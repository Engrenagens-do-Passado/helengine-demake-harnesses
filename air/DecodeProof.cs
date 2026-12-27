using System.Globalization;
using System.Text.Json;
namespace Helen.Air;

record DecodeSample(string Package,int Export,int Width,int Height,string Rgba,string Asset,string Bulk,string Receipt);
record DecodeReceipt(int App,string Report,string Original,string Reference,string Tool,string Reader,DateTimeOffset Checked,int Examined,
    int Decoded,int DistinctImages,int ObjectErrors,int PackageErrors,int Packages,int External,long RgbaBytes,DecodeSample[] Checks);
record DecodeStats(string Game,string Edition,int Examined,int Decoded,int DistinctImages,int ObjectErrors,
    int PackageErrors,int Packages,int External);

static class DecodeProof
{
    public static string Name(DecodeReceipt r,byte[] content)=>VisualProof.Name("pixels",r.Checked,content);
    public static Proof Check(string id,byte[] content)
    {
        var r=JsonSerializer.Deserialize<DecodeReceipt>(content,TableProof.Strict)??throw new InvalidDataException();
        var game=Target.ById(r.App);
        if(!game.Added||!Library.Digest(r.Report)||!Library.Digest(r.Original)||!Library.Digest(r.Reader)||!Library.Digest(r.Reference)||!Library.Digest(r.Tool)||
           r.Checked.Year<2020||r.Checked>DateTimeOffset.UtcNow.AddMinutes(1)||r.Checked.UtcDateTime.Date>DateTime.UtcNow.Date||
           Name(r,content)!=id||r.Examined is <1 or >9999999||r.Decoded<=0||r.ObjectErrors<0||
           (long)r.Decoded+r.ObjectErrors!=r.Examined ||r.PackageErrors is <0 or >999999 ||
           r.DistinctImages<=0||r.DistinctImages>r.Decoded||r.Packages<1||r.Packages>r.Decoded ||
           r.External<0||r.External>r.Decoded||r.RgbaBytes<4L*r.Decoded||
           r.Checks is not {Length:>=2 and <=16}||r.Checks.Length>r.Decoded||r.RgbaBytes%4!=0)
           throw new InvalidDataException("Unsupported pixel audit");
        if(r.Checks.Any(x=>x is null||x.Export<=0||x.Width is <1 or >32768||x.Height is <1 or >32768||
                !Library.Digest(x.Package)||!Library.Digest(x.Rgba)||!Library.Digest(x.Asset)||
                !Library.Digest(x.Bulk)||!Library.Digest(x.Receipt))||
           r.Checks.DistinctBy(x=>(x.Package,x.Export)).Count()!=r.Checks.Length||
           r.Checks.DistinctBy(x=>x.Receipt).Count()!=r.Checks.Length||
           r.External>0&&!r.Checks.Any(x=>x.Bulk!=x.Package)||
           r.External<r.Decoded&&!r.Checks.Any(x=>x.Bulk==x.Package))
           throw new InvalidDataException("Insufficient independent decode checks");
        var stats=new DecodeStats(game.Label,game.Edition,r.Examined,r.Decoded,r.DistinctImages,r.ObjectErrors,r.PackageErrors,r.Packages,r.External);
        return new(id,TableProof.Sha(content),15,new(game.Key,"UE3 Harness","Offline test","PC"),7,
            DateOnly.FromDateTime(r.Checked.UtcDateTime),null,Pixels:stats);
    }
    public static Proof Load(string root,string id)
    {
        if(id.Length!=82||!id.StartsWith("pixels-",StringComparison.Ordinal)||id[17]!='-'||!Library.Digest(id[18..])||
           !DateOnly.TryParseExact(id[7..17],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
            throw new InvalidDataException("Invalid pixel proof");
        var f=new FileInfo(Path.Combine(root,"review","proofs",id+".json"));
        if(!f.Exists||f.LinkTarget!=null||f.Length is <100 or >32768)throw new InvalidDataException("Missing pixel report");
        var bytes=File.ReadAllBytes(f.FullName);
        var proof=Check(id,bytes);
        var r=JsonSerializer.Deserialize<DecodeReceipt>(bytes,TableProof.Strict)!;
        var tableFile=Directory.EnumerateFiles(f.DirectoryName!,"tables-????-??-??-"+r.Reference+".json").SingleOrDefault();
        if(tableFile==null)throw new InvalidDataException("Unmatched package reference");
        var reference=TableProof.Load(root,Path.GetFileNameWithoutExtension(tableFile));
        if(reference.Platform.Key!=proof.Platform.Key||reference.Tables!.Valid<r.Packages||
           reference.Tables.Examined<r.Packages+r.PackageErrors||reference.Date>proof.Date||
           reference.Tables.Errors>r.PackageErrors||r.Examined>reference.Tables.Exports)
            throw new InvalidDataException("Pixel counts incompatible with package reference");
        return proof;
    }
}