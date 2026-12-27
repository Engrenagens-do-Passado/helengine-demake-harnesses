using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using static System.IO.Path;

static string Hash(string file) {
    using var stream = File.OpenRead(file);
    return Convert.ToHexStringLower(SHA256.HashData(stream));
}
static void Require(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
static void Store(string source, string dest, string hash) {
    Require(Hash(source)==hash, source);
    Directory.CreateDirectory(GetDirectoryName(dest)!);
    if (!File.Exists(dest)) File.Copy(source, dest, false);
    Require(Hash(dest)==hash, dest);
}
static string Run(string exe, params string[] args) {
    var info = new ProcessStartInfo(exe){RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true};
    foreach (var arg in args) info.ArgumentList.Add(arg);
    using var p=Process.Start(info)!;
    var text=p.StandardOutput.ReadToEnd();
    p.WaitForExit();
    Require(p.ExitCode==0,exe);
    return text;
}
static bool Clip(string file) => Regex.IsMatch(file,@"^media/(?:(?:ps1|ps2|ps3|psp|dc|gc|windows|xbox|x360)(?:-cell|-choice)?|n64-(?:cell|choice|replay))\.mp4\z");
static bool News(string file) => Regex.IsMatch(file,@"\.(cs|cpp|h|inc|md|txt|ps1|js|py|json|jsonl|log|mp4|mkv|mov|webm|jpg|png|csproj|slnx|csv|wav|html|css|hlsl|glsl)$",RegexOptions.IgnoreCase)
    && !Regex.IsMatch(file,@"(^|/)(\.git|bin|obj|node_modules|\.vs|private|credentials|references|thumbs)(/|$)|\.local\.",RegexOptions.IgnoreCase);
static string Topic(string repo,string path) {
    string id=repo+"/"+path;
    if(Regex.IsMatch(id,@"batman|arkham|bmgame",RegexOptions.IgnoreCase))return "Batman: Arkham Asylum";
    if(Regex.IsMatch(id,@"bioshock|infinite|xgame/cookedpcconsole",RegexOptions.IgnoreCase))return "BioShock Infinite";
    if(Regex.IsMatch(id,@"mirror(s|['’]s)?([ \-_.]?edge|\b|[-_.])|tdgame",RegexOptions.IgnoreCase))return "Mirror’s Edge";
    if(Regex.IsMatch(id,@"bulletstorm|stormgame/",RegexOptions.IgnoreCase))return "Bulletstorm: Full Clip Edition";
    if(Regex.IsMatch(id,@"spec[ ._\-]?ops|srgame/",RegexOptions.IgnoreCase))return "Spec Ops: The Line";
    if(Regex.IsMatch(id,@"dishonored",RegexOptions.IgnoreCase))return "Dishonored";
    if(repo=="ue3-harness"||id.Contains("ue3",StringComparison.OrdinalIgnoreCase))return "UE3 Harness";
    if(repo.StartsWith("helengine."))return "Helengine";
    return repo=="engrenagens"?"Engrenagens do Passado":"Review";
}
if(args[0]=="test"){
    Require(Topic("engrenagens","output/mundo/texturas-ue3/mirror-me1.json")=="Mirror’s Edge"&&
        Topic("engrenagens","output/batman-upk.json")=="Batman: Arkham Asylum"&&Topic("engrenagens","output/bioshock-xxx.json")=="BioShock Infinite"&&
        Topic("engrenagens","output/steam/dishonored.files.jsonl")=="Dishonored"&&
        Topic("engrenagens","output/spec-ops.json")=="Spec Ops: The Line"&&Topic("bulletstorm","StormGame/level.upk")=="Bulletstorm: Full Clip Edition"&&
        Topic("helengine.files","assets/AssetSerializer.cs")=="Helengine"&&Topic("helengine.core","render/Reducer.cs")=="Helengine"&&Topic("ue3-harness","README.md")=="UE3 Harness","targets");
    Require(Clip("media/n64-replay.mp4") && Clip("media/psp.mp4") && !Clip("media/n64.mp4") && !Clip("media/ds-cell.mp4") && !Clip("media/../psp.mp4"),"allowlist");
    Require(News("output/proof.jsonl") && News("output/report.json") && News("footage/raw/failed.mp4") && News("src/change.cs") && !News("settings/review.local.json") && !News("src/obj/f.cs"),"news");
    Console.WriteLine("PASS media rules and private news filters"); return;
}
if(args[0]=="prepare"){
    string source=GetFullPath(args[1]), target=GetFullPath(args[2]);
    Require(Hash(source+".sha256")=="f40898418357ea49161e602bd4a91bb6e83cd4a88a9e544340c019ab6f004327","manifest identity");
    var hashes=new Dictionary<string,string>();
    foreach(var line in File.ReadLines(source+".sha256")){
        var f=line[66..];
        bool artwork = f is "barlow-web.woff2" or "OFL-web.txt" or "helen.png" or "lilita-one.woff2" or "OFL-Lilita.txt"
            || Regex.IsMatch(f,@"^logos/(ps1|ps2|ps3|psp|xbox|x360|gc|dc|n64|windows)\.svg$");
        if(!Clip(f) && !artwork) continue;
        var dest=Combine(target,f);
        Store(Combine(source,f),dest,line[..64]);
        if(!Clip(f))continue;
        var data=JsonDocument.Parse(Run("ffprobe","-v","error","-show_entries","stream=codec_name,channels,nb_frames,duration","-of","json",dest)).RootElement.GetProperty("streams");
        Require(data.GetArrayLength()==2 && data[0].GetProperty("codec_name").GetString()=="h264" && data[0].GetProperty("nb_frames").GetString()=="900" &&
            data[1].GetProperty("codec_name").GetString()=="aac" && data[1].GetProperty("channels").GetInt32()==2 &&
            data[0].GetProperty("duration").GetString()=="30.000000", f);
        double a=double.Parse(data[1].GetProperty("duration").GetString()!,System.Globalization.CultureInfo.InvariantCulture);
        if(Math.Abs(a-30)>.025) Console.WriteLine($"{f}: original AAC {a} s");
        Require(a>29 && a<31, f);
        hashes.Add(f,line[..64]);
    }
    Require(hashes.Count==30,"Incomplete reel");
    Store(args[3],Combine(target,"helengine.png"),Hash(args[3]));
    var receipt=Combine(GetDirectoryName(target)!,"approved.sha256");
    string body=string.Concat(hashes.Select(h=>$"{h.Value}  {h.Key}\n"));
    if(File.Exists(receipt)) Require(File.ReadAllText(receipt)==body,"Changed edition");
    else File.WriteAllText(receipt,body);
    Console.WriteLine($"{hashes.Count} approved clips. SHA-256, 900 frames, 30 s, H264 and stereo AAC verified.");return;
}
if(args[0] is not ("scan" or "watch")) throw new ArgumentException("test | prepare | scan | watch");
var inbox=GetFullPath(args[1]);
Directory.CreateDirectory(inbox);
bool full=args.Length==4 && args[2]=="--sources";
var config=full?JsonSerializer.Deserialize<Source[]>(File.ReadAllBytes(args[3]),JsonSerializerOptions.Web)!:
    args.Skip(2).Select(x=>new Source(GetFileName(x),GetFullPath(x),"git",null)).ToArray();
if(config.Length==0 || config.Any(x=>x.Mode is not ("git" or "packages" or "reports") || !IsPathRooted(x.Root)))
    throw new ArgumentException("Check the source list");
var previous=new Dictionary<string,State>(StringComparer.OrdinalIgnoreCase);
var opts=new EnumerationOptions {RecurseSubdirectories=false,AttributesToSkip=FileAttributes.ReparsePoint, IgnoreInaccessible=false};
IEnumerable<FileInfo> Items(DirectoryInfo dir,Source source) {
    foreach(var file in dir.EnumerateFiles("*",opts)) {
        if(source.Mode=="packages"){
            if(source.Extensions?.Contains(file.Extension,StringComparer.OrdinalIgnoreCase)==true)yield return file;
        } else if(News(file.FullName.Replace('\\','/')))yield return file;
    }
    foreach(var sub in dir.EnumerateDirectories("*",opts)){
        if(!News(sub.Name+"/item.md") || sub.Name.StartsWith('.'))continue;
        foreach(var f in Items(sub,source))yield return f;
    }
}
bool started=false;
do {
    var changes=new List<Change>();var errors=new List<string>();
    var counts=new Dictionary<string,int>();
    foreach(var source in config) {
        var root=GetFullPath(source.Root);
        try {
            var dirty=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(source.Mode=="git"){
                string top=Run("git","-C",root,"rev-parse","--show-toplevel").Trim();
                string basePath=GetRelativePath(top,root).Replace('\\','/');
                var lines=Run("git","--no-optional-locks","-C",root,"status","--porcelain","-z","-uall","--",".")
                    .Split('\0',StringSplitOptions.RemoveEmptyEntries);
                for(int k=0;k<lines.Length;k++){
                    var line=lines[k];if(line.Length<4)continue;
                    string relative=line[3..];
                    if(basePath=="."||relative.StartsWith(basePath+"/",StringComparison.OrdinalIgnoreCase))
                        dirty.Add(basePath=="."?relative:relative[(basePath.Length+1)..]);
                    if(line[0] is 'R' or 'C'||line[1] is 'R' or 'C')k++;
                }
            }
            var observed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var f in Items(new DirectoryInfo(root),source)){
                string path=GetRelativePath(root,f.FullName).Replace('\\','/');
                string key=source.Tag+"/"+path;
                observed.Add(key);
                var now=new State(f.Length,f.LastWriteTimeUtc,dirty.Contains(path));
                if(!previous.TryGetValue(key,out var old)||old!=now){
                    string status=old!=null?"updated":started?"added":"baseline";
                    previous[key]=now;
                    changes.Add(new(source.Tag,path,now.Utc,now.Size,now.Dirty,Topic(source.Tag,path),status));
                }
            }
            foreach(string missing in previous.Keys.Where(k=>k.StartsWith(source.Tag+"/",StringComparison.OrdinalIgnoreCase)&&!observed.Contains(k)).ToArray()){
                string path=missing[(source.Tag.Length+1)..];
                changes.Add(new(source.Tag,path,DateTime.UtcNow,0,false,Topic(source.Tag,path),"missing"));
                previous.Remove(missing);
            }
            counts.Add(source.Tag,observed.Count);
        }catch(Exception e){errors.Add($"{source.Tag} {e.GetType().Name}");}
    }
    var stamp=DateTime.UtcNow;
    if(changes.Count>0||errors.Count>0){
        var file=Combine(inbox,stamp.ToString("yyyyMMdd-HHmmss-fff")+".json");
        var sorted=changes.OrderByDescending(row=>row.utc).ToArray();
        using var output=new FileStream(file,FileMode.CreateNew);
        JsonSerializer.Serialize(output,new {review="private candidates only",errors,counts,changes=sorted},new JsonSerializerOptions{WriteIndented=true});
        Console.WriteLine($"{changes.Count} files, {errors.Count} errors. {file}");
        foreach(var item in sorted.Take(6))Console.WriteLine(item);
        foreach(var e in errors)Console.Error.WriteLine(e);
    }
    Console.WriteLine($"{stamp:O} {string.Join(", ",counts.Select(c=>c.Key+"="+c.Value))} errors={errors.Count}");
    started=true;
    if(args[0]=="scan"){if(errors.Count>0)Environment.ExitCode=2;return;}
    Thread.Sleep(TimeSpan.FromMinutes(2));
} while(true);
record Source(string Tag,string Root,string Mode,string[]? Extensions);
record State(long Size,DateTime Utc,bool Dirty);
record Change(string repo,string path,DateTime utc,long bytes,bool uncommitted,string topic,string status);