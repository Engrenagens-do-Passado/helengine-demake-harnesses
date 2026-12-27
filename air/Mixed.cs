using System.Text.Json;
namespace Helen.Air;

record VisualSet(string Texture,string[] Cameras,string Tour)
{
    public static VisualSet? Load(Library library)
    {
        var path=new FileInfo(Path.Combine(library.Root,"review","proofs","visuals.json"));
        if(!path.Exists)return null;
        try {
            if(path.LinkTarget!=null || path.Length>16384)throw new InvalidDataException();
            var set=JsonSerializer.Deserialize<VisualSet>(File.ReadAllBytes(path.FullName),TableProof.Strict)??throw new InvalidDataException();
            if(set.Cameras is not {Length:2} || library.Find(set.Texture).Conversion==null ||
                set.Cameras.Any(id=>library.Find(id) is not {Seconds:30,Camera:not null}) ||
                set.Cameras.DistinctBy(id=>library.Find(id).Fingerprint).Count()!=2||
                library.Find(set.Tour) is not {Seconds:52,Camera:not null} tour ||
                !set.Cameras.Any(x=>library.Find(x).Fingerprint==tour.Fingerprint))throw new InvalidDataException();
            return set;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
             or FormatException or ArgumentException or NullReferenceException or KeyNotFoundException or InvalidOperationException or OverflowException){
            Console.Error.WriteLine("Visual package unavailable. Using the verified rotation.");
            return null;
        }
    }
}

record FeaturedReports(string[] Reports)
{
    // An edition carries only exact content addresses. The channel never reads titles from a report.
    public Selection Apply(Library library,Selection basis){
        if(Reports is not {Length:>=2 and <=24}||Reports.Any(x=>string.IsNullOrWhiteSpace(x))||
           Reports.Distinct().Count()!=Reports.Length||Reports.Any(basis.Reports.Append(basis.Reserve).Contains))
            throw new InvalidDataException("Unexpected featured edition");
        var items=Reports.Select(library.Find).ToArray();
        if(items.Any(p=>p.Seconds!=15||p.IsVideo||p.HasAudio||(p.Tables==null && p.Pixels==null)) ||
           items.GroupBy(p=>(p.Platform.Key,p.Section)).Any(g=>g.Count()!=1)||
           items.Zip(items.Skip(1)).Any(pair=>pair.First.Platform.Key==pair.Second.Platform.Key))
            throw new InvalidDataException("Use separate verified reports");
        foreach(var p in items.Where(p=>p.Pixels!=null)){
            var source=JsonSerializer.Deserialize<DecodeReceipt>(
                File.ReadAllBytes(Path.Combine(library.Root,"review","proofs",p.Id+".json")),TableProof.Strict)!;
            if(!items.Any(t=>t.Tables!=null&&t.Platform.Key==p.Platform.Key&&t.Fingerprint==source.Reference))
                throw new InvalidDataException("Missing companion package report");
        }
        return basis with{Reports=[..Reports,..basis.Reports]};
    }
    public static Selection Read(Library library,Selection basis){
        var info=new FileInfo(Path.Combine(library.Root,"review","proofs","featured.json"));
        if(!info.Exists)return basis;
        try{
            if(info.LinkTarget!=null||info.Length>16384)throw new InvalidDataException();
            var list=JsonSerializer.Deserialize<FeaturedReports>(File.ReadAllBytes(info.FullName),TableProof.Strict)??throw new InvalidDataException();
            return list.Apply(library,basis);
        }catch(Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
            or FormatException or ArgumentException or NullReferenceException or KeyNotFoundException or InvalidOperationException or OverflowException){
            Console.Error.WriteLine("Featured proofs unavailable. Using previous verified rotation.");
            return basis;
        }
    }
}

record Selection(string[] Reports,string Reserve,[property:System.Text.Json.Serialization.JsonIgnore] VisualSet? Visuals=null)
{
    [System.Text.Json.Serialization.JsonIgnore] public bool WithOpenings { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public Proof[] WindowsCycle { get; init; }=[];
    public static Selection? Load(Library library){
        var path=new FileInfo(Path.Combine(library.Root,"review","proofs","rotation.json"));
        if(!path.Exists)return null;
        try {
            if(path.LinkTarget!=null || path.Length>32768)throw new InvalidDataException("Invalid selection");
            var value=JsonSerializer.Deserialize<Selection>(File.ReadAllBytes(path.FullName),TableProof.Strict)??throw new InvalidDataException();
            if(value.Reports is not {Length:>=1 and <=32} || value.Reports.Contains(value.Reserve) ||
               value.Reports.Distinct().Count()!=value.Reports.Length ||
               value.Reports.Append(value.Reserve).Any(id=>library.Find(id).IsVideo || library.Find(id).Seconds!=15))
                throw new InvalidDataException("Only dated reports are allowed");
            var visuals=VisualSet.Load(library);
            var baseSet=FeaturedReports.Read(library,visuals==null?value:value with {Visuals=visuals,Reports=[visuals.Texture,..value.Reports]});
            var previous=library.Boards.Spread(baseSet.Reports);
            return baseSet with {WindowsCycle=Rundown.WindowsRotation(library.Studies.Items),
                WithOpenings=library.Openings.Count==6 && previous.Length==14 && library.Samples.Ids.Length==12,
                Reports=previous.Length==14 && library.Diagrams.Count==7?[..previous,..library.Diagrams.Keys,..library.Samples.Ids]:previous};
        }catch(Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
            or FormatException or ArgumentException or NullReferenceException or KeyNotFoundException or InvalidOperationException or OverflowException){
            Console.Error.WriteLine("Invalid report selection. Continuing with the dated video library.");
            return null;
        }
    }
}

record EditorialCard(string Id,int Revision,string Title,string Text,DateOnly Reviewed)
{
    // Bind the illustration to the exact approved wording. Any edit gets a neutral timing chart.
    public string IllustrationKey=>Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes(string.Join('\0',Id,Title,Text))));
}

sealed partial class Rundown
{
    readonly Selection? selection;
    // Store the card reference only. The current ledger is the sole authority for both fields.
    EditorialCard? Approved(AirSlot s)=>s.Request==null && s.CardId!=null && Gate.Cards.TryGetValue(s.CardId,out var card)
        && card.Revision==s.CardRevision ? card : null;

    static bool Physics(EditorialCard c)=>c.Id.StartsWith("slide-physics-",StringComparison.Ordinal);

    // Keep the oldest-first order within each half of a balanced two-topic programme.
    // With unequal pools keep the ordinary full rotation, so a scarce topic never repeats early.
    EditorialCard[] CardOrder(List<string> recent)
    {
        var cards=Gate.Cards.Values.OrderBy(c=>recent.LastIndexOf(c.Id)).ToArray();
        int count=cards.Count(Physics);
        if(count==0 || count*2!=cards.Length)return cards;
        return cards.Where(Physics).Zip(cards.Where(c=>!Physics(c)),(a,b)=>new[]{a,b}).SelectMany(x=>x).ToArray();
    }

    // Two fresh illustrated topics can replace two repeats in the following block.
    // Keep the current block, the on-screen notices, timings, reserve proofs and priority cuts.
    bool DebutPair(long block)
    {
        var pair=Slots.FindAll(s=>s.Block==block && Approved(s)!=null);
        if(pair.Count!=2 || Slots.IndexOf(pair[0])<3 ||
           Slots.Any(s=>s.Block==block && s.Request!=null))return false;
        var past=State.Recent??[];
        if(!pair.All(s=>past.Contains(s.CardId)))return false;
        var taken=Slots.Where(s=>s.CardId!=null).Select(s=>s.CardId!).ToHashSet();
        var fresh=CardOrder([..past]).Where(c=>!taken.Contains(c.Id)&&!past.Contains(c.Id)).Take(2).ToArray();
        if(fresh.Length!=2 || !Physics(fresh[0]) || Physics(fresh[1]))return false;
        for(int i=0;i<2;i++)
            Slots[Slots.IndexOf(pair[i])]=pair[i] with{CardId=fresh[i].Id,CardRevision=fresh[i].Revision};
        return true;
    }

    bool IsRegular(AirSlot slot)=>slot.Format=="latest"&&slot.Position>0&&Library.Media.ContainsKey(slot.Id);
    AirSlot[] Block(long start,long number,string format,Proof? last)
    {
        if(format!="latest"||selection==null)return VideoBlock(start,number,format,last);
        long turn=Math.Max(0,number-State.MixStart);
        // Include the on-air block in rotation order. A withdrawal, a new title or a restart must
        // not jump to an already played item merely because the pool size just changed.
        var planned=Slots.TakeWhile(s=>s.Start<start).ToArray();
        var recent=(State.Recent??[]).Concat(planned.Select(s=>Approved(s)?.Id??s.Id)).ToList();
        int Last(string id)=>recent.LastIndexOf(id);
        var cards=CardOrder(recent);
        if(Focused)return WindowsBlock(start,number,planned,recent,cards);
        if(selection.Reports.Length is 21 or 33 && Library.Diagrams.Count==7)
            return Variety(start,number,planned,recent,cards);
        var facts=selection.Reports.OrderBy(Last).ToArray();
        Proof? editor=null;
        if(selection.Visuals is { } extra){
            int LastTake(string id)=>Math.Max(Last(id),Library.Find(id).Camera!.Start>0?Last(extra.Tour):-1);
            if(extra.Cameras.All(id=>LastTake(id)<0 || recent.Count-LastTake(id)>15))
                editor=Library.Find(extra.Cameras.OrderBy(LastTake).First());
        }
        bool expanded=facts.Length>=7;
        int cardCount=Math.Min(expanded?2:3,cards.Length);
        // In a broad news cycle, reserve two reports and two signed explanations alongside eight 30s recordings.
        // With fewer approvals, use one or two dated reports and never duplicate a card in a block.
        int reports=cardCount switch {0 or 2=>2,_=>1};
        int count=(20-reports-cardCount)/2;
        int[] offsets=[2,0,1,0,1,2,0,1,0,1];
        var bag=new List<Proof>();
        int cursor=(State.ReplayCursor+planned.Count(IsRegular))%Library.Media.Count;
        for(int i=0;i<count-(editor==null?0:1);i++){
            long ordinal=cursor+i;
            int port=(int)(ordinal%Library.Ports.Length);
            int scene=(int)((ordinal/Library.Ports.Length+offsets[port])%3);
            bag.Add(Library.Find(Library.ClipId(Library.Ports[port].Key,scene)));
        }
        var random=new Random(unchecked((int)(turn*15485863+start/30)));
        var slots=new List<AirSlot>();
        void Emit(Proof proof,EditorialCard? card=null)
        {
            slots.Add(new(start,proof.Id,proof.Seconds,number,slots.Count+1,"latest",null,card?.Id,card?.Revision??0));
            start+=proof.Seconds;
            if(proof.IsVideo)last=proof;
        }
        int placed=0, fact=0, editorial=0, videos=0;
        int proofs=count+reports;
        int[] points=cardCount switch {3=>[3,6,9],2=>expanded?[3,9]:[3,8],1=>expanded?[6]:[3],_=>[]};
        for(int i=1;i<=proofs;i++){
            if(i==(expanded?2:3) || (reports==2 && i==8)){
                Emit(Library.Find(facts[fact++%facts.Length]));
            }else if(i==5&&editor!=null){
                // Keep a game with its own sound on either side of the silent inspection.
                Emit(editor);
            }else{
                int untilWrap=Library.Media.Count-(cursor+videos++)%Library.Media.Count;
                var groups=bag.Take(untilWrap).GroupBy(x=>x.Scene).OrderBy(x=>random.Next()).OrderByDescending(x=>x.Count()).ToArray();
                var want=groups.FirstOrDefault(x=>x.Key!=last?.Scene && x.Any(p=>p.Platform!=last?.Platform))??
                    groups.FirstOrDefault(x=>x.Any(p=>p.Platform!=last?.Platform))??groups[0];
                var pick=want.OrderBy(_=>random.Next()).OrderBy(p=>p.Platform==last?.Platform).First();
                bag.Remove(pick);Emit(pick);
            }
            placed++;
            if(editorial<points.Length && placed==points[editorial]){
                var choice=cards[editorial++];
                // If the owner withdraws copy while it is visible, replace it immediately with soundless evidence.
                var backup=editorial%2==1?selection.Reserve:facts[reports%facts.Length];
                Emit(Library.Find(backup),choice);
            }
        }
        if(start-slots[0].Start!=300 || bag.Count!=0||fact!=reports||editorial!=cardCount)
            throw new InvalidDataException("Mixed clock allocation mismatch");
        return slots.ToArray();
    }
    bool AdoptSelection()
    {
        if(selection==null || State.Mixed)return false;
        // Migration protects everything already announced, including a reserved interruption.
        int keep=Math.Min(Slots.Count,Math.Max(2,Slots.FindLastIndex(s=>s.Request!=null)+1));
        long first=0;
        if(keep>0){
            first=Slots[keep-1].Block+1;
            Slots.RemoveRange(keep,Slots.Count-keep);
            Slots.AddRange(BlockForFirstMix(Slots[keep-1].End,first,Library.Find(Slots[keep-1].Id)));
        }
        State=State with{Mixed=true,MixStart=first};
        return true;
    }
    AirSlot[] BlockForFirstMix(long at,long block,Proof last)
    {
        State=State with{MixStart=block};
        return Block(at,block,"latest",last);
    }
}
