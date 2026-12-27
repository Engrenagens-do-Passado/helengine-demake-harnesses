using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Helen.Air;

record Platform(string Key,string Name,string Method,string App);
record Inventory(int Layers,int Objects,int Models,int Textures,int Triangles);
record Proof(string Id,string Fingerprint,int Seconds,Platform Platform,int Scene,DateOnly Date,Inventory? Data,TableStats? Tables=null,EditorView? Camera=null,TextureResult? Conversion=null,DecodeStats? Pixels=null,double TrimDb=0,StillPair? Pair=null,PackageScan? Scan=null,Kismet? Flow=null,MipPair? Mips=null,Startup? Opening=null,MenuSample? Menu=null,CaseStudy? Study=null,double? ExportSeconds=null)
{
    public bool IsVideo=>Study?.Film??Menu is null && Mips is null && Flow is null && Pair is null && Scan is null && Data is null && Tables is null && Conversion is null && Pixels is null;
    public bool HasAudio=>IsVideo && Camera is null && (Study?.Sound??Opening?.Sound??true);
    public string Game=>Study?.Game??Menu?.Game??Opening?.Game??(Mips!=null?Mips.Game:Flow!=null?Flow.Game:Scan!=null?"UE3 Harness":Pixels?.Game??Tables?.Game??"Engrenagens do Passado");
    public string Basis=>IsVideo?"Recorded":"Verified";
    public string Label=>Study!=null?Study.Topic:Menu!=null?Menu.Game+" · Menu":Opening!=null?Opening.Game+" · PS1":Mips!=null?Mips.Game+" · Mipmaps":Flow!=null?Flow.Game+" · Kismet":Pair!=null?"PC / "+Platform.Name:Scan!=null?"UE3 · 7 PC games":Pixels!=null?Pixels.Game+" · Textures":Camera!=null?"Editor · "+Camera.Shot:Conversion!=null?"UE3 to HELE · Textures":Tables?.Game??(IsVideo?Platform.Name+" · "+Section:"SP_Prison · Offline inventory");
    public string? Clip=>IsVideo?Id:null;
    public VideoMeter? Meter=>VideoMeter.Read(this);
    public string Section=>Scene switch{0=>"Cell",1=>"Route choice",2=>"Gameplay",4=>"Package tables",5=>Camera!.Shot,6=>"Texture comparison",7=>"Texture decoding",8=>"Frame comparison",9=>"Package tables",10=>"Kismet links",11=>"Texture mipmaps",14=>Study!.Topic,13=>"Menu screens",12=>Opening!.Scope,_=>"Offline inventory"};
}


// The meter belongs to the exact archived file. Keep these outside the 30 gameplay IDs.
record Startup(string Game,string Scope,int Presented,int Source,double Fps,double VideoSeconds,bool Sound);
static class StartupLibrary
{
    public static string Folder=>Path.Combine(AppContext.BaseDirectory,"openings");
    public static Dictionary<string,Proof> Load(Platform ps1){
        var result=new Dictionary<string,Proof>(StringComparer.Ordinal);
        var folder=new DirectoryInfo(Folder);
        if(!folder.Exists)return result;
        var day=new DateOnly(2026,12,18);
        if(folder.LinkTarget!=null || day>DateOnly.FromDateTime(DateTime.UtcNow))throw new InvalidDataException("Invalid opening source");
        const string configured="Configured startup excerpt";
        void Add(string key,string sha,string game,string scope,int shown,int total,double fps,double seconds,double? integrated,double peak){
            string id="opening-"+key+"-"+sha[..12];
            var film=new FileInfo(Path.Combine(Folder,key+".mp4"));
            if(!film.Exists||film.LinkTarget!=null||film.Length is <1 or >64000000)throw new InvalidDataException("Missing opening "+key);
            using var input=film.OpenRead();
            if(Convert.ToHexStringLower(SHA256.HashData(input))!=sha)throw new InvalidDataException("Changed opening "+key);
            var startup=new Startup(game,scope,shown,total,fps,seconds,integrated.HasValue);
            result.Add(id,new(id,sha,seconds<15?20:35,ps1,12,day,null,
                TrimDb:integrated is double meter?PlaybackLevels.Gain(meter,peak):0,Opening:startup));
        }
        Add("mirror","898b31e996934b02f6de38de15180254d3bb1091a3384ca84eea90152225d4f6","Mirror’s Edge",configured,216,420,15.24,14,-19.3,-5.5);
        Add("batman","0a7df9fdf999cdef62c714667471bebe73e562df2d9241a63b71702cf33c8735","Batman: Arkham Asylum",configured,440,844,15.51,28.133333,-24.6,-8.1);
        Add("bioshock","59027406e0c10e9f48bb6c8583ec1f2d366fa421c2874e20510aa314f6ea3f64","BioShock Infinite",configured,467,900,15.43,30.013317,-18.2,-2.7);
        Add("dishonored","506b2d79232f0e6fc9ffa81157afff62631f80cea8edb3a2f1379d96fa796191","Dishonored",configured,460,900,15.19,30,-16.5,-3.6);
        Add("specops","0afa4b6c0e9e813b99be2354922b9b791c5983092d66cfeda2eff3ecf5891b5a","Spec Ops: The Line","Opening movie excerpt",453,900,14.97,30,-54.4,-37.9);
        Add("bulletstorm","a8a37887ebb5dd693de94f6b50c1a2969329068f38426bdbb1b20e8511b116a9","Bulletstorm: Full Clip Edition","Silent splash presentation test",151,300,14.89,10,null,0);
        return result;
    }
}

sealed class Library
{
    public static readonly Platform[] Ports=[
        new("psp","PSP","Emulation","PPSSPP"), new("ps3","PlayStation 3","Emulation","RPCS3"),
        new("windows","Windows","Native test","DirectX 11"),new("x360","Xbox 360","Emulation","Xenia"),
        new("n64","Nintendo 64","Emulation","Gopher64"),new("ps1","PlayStation","Emulation","DuckStation"),
        new("ps2","PlayStation 2","Emulation","PCSX2"),new("dc","Dreamcast","Emulation","Flycast"),
        new("gc","GameCube","Emulation","Dolphin"),new("xbox","Xbox","Emulation","xemu")];
    public static readonly Platform Editor=new("editor","Helengine","Offline test","SP_Prison");
    public static string ClipId(string port,int scene)=>scene switch{
        0=>port+"-cell",1=>port+"-choice",2=>port=="n64"?"n64-replay":port,
        _=>throw new ArgumentOutOfRangeException(nameof(scene))};
    public static bool Digest(string s)=>s is {Length:64} && s.All(c=>char.IsAsciiDigit(c)||c is >= 'a' and <= 'f');
    static string Sha(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
    public readonly string Root;
    public readonly ProofBoards Boards;
    public readonly Dictionary<string,Proof> Openings=StartupLibrary.Load(Ports.Single(p=>p.Key=="ps1"));
    public readonly CaseLibrary Studies=CaseLibrary.Load(Ports.Single(p=>p.Key=="windows"));
    public readonly MenuBoards Menus=MenuBoards.Load();
    public readonly MipBoards Samples=MipBoards.Load();
    public readonly Dictionary<string,Proof> Diagrams=Kismet.Load();
    public readonly Dictionary<string,Proof> Media=new(StringComparer.Ordinal);
    readonly System.Collections.Concurrent.ConcurrentDictionary<string,Proof> facts=new(StringComparer.Ordinal);
    readonly HashSet<string> inspected=new(StringComparer.Ordinal);
    public string? Playable(string id)
    {
        if(Studies.FilmPath(id) is {} studyPath)return studyPath;
        if(Openings.ContainsKey(id))return Path.Combine(StartupLibrary.Folder,id.Split('-')[1]+".mp4");
        if(Media.ContainsKey(id))return Path.Combine(Root,"channel","media",id+".mp4");
        return facts.TryGetValue(id,out var shot)&&shot.Camera!=null ?
            VisualProof.PathFor(Root,VisualProof.Source(shot.Fingerprint)) : null;
    }
    public Library(string root,string? catalogue=null)
    {
        Root=root;
        var dates=JsonSerializer.Deserialize<Dictionary<string,MediaDate>>(File.ReadAllBytes(catalogue??Path.Combine(AppContext.BaseDirectory,"dates.json")),JsonSerializerOptions.Web)!;
        var lines=File.ReadAllLines(Path.Combine(root,"approved.sha256"));
        if(lines.Length!=Ports.Length*3)throw new InvalidDataException("Unexpected number of approved cuts");
        foreach(var port in Ports)for(int scene=0;scene<3;scene++){
            string id=ClipId(port.Key,scene);
            string line=lines.Single(l=>l.EndsWith("  media/"+id+".mp4",StringComparison.Ordinal));
            string hash=line[..64];
            if(!Digest(hash)||line!=hash+"  media/"+id+".mp4")throw new InvalidDataException("Unexpected manifest entry");
            var file=new FileInfo(Path.Combine(root,"channel","media",id+".mp4"));
            if(file.LinkTarget!=null)throw new InvalidDataException("Media symlink refused");
            using var stream=file.OpenRead();
            if(Convert.ToHexStringLower(SHA256.HashData(stream))!=hash)throw new InvalidDataException("Media mismatch "+id);
            if(!dates.TryGetValue(id,out var info)||info.FileHash!=hash||!Digest(info.SourceHash)||info.Date>Today||info.Date.Year<2020)
                throw new InvalidDataException("Unverified proof date "+id);
            Media.Add(id,new(id,hash,30,port,scene,info.Date,null));
        }
        Boards=ProofBoards.Load(root,Media);
    }
    static DateOnly Today=>DateOnly.FromDateTime(DateTime.UtcNow);
    public Proof Find(string id)
    {
        if(Media.TryGetValue(id,out var clip))return clip;
        if(Openings.TryGetValue(id,out var opening))return opening;
        if(Diagrams.TryGetValue(id,out var diagram))return diagram;
        if(Studies.Item(id) is {} study)return study;
        if(Menus.Item(id) is { } menu)return menu;
        if(Samples.Item(id) is { } sample)return sample;
        if(Boards.Item(id) is { } verified)return verified;
        if(facts.TryGetValue(id,out var fact))return fact;
        if(id.StartsWith("camera-",StringComparison.Ordinal)||id.StartsWith("texture-",StringComparison.Ordinal))
        {
            var item=VisualProof.Load(Root,id);
            if(item.Camera!=null && !inspected.Contains(item.Fingerprint)){
                VisualProof.CheckFilm(Root,VisualProof.Source(item.Fingerprint));
                inspected.Add(item.Fingerprint);
            }
            return facts[id]=item;
        }
        if(id.StartsWith("pixels-",StringComparison.Ordinal))return facts[id]=DecodeProof.Load(Root,id);
        if(id.StartsWith("tables-",StringComparison.Ordinal))return facts[id]=TableProof.Load(Root,id);
        if(!id.StartsWith("inventory-",StringComparison.Ordinal)||id.Length!=85||id[20]!='-'||!Digest(id[21..]))throw new InvalidDataException("Unknown proof type");
        var date=DateOnly.ParseExact(id[10..20],"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        if(date.Year<2020||date>Today)throw new InvalidDataException("Unverified report date");
        string hash=id[21..];
        var file=new FileInfo(Path.Combine(Root,"review","proofs",id+".json"));
        if(!file.Exists||file.LinkTarget!=null||file.Length>262144)throw new InvalidDataException("Unknown inventory");
        var bytes=File.ReadAllBytes(file.FullName);
        if(Sha(bytes)!=hash)throw new InvalidDataException("Report hash mismatch");
        var data=VerifyInventory(bytes);
        return facts[id]=new(id,hash,15,Editor,3,date,data);
    }
    public static Inventory VerifyInventory(byte[] bytes)
    {
        using var doc=JsonDocument.Parse(bytes);
        var item=doc.RootElement;
        static int Number(JsonElement e,string name)
        {
            int n=e.GetProperty(name).GetInt32();
            return n is >=0 and <=999999999?n:throw new InvalidDataException("Invalid inventory count");
        }
        int objects=Number(item,"objects"),triangles=Number(item,"allTriangles");
        if(item.GetProperty("level").GetString()!="SP_Prison" || Number(item,"version")!=1 ||
           !Digest(item.GetProperty("sceneSha256").GetString()??"") || !Digest(item.GetProperty("sourceSha256").GetString()??"") ||
           item.GetProperty("streaming").GetBoolean() ||
           item.GetProperty("scope").GetString()!="Offline scene inventory. Runtime residency and visible pixels require a separate editor session.")
            throw new InvalidDataException("Missing offline proof scope");
        var layers=item.GetProperty("layers").EnumerateArray().ToArray();
        if(layers.Length is 0 or >512 || layers.DistinctBy(l=>l.GetProperty("name").GetString()).Count()!=layers.Length ||
           layers.Sum(l=>(long)Number(l,"objects"))!=objects || layers.Sum(l=>(long)Number(l,"triangles"))!=triangles ||
           (long)Number(item,"texturedTriangles")+Number(item,"neutralTriangles")!=triangles)
            throw new InvalidDataException("Layer totals mismatch");
        return new(layers.Length,objects,Number(item,"importedModels"),Number(item,"textures"),triangles);
    }
    public static string Attest(string path)
    {
        var file=new FileInfo(path);
        if(!file.Exists||file.Length>262144||file.LinkTarget!=null)throw new InvalidDataException("Invalid inventory input");
        var bytes=File.ReadAllBytes(file.FullName);
        var evidence=VerifyInventory(bytes);
        Console.WriteLine(evidence);
        return $"inventory-{DateTime.UtcNow:yyyy-MM-dd}-"+Sha(bytes);
    }
}
