using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Helen.Air;

static class AudioLevels
{
    record Levels(double Integrated,double Range,double TruePeak,double Silence,double Longest);
    record Source(string Id,string Hash,int Rate,int Channels,double Duration,Levels Level);
    static void Check(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}
    static string Hash(string file){
        using var f=File.OpenRead(file);
        return Convert.ToHexStringLower(SHA256.HashData(f));
    }
    static (string Output,string Log) RunTool(string exe, params string[] args){
        var start=new ProcessStartInfo(exe){CreateNoWindow=true,UseShellExecute=false,
            RedirectStandardError=true,RedirectStandardOutput=true};
        foreach(var arg in args)start.ArgumentList.Add(arg);
        start.Environment["AV_LOG_FORCE_NOCOLOR"]="1";
        using var p=Process.Start(start)??throw new IOException("Cannot start audio tool");
        var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
        if(!p.WaitForExit(55000)){p.Kill();throw new InvalidOperationException("Audio measurement timeout");}
        Check(p.ExitCode==0,exe+" returned "+p.ExitCode);
        return(stdout.Result,stderr.Result);
    }
    static double Value(string text){
        if(double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var d)&&double.IsFinite(d))return d;
        throw new InvalidDataException("Invalid audio value");
    }
    static Levels Parse(string text,double duration){
        double Read(string name,string unit){
            var found=Regex.Matches(text,@"(?m)^\s*"+name+@":\s+(-?[0-9]+(?:\.[0-9]+)?)\s+"+unit+@"\s*$");
            Check(found.Count==1,"Missing or repeated audio measure "+name);
            return Value(found.Single().Groups[1].Value);
        }
        var lengths=Regex.Matches(text,@"\bsilence_duration:\s*([0-9.]+)").Select(x=>Value(x.Groups[1].Value)).ToArray();
        Check(lengths.Length==Regex.Matches(text,@"\bsilence_start:").Count&&
            lengths.All(s=>s>=0)&&lengths.Sum()<=duration+.1,"Inconsistent silence windows");
        var result=new Levels(Read("I","LUFS"),Read("LRA","LU"),Read("Peak","dBFS"),lengths.Sum(),lengths.DefaultIfEmpty().Max());
        Check(result.Integrated is >=-70 and <=10&&result.TruePeak is >=-95 and <=20&&result.Range>=0,"Meter out of range");
        return result;
    }
    static void Test(){
        const string sample="  I: -18.9 LUFS\n  LRA: 3.1 LU\n  Peak: -1.5 dBFS\nsilence_start: 0\nsilence_end: 0.7 | silence_duration: 0.7\n";
        Check(Parse(sample,30)==new Levels(-18.9,3.1,-1.5,0.7,0.7),"Meter fixture");
        foreach(var bad in new[]{sample+sample,sample.Replace("-18.9","-inf"),sample.Replace("0.7","31.1"),sample+"silence_start: 1\n"}){
            try{Parse(bad,30);}catch(InvalidDataException){continue;}
            throw new InvalidDataException("Invalid fixture accepted");
        }
        Console.WriteLine("PASS levels / invalid, empty, inconsistent and duplicate windows");
    }
    public static void Run(string project,string folder){
        Test();
        Check(!Directory.Exists(folder),"Choose new evidence folder");
        Directory.CreateDirectory(folder);
        var library=new Library(project,Path.Combine(project,"air","dates.json"));
        var items=new List<Source>();
        foreach(var p in library.Media.Values.OrderBy(p=>p.Id)){
            string file=library.Playable(p.Id)??throw new InvalidDataException("Unverified recording");
            var raw=RunTool("ffprobe","-v","error","-select_streams","a","-show_entries","stream=codec_name,channels,sample_rate,channel_layout,duration","-of","json",file);
            using var doc=JsonDocument.Parse(raw.Output);
            var info=doc.RootElement.GetProperty("streams").EnumerateArray().Single();
            int rate=int.Parse(info.GetProperty("sample_rate").GetString()!,CultureInfo.InvariantCulture);
            int count=info.GetProperty("channels").GetInt32();
            double duration=Value(info.GetProperty("duration").GetString()!);
            Check(p.HasAudio&&p.Seconds==30&&count==2&&rate is 44100 or 48000&&duration is >=29.8 and <=30.1&&
                info.GetProperty("codec_name").GetString()=="aac","Unexpected recording "+p.Id);
            var ff=RunTool("ffmpeg","-nostdin","-nostats","-hide_banner","-loglevel","info","-threads","1","-filter_threads","1",
               "-i",file,"-map","0:a:0","-af","silencedetect=noise=-60dB:d=0.4,ebur128=peak=true:framelog=verbose","-f","null","-");
            File.WriteAllText(Path.Combine(folder,p.Id+".log"),ff.Log);
            var stats=Parse(ff.Log,duration);
            Check(Hash(file)==p.Fingerprint,"Recording changed while reading");
            items.Add(new(p.Id,p.Fingerprint,rate,count,duration,stats));
        }
        var ordered=items.OrderBy(x=>x.Level.Integrated).ToArray();
        Check(ordered.Length==30&&ordered.Select(x=>x.Hash).Distinct().Count()==30,"Incomplete measurements");
        var docOut=new{checkedAt=DateTimeOffset.UtcNow,signal="original gameplay cuts",cutoffDb=-60,minSilenceSeconds=.4,
            ffmpeg=RunTool("ffmpeg","-version").Output.Split('\n')[0].Trim(),items=ordered};
        File.WriteAllBytes(Path.Combine(folder,"levels.json"),JsonSerializer.SerializeToUtf8Bytes(docOut,JsonSerializerOptions.Web));
        Console.WriteLine($"clips={ordered.Length} quietest={ordered.First().Level.Integrated} mid={(ordered[14].Level.Integrated+ordered[15].Level.Integrated)/2} loudest={ordered.Last().Level.Integrated} peak={ordered.Max(x=>x.Level.TruePeak)} max silence={ordered.Max(x=>x.Level.Longest)}");
        foreach(var e in ordered)Console.WriteLine($"{e.Id} {e.Level.Integrated:F1} LUFS {e.Level.TruePeak:F1} dBTP {e.Level.Longest:F2}s");
    }
    static string ThroughEncoder(string file,double db){
        ProcessStartInfo Pipe(params string[] args){
            var info=new ProcessStartInfo("ffmpeg"){CreateNoWindow=true,UseShellExecute=false,RedirectStandardError=true};
            info.Environment["AV_LOG_FORCE_NOCOLOR"]="1";
            foreach(var arg in args)info.ArgumentList.Add(arg);
            return info;
        }
        var first=Pipe("-nostdin","-hide_banner","-nostats","-loglevel","error","-threads","1","-filter_threads","1",
            "-i",file,"-map","0:a:0","-af","volume="+db.ToString("0.0",CultureInfo.InvariantCulture)+"dB,aresample=async=1",
            "-ar","44100","-ac","2","-c:a","libmp3lame","-b:a","128k","-abr","0",
            "-f","flv","-flvflags","no_duration_filesize","pipe:1");
        first.RedirectStandardOutput=true;
        var second=Pipe("-nostdin","-hide_banner","-nostats","-loglevel","info","-threads","1","-filter_threads","1",
            "-f","flv","-i","pipe:0","-map","0:a:0","-af","silencedetect=noise=-60dB:d=0.4,ebur128=peak=true:framelog=verbose","-f","null","-");
        second.RedirectStandardInput=true;
        using var receiver=Process.Start(second)??throw new IOException("Missing audio receiver");
        using var encoder=Process.Start(first)??throw new IOException("Missing local encoder");
        var errors=encoder.StandardError.ReadToEndAsync();
        var log=receiver.StandardError.ReadToEndAsync();
        using var time=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try{
            encoder.StandardOutput.BaseStream.CopyToAsync(receiver.StandardInput.BaseStream,time.Token).GetAwaiter().GetResult();
            receiver.StandardInput.Close();
            if(!encoder.WaitForExit(45000)||!receiver.WaitForExit(45000))throw new TimeoutException("Audio pipe");
            Check(encoder.ExitCode==0&&receiver.ExitCode==0&&string.IsNullOrWhiteSpace(errors.Result),"Unexpected audio process failure");
            Check(log.Result.Contains("44100 Hz, stereo")&&log.Result.Contains("128 kb/s")&&log.Result.Contains("Audio: mp3"),"Unexpected audio profile");
            return log.Result;
        }finally{
            if(!encoder.HasExited)encoder.Kill();
            if(!receiver.HasExited)receiver.Kill();
        }
    }
    public static void Post(string project,string publication,string folder){
        Test();
        var library=new Library(project,Path.Combine(project,"air","dates.json"));
        var levels=PlaybackLevels.Read(File.ReadAllBytes(Path.Combine(publication,"levels.json")));
        var gains=PlaybackLevels.Verify(library,levels);
        Check(!Directory.Exists(folder),"Use a new output folder");
        Directory.CreateDirectory(folder);
        var data=new List<Source>();
        foreach(var p in library.Media.Values.OrderBy(p=>p.Id)){
            var file=library.Playable(p.Id)!;
            var log=ThroughEncoder(file,gains[p.Id]);
            File.WriteAllText(Path.Combine(folder,p.Id+".log"),log);
            var result=Parse(log,p.Seconds);
            Check(Hash(file)==p.Fingerprint,"Source changed");
            data.Add(new(p.Id,p.Fingerprint,44100,2,p.Seconds,result));
        }
        var after=data.OrderBy(x=>x.Level.Integrated).ToArray();
        var peaks=after.MaxBy(x=>x.Level.TruePeak)!;
        var record=new{checkedAt=DateTimeOffset.UtcNow,signal="offline FLV, MP3 CBR, stereo, 44100 Hz, 128 kbps",meter=PlaybackLevels.Digest,gains,items=after};
        File.WriteAllBytes(Path.Combine(folder,"after.json"),JsonSerializer.SerializeToUtf8Bytes(record,JsonSerializerOptions.Web));
        Console.WriteLine($"{after.Length} MP3 / min {after[0].Id} {after[0].Level.Integrated} max {after[^1].Id} {after[^1].Level.Integrated} LUFS / peak {peaks.Id} {peaks.Level.TruePeak} dBTP / longest silence {after.Max(x=>x.Level.Longest)} s");
        Check(peaks.Level.TruePeak<=-1&&after.All(x=>x.Level.Longest<.4 && x.Level.Integrated is >=-23 and <=-20),
            "Inspect true peaks, silence, integrated loudness and thresholds");
        Console.WriteLine("PASS offline MP3 true peaks and levels of every approved replay");
    }
}