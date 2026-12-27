namespace Helen.Air;

sealed partial class Rundown
{
    // Count each run by scene even when the device changes. Ignore intervening slates when finding the last scene.
    AirSlot[] Variety(long start,long number,AirSlot[] planned,List<string> recent,EditorialCard[] cards)
    {
        var selection=this.selection!;
        int Last(string id)=>recent.LastIndexOf(id);
        var shots=selection.Visuals;
        string? shot=null;
        if(shots!=null){
            int LastTake(string id)=>Math.Max(Last(id),Library.Find(id).Camera!.Start>0?Last(shots.Tour):-1);
            if(shots.Cameras.All(id=>LastTake(id)<0 || recent.Count-LastTake(id)>15))
                shot=shots.Cameras.MinBy(LastTake);
        }
        // Leave the editor on other blocks. Combining two silent 30 s films
        // here would force a gap longer than a minute in the original sound.
        if(selection.WithOpenings && Library.Studies.Items.Any() && (number%6==1||number%3==2))shot=null;
        var cursor=(State.ReplayCursor+planned.Count(IsRegular))%Library.Media.Count;
        var past=ReplayHistory().Concat(planned.Where(IsRegular).Select(s=>s.Id)).Select(Library.Find).ToList();
        var slots=new List<AirSlot>();
        long at=start;
        void Emit(string id,EditorialCard? card=null){
            var proof=Library.Find(id);
            slots.Add(new(at,id,proof.Seconds,number,slots.Count+1,"latest",null,card?.Id,card?.Revision??0));
            at+=proof.Seconds;
        }
        var random=new Random(unchecked((int)(number*15485863+start/30)));
        void Run(){
            // Honour the 30-cut cursor across a deployment and through the middle of a block.
            var used=past.TakeLast(cursor).Select(p=>p.Id).ToHashSet();
            var last=past.LastOrDefault();
            var choices=Library.Media.Values.Where(p=>!used.Contains(p.Id)).ToArray();
            var groups=choices.GroupBy(p=>p.Scene).OrderBy(g=>g.Key==last?.Scene)
                .ThenByDescending(g=>g.Count()).ThenBy(g=>random.Next()).ToArray();
            var pick=groups[0].OrderBy(p=>p.Platform==last?.Platform)
                .ThenBy(p=>past.TakeLast(5).Any(h=>h.Platform==p.Platform))
                .ThenBy(p=>past.TakeLast(18).Contains(p))
                .ThenBy(p=>random.Next()).First();
            Emit(pick.Id);past.Add(pick);
            cursor=(cursor+1)%Library.Media.Count;
        }

        // Seven diagrams, seven table surveys, seven image studies. Independent oldest-first queues.
        int Family(Proof p)=>p.Mips!=null?3:p.Flow!=null?0:p.Tables!=null||p.Scan!=null?1:2;
        var queues=selection.Reports.Select(Library.Find).OrderBy(p=>p.Flow?.Game=="Gears of War").GroupBy(Family)
            .ToDictionary(g=>g.Key,g=>new Queue<Proof>(g.OrderBy(p=>Last(p.Id))));
        int signed=0,proofIndex=0,otherIndex=(int)(number%3);
        bool pictures=queues.ContainsKey(3);
        void Piece(char code){
            if(code=='C' && signed<cards.Length){
                var backup=signed==0?selection.Reserve:queues[1].Peek().Id;
                Emit(backup,cards[signed++]);return;
            }
            // Two comparisons, four older reports. Cycle the three previous families without skipping a title.
            int group;
            if(pictures && code!='C')group=proofIndex++%3==0?3:otherIndex++%3;
            else group=code=='C'?queues.Where(k=>k.Key!=3).MinBy(kv=>Last(kv.Value.Peek().Id)).Key:code-'0';
            Emit(queues[group].Dequeue().Id);
        }
        // Every audible cut is followed by 15 or 30 seconds of other programming.
        // Vary the position of the editor and the pairing of reports across blocks.
        string[][] patterns=shot==null?
            [["0","1C","2","01","2","C"],["1","02","C","1","0C","2"],["2","0","1C","2","C","01"]]:
            [["0C","12","E","01","2C"],["12","E","0C","21","0C"],["21","0C","12","E","C0"]];
        var batch=selection.WithOpenings?Library.Openings.Values.OrderBy(p=>Last(p.Id)).ToArray():[];
        if(batch.Length==6 && batch.All(x=>Last(x.Id)<0)){
            // First unannounced block only. Six complete takes plus 2 cuts, 2 comparisons and 2 signed slides.
            void Opening(string key)=>Emit(batch.Single(p=>p.Id.StartsWith("opening-"+key+"-",StringComparison.Ordinal)).Id);
            Opening("specops");Opening("mirror");Run();Emit(queues[3].Dequeue().Id);
            Opening("batman");Piece('C');Opening("bulletstorm");Opening("dishonored");
            Emit(queues[3].Dequeue().Id);Run();Opening("bioshock");Piece('C');
            if(at-start!=300)throw new InvalidDataException("Opening clock mismatch");
            return slots.ToArray();
        }
        var gaps=patterns[(int)(number%patterns.Length)];
        int i=0;
        // Spread a short and two longer tests across a block. Keep the original 90s budget and cursor.
        bool include=batch.Length==6 && number%3==0 && recent.Count-batch.Max(p=>Last(p.Id))>28;
        var longTests=new Queue<Proof>(batch.Where(p=>p.Seconds==35));
        foreach(string gap in gaps){
            if(include && i==2)Emit(batch.First(p=>p.Seconds==20).Id);
            else if(include && (i==0||i==4))Emit(longTests.Dequeue().Id);
            else Run();
            i++;
            if(gap=="E")Emit(shot!);
            else foreach(char code in gap)Piece(code);
        }
        // Replace only the second report in the repeated family. Preserve both mip pairs, the
        // first survey of each family, signed slots, recordings and all existing time cues.
        if(selection.WithOpenings && pictures && Library.Menus.Items.Any()){
            var duplicate=slots.Where(s=>s.CardId==null && selection.Reports.Contains(s.Id))
                .GroupBy(s=>Family(Library.Find(s.Id))).FirstOrDefault(g=>g.Key!=3 && g.Count()>1);
            if(duplicate!=null){
                var slot=duplicate.Last();
                int pos=slots.IndexOf(slot);
                var adjacent=new[]{pos-1,pos+1}.Where(i=>i>=0&&i<slots.Count)
                    .Select(i=>Library.Find(slots[i].Id).Game).ToHashSet();
                var menu=Library.Menus.Items.OrderBy(m=>Last(m.Id)).ThenBy(m=>adjacent.Contains(m.Game)).First();
                slots[pos]=slot with{Id=menu.Id};
            }
        }
        if(at-start!=300||slots.Count!=14)throw new InvalidDataException("Variety clock mismatch");
        return selection.WithOpenings?WithStudies(slots,recent,start,number):slots.ToArray();
    }

    // One Windows take per block. Preserve the prefix of the original gameplay draw:
    // only transmitted gameplay advances the thirty-cut cursor. The old cue list stays immutable.
    AirSlot[] WithStudies(List<AirSlot> schedule,List<string> recent,long start,long number){
        if(!Library.Studies.Items.Any()||!schedule.Any(x=>Library.Find(x.Id).Menu!=null))return [..schedule];
        var past=new List<string>(recent);
        AirSlot Slot(Proof p)=>new(start,p.Id,p.Seconds,number,1,"latest");
        var takes=Library.Studies.Items.Where(x=>x.IsVideo&&!CaseLibrary.Inspection(x)&&!CaseLibrary.Gameplay(x)&&!CaseLibrary.Fresh(x)).OrderBy(x=>past.LastIndexOf(x.Id));
        bool ps1=schedule.Any(x=>Library.Find(x.Id).Opening!=null);
        var test=(number%6) switch {
            1=>takes.Single(p=>p.Seconds==120),
            4=>takes.Single(p=>p.Seconds==60),
            _=>takes.First(p=>p.Seconds==15)
        };
        past.Add(test.Id);
        AirSlot Page(){
            // The Bink mix follows the full Batman take on its second result screen.
            var p=Library.Studies.Items.Where(p=>!p.IsVideo&&p.Study!.Key!="bink"&&!CaseLibrary.Geometry(p))
                .OrderBy(p=>past.LastIndexOf(p.Id)).ThenBy(p=>p.Game==test.Game).First();
            past.Add(p.Id);return Slot(p);
        }
        var reports=schedule.Where(s=>s.Seconds==15).ToList();
        var units=schedule.Except(reports).ToList();
        var old=reports.Where(s=>s.CardId==null&&selection!.Reports.Contains(s.Id)&&Library.Find(s.Id).Mips==null)
            .OrderByDescending(s=>recent.LastIndexOf(s.Id)).ToArray();
        if(old.Length<(ps1&&number%2==0?3:2))throw new InvalidDataException("Insufficient rotating reports");
        reports[reports.IndexOf(old[0])]=Page();
        // Every other block, give a rotating report slot to a mesh diagram. Keep
        // this five-item circuit independent of both page and recording history.
        if(number%2==0){
            var art=Library.Studies.Items.Where(CaseLibrary.Geometry)
                .OrderBy(p=>past.LastIndexOf(p.Id)).ThenBy(p=>p.Game==test.Game).First();
            reports[reports.IndexOf(old[ps1?2:1])]=Slot(art);
        }
        if(ps1){
            reports[reports.IndexOf(old[1])]=Slot(test);
        }else{
            int omit=test.Seconds==15?1:test.Seconds/30;
            var tail=units.Where(IsRegular).TakeLast(omit).ToArray();
            if(tail.Length!=omit)throw new InvalidDataException("Short gameplay deck");
            foreach(var item in tail)units.Remove(item);
            if(test.Seconds>15)units.Insert(1,Slot(test));
            else {reports.Add(Slot(test));reports.Add(Page());}
        }
        // One of every three regular blocks has space for a new 30 s run.
        // Replace only the last cut to preserve the original 30-cut cursor.
        // Index the independent circuit by block, beyond the recent-history window.
        if(!ps1 && number%3==2 && test.Seconds==15){
            var games=Library.Studies.Items.Where(CaseLibrary.Gameplay).ToArray();
            var last=units.FindLastIndex(IsRegular);
            if(games.Length!=7||last<0)throw new InvalidDataException("Missing gameplay slot");
            units[last]=Slot(games[(int)((number/3)%games.Length)]);
        }
        // Distribute whole silent segments between audible clips. This also separates
        // the silent PS1 opening from the silent editor tour in the same block.
        var audible=units.Where(x=>Library.Find(x.Id).HasAudio).ToList();
        var rests=audible.Select(_=>new List<AirSlot>()).ToArray();
        int Cost(int j){
            var p=Library.Find(audible[j].Id);
            var next=Library.Find(audible[(j+1)%audible.Count].Id);
            int tail=p.Study!=null?p.Seconds-p.Study.Frames/30:p.Opening!=null?p.Seconds-(int)p.Opening.VideoSeconds:0;
            int lead=next.Study?.Sound==true&&!CaseLibrary.Gameplay(next)?8:0;
            return tail+lead+rests[j].Sum(s=>s.Seconds);
        }
        int Shortest()=>Enumerable.Range(0,audible.Count).MinBy(Cost);
        foreach(var s in units.Where(s=>!Library.Find(s.Id).HasAudio).OrderBy(x=>Library.Find(x.Id).Camera!=null)){
            int j=Library.Find(s.Id).Opening!=null?audible.IndexOf(units.TakeWhile(u=>u!=s).Last(audible.Contains)):Shortest();
            rests[j].Add(s);
        }
        long at=start;
        var output=new List<AirSlot>();
        void Add(AirSlot s){
            output.Add(s with {Start=at,Position=output.Count+1});
            at+=s.Seconds;
        }
        var gaps=new int[audible.Count];
        for(int i=0;i<reports.Count;i++){
            var idx=Enumerable.Range(0,gaps.Length).MinBy(j=>15*gaps[j]+Cost(j));
            gaps[idx]++;
        }
        // Spread the signed pair, the short test and the evidence across the breaks.
        var cards=reports.Where(x=>x.CardId!=null).ToArray();
        var other=reports.Except(cards).ToList();
        string Game(AirSlot x)=>x.CardId!=null?"":Library.Find(x.Id).Game;
        int sent=0;
        for(int i=0;i<audible.Count;i++){
            Add(audible[i]);
            foreach(var s in rests[i])Add(s);
            for(int j=0;j<gaps[i];j++){
                if(sent<cards.Length && (i>=(sent==0?0:audible.Count/2)||other.Count==0) && (j==0||other.Count==0)){
                    Add(cards[sent++]);continue;
                }
                var avoid=Game(audible[(i+1)%audible.Count]);
                var next=other.OrderBy(s=>Game(s)==Game(output[^1])||Game(s)==avoid)
                    .ThenBy(s=>Library.Find(s.Id).Study!=null&&Library.Find(output[^1].Id).Study!=null).First();
                Add(next);other.Remove(next);
            }
        }
        if(at-start!=300||sent!=cards.Length||other.Count!=0||output.Count>16)throw new InvalidDataException("Case study rotation");
        // Exchange one silent editor slot for a complete inspection. Keep the
        // 30 s clock, avoid adjacent coverage of the same game and retain the
        // original camera queue. Its next selection uses only transmitted shots.
        int camera=output.FindIndex(s=>s.CardId==null && s.Seconds==30 && Library.Find(s.Id).Camera!=null);
        if(camera>0 && camera+1<output.Count){
            var orbit=Library.Studies.Items.Single(CaseLibrary.Inspection);
            if(!recent.TakeLast(75).Contains(orbit.Id) && test.Game!=orbit.Game &&
               Game(output[camera-1])!=orbit.Game && Game(output[camera+1])!=orbit.Game &&
               !output.Any(s=>s.CardId==null && Library.Find(s.Id).Study?.Key=="spectre")){
                output[camera]=output[camera] with{Id=orbit.Id};
            }
        }
        return [..output];
    }

}
