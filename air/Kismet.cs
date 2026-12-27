using System.Text.Json;
using static Helen.Air.BoardData;
namespace Helen.Air;

record LinkNode(int Id,string Kind);
record LinkEdge(int From,string Pin,int To,int Input);
record Diagram(LinkNode[] Left,LinkNode[] Right,LinkEdge[] Wires);
record Kismet(string Game,string Package,Diagram Graph)
{
    // Pinned excerpts only. No package path or other private field is sent to the browser.
    const string Fingerprint="ca7af4b609a6dff8b4c7416039a5d15b52b43b7ee71dfbaa3cef68199cb25c76";
    public static readonly string FileName=Path.Combine(AppContext.BaseDirectory,"kismet.json");
    public static Proof[] Verify(byte[] bytes){
        var date=new DateOnly(2026,12,18);
        Need(Hash(bytes)==Fingerprint && date<=DateOnly.FromDateTime(DateTime.UtcNow));
        var data=JsonSerializer.Deserialize<Diagram[]>(bytes,TableProof.Strict)!;
        string[] packages=["SP_Prison_P.war","TT_TutorialA01_p.me1","Admin.umap","S_Light_P.xxx",
            "SP_Prologue_WallWalking_P.upk","SP_Desert01_270_HIntro.upk","L_Tower_P.upk"];
        Need(data.Length==Targets.Length);
        return data.Select((d,i)=>{
            var game=Targets[i];
            var sha=PairHash(Fingerprint,game.Item);
            Need(d.Wires.Length>0 && d.Wires.All(w=>d.Left.Any(n=>n.Id==w.From)&&d.Right.Any(n=>n.Id==w.To)));
            return new Proof(Key("links",date,sha),sha,15,new(game.Item,"UE3 Kismet","Offline test","PC"),10,date,null,
                Flow:new(game.Title,packages[i],d));
        }).ToArray();
    }
    public static Dictionary<string,Proof> Load(){
        try{
            var file=new FileInfo(FileName);
            Need(file.Exists && file.LinkTarget==null && file.Length is >0 and <16384);
            return Verify(File.ReadAllBytes(FileName)).ToDictionary(p=>p.Id);
        }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
            Console.Error.WriteLine("Kismet evidence unavailable. Keeping previous reports.");return new();
        }
    }
}