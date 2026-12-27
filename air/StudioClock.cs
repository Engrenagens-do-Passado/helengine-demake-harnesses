using System.Text.Json;
using Helen;
namespace Helen.Air;

static class Journal
{
    // Commit a durable queue generation by rename. Readers never observe a half-written schedule.
    public static void Write<T>(string path,T value,bool replace=true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var pending=path+"."+Guid.NewGuid().ToString("N")+".writing";
        using(var f=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            JsonSerializer.Serialize(f,value,JsonSerializerOptions.Web);
            f.Flush(true);
        }
        File.Move(pending,path,replace);
    }
    public static T Read<T>(string path)
    {
        using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        return JsonSerializer.Deserialize<T>(f,JsonSerializerOptions.Web)??throw new InvalidDataException();
    }
}

sealed class StudioClock
{
    readonly object sync=new();
    readonly string requests,history,checkpoint,guide,logs;
    readonly Rundown order;
    readonly CopyGate gate=new();
    long lastStart=-1,lastGuide=-1,lastVersion=-1,lastScan=-1;
    bool persist;
    string? lastId;
    public StudioClock(Library lib,string root)
    {
        requests=Path.Combine(root,"review","requests");
        history=Path.Combine(root,"review","editor","editions");
        checkpoint=Path.Combine(root,"review","guide","queue.json");
        guide=Path.Combine(root,"review","guide","current.json");
        logs=Path.Combine(root,"review","lineup");
        Directory.CreateDirectory(logs);Directory.CreateDirectory(requests);
        Directory.CreateDirectory(Path.GetDirectoryName(checkpoint)!);
        var selection=Selection.Load(lib);
        try{
            order=new(lib,gate,File.Exists(checkpoint)?Journal.Read<SlideQueue>(checkpoint):null,selection);
        }catch(Exception e) when(e is JsonException or IOException or InvalidDataException or FormatException or ArgumentException or NullReferenceException or InvalidOperationException or KeyNotFoundException or OverflowException){
            Console.Error.WriteLine("Queue recovery from verified clips");
            if(File.Exists(checkpoint))File.Copy(checkpoint,checkpoint+".rejected-"+Guid.NewGuid().ToString("N"));
            order=new(lib,gate,null,selection);
        }
    }
    void Poll(long now)
    {
        foreach(var path in Directory.EnumerateFiles(requests,"*.request").Order(StringComparer.Ordinal).Take(12))
        {
            Outcome result;
            try{
                var file=new FileInfo(path);
                if(file.LinkTarget!=null||file.Length>2048)throw new InvalidDataException();
                var r=Journal.Read<Request>(path);
                if(Path.GetFileNameWithoutExtension(path)!=r.Token || string.IsNullOrEmpty(r.Id))throw new InvalidDataException();
                if(order.State.Handled.Contains(r.Token)){
                    var slide=order.Slots.FirstOrDefault(s=>s.Request==r.Token);
                    result=new(true,"scheduled",slide?.Start??0);
                }else result=order.Insert(r,now);
                if(result.Accepted)persist=true;
            }catch(Exception e) when(e is JsonException or IOException or InvalidDataException or FormatException or InvalidOperationException or OverflowException or KeyNotFoundException or ArgumentException){
                result=new(false,"unverified",0);
            }
            if(persist){Journal.Write(checkpoint,order.State);persist=false;}
            var outcome=Path.ChangeExtension(path,".receipt");
            Journal.Write(outcome,result);
            File.Move(path,path+".done");
        }
    }
    public Lineup Tick()
    {
        lock(sync)
        {
            var ms=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();long now=ms/1000;
            var poll=now!=lastScan;
            if(poll){gate.Refresh(history);lastScan=now;}
            persist|=order.Advance(now);
            bool dirty=persist||gate.Version!=lastVersion;
            if(poll){
                var seq=order.State.Sequence;
                try{Poll(now);}
                catch(Exception e) when(e is IOException or UnauthorizedAccessException){Console.Error.WriteLine("Delivery inbox unavailable");}
                dirty|=seq!=order.State.Sequence;
            }
            var feed=order.View(ms);
            var s=feed.Slides[0];var next=feed.Slides[1];
            try{
                if(persist){Journal.Write(checkpoint,order.State);persist=false;}
                if(dirty || lastGuide<0 || now-lastGuide>=15 || now<lastGuide)
                {
                    var upcoming=feed.Slides.FirstOrDefault(x=>x.Block!=s.Block&&x.Position>0)??next;
                    bool change=upcoming.Programme!=s.Programme;
                    var target=change?upcoming:next;
                    Journal.Write(guide,new{
                        now=s.Label,
                        next=change?target.Programme:target.Label,
                        start=s.Start, change=target.Start, version=feed.Version,
                        platform=s.Card==null?s.Proof.Platform.Name:"Helen of Code",nextPlatform=next.Card==null?next.Proof.Platform.Name:"Helen of Code",
                        nowUtc=now,sequence=order.State.Sequence,
                        list=feed.Slides.Take(16).Select(x=>new{x.Start,x.Seconds,x.Programme,x.Priority,
                            platform=x.Card!=null?"Helen of Code":x.Proof.Platform.Name,x.Date,section=x.Card!=null?"Slide":x.Proof.Section,x.Id,x.Label,x.Basis,x.Game})
                    });
                    lastGuide=now;lastVersion=gate.Version;
                }
                if(lastStart!=s.Start || lastId!=s.Id){
                    string day=DateTimeOffset.FromUnixTimeSeconds(now).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                    var row=new{utc=now,s.Start,s.Seconds,s.Programme,s.Format,s.Id,s.Date,s.Basis,revision=s.Card?.Revision,fingerprint=s.Card==null?s.Proof.Fingerprint:null,s.Priority,feed.Version};
                    File.AppendAllText(Path.Combine(logs,day+"-slides.jsonl"),JsonSerializer.Serialize(row,JsonSerializerOptions.Web)+"\n");
                    lastStart=s.Start;lastId=s.Id;
                }
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){if(poll)Console.Error.WriteLine("Cannot record current schedule");}
            return feed;
        }
    }
    public static void Enqueue(Library lib,string id)
    {
        var proof=lib.Find(id);
        var token=Guid.NewGuid().ToString("N");
        var dir=Path.Combine(lib.Root,"review","requests");
        var path=Path.Combine(dir,token+".request");
        Journal.Write(path,new Request(token,proof.Id,DateTimeOffset.UtcNow.ToUnixTimeSeconds()),false);
        Console.WriteLine("Request "+token);
        for(int i=0;i<80;i++){
            Thread.Sleep(125);
            string result=Path.ChangeExtension(path,".receipt");
            if(!File.Exists(result))continue;
            var answer=Journal.Read<Outcome>(result);
            if(!answer.Accepted)throw new InvalidOperationException(answer.Reason);
            Console.WriteLine($"Scheduled for {DateTimeOffset.FromUnixTimeSeconds(answer.Scheduled):O}");
            return;
        }
        throw new TimeoutException("Inspect the original receipt before resubmitting");
    }
}