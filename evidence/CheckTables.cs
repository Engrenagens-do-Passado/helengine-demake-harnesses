using System.Security.Cryptography;
using System.Text.Json;
using Helen.Air;

static class CheckTables
{
    static string String(JsonElement e,string name)=>e.GetProperty(name).GetString()??throw new InvalidDataException(name);
    static int Int(JsonElement e,string name)=>e.GetProperty(name).GetInt32();
    static bool Bool(JsonElement e,string name)=>e.GetProperty(name).GetBoolean();
    static string Hash(string path) {
        using var f=File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(f));
    }
    static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
    static string Normalize(string root)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    static bool At(string a,string b)=>Normalize(a).Equals(Normalize(b),StringComparison.OrdinalIgnoreCase);
    public static void Verify(string directory,string harness,string root)
    {
        string PathIn(string name)=>Path.Combine(directory,name);
        var manifests=PathIn("installs.json");
        var local=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(manifests));
        Check(String(local,"query")=="steam" && Bool(local,"complete")&&Int(local,"errors")==0 &&
            Int(local,"count")>0 && Int(local,"count")==local.GetProperty("matches").GetArrayLength(),"incomplete local inventory");
        var app=Hash(Path.Combine(harness,"ue3-harness.dll"));
        var reader=Hash(Path.Combine(harness,"Unreal3.dll"));
        var folder=Directory.CreateDirectory(Path.Combine(root,"review","proofs")).FullName;
        var options=new EnumerationOptions{RecurseSubdirectories=true, AttributesToSkip=FileAttributes.ReparsePoint, IgnoreInaccessible=false};
        var requested=local.GetProperty("matches").EnumerateArray().Select(x=>Target.ById(Int(x,"appId"))).ToArray();
        Check(requested.Distinct().Count()==requested.Length,"Repeated install");
        foreach(var game in requested){
            var install=local.GetProperty("matches").EnumerateArray().Single(x=>Int(x,"appId")==game.SteamId);
            Check(Bool(install,"ready") && Bool(install,"present") && String(install,"name")==game.Name,"Edition mismatch");
            string packages=Normalize(Path.Combine(String(install,"path"),game.Packages));
            var entries=new List<TableSlice>();
            foreach(var ext in game.Extensions){
                string basename=game.Key+"-"+ext;
                var path=PathIn(basename+".json");
                var r=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(PathIn(basename+".receipt.json")));
                Check(String(r,"id")==game.Key&&Int(r,"app")==game.SteamId&&String(r,"ext")==ext &&
                    String(r,"appSha256")==app&&String(r,"librarySha256")==reader,"Wrong reader or edition");
                var args=r.GetProperty("command").EnumerateArray().Select(x=>x.GetString()).ToArray();
                Check(args.Length==(ext=="xxx"?11:9)&&args[0]=="conferir" && args[1]=="--raiz" && At(args[2]!,packages) &&
                    args[3]=="--arquivo"&&args[4]=="*."+ext&&args[5]=="--saida"&&At(args[6]!,path)&&
                    (ext!="xxx"||args[9]=="--lzo"&&args[10]=="*.xxx"),"Unverified selection");
                var begin=r.GetProperty("start").GetDateTimeOffset();
                var finish=r.GetProperty("finish").GetDateTimeOffset();
                Check(begin<=finish && finish<=DateTimeOffset.UtcNow && File.GetLastWriteTimeUtc(path)<=finish.UtcDateTime.AddSeconds(2),"Report date mismatch");
                var content=File.ReadAllBytes(path);
                var digest=TableProof.Sha(content);
                Check(digest==String(r,"reportSha256"),"Report changed");
                var source=JsonSerializer.Deserialize<JsonElement>(content);
                var summary=r.GetProperty("summary");
                int examined=Int(source,"examined"),valid=Int(source,"count"),errors=Int(source,"errors");
                Check(String(source,"query")=="conferir" && At(String(source,"provenance"),packages) &&
                    Int(r,"status")== (errors==0?0:2) && Bool(source,"complete")== (errors==0) &&
                    Bool(summary,"complete")== (errors==0) && valid==Int(summary,"valid") && errors==Int(summary,"errors") &&
                    examined==Int(summary,"examined") && valid+errors==examined &&
                    valid==source.GetProperty("matches").GetArrayLength()&&errors==source.GetProperty("diagnostics").GetArrayLength(),"Table counts disagree");
                var originals=Directory.EnumerateFiles(packages,"*."+ext,options).Where(x=>Path.GetExtension(x).Equals("."+ext,StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(x=>Path.GetRelativePath(packages,x).Replace('\\','/'),x=>x,StringComparer.OrdinalIgnoreCase);
                Check(originals.Count==examined,"File list changed");
                long imports=0,exports=0;var versions=new Dictionary<(int v,int r),int>();
                foreach(var x in source.GetProperty("matches").EnumerateArray()){
                    if(!originals.Remove(String(x,"file"),out var sourceFile))throw new InvalidDataException("Unknown or repeated package");
                    var head=x.GetProperty("header");
                    var version=head.GetProperty("version");
                    Check(!Bool(version,"bigEndian") && game.Accept(Int(version,"version"),Int(version,"licensee")),"Unexpected UE3 version");
                    var rev=(Int(version,"version"),Int(version,"licensee"));
                    versions[rev]=versions.GetValueOrDefault(rev)+1;
                    Check(Int(head,"imports")==Int(x,"imports")&&Int(head,"exports")==Int(x,"exports") &&
                        Int(x,"imports")>=0&&Int(x,"exports")>=0&&Int(x,"expandedBytes")>0&&Library.Digest(String(x,"expandedSha256")),"Invalid table counts");
                    Check(new FileInfo(sourceFile).Length==Int(x,"bytes")&&Hash(sourceFile)==String(x,"sha256"),"Current source hash differs");
                    imports+=Int(x,"imports");exports+=Int(x,"exports");
                }
                var failed=new List<string>();
                foreach(var raw in source.GetProperty("diagnostics").EnumerateArray()){
                    var issue=raw.GetString()??throw new InvalidDataException("Missing diagnostic");
                    var name=originals.Keys.Single(n=>issue.StartsWith(n+" ",StringComparison.Ordinal));
                    failed.Add(Hash(originals[name]));
                    originals.Remove(name);
                }
                Check(originals.Count==0 && imports==summary.GetProperty("imports").GetInt64() &&
                    exports==summary.GetProperty("exports").GetInt64(),"Partial summary mismatch");
                entries.Add(new(ext,examined,valid,errors,imports,exports,finish,digest,TableProof.Sha(JsonSerializer.SerializeToUtf8Bytes(failed)),
                    game.Added?versions.OrderBy(pair=>pair.Key).Select(pair=>new RevisionCount(pair.Key.v,pair.Key.r,pair.Value)).ToArray():null));
            }
            var receipt=new TableReceipt(game.SteamId,app,reader,Hash(manifests),entries.ToArray());
            var bytes=JsonSerializer.SerializeToUtf8Bytes(receipt,TableProof.Strict);
            var id=TableProof.Id(receipt,bytes);
            var checkedProof=TableProof.Check(id,bytes);
            var file=Path.Combine(folder,id+".json");
            if(!File.Exists(file)){
                using var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write);f.Write(bytes);f.Flush(true);
            }
            var reloaded=TableProof.Load(root,id);
            Check(reloaded==checkedProof && Hash(file)==checkedProof.Fingerprint,"Saved receipt changed");
            Console.WriteLine($"{game.Key} {id} {checkedProof.Tables!.Valid}/{checkedProof.Tables.Examined} errors {checkedProof.Tables.Errors}");
        }
    }
}