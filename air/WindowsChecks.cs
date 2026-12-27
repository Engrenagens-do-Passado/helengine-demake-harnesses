using Helen;
using System.Text.Json;
namespace Helen.Air;

static class WindowsChecks
{
    static void Check(bool condition,string reason){
        if(!condition)throw new InvalidOperationException("Windows rotation: "+reason);
    }

    // Read a live checkpoint as one snapshot. No StudioClock, requests, writes or wall-clock catch-up.
    public static void VerifyQueue(Library lib,string path)
    {
        var gate=new CopyGate();
        gate.Refresh(Path.Combine(lib.Root,"review","editor","editions"));
        Check(!gate.Holding&&gate.Version==27,"expected the approved edition 27");
        var selection=Selection.Load(lib)??throw new InvalidDataException("No selection");
        var queued=Journal.Read<SlideQueue>(path);
        CheckHandover(lib,gate,selection,queued);
    }

    static void CheckHandover(Library lib,CopyGate gate,Selection selection,SlideQueue queue)
    {
        var announced=queue.Items.ToArray();
        Check(announced.Length>=2&&queue.Mixed&&selection.WindowsCycle.Length==21,"missing Windows schedule");
        var plan=new Rundown(lib,gate,queue,selection);
        int cursor=plan.State.WindowsCursor!.Value;
        var history=plan.State.Recent??[];
        var first=announced[0].Start;
        plan.Advance(first);
        Check(plan.Slots.Take(announced.Length).SequenceEqual(announced)&&plan.State.Recent==queue.Recent&&
            plan.State.ReplayCursor==queue.ReplayCursor&&plan.State.WindowsCursor==cursor,"restart changed the announced queue");
        var feed=plan.View(first*1000);
        Check(feed.Version==27&&!feed.Holding&&feed.Slides.Take(announced.Length).Zip(announced).All(pair=>
            pair.First.Proof.Id==pair.Second.Id&&pair.First.Id==(pair.Second.CardId??pair.Second.Id)&&
            pair.First.Start==pair.Second.Start&&pair.First.Seconds==pair.Second.Seconds&&
            pair.First.Position==pair.Second.Position&&pair.First.Block==pair.Second.Block&&
            pair.First.Priority==(pair.Second.Request!=null)),"notice resolution");
        foreach(var id in history.Where(id=>id.StartsWith("study-dx9",StringComparison.Ordinal)))
            Check(lib.Playable(id)!=null&&CaseLibrary.Fresh(lib.Find(id)),"unresolved recent DX9 ID");
        bool Windows(AirSlot s)=>s.Position>0&&lib.Studies.Item(s.Id) is {} p&&(CaseLibrary.Fresh(p)||CaseLibrary.Gameplay(p));
        foreach(var slot in announced){
            Check(plan.Slots[0]==slot,"announced order");
            if(Windows(slot))cursor=(cursor+1)%21;
            plan.Advance(slot.End);
            Check(plan.State.WindowsCursor==cursor,"cursor lost at handover");
        }
        int played=0,dx9=0;
        for(int limit=0;limit<200&&played<21;limit++){
            var slot=plan.Slots[0];
            Check(!lib.Studies.ArchivedId(slot.Id),"archived item re-entered the rotation");
            if(Windows(slot)){
                var expected=selection.WindowsCycle[(cursor+played)%21];
                Check(slot.Id==expected.Id,"unexpected Windows cursor after notices");
                if(CaseLibrary.Fresh(expected))dx9++;
                played++;
            }
            plan.Advance(slot.End);
        }
        Check(played==21&&dx9==14,"two new DX9 videos per three Windows slots");
        Console.WriteLine($"PASS edition 27 / {announced.Length} notices unchanged / {announced.Count(s=>lib.Studies.ArchivedId(s.Id))} archived DX9 / next cycle 14 replay + 7 DX11");
    }

    public static void Run(Library lib,Selection selection,Entry[] cards,long t)
    {
        var studies=lib.Studies.Items.ToArray();
        var fresh=studies.Where(CaseLibrary.Fresh).ToArray();
        Check(studies.Length==45 && studies.Count(p=>p.IsVideo)==21 && studies.Count(p=>p.HasAudio)==4,"study coverage");
        Check(fresh.Length==7 && fresh.Count(p=>p.HasAudio)==1 && fresh.All(p=>p.HasAudio==(p.Study!.Key=="dx9gears")
            && p.IsVideo && p.Basis=="Recorded" && p.Platform.Key=="windows" && p.Study!.Frames==900 && p.Seconds==30
            && p.Date==new DateOnly(2026,12,19) && p.TrimDb==(p.HasAudio?PlaybackLevels.Gain(p.Study.Integrated!.Value,p.Study.Peak!.Value):0)
            && p.Study.RecordedInput && p.Meter is {Label:"PLAYBACK",RenderFps:null,FileFps:30,Api:"Windows · DirectX 9.0c"}
            && Path.GetFileName(Path.GetDirectoryName(lib.Playable(p.Id)))=="replay"
            && File.Exists(lib.Playable(p.Id)) && lib.Studies.Image(p.Study.Image)!=null),"D3D9 recordings, audio and stills");
        Check(selection.WindowsCycle.Length==21 && Rundown.WindowsRotation(studies.Except(fresh.Take(1))).Length==0 &&
            Rundown.WindowsRotation(studies.Except(studies.Where(CaseLibrary.Gameplay).Take(1))).Length==0,"incomplete decks");
        var archive=lib.Studies.Archived.ToArray();
        Check(archive.Length==7 && archive.All(p=>lib.Find(p.Id)==p && File.Exists(lib.Playable(p.Id)) &&
            p.Study is {RecordedInput:false} s && p.TrimDb==(p.HasAudio?-1.1:0) && lib.Studies.Image(s.Image)!=null &&
            p.Meter is {Label:"EXPORT",RenderFps:>0,FileFps:30} && !studies.Contains(p) &&
            fresh.Single(x=>x.Study!.Key==s.Key) is {} active && active.Id!=p.Id&&active.Game==p.Game&&
            lib.Playable(active.Id)!=lib.Playable(p.Id)),"prior IDs, audio, stills and export meters");
        Check(studies.Count(p=>p.Study!.RecordedInput)==7,"only seven recorded input markers");
        var review=new CopyGate();
        void Approve(Entry[] entries)=>review.Use(new(1,"test",null,DateTimeOffset.UtcNow,entries));
        Approve(cards);
        SlideQueue Clone(Rundown plan)=>JsonSerializer.Deserialize<SlideQueue>(JsonSerializer.Serialize(plan.State))!;
        review.Use(new(27,"test",null,DateTimeOffset.UtcNow,cards));
        var lastCycle=Rundown.WindowsRotation(studies.Except(fresh).Concat(archive));
        Check(lastCycle.Length==21&&lastCycle.Zip(selection.WindowsCycle).All(x=>x.First.Game==x.Second.Game&&
            (CaseLibrary.Fresh(x.First)?x.First.Id!=x.Second.Id:x.First.Id==x.Second.Id)),"catalogue replacement order");
        var legacy=new Rundown(lib,review,null,selection with{WindowsCycle=lastCycle});
        for(int step=0;step<15;step++)legacy.Advance(t+step*300);
        var checkpoint=Clone(legacy);
        Check(checkpoint.Recent!.Any(lib.Studies.ArchivedId)&&checkpoint.Items.Any(s=>lib.Studies.ArchivedId(s.Id)),
            "handover fixture lacks archived history");
        CheckHandover(lib,review,selection,checkpoint);
        Check(!legacy.Insert(new(Guid.NewGuid().ToString("N"),archive[0].Id,t),t).Accepted,"archived re-promotion");
        Approve(cards);
        void Day(bool specials){
            var plan=new Rundown(lib,review,null,selection);
            var all=new List<Slide>();
            var regular=new HashSet<string>();
            var seenCards=new HashSet<string>();
            var showOrder=new List<string>();
            string? previous=null;
            for(int i=0;i<288;i++){
                long at=t+300*i;
                plan.Advance(at);
                plan.Validate();
                var block=plan.View(at*1000).Slides.TakeWhile(x=>x.Start<at+300).ToArray();
                Check(block[0].Start==at && block.Sum(x=>x.Seconds)==300 && block.All(x=>!x.Priority),"five-minute clock and priority");
                all.AddRange(block);
                if(block[0].Format!="latest"){
                    showOrder.Add(block[0].Format);
                    Check(block.All(x=>x.Format==block[0].Format),"special interrupted");
                    previous=null;
                    continue;
                }
                var pair=block.Where(x=>x.Card!=null).ToArray();
                Check(pair.Length==2 && pair.Count(x=>x.Id.StartsWith("slide-physics-"))==1 &&
                    pair.All(x=>x.Seconds==15 && !x.Proof.IsVideo && !x.Proof.HasAudio),"signed slots and reserves");
                foreach(var s in pair)Check(seenCards.Add(s.Id),"repeated approved card");
                if(seenCards.Count==cards.Length)seenCards.Clear();
                foreach(var s in block.Where(x=>x.Proof.IsVideo)){
                    string game=Rundown.FilmGame(s.Proof);
                    Check(previous!=game,"consecutive "+game+" at "+s.Start);
                    previous=game;
                    if(lib.Media.ContainsKey(s.Id)){
                        Check(regular.Add(s.Id),"repeated replay before wrap");
                        if(regular.Count==lib.Media.Count)regular.Clear();
                    }
                }
                if(i%7==3){
                    var restart=new Rundown(lib,review,Clone(plan),selection);
                    restart.Advance(at+1);
                    Check(plan.Slots.SequenceEqual(restart.Slots),"restart mutated preview");
                    plan=restart;
                }
            }
            var games=all.Where(x=>CaseLibrary.Gameplay(x.Proof)||CaseLibrary.Fresh(x.Proof)).ToArray();
            var dx9=games.Where(x=>CaseLibrary.Fresh(x.Proof)).ToArray();
            Check(games.Select((s,i)=>s.Id==selection.WindowsCycle[i%21].Id&&
                s.Proof.Study!.RecordedInput==(i%3!=2)).All(ok=>ok),"DX9 replay, DX9 replay, DX11 cadence");
            int total=all.Sum(x=>x.Seconds),seconds=games.Sum(x=>x.Seconds),latest=dx9.Sum(x=>x.Seconds);
            Check(total==86400 && seconds*10>=7*total && seconds*10<=8*total && latest*2>seconds,"airtime share");
            Check(games.All(x=>x.First==null && x.Second==null && x.Card==null && x.Seconds==30 &&
                x.Proof.HasAudio==(x.Game=="Gears of War")),"recorded sound or copy");
            Check(games.Select(x=>x.Game).Zip(games.Skip(7).Select(x=>x.Game)).All(x=>x.First==x.Second) &&
                games.Take(7).DistinctBy(x=>x.Game).Count()==7,"game order");
            var counts=games.GroupBy(x=>x.Id).Select(g=>g.Count()).ToArray();
            Check(counts.Length==14 && counts.Max()<=2*counts.Min()+2,"unbalanced title coverage");
            if(specials){
                Check(showOrder.Count>=DeskRules.Shows.Length && showOrder.Select((s,i)=>s==DeskRules.Shows[i%DeskRules.Shows.Length]).All(ok=>ok),"approved order");
            }else{
                var aired=all.Select(x=>x.Id).ToHashSet();
                Check(studies.Where(x=>x.Study!.Key!="bink").Concat(lib.Menus.Items).All(x=>aired.Contains(x.Id))
                    && selection.Reports.Concat(lib.Openings.Keys).Concat(lib.Media.Keys).Concat(selection.Visuals!.Cameras).All(aired.Contains),
                    "missing topic or film");
            }
            Console.WriteLine($"PASS 24h / {showOrder.Count} specials / {all.Count} slots / {games.Length} Windows recordings, {seconds}/{total}s ({100.0*seconds/total:F2}%) / D3D9 {dx9.Length} ({latest}s), D3D11 {games.Length-dx9.Length} ({seconds-latest}s) / Gears audio {dx9.Count(s=>s.Proof.HasAudio)} + {games.Count(s=>s.Proof.HasAudio)-dx9.Count(s=>s.Proof.HasAudio)}");
        }
        Day(false);
        Entry Editorial(string id,string kind){
            var idea=cards[0].Copy with{Id=id,Kind=kind,Title=null};
            return new(idea,1,"approved",DateTimeOffset.UtcNow,Entry.Hash(idea,1));
        }
        Approve([..cards,..DeskRules.Shows.Select(id=>Editorial(id,"show")),Editorial("test-news","news")]);
        Day(true);
        for(int n=0;n<2;n++){
            Approve(cards.Take(n).ToArray());
            var sparse=new Rundown(lib,review,null,selection);
            sparse.Advance(t);
            var block=sparse.View(t*1000).Slides.TakeWhile(x=>x.Start<t+300).ToArray();
            Check(block.Count(s=>s.Card!=null)==n && block.Count(s=>!s.Proof.IsVideo)==2 &&
                block.Sum(s=>s.Seconds)==300,"sparse approvals changed clock");
            var locked=sparse.Slots.Take(2).ToArray();
            var target=block.Skip(3).First(x=>CaseLibrary.Fresh(x.Proof) && locked.All(y=>y.Id!=x.Id));
            var urgent=sparse.Insert(new(Guid.NewGuid().ToString("N"),target.Id,t),t);
            Check(urgent.Accepted && sparse.Slots.Take(2).SequenceEqual(locked) && sparse.Slots[2].Id==target.Id &&
                sparse.Slots.TakeWhile(x=>x.Start<t+300).Count(x=>x.Id==target.Id)==1,"D3D9 promotion or duplicate");
            sparse.Validate();
        }
        Approve(cards);
        var old=new Rundown(lib,review,null,selection with{WindowsCycle=[]});
        for(int i=0;i<5;i++)old.Advance(t+300*i);
        long now=t+1200;
        var announced=old.Slots.Take(2).ToArray();
        var request=new Request(Guid.NewGuid().ToString("N"),fresh[0].Id,now);
        Check(old.Insert(request,now).Accepted,"priority refused");
        var next=new Rundown(lib,review,Clone(old) with{ReplayHistory=null,WindowsCursor=null},selection);
        next.Advance(now+1);
        Check(next.Slots.SequenceEqual(old.Slots) && next.Slots.Take(2).SequenceEqual(announced) &&
            next.Slots[2].Request==request.Token && !next.Insert(request,now+1).Accepted,"announcements and urgent order");
        var played=(old.State.Recent??[]).Where(lib.Media.ContainsKey).TakeLast(old.State.ReplayCursor).ToHashSet();
        var older=studies.Where(CaseLibrary.Gameplay).Select(p=>p.Id).ToArray();
        var lastPlay=(old.State.Recent??[]).Concat(old.Slots.Select(x=>x.Id)).Last(older.Contains);
        var expected=older[(Array.IndexOf(older,lastPlay)+1)%older.Length];
        string? firstPlay=null;
        int remaining=lib.Media.Count-played.Count;
        while(played.Count<lib.Media.Count && now<t+86400){
            var slot=next.Slots[0];
            if(slot.Start>=old.Slots[^1].End && older.Contains(slot.Id))firstPlay??=slot.Id;
            if(lib.Media.ContainsKey(slot.Id))Check(played.Add(slot.Id),"legacy cursor lost");
            now=slot.End;
            next.Advance(now);
        }
        Check(played.Count==lib.Media.Count && firstPlay==expected,"legacy replay rotation stalled or D3D11 order lost");
        var signed=next.Slots.First(s=>s.CardId!=null);
        next.Advance(signed.Start);
        review.Use(null);
        var withdrawn=next.View(signed.Start*1000);
        Check(withdrawn.Holding && withdrawn.Slides.All(s=>s.Card==null) &&
            withdrawn.Slides[0].Id==signed.Id && !withdrawn.Slides[0].Proof.IsVideo,"withdrawal");
        Console.WriteLine($"PASS Windows handover / preserved notices, +2, {remaining} legacy cuts to wrap / immediate withdrawal");
    }
}
