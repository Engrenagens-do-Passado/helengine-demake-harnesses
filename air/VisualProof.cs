using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Helen.Air;

record EditorFootage(string File,string Media,string Stats,string Title,int Length);
record CameraReceipt(DateTimeOffset Observed,string Source,string Stats,string Scene,string Manifest,string Archive,
    int Frames,int Duration,double RenderSeconds,int Meshes,int Start,int Seconds);
record EditorView(string Shot,int Duration,double RenderSeconds,int Meshes,int Start);
record TextureSample(string Source,int Export,int Mip,int Width,int Height,string Pixel,string Historical,string Converted,
    int References,int Bytes);
record TextureReceipt(DateTimeOffset Checked,string Report,string Comparison,string Decoder,string Serializer,
    int Textures,int Pixels,int Identical,int References,long Bytes,int Written,TextureSample[] Samples);
record TextureResult(int Textures,int Pixels,int Identical,int References,int DistinctPixels,long Bytes,int Written);

static class VisualProof
{
    // Only local archives inspected by the producer. Never use a filename or title supplied by a receipt.
    public const string Scene="23e5988d495ea5e4b2a58953088ad113b68580a38b4deeca070489c1d1aa8c95";
    public static readonly EditorFootage[] Archive=[
        new("20261217-230214Z-windows-editor-prologo-v5-c867cdac873cd885e206-c867cdac873c.mp4","c867cdac873cd885e206293e6f0e3344d5f5bd33d4470db70728162139283bea",
            "150412529df38fe286a84a6678cc09578e151a89fd3f3a7a89ffcec9e7fb1ed0","Orbit",30),
        new("20261217-230700Z-windows-editor-prologo-v5-3b0d2cbf83a11296303d-3b0d2cbf83a1.mp4","3b0d2cbf83a11296303dbcba8460f7cff45db98273c0f93287d266f7ce194247",
            "29def8f3c8b0ce02b1530dfdba58a93eab60cda48a9301d1e91465a3f539f94a","Scene tour",52)
    ];
    public static string Name(string kind,DateTimeOffset stamp,byte[] bytes)=>
        kind+"-"+stamp.UtcDateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"-"+TableProof.Sha(bytes);
    public static string PathFor(string root,EditorFootage film)=>
        Path.GetFullPath(Path.Combine(root,"..","engrenagens","footage","windows",film.File));
    public static EditorFootage Source(string media)=>Archive.SingleOrDefault(x=>x.Media==media)
        ??throw new InvalidDataException("Unknown editor take");
    public static void CheckFilm(string root,EditorFootage film)
    {
        var file=new FileInfo(PathFor(root,film));
        if(!file.Exists || file.LinkTarget!=null || file.Length is <1000 or >2_000_000_000)
            throw new InvalidDataException("Missing native take");
        using var stream=file.OpenRead();
        if(Convert.ToHexStringLower(SHA256.HashData(stream))!=film.Media)throw new InvalidDataException("Unexpected archive bytes");
    }
    static DateOnly Stamp(DateTimeOffset time)
    {
        if(time.Year<2020 || time>DateTimeOffset.UtcNow.AddMinutes(1) || time.UtcDateTime.Date>DateTime.UtcNow.Date)
            throw new InvalidDataException("Unverified proof day");
        return DateOnly.FromDateTime(time.UtcDateTime);
    }
    public static Proof Camera(string id,byte[] bytes)
    {
        var r=JsonSerializer.Deserialize<CameraReceipt>(bytes,TableProof.Strict)??throw new InvalidDataException();
        var film=Source(r.Source);
        bool excerpt=film.Length==52&&r.Start==9&&r.Seconds==30;
        if(r.Stats!=film.Stats||r.Scene!=Scene||!Library.Digest(r.Manifest)||!Library.Digest(r.Archive)||
           r.Meshes!=5195||r.Frames!=30*film.Length||r.Duration!=film.Length||r.RenderSeconds<=r.Duration||r.RenderSeconds>600||
           (!excerpt&&(r.Start!=0||r.Seconds!=r.Duration))||Name("camera",r.Observed,bytes)!=id)
            throw new InvalidDataException("Unknown camera settings");
        var shot=new EditorView(excerpt?"Tour excerpt":film.Title,r.Duration,r.RenderSeconds,r.Meshes,r.Start);
        return new(id,r.Source,r.Seconds,new("windows","Windows","Editor","DirectX 11"),5,Stamp(r.Observed),null,Camera:shot);
    }
    public static Proof Textures(string id,byte[] bytes)
    {
        var r=JsonSerializer.Deserialize<TextureReceipt>(bytes,TableProof.Strict)??throw new InvalidDataException();
        if(!Library.Digest(r.Report)||!Library.Digest(r.Comparison)||!Library.Digest(r.Decoder)||!Library.Digest(r.Serializer)
            ||r.Samples is not {Length:>0 and <=4096}||Name("texture",r.Checked,bytes)!=id)
            throw new InvalidDataException("No texture evidence");
        var identities=new HashSet<(string,int)>();
        var files=new HashSet<string>();
        foreach(var row in r.Samples)
            if(row is null||row.Export<=0||!Library.Digest(row.Source)||!identities.Add((row.Source,row.Export))||
               row.Mip is <0 or >32||row.Width is <1 or >16384||row.Height is <1 or >16384||
               row.Bytes<(long)row.Width*row.Height*4 || row.References is <1 or >10000 ||
               !Library.Digest(row.Pixel)||!Library.Digest(row.Historical)||row.Historical!=row.Converted||!files.Add(row.Historical))
                throw new InvalidDataException("Invalid output or duplicate source");
        if(r.Written!=0||r.Textures!=r.Samples.Length||r.Textures!=r.Pixels||r.Identical!=r.Textures||
           r.References!=r.Samples.Sum(x=>x.References)||r.Bytes!=r.Samples.Sum(x=>(long)x.Bytes))
            throw new InvalidDataException("Invalid texture totals");
        var result=new TextureResult(r.Textures,r.Pixels,r.Identical,r.References,r.Samples.DistinctBy(x=>x.Pixel).Count(),r.Bytes,r.Written);
        return new(id,TableProof.Sha(bytes),15,new("textures","Helengine","Offline test","C#"),6,Stamp(r.Checked),null,Conversion:result);
    }
    public static Proof Load(string root,string id)
    {
        var kind=id.StartsWith("camera-",StringComparison.Ordinal)?"camera":"texture";
        int n=kind.Length+1;
        if(!id.StartsWith(kind+"-",StringComparison.Ordinal)||id.Length!=n+75||id[n+10]!='-'||!Library.Digest(id[(n+11)..])||
            !DateOnly.TryParseExact(id.Substring(n,10),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
            throw new InvalidDataException("Invalid visual ID");
        var f=new FileInfo(Path.Combine(root,"review","proofs",id+".json"));
        if(!f.Exists||f.LinkTarget!=null||f.Length is <100 or >2_621_440)throw new InvalidDataException("Invalid visual receipt");
        var bytes=File.ReadAllBytes(f.FullName);
        return kind=="camera"?Camera(id,bytes):Textures(id,bytes);
    }
}