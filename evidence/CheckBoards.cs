using Helen.Air;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static Helen.Air.BoardData;

static class CheckBoards
{
    static string FileHash(string path){
        var info=new FileInfo(path);
        Need(info.Exists&&info.LinkTarget==null);
        using var input=info.OpenRead();
        return Convert.ToHexStringLower(SHA256.HashData(input));
    }
    static JsonElement Verified(string path,string expected){
        var bytes=File.ReadAllBytes(path);
        Need(Hash(bytes)==expected);
        return JsonSerializer.Deserialize<JsonElement>(bytes);
    }
    static string Str(this JsonElement obj,string key)=>obj.GetProperty(key).GetString()??throw new InvalidDataException(key);
    static int Num(this JsonElement obj,string key)=>obj.GetProperty(key).GetInt32();
    static void Save(string path,byte[] content){
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);stream.Write(content);
    }
    static ScanLine[] Count(string game,string summary){
        var world=Path.Combine(game,"output","mundo","steam");
        var input=Path.Combine(world,"tabelas-sete-001");
        var report=Verified(summary,Summary);
        Need(FileHash(Path.Combine(world,"resumo-sete-002","resumo.json"))==Summary && report.Str("inventorySha256")==BoardData.Inventory && report.GetProperty("partial").GetBoolean());
        var source=Verified(Path.Combine(input,"acervo.json"),BoardData.Inventory);
        var groups=source.GetProperty("targets").EnumerateArray().ToArray();
        var policy=Verified(Path.Combine(input,"configuration.json"),source.Str("configurationSha256")).GetProperty("targets").EnumerateArray().ToArray();
        var lines=report.GetProperty("sources").EnumerateArray().ToArray();
        Need(groups.Length==Targets.Length && lines.Length==groups.Length && policy.Length==groups.Length);
        var results=new List<ScanLine>();
        for(int i=0;i<groups.Length;i++){
            var id=Targets[i].Item;
            var group=groups[i];var item=lines[i];var rule=policy[i];
            Need(group.Str("id")==id && item.Str("id")==id && rule.Str("id")==id && group.Str("details")==id+".files.jsonl" &&
                group.Num("readErrors")==0 && group.Num("convertedObjects")==0 && !group.GetProperty("incompleteInstallation").GetBoolean());
            var ledger=Path.Combine(input,id+".files.jsonl");
            string checksum=item.Str("ledgerHash");
            Need(FileHash(ledger)==checksum);
            var extensions=rule.GetProperty("expectedExtensions").EnumerateArray().Select(x=>x.GetString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int read=0,failed=0,extra=0,exports=0;
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string row in File.ReadLines(ledger)){
                using var parsed=JsonDocument.Parse(row);
                var entry=parsed.RootElement;
                var file=entry.Str("file");
                Need(paths.Add(file) && entry.Num("convertedObjects")==0);
                string ext=Path.GetExtension(file);
                var proof=entry.GetProperty("proof");
                bool counted=proof.ValueKind==JsonValueKind.Object;
                bool error=entry.GetProperty("failure").ValueKind==JsonValueKind.String;
                bool configured=extensions.Contains(ext)||id=="gears"&&ext.Equals(".comp",StringComparison.OrdinalIgnoreCase);
                bool wanted=!ext.Equals(".tfc",StringComparison.OrdinalIgnoreCase) && (configured||entry.Str("category")=="package-prefix");
                Need(!(error&&counted) && (error||counted)==wanted && entry.Num("tablesRead")==(counted?1:0));
                if(!wanted)continue;
                if(!configured)extra++;
                if(error){
                    Need(entry.Str("failure").Length>0);
                    failed++;
                }else{
                    int amount=proof.Num("Exports");
                    Need(amount>=0&&Library.Digest(proof.Str("Sha256")));
                    read++;
                    exports=checked(exports+amount);
                }
            }
            var declared=item.GetProperty("total");
            Need(FileHash(ledger)==checksum && paths.Count==group.Num("files") &&
                read==group.Num("tablesRead")&&read==declared.Num("read")&&failed==declared.Num("failures") &&
                extra==item.GetProperty("otherExtensions").Num("examined")&&read+failed==declared.Num("examined")&&exports==declared.Num("exports"));
            results.Add(new(id,read,failed,extra,exports,checksum));
            Console.WriteLine($"{id} {read}/{read+failed} failures {failed} other {extra}");
        }
        var sum=report.GetProperty("all");
        Need(results.Sum(x=>x.Read)==sum.Num("read") && results.Sum(x=>x.Failed)==sum.Num("failures") &&
            results.Sum(x=>x.Exports)==sum.Num("exports"));
        return results.ToArray();
    }

    static string Extract(string path,int frame,int hz,int width,int height,string directory){
        // Seek to an exact integral second, then count presented frames. Do not crop, draw on, or re-time the source.
        var info=new ProcessStartInfo("ffmpeg"){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true};
        foreach(string option in new[]{"-nostdin","-v","error","-xerror","-threads","2","-ss",(frame/hz).ToString(CultureInfo.InvariantCulture),
            "-i",path,"-map","0:v:0","-an","-sn","-dn","-map_metadata","-1","-vf",$"select=eq(n\\,{frame%hz})",
            "-fps_mode","passthrough","-frames:v","1","-pix_fmt","rgb24","-threads","1","-c:v","png","-f","image2pipe","pipe:1"})
            info.ArgumentList.Add(option);
        using var job=Process.Start(info)!;
        using var stream=new MemoryStream();
        job.StandardOutput.BaseStream.CopyTo(stream);
        job.WaitForExit();Need(job.ExitCode==0);
        byte[] bytes=stream.ToArray();Png(bytes,width,height);
        var key=Hash(bytes);Save(Path.Combine(directory,key+".png"),bytes);
        return key;
    }

    public static void Run(string station,string game,string summary,string destination){
        if(Path.Exists(destination))throw new IOException("Use new output directory.");
        var lines=Count(game,summary);
        var route=Verified(Path.Combine(game,"output","route","inputs-20261216-183245","index.json"),BoardData.Index);
        var original=route.GetProperty("source");var clock=route.GetProperty("clock");
        Need(original.Str("video")=="obs/20261216-183245Z-obs-pc-f4b3c5228738.mp4" && original.Str("videoSha256")==Reference && clock.Num("fps")==60);
        var file=Path.Combine(game,"footage",original.Str("video"));
        var range=route.GetProperty("sections").EnumerateArray().Single(s=>s.Str("name")=="replay");
        var dates=Path.Combine(station,"air","dates.json");
        var library=new Library(station,dates);
        var records=JsonSerializer.Deserialize<Dictionary<string,MediaDate>>(File.ReadAllBytes(dates),JsonSerializerOptions.Web)!;
        Need(FileHash(file)==Reference);
        var folder=Directory.CreateDirectory(Path.Combine(destination,"stills")).FullName;
        var pairs=new List<StillPair>();
        foreach(var (clip,start,cut) in Shots){
            Need(start>=range.Num("startFrame")&&start<range.Num("endFrameExclusive")&&cut>=0&&cut<900);
            var proof=library.Media[clip];
            var meta=records[clip];
            var take=Directory.EnumerateFiles(Path.Combine(game,"footage",clip.StartsWith("ps1-",StringComparison.Ordinal)?"menu":proof.Platform.Key),
                "*-"+meta.SourceHash[..12]+".mp4",SearchOption.TopDirectoryOnly).Single();
            Need(FileHash(take)==meta.SourceHash && Path.GetFileName(take)[..8]==meta.Date.ToString("yyyyMMdd",CultureInfo.InvariantCulture));
            string path=library.Playable(clip)!;
            var reference=Extract(file,start,60,1920,1080,folder);
            var image=Extract(path,cut,30,clip=="ps1-cell"?640:768,clip=="ps1-cell"?480:432,folder);
            Need(FileHash(path)==proof.Fingerprint);
            pairs.Add(new(clip,start,cut,reference,image,proof.Fingerprint,meta.SourceHash,meta.Date,new(2026,12,16)));
            Console.WriteLine($"{clip} frames {start}/{cut} digest {reference[..12]} / {image[..12]}");
        }
        Need(FileHash(file)==Reference);
        var receipt=new BoardReceipt(1,DateOnly.FromDateTime(DateTime.UtcNow),Reference,BoardData.Index,Summary,BoardData.Inventory,lines,pairs.ToArray());
        var checks=Check(receipt);
        var manifest=JsonSerializer.SerializeToUtf8Bytes(receipt,JsonSerializerOptions.Web);
        Save(Path.Combine(destination,"frameset.json"),manifest);
        Console.WriteLine($"pass {checks.Read}/{checks.Total} failed={checks.Errors} receipt={Hash(manifest)}");
    }
}
