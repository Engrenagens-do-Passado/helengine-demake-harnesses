namespace Helen.Air;

sealed partial class Rundown
{
    bool Focused=>selection is {WithOpenings:true,Reports.Length:33,WindowsCycle.Length:21};

    // Seven games and a three-cut cadence give each game two D3D9 and one D3D11
    // turns per cycle. Neither API needs a synthetic priority request or a premiere.
    internal static Proof[] WindowsRotation(IEnumerable<Proof> studies)
    {
        var first=studies.Where(CaseLibrary.Fresh).ToArray();
        var second=studies.Where(CaseLibrary.Gameplay).ToArray();
        if(first.Length!=7 || second.Length!=7 || first.DistinctBy(p=>p.Game).Count()!=7 ||
           !first.Select(p=>p.Game).ToHashSet().SetEquals(second.Select(p=>p.Game)) ||
           first.Concat(second).Any(p=>!p.IsVideo || p.Seconds!=30 || p.Study!.Frames!=900))return [];
        // Walk backwards by two games per turn. Three turns advance one position
        // in the previous D3D11 order (-6 mod 7), preserving its next title.
        var byGame=first.ToDictionary(p=>p.Game);
        var cycle=new List<Proof>();
        for(int i=0;i<7;i++){
            cycle.Add(byGame[second[(i+4)%7].Game]);
            cycle.Add(byGame[second[(i+2)%7].Game]);
            cycle.Add(second[i]);
        }
        return [..cycle];
    }

    int InitialWindowsCursor()
    {
        var deck=selection!.WindowsCycle;
        var queued=Slots.Where(IsWindowsCut).Select(s=>s.Id).ToArray();
        var last=(State.Recent??[]).Concat(queued).LastOrDefault(id=>Library.Studies.Item(id) is {} p && CaseLibrary.Gameplay(p));
        int after=Array.FindIndex(deck,p=>p.Id==last)+1;
        return (after+deck.Length-queued.Length%deck.Length)%deck.Length;
    }

    bool IsWindowsCut(AirSlot slot)=>slot.Position>0 && Library.Studies.Item(slot.Id) is {} p &&
        (CaseLibrary.Fresh(p)||CaseLibrary.Gameplay(p));

    IEnumerable<string> ReplayHistory()=>State.ReplayHistory??(State.Recent??[]).Where(Library.Media.ContainsKey);

    Proof RegularCut(AirSlot[] planned)
    {
        var queued=planned.Where(IsRegular).Select(s=>s.Id).ToArray();
        var history=ReplayHistory().Concat(queued).Select(Library.Find).ToArray();
        int cursor=(State.ReplayCursor+queued.Length)%Library.Media.Count;
        var remaining=Library.Media.Values.Except(history.TakeLast(cursor));
        var last=history.LastOrDefault();
        return remaining.GroupBy(p=>p.Scene).OrderBy(g=>g.Key==last?.Scene).ThenByDescending(g=>g.Count())
            .First().OrderBy(p=>p.Platform==last?.Platform)
            .ThenBy(p=>Array.FindLastIndex(history,h=>h.Platform==p.Platform))
            .ThenBy(p=>p.Id,StringComparer.Ordinal).First();
    }

    // Per regular hour, ten short breaks, three PS1 films in one block and one
    // 60/120 s Windows test. Two separate 15 s signed slots stay available in each block.
    Proof[] OtherProofs(long number,AirSlot[] planned)
    {
        var set=selection!;
        long hour=number/12;
        int phase=(int)(number%12);
        var studies=Library.Studies.Items;
        switch(phase){
            case 0 or 4 or 8 or 10:return [RegularCut(planned)];
            case 3:
                var shots=(set.Visuals?.Cameras??[]).Select(Library.Find).Append(studies.Single(CaseLibrary.Inspection)).ToArray();
                return [shots[hour%shots.Length]];
            case 6:
                var ps1=Library.Openings.Values.OrderBy(x=>x.Id,StringComparer.Ordinal);
                return [ps1.Where(x=>x.Seconds==20).ElementAt((int)(hour%2)),
                    ..ps1.Where(x=>x.Seconds==35).Skip((int)(hour%2)*2).Take(2)];
            case 11:return [studies.Single(x=>x.IsVideo && x.Seconds==(hour%2==0?120:60))];
        }
        // Pages turn more slowly than the recent-cue buffer. Index by the block
        // instead of forgetting the last page after a few hours. Bink is inside Batman.
        var pages=set.Reports.Select(Library.Find).Concat(Library.Menus.Items)
            .Concat(studies.Where(x=>!x.IsVideo && x.Study!.Key!="bink")).ToArray();
        Proof Page(int index)=>pages[(hour*9+index)%pages.Length];
        if(phase==5){
            var clips=studies.Where(x=>x.IsVideo && x.Seconds==15).ToArray();
            return [clips[hour%clips.Length],Page(8)];
        }
        int offset=phase switch{1=>0,2=>2,7=>4,9=>6,_=>throw new InvalidDataException("Unexpected Windows block")};
        return [Page(offset),Page(offset+1)];
    }

    internal static string FilmGame(Proof p)=>p.Game=="Engrenagens do Passado"?"Gears of War":p.Game;

    AirSlot[] WindowsBlock(long start,long number,AirSlot[] planned,List<string> recent,EditorialCard[] cards)
    {
        var set=selection!;
        var extra=OtherProofs(number,planned);
        int count=(270-extra.Sum(p=>p.Seconds))/30;
        int cursor=State.WindowsCursor!.Value+planned.Count(IsWindowsCut);
        var order=Enumerable.Range(0,count).Select(i=>set.WindowsCycle[(cursor+i)%set.WindowsCycle.Length]).ToList();
        // Put additional films between different titles, even across the two names of Gears.
        foreach(var p in extra.Where(p=>p.IsVideo)){
            int at=Enumerable.Range(1,order.Count-1)
                .Where(i=>FilmGame(order[i-1])!=FilmGame(p)&&FilmGame(order[i])!=FilmGame(p))
                .MinBy(i=>Math.Abs(2*i-order.Count));
            order.Insert(at,p);
        }
        foreach(var p in extra.Where(p=>!p.IsVideo))order.Insert(order.Count/2,p);
        var slots=new List<AirSlot>();
        long time=start;
        void Add(Proof p,EditorialCard? card=null){
            slots.Add(new(time,p.Id,p.Seconds,number,slots.Count+1,"latest",null,card?.Id,card?.Revision??0));
            time+=p.Seconds;
        }
        var reserve=set.Reports.Where(id=>order.All(x=>x.Id!=id)).MinBy(recent.LastIndexOf)!;
        for(int i=0;i<order.Count;i++){
            if(i==2)Add(Library.Find(set.Reserve),cards.ElementAtOrDefault(0));
            if(i==order.Count-2)Add(Library.Find(reserve),cards.ElementAtOrDefault(1));
            Add(order[i]);
        }
        if(time-start!=300 || slots.Count>16)throw new InvalidDataException("Windows rotation clock mismatch");
        return [..slots];
    }
}
