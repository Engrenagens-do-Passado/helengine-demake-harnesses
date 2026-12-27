using System.Text.Json;
using Helen;

namespace Helen.Air;

record AirSlot(long Start,string Id,int Seconds,long Block,int Position,string Format,string? Request=null,string? CardId=null,int CardRevision=0)
{
    public long End=>Start+Seconds;
}
record SlideQueue(List<AirSlot> Items, int ShowTurn, List<string> Handled, long Sequence,bool Mixed=false,long MixStart=0,
    string[]? Recent=null,int ReplayCursor=0,string[]? ReplayHistory=null,int? WindowsCursor=null);
record Note(string Text,DateOnly Date);
record Slide(long Start, int Seconds, Proof Proof, string Programme, string Format, long Block, int Position, bool Priority, Note? First, Note? Second, EditorialCard? Card=null)
{
    public string Label=>Card?.Title??Proof.Label;
    public string Basis=>Card!=null?"Reviewed":Proof.Basis;
    public DateOnly Date=>Card?.Reviewed??Proof.Date;
    public string Game=>Card!=null?"Helen of Code":Proof.Game;
    public string Id=>Card?.Id??Proof.Id;
}
record Lineup(long NowMs,long Version,bool Holding,Slide[] Slides);
record Request(string Token,string Id,long Requested);
record Outcome(bool Accepted,string Reason,long Scheduled);
sealed class CopyGate
{
    public long Version {get;private set;}
    public bool Holding {get;private set;}
    public const string Standard="Latest Proofs";
    public Dictionary<string,string> Titles {get;private set;}=new();
    public Dictionary<string,EditorialCard> Cards {get;private set;}=new();
    public Note[] Notes {get;private set;}=[];
    string? file;
    public void Refresh(string history)
    {
        try
        {
            var current=DeskBook.Latest(history);
            if(current!=null && file==current&&!Holding)return;
            Use(current is null?null:DeskBook.ReadVersion(current));
            file=current;
        }
        catch(Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException or NullReferenceException)
        {
            Use(null);Holding=true;file=null;
        }
    }
    public void Use(Ledger? state)
    {
        Holding=state==null;
        Version=state?.Version??0;
        var verified=state?.Entries.Where(e=>e.Eligible()).ToArray()??[];
        Cards=verified.Where(e=>e.Copy.Kind=="slide").Select(e=>new EditorialCard(e.Copy.Id,e.Revision,e.Copy.Title!,e.Copy.Text,DateOnly.FromDateTime(e.Updated.UtcDateTime)))
            .ToDictionary(x=>x.Id,StringComparer.Ordinal);
        Notes=verified.Where(e=>e.Copy.Kind=="news").OrderByDescending(e=>e.Copy.Date).ThenByDescending(e=>e.Updated)
            .Select(e=>new Note(e.Copy.Text,e.Copy.Date)).ToArray();
        Titles=verified.Where(e=>e.Copy.Kind=="show"&&(e.Copy.Id!="news"||Notes.Length>0))
            .ToDictionary(e=>e.Copy.Id,e=>e.Copy.Text,StringComparer.Ordinal);
    }
    public string Title(string format)=>Titles.GetValueOrDefault(format,Standard);
}

sealed partial class Rundown
{
    public SlideQueue State {get;private set;}
    public readonly Library Library;
    public readonly CopyGate Gate;
    public List<AirSlot> Slots=>State.Items;
    public Rundown(Library library,CopyGate gate,SlideQueue? previous=null,Selection? rotation=null)
    {
        Library=library;Gate=gate;selection=rotation;
        State=previous??new([],0,[],0,Recent:[]);
        Validate();
        if(Focused && State.WindowsCursor==null)State=State with{WindowsCursor=InitialWindowsCursor()};
        if(previous is {Mixed:true,Recent:null}&&Slots.Count>0){
            // v5 kept the cursor implicit. Use the complete queued block to continue its 30-cut cycle.
            long end=Slots[^1].Block;
            int perBlock=Slots.Count(s=>s.Block==end&&IsRegular(s));
            if(Slots[0].Block==State.MixStart && Slots[0].Position==1)
                State=State with{ReplayCursor=0,Recent=[]};
            else if(perBlock is 8 or 9){
                var cursor=(int)(((Math.Max(0,end-State.MixStart)%30+1)*perBlock+60-Slots.Count(IsRegular))%30);
                State=State with {ReplayCursor=cursor,Recent=[]};
            }
        }
    }
    public void Validate()
    {
        if(Slots.Count>96||State.ShowTurn<0 || State.ReplayCursor is <0 or >=30 ||
           State.WindowsCursor is <0 or >=21 || State.ReplayHistory?.Length>30 ||
           State.ReplayHistory?.Any(x=>x==null||!Library.Media.ContainsKey(x))==true ||
           State.Recent?.Length>200 || State.Recent?.Any(x=>x is null or {Length:>120})==true)throw new InvalidDataException("Invalid rundown");
        for(int i=0;i<Slots.Count;i++){
            var s=Slots[i];
            if(s.Start<=0||(i>0&&s.Start!=Slots[i-1].End)||Library.Find(s.Id).Seconds!=s.Seconds||
               (s.Format!="latest"&&!DeskRules.Shows.Contains(s.Format))||s.Position is <0 or >16 ||
               (s.CardId!=null&&(s.CardRevision<1||s.Seconds!=15||s.Request!=null||s.Format!="latest")))
                throw new InvalidDataException("Invalid schedule entry");
        }
    }
    string Choose(string previous,long block)
    {
        // Keep approved specials in their existing order without consuming every other five minutes.
        if(previous!="latest" || (Focused && block%17!=16))return "latest";
        int cursor=State.ShowTurn%DeskRules.Shows.Length;
        for(int i=0;i<DeskRules.Shows.Length;i++)
        {
            int index=(cursor+i)%DeskRules.Shows.Length;
            if(!Gate.Titles.ContainsKey(DeskRules.Shows[index]))continue;
            State=State with{ShowTurn=(index+1)%DeskRules.Shows.Length};
            return DeskRules.Shows[index];
        }
        return "latest";
    }
    // Each block has exactly one cut per platform. The phase offsets give 4,4,2 cuts
    // for paired comparisons, and every platform cycles through all three scenes.
    AirSlot[] VideoBlock(long start,long number,string format,Proof? last)
    {
        int[] offsets=[2,0,1,0,1,2,0,1,0,1];
        var available=Library.Ports.Select((port,index)=>Library.Find(Library.ClipId(port.Key,(int)((number+offsets[index])%3)))).ToList();
        var result=new List<AirSlot>();
        var random=new Random(unchecked((int)(number*15485863+start/30)));
        bool paired=format=="duel";
        while(available.Count>0)
        {
            var groups=available.GroupBy(c=>c.Scene).ToArray();
            int scene;
            if(format=="route")scene=groups.Min(g=>g.Key);
            else if(paired&&result.Count%2==1)scene=last!.Scene;
            else
            {
                var choices=groups.OrderBy(g=>random.Next()).OrderByDescending(g=>g.Count()).ToList();
                scene=(choices.FirstOrDefault(g=>g.Key!=last?.Scene)??choices[0]).Key;
            }
            var options=available.Where(c=>c.Scene==scene).OrderBy(_=>random.Next()).ToArray();
            var pick=options.FirstOrDefault(c=>c.Platform!=last?.Platform)??options[0];
            available.Remove(pick);
            result.Add(new(start,pick.Id,pick.Seconds,number,result.Count+1,format));
            start+=pick.Seconds;last=pick;
        }
        return result.ToArray();
    }
    public bool Advance(long now)
    {
        bool changed=false;
        if(Slots.Count==0)changed=AdoptSelection();
        if(Slots.Count==0||now>=Slots[^1].End||now<Slots[0].Start)
        {
            // Clock jumps restart with the verified fallback, not a stale bulletin.
            long block=Slots.Count>0?Slots[^1].Block+1:0;
            Slots.Clear();Slots.AddRange(Block(now/30*30,block,"latest",null));changed=true;
        }
        while(Slots.Count>0&&Slots[0].End<=now){
            var item=Slots[0];
            var past=(State.Recent??[]).Append(Approved(item)?.Id??item.Id).TakeLast(200).ToArray();
            // The last thirty regular cuts now span more than 200 cues. Preserve that history separately.
            var regular=IsRegular(item);
            State=State with {Recent=past, ReplayCursor=(State.ReplayCursor+(regular?1:0))%Library.Media.Count,
                ReplayHistory=regular?ReplayHistory().Append(item.Id).TakeLast(30).ToArray():State.ReplayHistory,
                WindowsCursor=Focused?(State.WindowsCursor+(IsWindowsCut(item)?1:0))%21:null};
            Slots.RemoveAt(0);changed=true;
        }
        changed|=AdoptSelection();
        var current=Slots.FirstOrDefault(s=>s.Position>0)??Slots[0];
        var tail=Slots.Last(s=>s.Position>0);
        if(tail.Block==current.Block)
        {
            string next=Choose(Effective(current),tail.Block+1);
            Slots.AddRange(Block(Slots[^1].End,tail.Block+1,next,Library.Find(tail.Id)));
            changed=true;
        }
        if(current.Block!=tail.Block && tail.Format=="latest" && Gate.Cards.Count>0)
            changed|=DebutPair(tail.Block);
        // A newly approved format may replace a future fallback block. It must
        // never disturb the current slide, the announced next slide or a priority cut.
        int future=Slots.FindIndex(s=>s.Block>current.Block&&s.Position>0);
        if(future>=2 && Effective(current)=="latest" && Effective(Slots[future])=="latest" &&
            Gate.Titles.Count>0 && Slots.Skip(future).All(x=>x.Request==null) &&
            Slots.Skip(future).Select(x=>x.Block).Distinct().Count()==1)
        {
            var next=Choose("latest",Slots[future].Block);
            if(next!="latest")
            {
                var first=Slots[future];
                var replacement=Block(first.Start,first.Block,next,Library.Find(Slots[future-1].Id));
                Slots.RemoveRange(future,Slots.Count-future);Slots.AddRange(replacement);changed=true;
            }
        }
        if(changed)State=State with{Sequence=State.Sequence+1};
        return changed;
    }
    string Effective(AirSlot s)=>Gate.Titles.ContainsKey(s.Format)?s.Format:"latest";
    public Outcome Insert(Request r,long now)
    {
        if(!Guid.TryParseExact(r.Token,"N",out _)||State.Handled.Contains(r.Token))return new(false,"duplicate",0);
        if(r.Requested<now-120||r.Requested>now+15)return new(false,"expired",0);
        if(Library.Studies.ArchivedId(r.Id))return new(false,"archived",0);
        var proof=Library.Find(r.Id);
        if(Slots.Count<3||Slots[2].Request!=null)return new(false,"reserved",0);
        if(Slots.Take(2).Any(s=>Approved(s)==null && (s.Id==r.Id||
            (proof.Camera!=null && Library.Find(s.Id).Fingerprint==proof.Fingerprint))))return new(false,"already_next",0);
        if(Slots.Any(x=>x.Request!=null&&(x.Id==r.Id || (proof.Camera!=null&&Library.Find(x.Id).Fingerprint==proof.Fingerprint))))return new(false,"already_queued",0);
        long at=Slots[2].Start;
        // For a cut already in the fallback block, promote it instead of duplicating it.
        int original=Slots.FindIndex(2,x=>x.Id==r.Id&&x.CardId==null);
        if(original>=2 && Slots[original].Block==Slots[2].Block && Effective(Slots[original])=="latest" &&
            Slots.Skip(2).Take(original-1).All(x=>x.Request==null))
        {
            var promoted=Slots[original];
            Slots.RemoveAt(original);
            Slots.Insert(2,promoted with{Start=at,Request=r.Token,Format="latest"});
        }
        else
        {
            Slots.Insert(2,new(at,proof.Id,proof.Seconds,Slots[2].Block,0,"latest",r.Token));
        }
        for(int i=3;i<Slots.Count;i++)Slots[i]=Slots[i] with{Start=Slots[i-1].End};
        State.Handled.Add(r.Token);
        if(State.Handled.Count>256)State.Handled.RemoveAt(0);
        State=State with{Sequence=State.Sequence+1};
        return new(true,"scheduled",at);
    }
    public Lineup View(long ms)
    {
        Slide Describe(AirSlot slot)
        {
            string format=Effective(slot);
            var proof=Library.Find(slot.Id);
            var notes=Gate.Notes;
            long index=slot.Block*10+Math.Max(0,slot.Position-1);
            Note? a=null,b=null;
            if(slot.Request==null && notes.Length>0 && proof.HasAudio && proof.Opening==null && proof.Study==null)
            {
                if(format=="news"){
                    a=notes[(int)(index*2%notes.Length)];
                    if(notes.Length>1)b=notes[(int)((index*2+1)%notes.Length)];
                }else if(index%2==0)b=notes[(int)(index/2%notes.Length)];
            }
            return new(slot.Start,slot.Seconds,proof,Gate.Title(format),format,slot.Block,slot.Position,slot.Request!=null,a,b,Approved(slot));
        }
        return new(ms,Gate.Version,Gate.Holding,Slots.Select(Describe).ToArray());
    }
}
