using System.Text.Json;
using static Helen.Air.BoardData;
namespace Helen.Air;

record MenuStep(int Index,string Label,string Png,string Rgb);
record MenuSample(string Key,string Game,string Source,MenuStep[] Steps);

sealed class MenuBoards
{
    // The pinned manifest ties each complete DX11 image to the archived run and the original RGB digest.
    const string Receipt="7a07a7161474f246ac8cf8d2351232ec0d7025c91cb84e946e4ac416e755ee3e";
    readonly Dictionary<string,byte[]> images=new(StringComparer.Ordinal);
    readonly Dictionary<string,Proof> items=new(StringComparer.Ordinal);
    public IEnumerable<Proof> Items=>items.Values;
    public Proof? Item(string id)=>items.GetValueOrDefault(id);
    public byte[]? Image(string digest)=>images.GetValueOrDefault(digest);

    static byte[] Read(string path,int limit){
        var f=new FileInfo(path);
        Need(f.Exists && f.LinkTarget==null && f.Length>0 && f.Length<=limit);
        var bytes=File.ReadAllBytes(path);
        Need(bytes.Length<=limit);return bytes;
    }

    public static MenuBoards Load(){
        var boards=new MenuBoards();
        var date=new DateOnly(2026,12,18);
        var folder=new DirectoryInfo(Path.Combine(AppContext.BaseDirectory,"menus"));
        if(!folder.Exists)return boards;
        Need(folder.LinkTarget==null && date<=DateOnly.FromDateTime(DateTime.UtcNow));
        var bytes=Read(Path.Combine(folder.FullName,"steps.json"),32768);
        Need(Hash(bytes)==Receipt);
        var samples=JsonSerializer.Deserialize<MenuSample[]>(bytes,TableProof.Strict)??throw new InvalidDataException();
        Need(samples.Length==6);
        foreach(var sample in samples){
            Need(Library.Digest(sample.Source)&&sample.Steps.Length==3);
            int last=-1;
            foreach(var step in sample.Steps){
                Need(step.Index>last&&Library.Digest(step.Png)&&Library.Digest(step.Rgb));
                var data=Read(Path.Combine(folder.FullName,step.Png+".png"),1000000);
                Png(data,1280,720);
                Need(Hash(data)==step.Png);
                boards.images.Add(step.Png,data);
                last=step.Index;
            }
            string id="menu-"+sample.Key+"-"+sample.Source[..12];
            boards.items.Add(id,new Proof(id,sample.Source,15,Library.Ports.Single(p=>p.Key=="windows"),13,date,null,Menu:sample));
        }
        return boards;
    }
}