using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;

var root=Path.GetFullPath(args[0]);
var scratch=Path.GetFullPath(args[1]);
if(!scratch.StartsWith(@"C:\sweet-temp\",StringComparison.OrdinalIgnoreCase)||Directory.Exists(scratch))throw new Exception("Expected a new Sweet Storage test directory");
var media=Path.Combine(scratch,"channel","media");
Directory.CreateDirectory(media);
// Only synthetic media in this fixture. Use real metadata to check the editorial contract.
var manifest=Path.Combine(scratch,"approved.sha256");
foreach(var item in File.ReadLines(Path.Combine(root,"approved.sha256"))){
    var bytes=System.Text.Encoding.UTF8.GetBytes(item[66..]);
    File.WriteAllBytes(Path.Combine(media,Path.GetFileName(item[66..])),bytes);
    File.AppendAllText(manifest,Convert.ToHexStringLower(SHA256.HashData(bytes))+"  "+item[66..]+"\n");
}
// Optional path to a private editorial draft. The running schedule stays untouched.
var candidate=args.Length>2?Path.GetFullPath(args[2]):Path.Combine(root,"edition.json");
var realStation=new Station(root); // verifies every SHA-256 in the actual media library
string json=File.ReadAllText(candidate),path=Path.Combine(scratch,"edition.json");
var draft=JsonSerializer.Deserialize<Edition>(json,JsonSerializerOptions.Web)!;
Check(draft.Stories.All(s=>realStation.Approved(s.Clip)),"every planned recording exists in the verified library");
Check(draft.Wire.DistinctBy(b=>b.Text).Count()==draft.Wire.Length,"distinct lab news");
File.WriteAllText(path,json);
var station=new Station(scratch);
station.Test();
long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds()/60*60000;
JsonElement At(int minutes)=>JsonSerializer.SerializeToElement(station.Get(now+minutes*60000),JsonSerializerOptions.Web);
void Check(bool ok,string message){
    if(!ok)throw new Exception(message);
    Console.WriteLine("PASS "+message);
}
var initial=At(0);
File.WriteAllText(path,"{");
var broken=At(1);
Check(broken.GetProperty("holding").GetBoolean(),"invalid JSON holds last good edition");
Check(initial.GetProperty("next").ToString()==broken.GetProperty("current").ToString(),"published minute stays unchanged");
var data=JsonNode.Parse(json)!;
data["stories"]![0]!["clip"]="../secret";
File.WriteAllText(path,data.ToJsonString());
Check(At(2).GetProperty("holding").GetBoolean(),"path outside approved set rejected");
data=JsonNode.Parse(json)!;
data["wire"]![0]!["text"]="Newly reviewed test";
File.WriteAllText(path,data.ToJsonString());
var updated=At(3);
Check(!updated.GetProperty("holding").GetBoolean()&&updated.GetProperty("next").ToString().Contains("Newly reviewed test"),"fresh headline appears in the queued minute");
var leap=At(120);
Check(leap.GetProperty("current").GetProperty("start").GetInt64()==now/1000+7200,"resynchronizes after clock jump");
File.AppendAllText(Directory.GetFiles(media)[0],"tamper");
try { _=new Station(scratch);throw new Exception("tamper accepted"); }
catch(InvalidDataException){ Console.WriteLine("PASS SHA-256 mismatch rejected"); }
using var http=new HttpClient(){BaseAddress=new Uri("http://127.0.0.1:8798")};
foreach(string forbidden in new[]{"/edition.json","/review/","/approved.sha256","/media/n64.mp4","/media/ds.mp4","/media/unknown.mp4","/AGENTS.md"}){
    using var response=await http.GetAsync(forbidden);
    Check((int)response.StatusCode==404,"private or excluded "+forbidden);
}
foreach(var line in File.ReadLines(Path.Combine(root,"approved.sha256"))){
    using var req=new HttpRequestMessage(HttpMethod.Get,"/"+line[66..]);
    req.Headers.Range=new System.Net.Http.Headers.RangeHeaderValue(0,63);
    using var res=await http.SendAsync(req);
    if((int)res.StatusCode!=206||res.Content.Headers.ContentLength!=64)throw new Exception("range test "+line);
}
Console.WriteLine("PASS every approved clip supports seeking");