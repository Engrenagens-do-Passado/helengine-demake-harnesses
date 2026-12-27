using System.Text.Json;
using static Helen.Air.BoardData;
namespace Helen.Air;

sealed class ProofBoards
{
    // The receipt pins every pixel digest and the approved cuts. Read only the approved snapshot into memory.
    public const string Receipt="90e890e4c0257243ffe15fc1cc2998c65ae3c84be46b0f193782e2fe98149e47";
    readonly Dictionary<string,byte[]> images=new(StringComparer.Ordinal);
    readonly Dictionary<string,Proof> items=new(StringComparer.Ordinal);
    public Proof? Item(string id)=>items.GetValueOrDefault(id);
    public byte[]? Image(string key)=>images.GetValueOrDefault(key);
    public string[] Ids=>items.Keys.ToArray();
    static byte[] Read(string path,int limit){
        var file=new FileInfo(path);
        Need(file.Exists && file.LinkTarget==null && file.Length>0 && file.Length<=limit);
        var bytes=File.ReadAllBytes(path);Need(bytes.Length<=limit);return bytes;
    }
    internal static BoardReceipt Verify(byte[] bytes){
        Need(Hash(bytes)==Receipt);
        return JsonSerializer.Deserialize<BoardReceipt>(bytes,TableProof.Strict)??throw new InvalidDataException();
    }
    public static ProofBoards Load(string root,Dictionary<string,Proof> media){
        var folder=Path.Combine(root,"review","proofs");
        var path=Path.Combine(folder,"frameset.json");
        if(!File.Exists(path))return new();
        try{
            var set=Verify(Read(path,32768));
            var totals=Check(set);
            var boards=new ProofBoards();
            var stills=new DirectoryInfo(Path.Combine(folder,"stills"));
            Need(stills.Exists && stills.LinkTarget==null);
            void Open(string sha,int width,int height){
                var content=Read(Path.Combine(stills.FullName,sha+".png"),10000000);
                Need(Hash(content)==sha);
                Png(content,width,height);boards.images.Add(sha,content);
            }
            foreach(var pair in set.Pairs){
                var clip=media[pair.Clip];
                Need(clip.Date==pair.Recorded && clip.Fingerprint==pair.ClipHash && clip.Platform.Method=="Emulation");
                Open(pair.ReferencePng,1920,1080);
                Open(pair.DemakePng,pair.Clip=="ps1-cell"?640:768,pair.Clip=="ps1-cell"?480:432);
                string sha=PairHash(Receipt,pair.Clip);
                var id=Key("pair",set.Verified,sha);
                boards.items.Add(id,new(id,sha,15,clip.Platform,8,set.Verified,null,Pair:pair));
            }
            var catalog=Key("catalog",set.Verified,Receipt);
            boards.items.Add(catalog,new(catalog,Receipt,15,new("ue3-pc","UE3 Harness","Offline test","PC"),9,set.Verified,null,Scan:totals));
            return boards;
        }catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException
                or KeyNotFoundException or ArgumentException or InvalidOperationException or OverflowException){
            Console.Error.WriteLine("Unverified frame set. Continuing with earlier proofs.");
            return new();
        }
    }

    public string[] Spread(string[] previous){
        var extra=Ids;
        if(extra.Length==0 || previous.Length<7)return previous;
        // Preserve the order of the previous rotation. Split the four additions across the full rotation.
        var list=previous.ToList();
        for(int i=0;i<extra.Length;i++)list.Insert(i+i*previous.Length/extra.Length,extra[i]);
        return list.ToArray();
    }
}
