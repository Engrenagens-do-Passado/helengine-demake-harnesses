using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Helen.Air;

record MediaDate(string FileHash,string SourceHash,DateOnly Date);
static class Provenance
{
    // Source dates stay attached to file hashes when clips are copied or replayed.
    public static void Build(string root,string game,string destination)
    {
        string Out(string file)=>Path.Combine(game,"output",file);
        static JsonElement Read(string name)=>JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(name));
        static string Field(JsonElement item,string key)=>item.GetProperty(key).GetString()??throw new InvalidDataException(key);
        var old=Read(Out("site-stream-audio/legacy-audit.json"));
        var original=Read(Out("site-pages-audio-validation.json"));
        var xbox=Read(Out("site-archive-audio-coverage.json")).GetProperty("records").EnumerateArray().Single(x=>
            x.GetProperty("representedByDelivery").GetBoolean() && Field(x,"key").StartsWith("x360/") &&
            x.GetProperty("hasAudioTrack").GetBoolean() && x.GetProperty("hashValid").GetBoolean());
        var dates=new Dictionary<string,MediaDate>();
        var manifest=File.ReadAllLines(Path.Combine(root,"approved.sha256"));
        foreach(var port in Library.Ports)
        {
            var name=Out($"site-stream-audio/{port.Key}/selection.json");
            JsonElement source=File.Exists(name)?Read(name).GetProperty("clips"):port.Key=="x360"?original:old;
            var hashes=new HashSet<string>();
            var cuts=new List<(string id,string sha)>();
            foreach(int scene in Enumerable.Range(0,3))
            {
                string id=Library.ClipId(port.Key,scene),rel=$"media/{id}.mp4";
                string digest=manifest.Single(line=>line.EndsWith("  "+rel,StringComparison.Ordinal))[..64];
                var record=source.EnumerateArray().Single(row=>Field(row,port.Key=="x360"?"path":"src").Split('?')[0]==rel);
                if(digest!=Field(record,"sha256"))throw new InvalidDataException("Different delivery "+id);
                if(port.Key!="x360" && (!record.GetProperty("audio").GetBoolean()||record.GetProperty("frames").GetInt32()!=900))
                    throw new InvalidDataException("Unverified media "+id);
                hashes.Add(port.Key=="x360"?Field(xbox,"sha256"):Field(record,"sourceSha256"));
                cuts.Add((id,digest));
            }
            string sourceHash=hashes.Single();
            if(!Library.Digest(sourceHash))throw new InvalidDataException("Missing original");
            string sub=port.Key switch { "gc"=>"gamecube", "ps1"=>"menu", _=>port.Key};
            string take=Directory.EnumerateFiles(Path.Combine(game,"footage",sub),"*"+sourceHash[..12]+".mp4").Single();
            using var file=File.OpenRead(take);
            if(Convert.ToHexStringLower(SHA256.HashData(file))!=sourceHash)throw new InvalidDataException("Original mismatch "+port.Key);
            string stamp=Regex.Match(Path.GetFileName(take),@"^(\d{8}-\d{6}Z)-").Groups[1].Value;
            var date=DateOnly.FromDateTime(DateTime.ParseExact(stamp,"yyyyMMdd-HHmmss'Z'",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal));
            foreach(var (id,sha) in cuts)dates.Add(id,new(sha,sourceHash,date));
            Console.WriteLine($"{port.Key} {stamp} {sourceHash[..12]} {cuts.Count} verified cuts");
        }
        using var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write);
        JsonSerializer.Serialize(output,dates,JsonSerializerOptions.Web);
    }
}