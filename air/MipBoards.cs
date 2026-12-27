using System.Text.Json;
using static Helen.Air.BoardData;
namespace Helen.Air;

record StoredLevel(int Size,int Index,string Png,string Rgba,bool External);
record StoredMipSample(string Game,int Entry,int Id,string Format,string PackageHash,string BulkHash,
    string AssetHash,string Original,StoredLevel Large,StoredLevel Small);
record SampleReceipt(DateOnly Verified,StoredMipSample[] Map);
record MipPair(string Game,string Developer,int Export,string Format,StoredLevel Large,StoredLevel Small);

sealed class MipBoards
{
    public const string Receipt="1fb958f6d44dbded7cca2e7c2c0dfeb5b6e8f9c9b81dca9e722c06a4d4f68a62";
    readonly Dictionary<string,byte[]> images=new(StringComparer.Ordinal);
    readonly Dictionary<string,Proof> items=new(StringComparer.Ordinal);
    public Proof? Item(string id)=>items.GetValueOrDefault(id);
    public byte[]? Image(string key)=>images.GetValueOrDefault(key);
    public string[] Ids=>items.Keys.ToArray();
    public static string Folder=>Path.Combine(AppContext.BaseDirectory,"mipmaps");

    static byte[] Read(string folder,string name,int limit){
        var file=new FileInfo(Path.Combine(folder,name));
        Need(file.Exists&&file.LinkTarget==null&&file.Length>0&&file.Length<=limit);
        byte[] data=File.ReadAllBytes(file.FullName);Need(data.Length<=limit);return data;
    }
    internal static SampleReceipt Verify(byte[] bytes){
        Need(Hash(bytes)==Receipt);
        var data=JsonSerializer.Deserialize<SampleReceipt>(bytes,TableProof.Strict)??throw new InvalidDataException();
        Need(data.Verified==new DateOnly(2026,12,18)&&data.Verified<=DateOnly.FromDateTime(DateTime.UtcNow)&&
            data.Map.Length==12&&data.Map.DistinctBy(x=>x.Original).Count()==12);
        return data;
    }
    internal static void ValidateImage(StoredLevel m,byte[] bytes){
        Need(Hash(bytes)==m.Png && Library.Digest(m.Rgba));Png(bytes,m.Size,m.Size);
    }
    public static MipBoards Load(){
        try{
            var dir=new DirectoryInfo(Folder);
            if(!dir.Exists)return new();
            Need(dir.LinkTarget==null);
            var data=Verify(Read(Folder,"samples.json",16384));
            var result=new MipBoards();
            var sources=new[]{("dishonored","Arkane Studios"),("bulletstorm","People Can Fly"),("spec-ops","YAGER")};
            // Keep independent samples interleaved by game through all four laps.
            for(int n=0;n<4;n++)foreach(var (game,developer) in sources){
                string title=Targets.Single(x=>x.Item==game).Title;
                var row=data.Map.Where(x=>x.Game==game).ElementAt(n);
                Need(row.Id>0 && row.Format is "DXT1" or "DXT5" &&
                     row.Large is {Size:512,External:true} && row.Small is {Size:32,External:false} &&
                     row.Small.Index==row.Large.Index+4);
                foreach(var m in new[]{row.Large,row.Small}){
                    Need(Library.Digest(m.Png));
                    var bytes=Read(Folder,m.Png+".png",1500000);
                    ValidateImage(m,bytes);result.images.Add(m.Png,bytes);
                }
                var sha=PairHash(Receipt,row.AssetHash);
                var id=Key("mips",data.Verified,sha);
                var pair=new MipPair(title,developer,row.Id,row.Format,row.Large,row.Small);
                result.items.Add(id,new(id,sha,15,new(game,"Texture2D","Offline test","PC"),11,data.Verified,null,Mips:pair));
            }
            return result;
        }catch(Exception ex)when(ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException){
            Console.Error.WriteLine("Texture samples unavailable. Keeping previous proofs.");return new();
        }
    }
}