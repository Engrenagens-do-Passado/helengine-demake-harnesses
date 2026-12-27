using Helen;
using System.Text.Json;
namespace Helen.Air;
static class Tests
{
    static void Check(bool ok,string label){if(!ok)throw new Exception("Test failure: "+label);}
    static void Passed(string label)=>Console.WriteLine("PASS "+label);
    public static void Run(Library lib)
    {
        long t=DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30*30;
        var date=DateOnly.FromDateTime(DateTime.UtcNow);
        var now=DateTimeOffset.UtcNow;
        Entry Make(string id,string kind,string title,string status="approved",int revision=1){
            var idea=new Idea(id,kind,title,"A","B","C",date);
            return new(idea,revision,status,now,Entry.Hash(idea,revision));
        }
        Ledger State(params Entry[] items)=>new(1,"test",null,now,items);
        var gate=new CopyGate();
        gate.Use(State(Make("news","show","Editorial"),Make("tester","news","Not approved","pending"),
            Make("duel","show","No","rejected"), Make("relay","show","Wrong revision") with{Revision=2}));
        Check(gate.Titles.Count==0&&gate.Notes.Length==0,"fail closed");
        var plan=new Rundown(lib,gate);plan.Advance(t);
        var noCopy=JsonSerializer.Serialize(plan.View(t*1000));
        Check(!noCopy.Contains("Editorial")&&!noCopy.Contains("Not approved")&&!noCopy.Contains("Wrong revision"),"no draft text");
        Passed("draft, rejected and edited text excluded. News programme needs approved news");
        for(int i=0;i<2880;i++){
            plan.Advance(t+30*i);var slot=plan.Slots[0];
            Check(slot.Start==t+30*i && slot.Seconds==30 && slot.Format=="latest","fallback clock");
            if(i%10==0)Check(plan.Slots.Take(10).Select(x=>lib.Find(x.Id).Platform.Key).Distinct().Count()==10,"ten platforms");
            Check(slot.Id!=plan.Slots[1].Id && lib.Find(slot.Id).Scene!=lib.Find(plan.Slots[1].Id).Scene &&
                lib.Find(slot.Id).Platform!=lib.Find(plan.Slots[1].Id).Platform,"adjacency "+i);
            if(i%30==0){
                var clone=new Rundown(lib,gate,JsonSerializer.Deserialize<SlideQueue>(JsonSerializer.Serialize(plan.State))!);
                var cutIds=new HashSet<string>();
                for(int j=0;j<30;j++){
                    clone.Advance(t+(i+j)*30);
                    Check(cutIds.Add(clone.Slots[0].Id),"round repeat");
                }
                Check(cutIds.Count==30,"all cuts");
            }
        }
        Passed("24h Latest Proofs / 2880 slides / no adjacent scene or platform / 30 unique clips per 15 min");
        var formats=State(Make("news","show","Test News"),Make("duel","show","Test Compare"),Make("relay","show","Test Tour"),
            Make("route","show","Test Route"),Make("headline","news","An explicitly reviewed test"));
        plan=new(lib,gate);plan.Advance(t);
        var two=plan.Slots.Take(2).ToArray();
        gate.Use(formats);plan.Advance(t+1);
        Check(plan.Slots.Take(2).SequenceEqual(two),"promised slide changed");
        Check(plan.Slots[10].Start==t+300&&plan.Slots[10].Format=="relay","five minute preview");
        HashSet<string> shows=[];
        for(int b=0;b<288;b++){
            long start=t+b*300;
            plan.Advance(start);
            var clips=plan.Slots.Take(10).Select(x=>lib.Find(x.Id)).ToArray();
            var role=plan.Slots[0].Format;
            shows.Add(role);
            Check(plan.Slots[10].Start==start+300&&clips.DistinctBy(x=>x.Platform).Count()==10,"block");
            if(role=="duel")for(int k=0;k<10;k+=2)Check(clips[k].Scene==clips[k+1].Scene,"pairing");
            if(role=="route")Check(clips.Select(x=>x.Scene).SequenceEqual(clips.Select(x=>x.Scene).Order()),"story order");
            if(role=="news")Check(plan.View(start*1000).Slides[0].First!=null,"missing news");
        }
        Check(shows.Count==5,"all formats");
        gate.Use(State());
        Check(plan.View(t*1000).Slides.All(s=>s.Programme==CopyGate.Standard&&s.First==null&&s.Second==null),"withdrawal");
        Passed("24h mixed schedule / 4 approved formats + fallback / date, pairing, route order, five-minute cue, immediate revocation");
        plan=new(lib,gate);plan.Advance(t);
        var protectedSlides=plan.Slots.Take(2).ToArray();var displaced=plan.Slots[2];
        var req=new Request(Guid.NewGuid().ToString("N"),plan.Slots[6].Id,t);
        var ok=plan.Insert(req,t);
        Check(ok.Accepted&&ok.Scheduled==t+60&&plan.Slots[2].Id==req.Id&&plan.Slots[3].Id==displaced.Id,"+2");
        Check(plan.Slots.Take(2).SequenceEqual(protectedSlides)&&!plan.Insert(req,t).Accepted,"priority reservation");
        Check(!plan.Insert(req with{Token=Guid.NewGuid().ToString("N"),Id=plan.Slots[4].Id},t).Accepted,"collision");
        Check(plan.Slots.Take(10).DistinctBy(s=>s.Id).Count()==10,"duplicate from priority move");
        plan.Validate();
        Passed("manual +2 keeps both protected slides / no duplicate on promotion / collision refused");
        var dir=Path.Combine(lib.Root,"review","proofs");
        var report=Directory.Exists(dir)?Directory.EnumerateFiles(dir,"inventory-*.json").Order().LastOrDefault():null;
        if(report!=null){
            string id=Path.GetFileNameWithoutExtension(report);
            var evidence=lib.Find(id);
            Check(evidence.Seconds==15&&!evidence.IsVideo&&evidence.Data!=null,"report verified");
            var json=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(report))!;
            json["objects"]=0;
            try{Library.VerifyInventory(JsonSerializer.SerializeToUtf8Bytes(json));throw new Exception("altered report accepted");}
            catch(InvalidDataException){}
            plan=new(lib,gate);plan.Advance(t);var old=plan.Slots[2];
            var result=plan.Insert(new(Guid.NewGuid().ToString("N"),id,t),t);plan.Validate();
            Check(result.Scheduled==t+60&&plan.Slots[2].Id==id&&plan.Slots[3].Start==old.Start+15,"offline sequence");
            var restart=new Rundown(lib,gate,JsonSerializer.Deserialize<SlideQueue>(JsonSerializer.Serialize(plan.State))!);
            restart.Advance(t+61);Check(restart.Slots[0].Id==id,"restore");
            restart.Advance(t+75);Check(restart.Slots[0].Id==old.Id,"resume");
            Passed("silent offline proof +2 / 15s / shifted cue / resume after restart / altered totals rejected");
        }
        var rotation=Selection.Load(lib);
        if(rotation!=null){
            var full=rotation;
            rotation=rotation with{Visuals=null,Reports=rotation.Reports.Where(id=>lib.Find(id).Tables!=null && lib.Find(id).Platform.Key is "batman" or "infinite" or "mirrors-edge").ToArray()};
            Entry Card(int i){
                var spec=new Idea("concept-"+i,"slide","Exact reviewed body "+i,"feature","source notes","owner",date,"Card "+i);
                return new(spec,2,"approved",now,Entry.Hash(spec,2));
            }
            Entry[] concepts=Enumerable.Range(1,6).Select(Card).ToArray();
            var rejected=Card(99) with{Status="rejected"};
            var changed=Card(100) with{Copy=Card(100).Copy with{Title="Unreviewed title"}};
            var badBody=Card(101) with{Copy=Card(101).Copy with{Text="Unreviewed content"}};
            gate.Use(State([..concepts,rejected,changed,badBody]));
            Check(gate.Cards.Count==6,"exact card pair");
            var mixed=new Rundown(lib,gate,null,rotation);mixed.Advance(t);
            var labels=new HashSet<string>();var files=new HashSet<string>();
            var reported=new List<string>();int watched=0,visible=0;
            for(int i=0;i<288;i++){
                long at=t+i*300;
                mixed.Advance(at);mixed.Validate();
                var block=mixed.View(at*1000).Slides.Take(12).ToArray();
                Check(block[0].Start==at && block[^1].Start+block[^1].Seconds==at+300,"five minutes exactly");
                Check(block.Count(s=>s.Proof.IsVideo)==8 && block.Count(s=>s.Card!=null)==3 &&
                    block.Count(s=>s.Card==null && s.Proof.Tables!=null)==1,"mixed roster");
                Check(block.Where(s=>s.Proof.IsVideo).Select(s=>s.Proof.Platform.Key).Distinct().Count()==8,"eight player identities");
                for(int j=0;j<block.Length;j++){
                    var s=block[j];visible++;
                    Check(s.Card!=null==(j%4==3),"one explainer after three proofs");
                    if(s.Card!=null){
                        Check(labels.Add(s.Id)&&s.Date==date&&s.Basis=="Reviewed","card only once");
                        if(labels.Count==6)labels.Clear();
                    }else if(s.Proof.Tables!=null){
                        var tab=s.Proof.Tables;
                        Check(tab.Valid+tab.Errors==tab.Examined&&s.Basis=="Verified","package totals");
                        reported.Add(s.Game);
                    }else{
                        files.Add(s.Id);watched++;
                        if(watched%120==0){Check(files.Count==30,"all 30 cuts in mixed pool");files.Clear();}
                    }
                }
            }
            Check(reported.Distinct().Count()==rotation.Reports.Length,"all featured reports");
            Passed($"24h mixed, {visible} individual programmes / {watched} full clips / {reported.Count} technical reports / 864 signed explanations");
            for(int n=0;n<=6;n++){
                gate.Use(State(concepts.Take(n).ToArray()));
                mixed=new(lib,gate,null,rotation);mixed.Advance(t);
                var b=mixed.View(t*1000).Slides.TakeWhile(s=>s.Start<t+300).ToArray();
                Check(b.Sum(s=>s.Seconds)==300&&b.Count(s=>s.Card!=null)==Math.Min(n,3),"sparse approvals "+n);
            }
            var currentCard=mixed.Slots[3];mixed.Advance(currentCard.Start);
            Check(mixed.View(currentCard.Start*1000).Slides[0].Card!=null,"on-air editorial");
            var restart=new Rundown(lib,gate,JsonSerializer.Deserialize<SlideQueue>(JsonSerializer.Serialize(mixed.State))!,rotation);
            var request=new Request(Guid.NewGuid().ToString("N"),rotation.Reports[1],currentCard.Start);
            var protectedPair=restart.Slots.Take(2).ToArray();
            var receipt=restart.Insert(request,currentCard.Start);restart.Validate();
            Check(receipt.Accepted&&receipt.Scheduled==protectedPair[1].End&&restart.Slots.Take(2).SequenceEqual(protectedPair),"priority after restart");
            gate.Use(null);
            var redacted=restart.View(currentCard.Start*1000);
            Check(redacted.Holding&&redacted.Slides.All(s=>s.Card==null)&&!redacted.Slides[0].Proof.IsVideo &&
                !JsonSerializer.Serialize(redacted).Contains("Exact reviewed"),"live withdrawal");
            var old=new Rundown(lib,gate);old.Advance(t);
            var keep=old.Slots.Take(2).ToArray();gate.Use(State(concepts));
            var upgrade=new Rundown(lib,gate,old.State,rotation);upgrade.Advance(t+1);upgrade.Validate();
            Check(upgrade.Slots.Take(2).SequenceEqual(keep)&&upgrade.Slots.Count==14 && upgrade.Slots[5].CardId!=null,"preserve rollout");
            var path=Path.Combine(lib.Root,"review","proofs",rotation.Reports[0]+".json");
            var known=File.ReadAllBytes(path);
            var malicious=System.Text.Json.Nodes.JsonNode.Parse(known)!;
            malicious["parts"]![0]!["valid"]=100000;
            var mutated=JsonSerializer.SerializeToUtf8Bytes(malicious);
            var fake=JsonSerializer.Deserialize<TableReceipt>(mutated,TableProof.Strict)!;
            try{TableProof.Check(TableProof.Id(fake,mutated),mutated);throw new Exception("forged totals accepted");}
            catch(InvalidDataException){}
            malicious["headline"]="Private";
            try{TableProof.Check(rotation.Reports[0],JsonSerializer.SerializeToUtf8Bytes(malicious));throw new Exception("report text accepted");}
            catch(JsonException){}
            if(full.Visuals is { } extra) VisualChecks.Run(lib,full,concepts,gate,t);
            else if(File.Exists(Path.Combine(dir,"visuals.json")))throw new InvalidDataException("Invalid visual selection");
            Passed("zero through six approvals / preserve two at upgrade / live withdrawal / no title or message forgery / report text and inconsistent numbers rejected");
        }
        Check(lib.Media.Count==30&&lib.Media.Values.All(x=>x.Date<=date),"media and dates");
        Passed("30 playback SHA-256 matches with proof dates");
    }
}