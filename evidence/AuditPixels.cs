using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Helen.Air;

static class AuditPixels
{
    sealed record Row(string Package,string PackageSha256,string Version,int Id,string Kind,string ExportSha256,
        string Format,int SelectedMip,int Width,int Height,string BulkFile,string BulkSha256,string Channels,long RgbaBytes,string RgbaSha256);
    sealed record Batch(string Query,string Provenance,int Count,int Errors,int Examined,bool Complete,Row[] Matches,string[] Diagnostics);
    sealed record Summary(int Examined,int Decoded,int Errors,bool Complete,int PackagesWithPixels,int UniqueImages,
        int DifferentBulkFile,long RgbaBytes);
    sealed record Entry(int Exports,string Hash,string Version);
    static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){RespectRequiredConstructorParameters=true};
    static T Read<T>(string path) {
        using var f=File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(f,Json)??throw new InvalidDataException("Empty "+typeof(T).Name);
    }
    static string Hash(string path) {
        using var f=File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(f));
    }
    static void Save(string path,byte[] bytes){
        using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
        file.Write(bytes);file.Flush(true);
    }
    static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
    static string Str(JsonElement e,string key)=>e.GetProperty(key).GetString()??throw new InvalidDataException(key);
    static int Num(JsonElement e,string key)=>e.GetProperty(key).GetInt32();
    static string Normalize(string p)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
    static bool Same(string a,string b)=>Normalize(a).Equals(Normalize(b),StringComparison.OrdinalIgnoreCase);
    static string Channels(string fmt)=>fmt switch{
        "PF_V8U8"=>"UV-signed-bits-in-RG-B0-A255",
        "PF_BC5"=>"RG-unorm-B0-A255",
        "PF_G8"=>"L-in-RGB-A255",
        "PF_DXT1" or "PF_DXT3" or "PF_DXT5" or "PF_A8R8G8B8"=>"RGBA",
        _=>throw new InvalidDataException("Not a reviewed texture format")
    };
    static void EnsureReport(Batch b,string source){
        Check(b.Query=="textura"&&Same(b.Provenance,source)&&b.Matches.Length==b.Count&&b.Count>0&&
            b.Errors==b.Diagnostics.Length&&b.Complete==(b.Errors==0)&&b.Count<=b.Examined,"Texture batch mismatch");
    }
    static Dictionary<string,string> Map(string root,string ext) {
        var options=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=false,AttributesToSkip=FileAttributes.ReparsePoint};
        return Directory.EnumerateFiles(root,"*."+ext,options).Where(x=>Path.GetExtension(x).Equals("."+ext,StringComparison.OrdinalIgnoreCase))
            .ToDictionary(f=>Path.GetRelativePath(root,f).Replace('\\','/'),f=>f,StringComparer.Ordinal);
    }
    static (Summary,Batch) Open(string file,string cli,string pkg,string summaryPath){
        var (status,output)=Survey.Invoke(cli,"resumo","--relatorio",file);
        var s=JsonSerializer.Deserialize<Summary>(output,Json)??throw new InvalidDataException();
        var b=Read<Batch>(file);EnsureReport(b,pkg);
        Check(status==(b.Complete?0:2)&&s.Examined==b.Examined&&s.Decoded==b.Count&&s.Errors==b.Errors&&s.Complete==b.Complete,
            "Summary mismatch");
        Save(summaryPath,System.Text.Encoding.UTF8.GetBytes(output));
        return (s,b);
    }
    static HashSet<(string,int)> Unread(Batch b,Dictionary<string,Entry> sources,HashSet<string> missing){
        var seen=new HashSet<(string,int)>();
        foreach(var message in b.Diagnostics){
            Check(!message.Contains("OutOfMemory",StringComparison.OrdinalIgnoreCase)&&
                  !message.Contains("memory",StringComparison.OrdinalIgnoreCase),"Incomplete due to memory");
            var i=message.IndexOf(" #",StringComparison.Ordinal);
            int j=message.IndexOf(": ",StringComparison.Ordinal);
            Check(j>0,"Ambiguous diagnostic");
            if(i>0&&i<j){
                string f=message[..i];
                int k=message.IndexOf(' ',i+2);
                Check(k>i+2&&int.TryParse(message.AsSpan(i+2,k-i-2),NumberStyles.None,CultureInfo.InvariantCulture,out var id)&&
                    sources.TryGetValue(f,out var table)&&id>0&&id<=table.Exports&&seen.Add((f,id)),"Invalid object diagnostic");
            }else{
                string f=message[..j];
                Check((missing.Contains(f)||sources.ContainsKey(f))&&seen.Add((f,0)),"Invalid package diagnostic");
            }
        }
        Check(missing.All(f=>seen.Contains((f,0)))&&b.Count+seen.Count(x=>x.Item2!=0)==b.Examined,"Incomplete diagnostics");
        return seen;
    }
    public static void Run(string tables,string harness,string reports,string audit,string station,string id,string? replay=null){
        var gameProof=TableProof.Load(station,id);
        var receipt=Read<TableReceipt>(Path.Combine(station,"review","proofs",id+".json"));
        var game=Target.ById(receipt.App);
        Check(game.Added,"Unreviewed texture scope");
        string manifest=Path.Combine(tables,"installs.json");
        var records=Read<JsonElement>(manifest).GetProperty("matches").EnumerateArray().ToArray();
        string appList=string.Join(",",records.Select(x=>Target.ById(Num(x,"appId")).SteamId));
        string cli=Path.Combine(harness,"ue3-harness.dll"),library=Path.Combine(harness,"Unreal3.dll");
        string tool=Hash(cli),reader=Hash(library);
        Check(!Directory.Exists(audit),"Use a new audit folder");
        Directory.CreateDirectory(audit);
        string Out(string name)=>Path.Combine(audit,name);
        var installCheck=Survey.Invoke(cli,"steam","--app",appList,"--limite","1","--saida",Out("installs.json"));
        Check(installCheck.Status==0&&Hash(manifest)==receipt.Manifest&&Hash(Out("installs.json"))==receipt.Manifest,
            "Steam source changed");
        var install=records.Single(x=>Num(x,"appId")==game.SteamId);
        Check(install.GetProperty("ready").GetBoolean()&&install.GetProperty("present").GetBoolean()&&
            Str(install,"name")==game.Name,"Unexpected edition");
        string pkg=Normalize(Path.Combine(Str(install,"path"),game.Packages));
        var part=receipt.Parts.Single(p=>p.Ext=="upk");
        var path=Path.Combine(tables,game.Key+"-upk.json");
        var index=Read<JsonElement>(path);
        var stamp=Read<JsonElement>(Path.Combine(tables,game.Key+"-upk.receipt.json"));
        Check(Hash(path)==part.Digest&&Str(stamp,"reportSha256")==part.Digest&&Str(stamp,"librarySha256")==receipt.Library&&
            Str(stamp,"appSha256")==receipt.Tool&&Num(stamp.GetProperty("summary"),"memoryFailures")==0&&
            Str(index,"query")=="conferir"&&Same(Str(index,"provenance"),pkg),"Unknown table source");
        var upks=Map(pkg,"upk");
        var sources=new Dictionary<string,Entry>(StringComparer.Ordinal);
        foreach(var p in index.GetProperty("matches").EnumerateArray()){
            var h=p.GetProperty("header").GetProperty("version");
            var version=Num(h,"version");var license=Num(h,"licensee");
            var fmt=$"{version}/{license} LE (0x{Num(h,"stamp"):x8})";
            var file=Str(p,"file");var digest=Str(p,"sha256");
            Check(game.Accept(version,license)&&!h.GetProperty("bigEndian").GetBoolean()&&
                upks.Remove(file,out var current)&&Hash(current)==digest&&
                sources.TryAdd(file,new(Num(p,"exports"),digest,fmt)),"Current package differs");
        }
        var failed=new List<string>();
        foreach(var problem in index.GetProperty("diagnostics").EnumerateArray()){
            var message=problem.GetString()!;
            var file=upks.Keys.Single(f=>message==f+" Unknown Unreal package signature.");
            failed.Add(Hash(upks[file]));
        }
        Check(failed.Count==upks.Count&&upks.Count==part.Errors&&sources.Count==part.Valid&&
            TableProof.Sha(JsonSerializer.SerializeToUtf8Bytes(failed))==part.ErrorDigest,"Unknown package failures");
        // A full invocation with the new library is authoritative for the current package scope.
        // Keep the historical UIArcPackage diagnostic in the superseded private run, never merge different readers.
        bool rerun=game.SteamId==50300 && replay!=null;
        var first=Path.Combine(reports,rerun?"verificacao-03":"ondas-2348",game.Key+".json");
        var second=Path.Combine(replay??Path.Combine(reports,"verificacao-03"),game.Key+".json");
        Check(!Same(first,second),"The original and repeated reports must have two sources");
        if(replay!=null){
            var run=JsonDocument.Parse(File.ReadAllText(Path.Combine(replay,"replay.json"))).RootElement;
            Check(Num(run,"app")==game.SteamId && Str(run,"query")=="textura" && Str(run,"files")=="*.upk" &&
                Str(run,"external")=="*.tfc" && Str(run,"cli").ToLowerInvariant()==tool &&
                Str(run,"reader").ToLowerInvariant()==reader && Str(run,"report").ToLowerInvariant()==Hash(second) &&
                run.GetProperty("started").GetDateTimeOffset()<=run.GetProperty("ended").GetDateTimeOffset() &&
                run.GetProperty("ended").GetDateTimeOffset()<=DateTimeOffset.UtcNow &&
                Num(run,"status") is 0 or 2, "Invalid replay record");
            Save(Out("replay.json"),File.ReadAllBytes(Path.Combine(replay,"replay.json")));
        }
        string original=Hash(first),currentReport=Hash(second);
        var (prior,oldBatch)=Open(first,cli,pkg,Out("initial-summary.json"));
        var (summary,b)=Open(second,cli,pkg,Out("summary.json"));
        Check(oldBatch.Matches.SequenceEqual(b.Matches),"Texture reports disagree on decoded records");
        Check(prior==summary,"Texture reports disagree on summary or diagnostics");
        var missing=upks.Keys.ToHashSet();
        var errors=Unread(b,sources,missing);
        Check(errors.SetEquals(Unread(oldBatch,sources,missing)),"Different texture failures in the two runs");
        int objectErrors=errors.Count(x=>x.Item2>0),packageErrors=errors.Count-objectErrors;
        var payloads=Map(pkg,"tfc");
        var checkedBulk=new Dictionary<string,string>();
        var seenRows=new HashSet<(string,int)>();
        var images=new HashSet<(string,int,int)>();
        long size=0;int external=0;
        foreach(var row in b.Matches){
            if(!sources.TryGetValue(row.Package,out var e))throw new InvalidDataException("Unverified texture package");
            Check(row.Version==e.Version&&row.Id>0&&row.Id<=e.Exports&&row.PackageSha256==e.Hash&&
                seenRows.Add((row.Package,row.Id))&&!errors.Contains((row.Package,row.Id))&&!errors.Contains((row.Package,0))&&
                row.Kind=="Texture2D"&&row.SelectedMip is >=0 and <64&&row.Width is >0 and <=32768&&row.Height is >0 and <=32768&&
                row.Channels==Channels(row.Format)&&row.RgbaBytes==4L*row.Width*row.Height&&Library.Digest(row.ExportSha256)&&
                Library.Digest(row.RgbaSha256)&&Library.Digest(row.BulkSha256), $"Unexpected decoded export {row.Id} ({row.Format}, {row.Version}, {e.Version})");
            if(row.BulkFile==row.Package)Check(row.BulkSha256==e.Hash,"Inline bulk mismatch");
            else {
                if(!checkedBulk.ContainsKey(row.BulkFile)){
                    if(!payloads.TryGetValue(row.BulkFile,out var cache))throw new InvalidDataException("Missing external source");
                    checkedBulk.Add(row.BulkFile,Hash(cache));
                }
                Check(checkedBulk[row.BulkFile]==row.BulkSha256,"External bulk mismatch");
                external++;
            }
            images.Add((row.RgbaSha256,row.Width,row.Height));
            size=checked(size+row.RgbaBytes);
        }
        int packages=b.Matches.Select(r=>r.Package).Distinct().Count();
        Check(size==summary.RgbaBytes&&images.Count==summary.UniqueImages&&packages==summary.PackagesWithPixels&&
            external==summary.DifferentBulkFile,"Different independent pixel totals");
        var samples=new List<DecodeSample>();
        foreach(var ext in new[]{false,true}){
            var row=b.Matches.Where(r=>(r.BulkFile!=r.Package)==ext&&r.Width is >=16 and <=1024&&r.Height is >=16 and <=1024&&
                r.Package.IndexOfAny(['*','?','<','>','"'])<0).OrderByDescending(r=>r.RgbaBytes).ThenBy(r=>r.Package,StringComparer.Ordinal)
                .ThenBy(r=>r.Id).First();
            var output=Out(ext?"external.json":"inline.json");
            string[] args=["textura","--raiz",pkg,"--arquivo",row.Package,"--id",row.Id.ToString(CultureInfo.InvariantCulture),
                "--externos","*.tfc","--saida",output,"--limite","1"];
            Save(output+".arguments.json",JsonSerializer.SerializeToUtf8Bytes(args));
            var (status,_)=Survey.Invoke(cli,args);
            var check=Read<Batch>(output);
            EnsureReport(check,pkg);
            Check(status==0&&check.Complete&&check.Examined==1&&check.Matches.Single()==row,"Independent pixel sample differs");
            samples.Add(new(row.PackageSha256,row.Id,row.Width,row.Height,row.RgbaSha256,row.ExportSha256,row.BulkSha256,Hash(output)));
        }
        Check(tool==Hash(cli)&&reader==Hash(library)&&original==Hash(first)&&currentReport==Hash(second),"Audit changed in progress");
        var proof=new DecodeReceipt(game.SteamId,currentReport,original,gameProof.Fingerprint,tool,reader,DateTimeOffset.UtcNow,b.Examined,
            b.Count,images.Count,objectErrors,packageErrors,packages,external,size,samples.ToArray());
        var content=JsonSerializer.SerializeToUtf8Bytes(proof,TableProof.Strict);
        var key=DecodeProof.Name(proof,content);
        var verified=DecodeProof.Check(key,content);
        Save(Out("receipt.json"),content);
        Save(Path.Combine(station,"review","proofs",key+".json"),content);
        Check(DecodeProof.Load(station,key)==verified,"Reload changed");
        Console.WriteLine($"{game.Key} {key} decoded={b.Count}/{b.Examined} images={images.Count} objectErrors={objectErrors} packageErrors={packageErrors} checks={samples.Count}");
    }
}