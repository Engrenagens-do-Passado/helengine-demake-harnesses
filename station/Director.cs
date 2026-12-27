using System.Text.Json;
using System.Security.Cryptography;
using System.Globalization;

record Story(string Clip,string Series,string Headline,string Open,string Close,string Tease);
record Bulletin(string Text,DateOnly Date,int Priority);
record Edition(DateOnly Date,Dictionary<string,string[]> Platforms,Story[] Stories,Bulletin[] Wire);
record Slot(Story Story,string Platform,string Method,Bulletin First,Bulletin Second);
record Minute(long Start,Slot[] Slots);

sealed class Director {
    readonly Queue<string> rotation=new();
    readonly Queue<string> recent=new();
    string lastScene="";
    public static string Scene(Story s)=>s.Clip.EndsWith("-cell")?"cell":s.Clip.EndsWith("-choice")?"choice":"door";
    readonly Dictionary<string,long> lastRead=[];
    readonly Random random;
    long tick;
    string lastSeries="",lastPort="";
    public Director(int seed) => random=new(seed);
    public static string Port(Story s)=>s.Clip.Split('-')[0];
    public static Edition Read(string path,HashSet<string> approved,DateOnly today){
        var e=JsonSerializer.Deserialize<Edition>(File.ReadAllBytes(path),JsonSerializerOptions.Web)!;
        static bool Invalid(string? s,int cap) => string.IsNullOrWhiteSpace(s)||s.Length>cap||s.Any(char.IsControl);
        if(e.Date>today || e.Stories.Length<6 || e.Wire.Length<5 ||
           e.Stories.DistinctBy(s=>s.Clip).Count()!=e.Stories.Length ||
           e.Stories.Select(Port).Distinct().Count()<3 ||
           e.Stories.Any(s=>!approved.Contains(s.Clip)||!e.Platforms.TryGetValue(Port(s),out var p)||p.Length!=2||
             p.Any(x=>Invalid(x,24))|| Invalid(s.Headline,36)||Invalid(s.Series,20)||Invalid(s.Open,128)||Invalid(s.Close,128)||Invalid(s.Tease,26))||
           e.Wire.Any(n=>Invalid(n.Text,107)||n.Priority is <0 or >3||n.Date>today)) throw new InvalidDataException("Invalid edition or unapproved clip");
        return e;
    }
    Bulletin News(Edition e){
        tick++;
        var item=e.Wire.OrderByDescending(n=>!lastRead.ContainsKey(n.Text))
            .ThenByDescending(n=>lastRead.ContainsKey(n.Text)?0:n.Date.DayNumber)
            .ThenByDescending(n=>(tick-lastRead.GetValueOrDefault(n.Text))*(5+n.Priority)).First();
        lastRead[item.Text]=tick;
        return item;
    }
    Slot Choose(Edition e){
        if(rotation.Count==0 || rotation.Any(id=>!e.Stories.Any(s=>s.Clip==id))) {
            rotation.Clear();
            // Plan the entire round before committing. Keep a gap across round boundaries.
            var best=new List<Story>();
            var minCost=int.MaxValue;
            for(int attempt=0;attempt<80;attempt++){
                var remaining=e.Stories.ToList();
                var round=new List<Story>();
                string port=lastPort, scene=lastScene, series=lastSeries;
                int cost=0;
                while(remaining.Count>0) {
                    var groups=remaining.GroupBy(Scene).ToDictionary(g=>g.Key,g=>g.Count());
                    var candidates=remaining.OrderBy(x=>random.Next()).OrderBy(x=>
                        (Scene(x)==scene?1000:0)+(Port(x)==port?1000:0)+
                        (round.Count<recent.Count&&recent.Skip(round.Count).Contains(x.Clip)?100:0)+
                        (x.Series==series?2:0)-groups[Scene(x)]*3);
                    var pick=tick==0&&round.Count==0?remaining[0]:candidates.First();
                    if(Scene(pick)==scene||Port(pick)==port)cost+=100;
                    if(round.Count<recent.Count && recent.Skip(round.Count).Contains(pick.Clip))cost+=10;
                    if(pick.Series==series)cost++;
                    port=Port(pick); scene=Scene(pick); series=pick.Series;
                    round.Add(pick);
                    remaining.Remove(pick);
                }
                if(cost<minCost){minCost=cost;best=round;}
                if(cost==0)break;
            }
            foreach(var s in best)rotation.Enqueue(s.Clip);
        }
        var id=rotation.Dequeue();
        var story=e.Stories.Single(s=>s.Clip==id);
        recent.Enqueue(id);
        while(recent.Count>Math.Min(10,e.Stories.Length/2))recent.Dequeue();
        lastScene=Scene(story);
        lastPort=Port(story);
        lastSeries=story.Series;
        var p=e.Platforms[lastPort];
        return new(story,p[0],(lastPort=="windows"?"Native test":"Emulation")+"  /  "+p[1],News(e),News(e));
    }
    public Minute Plan(Edition edition,long start)=>new(start,[Choose(edition),Choose(edition)]);
}

sealed class Station {
    readonly string root;
    readonly HashSet<string> approved=[];
    readonly Director director=new(Random.Shared.Next());
    readonly object sync=new();
    readonly string editionPath;
    Edition edition;
    Minute? current,next;
    string? error;
    public Station(string path) {
        root=path;
        editionPath=Path.Combine(root,"edition.json");
        var manifest=Path.Combine(root,"approved.sha256");
        foreach(var line in File.ReadLines(manifest)){
            string file=line[66..];
            if(!System.Text.RegularExpressions.Regex.IsMatch(file,@"^media/[a-z0-9-]+\.mp4$"))throw new InvalidDataException(file);
            using var f=File.OpenRead(Path.Combine(root,"channel",file));
            if(Convert.ToHexStringLower(SHA256.HashData(f))!=line[..64])throw new InvalidDataException(file);
            approved.Add(Path.GetFileNameWithoutExtension(file));
        }
        edition=Director.Read(editionPath,approved,DateOnly.FromDateTime(DateTime.UtcNow));
        Directory.CreateDirectory(Path.Combine(root,"review","lineup"));
    }
    public bool Approved(string id)=>approved.Contains(id);
    public void Test(){
        var d=new Director(17);
        var seen=new HashSet<string>();
        string last="",scene=""; var gap=new Queue<string>();
        for(int i=0;i<1440;i++){
            var m=d.Plan(edition,i*60);
            if(m.Slots.Length!=2||m.Start!=i*60)throw new Exception("clock");
            foreach(var s in m.Slots){
                if(Director.Scene(s.Story)==scene||gap.Contains(s.Story.Clip)||s.First==s.Second||!seen.Add(s.Story.Clip)||Director.Port(s.Story)==last) throw new Exception("duplicate "+i+" "+s.Story.Clip);
                last=Director.Port(s.Story);scene=Director.Scene(s.Story);gap.Enqueue(s.Story.Clip);if(gap.Count>10)gap.Dequeue();
                if(seen.Count==edition.Stories.Length)seen.Clear();
            }
        }
        try {Director.Read(editionPath,[],DateOnly.FromDateTime(DateTime.UtcNow));throw new Exception("approval bypass");}
        catch(InvalidDataException){}
        Console.WriteLine("PASS 1440 simulated minutes / 2880 slots / unique rotation / no successive platform or scene / 10-clip gap / rejected unapproved media");
    }
    public object Get(long nowMs) {
        lock(sync){
            long minute=nowMs/60000*60;
            if(current?.Start!=minute){
                try{
                    edition=Director.Read(editionPath,approved,DateOnly.FromDateTime(DateTime.UtcNow));
                    error=null;
                }catch(Exception ex){error=ex.GetType().Name; Console.Error.WriteLine("Holding last valid edition: "+error);}
                current=next?.Start==minute?next:director.Plan(edition,minute);
                next=director.Plan(edition,minute+60);
                var day=DateTimeOffset.FromUnixTimeSeconds(minute).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                var log=Path.Combine(root,"review","lineup",day+".jsonl");
                try{File.AppendAllText(log,JsonSerializer.Serialize(current,JsonSerializerOptions.Web)+"\n");}
                catch(IOException ex){Console.Error.WriteLine(ex.Message);}
            }
            return new {nowMs,current,next,holding=error!=null};
        }
    }
}