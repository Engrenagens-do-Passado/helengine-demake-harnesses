using System.Security.Cryptography;
using System.Text.Json;
using static Helen.Air.BoardData;
namespace Helen.Air;

// A still is an offline observation. A film includes its own result image for the time after playback.
record CaseStudy(string Key,string Game,string Topic,string Image,string Source,int Seconds,int Frames,
    bool Sound,double? Integrated,double? Peak,string? Second)
{
    public bool Film=>Frames>0;
    public bool RecordedInput {get;init;}
}

sealed class CaseLibrary
{
    record GameTake(CaseStudy Take,DateOnly Recorded,string Evidence,double? RenderSeconds=null);
    const string ExportReceipt="49d85a54279fb4a643b9a09405857646e770da8ede72b4de1c58d5f4879855b0";
    const string ReplayReceipt="cc52391070a7339d3ab4324d818d403db8a0d221789ebd0526ecb125b671f955";
    const string PlayReceipt="3c2024a62ccf17e86d36b56fb494d6fc9a721364fbbc53c714fc6d971c100d51";
    static readonly string[] Keys=["playfio","playasilo","playdesonrado","playespeciais","playinfinito","playchuvadebala","playgears"];
    public static bool Gameplay(Proof p)=>p.Study is {} s && Keys.Contains(s.Key);
    public static bool Fresh(Proof p)=>p.Study is {} s && s.Key.StartsWith("dx9",StringComparison.Ordinal);
    const string Receipt="2c76c8ac99df28416dddb5c93053a6c958cebca84efac74f022e9e6cef30259a";
    readonly Dictionary<string,byte[]> images=new(StringComparer.Ordinal);
    readonly Dictionary<string,Proof> items=new(StringComparer.Ordinal);
    readonly Dictionary<string,Proof> archive=new(StringComparer.Ordinal);
    readonly Dictionary<string,string> media=new(StringComparer.Ordinal);
    public IEnumerable<Proof> Items=>items.Values;
    // Older IDs remain valid for scheduled slots, their clocks and historical lookups.
    // Only Items may feed a new rotation or the public proof catalogue.
    internal IEnumerable<Proof> Archived=>archive.Values;
    public Proof? Item(string id)=>items.GetValueOrDefault(id)??archive.GetValueOrDefault(id);
    public bool ArchivedId(string id)=>archive.ContainsKey(id);
    public byte[]? Image(string digest)=>images.GetValueOrDefault(digest);
    public string? FilmPath(string id)=>media.GetValueOrDefault(id);
    public static bool Inspection(Proof p)=>p.Study?.Key=="orbit";
    public static bool Geometry(Proof p)=>p.Study?.Key is "window" or "wire" or "letters" or "empress" or "spectre";
    public static CaseLibrary Load(Platform windows){
        var pack=new CaseLibrary();
        var root=new DirectoryInfo(Path.Combine(AppContext.BaseDirectory,"studies"));
        if(!root.Exists)return pack;
        var date=new DateOnly(2026,12,18);
        Need(root.LinkTarget==null&&date<=DateOnly.FromDateTime(DateTime.UtcNow));
        FileInfo FileFor(string file,long max,DirectoryInfo? directory=null){
            var entry=new FileInfo(Path.Combine((directory??root).FullName,file));
            Need(entry.Exists&&entry.LinkTarget==null&&entry.Length>0&&entry.Length<=max);
            return entry;
        }
        var raw=File.ReadAllBytes(FileFor("studies.json",65536).FullName);
        Need(Hash(raw)==Receipt);
        var list=JsonSerializer.Deserialize<CaseStudy[]>(raw,TableProof.Strict)??throw new InvalidDataException();
        Need(list.Length==31&&list.Count(m=>m.Film)==7&&list.Count(m=>m.Sound)==2);
        Need(list.Single(m=>m.Key=="orbit") is {Frames:720,Seconds:30,Sound:false,Second:null});
        var extra=File.ReadAllBytes(FileFor("play.json",16384).FullName);
        Need(Hash(extra)==PlayReceipt);
        var gameTakes=JsonSerializer.Deserialize<GameTake[]>(extra,TableProof.Strict)??throw new InvalidDataException();
        Need(gameTakes.Select(x=>x.Take.Key).SequenceEqual(Keys)&&gameTakes.DistinctBy(x=>x.Take.Source).Count()==7);
        foreach(var entry in gameTakes) {
            var s=entry.Take;
            bool replay=s.Key=="playgears";
            Need(entry.Recorded==new DateOnly(2026,12,replay?17:19)&&entry.Recorded<=DateOnly.FromDateTime(DateTime.UtcNow)&&
                Library.Digest(entry.Evidence)&&s.Sound==replay&&s.Frames==900&&s.Seconds==30&&s.Second==null&&
                (replay?s.Integrated==-19.8&&s.Peak==-2.9:s.Integrated==null&&s.Peak==null));
        }
        var replayRoot=new DirectoryInfo(Path.Combine(root.FullName,"replay"));
        Need(replayRoot.Exists&&replayRoot.LinkTarget==null);
        GameTake[] ReadDx9(DirectoryInfo folder,string filename,string digest,double integrated,double peak){
            var batch=File.ReadAllBytes(FileFor(filename,16384,folder).FullName);
            Need(Hash(batch)==digest);
            var takes=JsonSerializer.Deserialize<GameTake[]>(batch,TableProof.Strict)??throw new InvalidDataException();
            Need(takes.Select(e=>e.Take.Key).SequenceEqual(Keys.Select(key=>"dx9"+key[4..])));
            for(int i=0;i<takes.Length;i++){
                var e=takes[i];
                var s=e.Take;
                bool prison=s.Key=="dx9gears";
                Need(e.Recorded==new DateOnly(2026,12,19)&&e.Recorded<=DateOnly.FromDateTime(DateTime.UtcNow)&&
                    e.RenderSeconds is >0 and <600&&Library.Digest(e.Evidence)&&s.Game==gameTakes[i].Take.Game&&
                    s.Sound==prison&&s.Frames==900&&s.Seconds==30&&s.Second==null&&
                    (prison?s.Integrated==integrated&&s.Peak==peak:s.Integrated==null&&s.Peak==null));
            }
            return takes;
        }
        var exports=ReadDx9(root,"dx9.json",ExportReceipt,-19.4,-3.3);
        var replays=ReadDx9(replayRoot,"replay.json",ReplayReceipt,-19.8,-2.9);
        Need(gameTakes.Concat(exports).Concat(replays).DistinctBy(e=>e.Take.Source).Count()==21);
        void Add(GameTake entry,DirectoryInfo folder,bool archived=false){
            var m=entry.Take with {RecordedInput=folder==replayRoot};
            bool dx9=entry.RenderSeconds.HasValue;
            Need((dx9?m.Key[3..]:m.Key).All(char.IsAsciiLetterLower)&&Library.Digest(m.Image)&&Library.Digest(m.Source));
            var png=File.ReadAllBytes(FileFor(m.Image+".png",8000000,folder).FullName);
            Need(Hash(png)==m.Image);Png(png,1920,1080);
            pack.images.TryAdd(m.Image,png);
            string id="study-"+m.Key+"-"+m.Source[..12];
            if(m.Film){
                Need((dx9||Keys.Contains(m.Key))?m.Seconds*30==m.Frames:m.Seconds-m.Frames/30.0 is >=6 and <20);
                var mp4=FileFor(m.Key+".mp4",125000000,folder);
                using var stream=mp4.OpenRead();
                Need(Convert.ToHexStringLower(SHA256.HashData(stream))==m.Source);
                pack.media.Add(id,mp4.FullName);
            }else Need(m.Frames==0 && m.Seconds==15 && !m.Sound);
            Need(m.Sound==(m.Integrated.HasValue&&m.Peak.HasValue));
            double db=m.Sound?PlaybackLevels.Gain(m.Integrated!.Value,m.Peak!.Value):0;
            var platform=m.Film?windows:new Platform("windows","PC",m.Key is "voices" or "roar"?"Recording":"Offline","File analysis");
            if(dx9)platform=windows with {App="DirectX 9.0c"};
            // Replays include skipped simulation steps in elapsed time. Only the old
            // exports measured the active render/encode time for exactly 900 frames.
            var target=archived?pack.archive:pack.items;
            target.Add(id,new(id,m.Source,m.Seconds,platform,14,entry.Recorded,null,TrimDb:db,Study:m,
                ExportSeconds:archived?entry.RenderSeconds:null));
        }
        foreach(var entry in list.Select(m=>new GameTake(m,date,Receipt)).Concat(gameTakes))Add(entry,root);
        foreach(var entry in exports)Add(entry,root,true);
        foreach(var entry in replays)Add(entry,replayRoot);
        Need(!pack.archive.Keys.Intersect(pack.items.Keys).Any());
        Need(list.Single(m=>m.Second!=null) is {Key:"batman",Seconds:120} bat &&
            bat.Second==list.Single(m=>m.Key=="bink").Image);
        return pack;
    }
}
