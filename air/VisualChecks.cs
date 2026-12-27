using Helen;
using System.Text.Json;
namespace Helen.Air;

static class VisualChecks
{
    static void Check(bool condition,string reason)
    {
        if(!condition)throw new InvalidOperationException(reason);
    }
    static void Reject(Action read,string name)
    {
        try{read();}catch(Exception error) when(error is InvalidDataException or JsonException or FormatException){return;}
        throw new InvalidOperationException(name+" accepted");
    }
    public static void Run(Library lib,Selection rotation,Entry[] approved,CopyGate gate,long t)
    {
        var extra=rotation.Visuals!;
        var received=Path.Combine(lib.Root,"review","proofs");
        byte[] Bytes(string id)=>File.ReadAllBytes(Path.Combine(received,id+".json"));
        bool expanded=rotation.Reports.Length>=7;
        bool pictures=rotation.Reports.Length==33;
        bool variety=pictures||rotation.Reports.Length==21;
        if(Directory.Exists(MipBoards.Folder)){
            Check(pictures && lib.Samples.Ids.Length==12,"Missing picture set");
            var bytes=File.ReadAllBytes(Path.Combine(MipBoards.Folder,"samples.json"));
            var set=MipBoards.Verify(bytes);
            bytes[10]^=1;
            Reject(()=>MipBoards.Verify(bytes),"Changed texture receipt");
            foreach(var pair in set.Map){
                foreach(var level in new[]{pair.Large,pair.Small}){
                    var png=lib.Samples.Image(level.Png)!.ToArray();
                    MipBoards.ValidateImage(level,png);
                    png[^1]^=1;
                    Reject(()=>MipBoards.ValidateImage(level,png),"Changed PNG");
                }
            }
            Check(lib.Samples.Ids.Select(lib.Find).All(p=>p.Mips!=null&&p.Seconds==15&&!p.IsVideo&&!p.HasAudio&&p.Basis=="Verified"&&lib.Playable(p.Id)==null),"Mip scope");
            Check(lib.Samples.Image("samples.json")==null&&lib.Samples.Image("../private")==null,"Invalid address");
            Console.WriteLine("PASS 12 texture pairs / 24 PNGs / digest, bounds, date, scope and route checks");
        }
        if(File.Exists(Kismet.FileName)){
            var data=File.ReadAllBytes(Kismet.FileName);
            var proofs=Kismet.Verify(data);
            Check(variety && proofs.Length==7 && proofs.Sum(p=>p.Flow!.Graph.Wires.Length)==14 &&
                proofs.All(p=>p.Basis=="Verified" && p.Seconds==15 && !p.IsVideo && !p.HasAudio &&
                lib.Playable(p.Id)==null && rotation.Reports.Contains(p.Id)),"Kismet catalogue");
            data[12]^=1;
            Reject(()=>Kismet.Verify(data),"Changed Kismet excerpt");
        }
        if(File.Exists(Path.Combine(received,"featured.json"))){
            Check(expanded,"Featured reports not loaded");
            var all=rotation.Reports.Select(lib.Find).ToArray();
            var pixels=all.Where(p=>p.Pixels!=null).ToArray();
            var tables=all.Where(p=>p.Tables!=null).ToArray();
            Check(pixels.Length>=1&&tables.Length==6,"Missing game");
            var proof=tables.Single(p=>p.Platform.Key=="spec-ops");
            Check(proof.Tables!.Revisions.Split('·').Length==3,"Mixed versions");
            var table=JsonSerializer.Deserialize<TableReceipt>(Bytes(proof.Id),TableProof.Strict)!;
            var part=table.Parts[0];
            void RejectVersion(TableSlice data){
                var forged=table with{Parts=[data,..table.Parts.Skip(1)]};
                var x=JsonSerializer.SerializeToUtf8Bytes(forged,TableProof.Strict);
                Reject(()=>TableProof.Check(TableProof.Id(forged,x),x),"Forged revision");
            }
            RejectVersion(part with{Versions=null});
            RejectVersion(part with{Versions=[new(740,26,part.Valid+1)]});
            RejectVersion(part with{Versions=[new(741,26,part.Valid)]});
            foreach(var p in pixels){
                Check(!p.IsVideo&&!p.HasAudio&&p.Seconds==15&&p.Date<=DateOnly.FromDateTime(DateTime.UtcNow)&&
                    p.Game==p.Pixels!.Game&&lib.Playable(p.Id)==null,"Unexpected decoder media");
                var px=JsonSerializer.Deserialize<DecodeReceipt>(Bytes(p.Id),TableProof.Strict)!;
                void RejectPixel(DecodeReceipt data,string why){
                    var x=JsonSerializer.SerializeToUtf8Bytes(data,TableProof.Strict);
                    Reject(()=>DecodeProof.Check(DecodeProof.Name(data,x),x),why);
                }
                RejectPixel(px with{Examined=px.Examined+1},"No error accounting");
                RejectPixel(px with{PackageErrors=-1},"Negative package errors");
                RejectPixel(px with{ObjectErrors=px.ObjectErrors+1},"Copied diagnostics");
                RejectPixel(px with{Checked=DateTimeOffset.UtcNow.AddDays(1)},"Future decoding");
                RejectPixel(px with{Reference="../file"},"Unexpected table reference");
                RejectPixel(px with{DistinctImages=px.Decoded+1},"Unique count");
                RejectPixel(px with{Checks=[px.Checks[0],px.Checks[0]]},"Repeated sample");
                RejectPixel(px with{Checks=[px.Checks[0]]},"Missing sample");
                var injected=System.Text.Json.Nodes.JsonNode.Parse(Bytes(p.Id))!;
                injected["caption"]="Free text";
                var changed=JsonSerializer.SerializeToUtf8Bytes(injected);
                Reject(()=>DecodeProof.Check(DecodeProof.Name(px,changed),changed),"Injected copy");
            }
            var baseEdition=rotation with{Reports=tables.Where(p=>p.Platform.Key is "batman" or "infinite" or "mirrors-edge").Select(p=>p.Id).ToArray()};
            Reject(()=>new FeaturedReports([proof.Id,proof.Id]).Apply(lib,baseEdition),"Duplicate feature");
            Reject(()=>new FeaturedReports([proof.Id,extra.Tour]).Apply(lib,baseEdition),"Tour in report slot");
            var chosen=pixels[0];
            var other=tables.First(p=>p.Platform!=chosen.Platform&&p.Platform.Key is "spec-ops" or "dishonored" or "bulletstorm");
            Reject(()=>new FeaturedReports([chosen.Id,other.Id]).Apply(lib,baseEdition),"Missing related table");
            Reject(()=>lib.Find("pixels-../../private"),"Traversal");
            Console.WriteLine($"PASS {tables.Length} UE3 package and {pixels.Length} decoded pixel proofs / dating / samples / error accounting / revisions / typed content");
        }
        if(File.Exists(Path.Combine(received,"frameset.json"))){
            var ids=lib.Boards.Ids;
            var newSet=ids.Select(lib.Find).ToArray();
            Check(newSet.Length==4 && ids.All(rotation.Reports.Contains)&&newSet.Count(x=>x.Pair!=null)==3 &&
                newSet.Count(x=>x.Scan!=null)==1 && newSet.All(x=>!x.IsVideo&&!x.HasAudio&&x.Seconds==15&&x.Basis=="Verified"&&
                    lib.Playable(x.Id)==null&&x.Clip==null),"Unexpected comparison edition");
            var scan=newSet.Single(x=>x.Scan!=null).Scan!;
            Check(scan.Rows.Length==7 && scan.Read==13815 && scan.Errors==69 && scan.Total==13884 && scan.Unusual==65,"Partial package result");
            var receipt=File.ReadAllBytes(Path.Combine(received,"frameset.json"));
            var set=ProofBoards.Verify(receipt);
            var broken=receipt.ToArray();broken[^5]^=1;
            Reject(()=>ProofBoards.Verify(broken),"Changed receipt");
            Reject(()=>BoardData.Check(set with{Verified=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))}),"Future report");
            Reject(()=>BoardData.Check(set with{Lines=[set.Lines[0] with {Read=1797},..set.Lines.Skip(1)]}),"Extra read");
            Reject(()=>BoardData.Check(set with{Pairs=[set.Pairs[0] with{Clip="bad"},..set.Pairs.Skip(1)]}),"Unapproved cut");
            Reject(()=>BoardData.Check(set with{Pairs=[set.Pairs[0] with{ReferenceFrame=12},..set.Pairs.Skip(1)]}),"Wrong frame");
            Reject(()=>BoardData.Check(set with{Pairs=[set.Pairs[0] with{ReferenceDate=set.Pairs[0].Recorded},..set.Pairs.Skip(1)]}),"Collapsed dates");
            Reject(()=>lib.Find("pair-../../private"),"Unknown still");
            Check(lib.Boards.Image("../unverified")==null && lib.Boards.Image(BoardData.Reference)==null,"Unapproved path served");
            foreach(var pair in set.Pairs){
                var original=lib.Boards.Image(pair.ReferencePng)!;
                Check(BoardData.Hash(original)==pair.ReferencePng && BoardData.Hash(lib.Boards.Image(pair.DemakePng)!)==pair.DemakePng &&
                    lib.Find(pair.Clip).Platform.Method=="Emulation","Unverified image or source");
                Reject(()=>BoardData.Png(original,1280,720),"Resized still");
            }
            Console.WriteLine("PASS 6 intact frames / 3 dated emulator comparisons / 7 PC game totals / tampering, future dates and unknown media denied");
        }
        var texture=JsonSerializer.Deserialize<TextureReceipt>(Bytes(extra.Texture),TableProof.Strict)!;
        void RejectTexture(TextureReceipt data,string name){
            var x=JsonSerializer.SerializeToUtf8Bytes(data,TableProof.Strict);
            Reject(()=>VisualProof.Textures(VisualProof.Name("texture",data.Checked,x),x),name);
        }
        RejectTexture(texture with{Textures=texture.Textures-1},"Missing texture");
        RejectTexture(texture with{Written=1},"Output scope");
        RejectTexture(texture with{Checked=DateTimeOffset.UtcNow.AddDays(1)},"Future proof");
        var rows=texture.Samples.ToArray();
        rows[0]=rows[0] with{Converted=new string('a',64)};
        RejectTexture(texture with{Samples=rows},"Changed serialization");
        rows[0]=rows[1];
        RejectTexture(texture with{Samples=rows},"Repeated identity");
        var tour=lib.Find(extra.Tour);
        Check(tour.Seconds==52&&tour.Camera!.Start==0&&!tour.HasAudio&&tour.IsVideo,"Uncut tour");
        var clip=JsonSerializer.Deserialize<CameraReceipt>(Bytes(extra.Tour),TableProof.Strict)!;
        void RejectCamera(CameraReceipt data,string name){
            var x=JsonSerializer.SerializeToUtf8Bytes(data,TableProof.Strict);
            Reject(()=>VisualProof.Camera(VisualProof.Name("camera",data.Observed,x),x),name);
        }
        RejectCamera(clip with{Seconds=53},"Seek outside archive");
        RejectCamera(clip with{Stats=clip.Source},"Wrong recording log");
        RejectCamera(clip with{Observed=DateTimeOffset.UtcNow.AddDays(2)},"Unverified camera date");
        Reject(()=>lib.Find("camera-../../private"),"Traversal");
        Check(lib.Playable("../private")==null&&lib.Playable(extra.Texture)==null&&lib.Playable(extra.Tour)!=null,"Movie route");
        Console.WriteLine("PASS typed receipt tests / file, pixel, bounds, date, mutation, output scope and path rejection");
        void Set(int count)=>gate.Use(new(count,"test",null,DateTimeOffset.UtcNow,approved.Take(count).ToArray()));
        Set(5);
        if(rotation.WithOpenings){
            Entry Sample(int i){
                var id=(i<10?"slide-physics-":"slide-example-")+i;
                var idea=approved[0].Copy with{Id=id,Text="Test copy "+i,Title="Example "+i};
                return new(idea,1,"approved",DateTimeOffset.UtcNow,Entry.Hash(idea,1));
            }
            var twenty=Enumerable.Range(0,20).Select(Sample).ToArray();
            if(lib.Studies.Items.Any(CaseLibrary.Fresh)){
                WindowsChecks.Run(lib,rotation,twenty,t);
                // Keep the earlier coverage and airtime assertions on their original roster.
                rotation=rotation with{WindowsCycle=[]};
                Console.WriteLine("Legacy rotation regression checks");
            }
            var review=new CopyGate();
            review.Use(new(1,"test",null,DateTimeOffset.UtcNow,twenty.Skip(15).ToArray()));
            var mix=new Rundown(lib,review,null,rotation);
            for(int step=0;step<5;step++)mix.Advance(t+300*step);
            var before=mix.Slots.ToArray();
            review.Use(new(2,"test",null,DateTimeOffset.UtcNow,twenty));
            mix.Advance(t+1201);
            Check(mix.Slots.Take(3).SequenceEqual(before.Take(3)) &&
                mix.Slots.Zip(before).Count(x=>x.First!=x.Second)==2 &&
                mix.Slots.Zip(before).All(x=>(x.First with{CardId=x.Second.CardId,CardRevision=x.Second.CardRevision})==x.Second),"Only future repeat cards may change");
            var seen=new HashSet<string>();
            var menus=new HashSet<string>();
            for(int step=5;step<293;step++){
                long at=t+step*300;
                mix.Advance(at);mix.Validate();
                var pair=mix.View(at*1000).Slides.Where(s=>s.Start<at+300 && s.Card!=null).ToArray();
                Check(pair.Length==2&&pair.Count(s=>s.Id.StartsWith("slide-physics-"))==1,"Physics balance");
                foreach(var s in pair)Check(seen.Add(s.Id),"Repeated a card before the twentieth");
                if(seen.Count==20)seen.Clear();
                if(lib.Menus.Items.Any()){
                    var m=mix.View(at*1000).Slides.Single(s=>s.Start<at+300&&s.Proof.Menu!=null);
                    Check(menus.Add(m.Id)&&!m.Proof.HasAudio&&!m.Proof.IsVideo&&m.Seconds==15&&m.Card==null
                        &&m.Proof.Menu!.Steps.All(x=>lib.Menus.Image(x.Png)!=null),"Six DX11 menu sets before repeat");
                    if(menus.Count==6)menus.Clear();
                }
            }
            if(lib.Studies.Items.Any()){
                var studies=lib.Studies.Items.Where(p=>!CaseLibrary.Gameplay(p)&&!CaseLibrary.Fresh(p)).ToArray();
                var plays=lib.Studies.Items.Where(CaseLibrary.Gameplay).ToArray();
                Check(plays.Length==7&&plays.DistinctBy(x=>x.Game).Count()==7&&plays.Count(p=>p.HasAudio)==1&&
                      plays.All(p=>p.IsVideo&&p.Basis=="Recorded"&&p.Platform.Key=="windows"&&p.Study!.Frames==900&&
                          p.Seconds==30&&p.Date==new DateOnly(2026,12,p.HasAudio?17:19)&&p.HasAudio==(p.Study.Key=="playgears")&&
                          File.Exists(lib.Playable(p.Id))&&lib.Studies.Image(p.Study.Image)!=null&&
                          (p.HasAudio?p.TrimDb==-.7:p.TrimDb==0)),"Gameplay dates, audio, frames and fallback");
                var gameCycle=new Queue<string>();
                var playIds=plays.Select(p=>p.Id).ToHashSet();
                var gameRepeats=new Dictionary<string,int>();
                var launchCheck=new Rundown(lib,review,null,rotation);
                launchCheck.Advance(t);
                var locked=launchCheck.Slots.Take(2).ToArray();
                var response=launchCheck.Insert(new(Guid.NewGuid().ToString("N"),plays[0].Id,t),t);
                Check(response.Accepted&&launchCheck.Slots.Take(2).SequenceEqual(locked)&&
                      launchCheck.Slots[2].Id==plays[0].Id&&launchCheck.Slots[2].Start==locked[1].End,"Gameplay priority slot");
                launchCheck.Validate();
                Check(studies.Length==31 && studies.Count(p=>p.IsVideo)==7 && studies.Count(p=>p.HasAudio)==2 &&
                    studies.All(p=>p.Date==new DateOnly(2026,12,18) && (lib.Playable(p.Id)!=null)==p.IsVideo &&
                        lib.Studies.Image(p.Study!.Image)!=null && p.TrimDb<=12) &&
                    lib.Playable("study-../private")==null && lib.Studies.Image("studies.json")==null,"Study files");
                var daily=new Rundown(lib,review,null,rotation);
                var counts=new Dictionary<string,int>();
                int regular=0,previous=0,quiet=0,longest=0,shortest=100,previousBlock=0;
                long firstStudy=0,total=0;
                var activeCycle=new HashSet<string>();
                var geometryCycle=new HashSet<string>();
                var inspection=studies.Single(CaseLibrary.Inspection);
                Check(inspection is {Seconds:30,IsVideo:true,HasAudio:false} && inspection.Study!.Frames==720,"Silent inspection");
                int seenSlots=0,previousOrbit=-1000,orbitGap=int.MaxValue;
                var cameras=new HashSet<string>();
                var shapes=studies.Where(CaseLibrary.Geometry).ToArray();
                Check(shapes.Length==5 && shapes.All(p=>!p.IsVideo && !p.HasAudio && p.Seconds==15),"Mesh illustrations");
                var stills=studies.Where(p=>!p.IsVideo && p.Study!.Key!="bink" && !CaseLibrary.Geometry(p)).ToArray();
                Check(stills.Length==18,"Missing illustrated study");
                for(int step=0;step<293;step++){
                    var now=t+300*step;
                    daily.Advance(now);daily.Validate();
                    if(step<5)continue;
                    var grid=daily.View(now*1000).Slides.TakeWhile(s=>s.Start<now+300).ToArray();
                    Check(grid.Sum(s=>s.Seconds)==300&&grid.Length<=16&&grid.Count(x=>x.Proof.Study?.Film==true&&!CaseLibrary.Inspection(x.Proof)&&!CaseLibrary.Gameplay(x.Proof))==1 &&
                         grid.Count(s=>s.Card!=null)==2 && grid.Count(s=>s.Proof.Mips!=null)==2 &&
                         grid.Count(s=>s.Proof.Menu!=null)==1,"New game clock");
                    foreach(var s in grid){
                        var p=s.Proof;
                        if(p.IsVideo&&p.HasAudio){
                            longest=Math.Max(longest,quiet+(p.Study!=null&&!CaseLibrary.Gameplay(p)?8:0));
                            quiet=0;
                        }
                        if(lib.Media.ContainsKey(s.Id)){regular++;previousBlock++;}
                        if(CaseLibrary.Gameplay(p)){
                            Check(playIds.Contains(s.Id)&&!gameCycle.Contains(s.Id),"Early gameplay repeat");
                            gameCycle.Enqueue(s.Id);
                            if(gameCycle.Count==playIds.Count)gameCycle.Dequeue();
                            gameRepeats[s.Id]=gameRepeats.GetValueOrDefault(s.Id)+1;
                        }
                        if(p.Camera!=null)cameras.Add(s.Id);
                        if(CaseLibrary.Inspection(p)){
                            var atOrbit=Array.IndexOf(grid,s);
                            Check(atOrbit>0 && atOrbit+1<grid.Length &&
                               !grid.Any(x=>x.Proof.Study?.Key=="spectre") &&
                               grid[atOrbit-1].Proof.Game!=p.Game && grid[atOrbit+1].Proof.Game!=p.Game,
                               "Inspection collision");
                            orbitGap=Math.Min(orbitGap,seenSlots-previousOrbit);
                            previousOrbit=seenSlots;
                        }
                        seenSlots++;
                        if(p.Study!=null){
                            Check(!s.Priority&&s.First==null&&s.Second==null&&s.Card==null&&
                                s.Basis==(p.IsVideo?"Recorded":"Verified"),"Study scope");
                            if(CaseLibrary.Geometry(p)){
                                Check(geometryCycle.Add(p.Id),"Early mesh repeat");
                                if(geometryCycle.Count==shapes.Length)geometryCycle.Clear();
                            }else if(!p.IsVideo){
                                Check(activeCycle.Add(p.Id),"Early study repeat");
                                if(activeCycle.Count==stills.Length)activeCycle.Clear();
                            }
                            firstStudy=firstStudy==0?s.Start:firstStudy;
                            total+=s.Seconds;
                        }
                        if(p.Opening!=null)previous+=p.Seconds;
                        counts[s.Id]=counts.GetValueOrDefault(s.Id)+1;
                        quiet+=p.HasAudio?p.Study!=null?s.Seconds-(p.Study.Frames/30):p.Opening!=null?s.Seconds-(int)p.Opening.VideoSeconds:0:s.Seconds;
                        longest=Math.Max(longest,quiet);
                    }
                    shortest=Math.Min(shortest,previousBlock);previousBlock=0;
                }
                var reportCounts=rotation.Reports.Select(id=>counts.GetValueOrDefault(id)).ToArray();
                Check(gameRepeats.Count==7&&gameRepeats.Values.Sum()==96&&gameRepeats.Values.Min()==13&&
                    gameRepeats.Values.Max()==14,"Missing gameplay in day");
                Console.WriteLine("PASS 24h gameplay / 96 complete 30-second runs / seven unique before repeat / locked priority pair");
                int[] geometryCounts=shapes.Select(p=>counts.GetValueOrDefault(p.Id)).ToArray();
                Console.WriteLine($"24h mesh reports / {geometryCounts.Length} different / {geometryCounts.Min()} to {geometryCounts.Max()} each");
                Check(geometryCounts.Sum()==144 && geometryCounts.Max()-geometryCounts.Min()<=1,"Uneven mesh rotation");
                int[] pageCounts=stills.Select(p=>counts.GetValueOrDefault(p.Id)).ToArray();
                Console.WriteLine($"24h illustrated reports / {pageCounts.Length} different / {pageCounts.Min()} to {pageCounts.Max()} each");
                Check(pageCounts.Min()>0 && pageCounts.Max()-pageCounts.Min()<=1,"Uneven study rotation");
                int orbitCount=counts.GetValueOrDefault(inspection.Id);
                Console.WriteLine($"24h inspection / {orbitCount} complete pairs / {orbitGap} slots minimum / {cameras.Count} retained editor shots");
                Check(orbitCount>=12 && orbitCount<=55 && orbitGap>=70 && cameras.Count>=2,"Inspection balance");
                int[] movies=studies.Where(p=>p.IsVideo&&!CaseLibrary.Inspection(p)).Select(p=>counts.GetValueOrDefault(p.Id)).ToArray();
                Console.WriteLine($"24h study sample / Windows [{string.Join(",",movies)}] / {total}s / {regular} Gears cuts / min {shortest} per block / longest quiet slots {longest}s / old reports {reportCounts.Min()} to {reportCounts.Max()} / PS1 {previous}s");
                Check(movies.All(n=>n==48) && reportCounts.Min()>0 && regular<1200 && shortest>=1 &&
                    longest<=60 && firstStudy>0 && previous==8640,"Study rotation balance");
                Console.WriteLine("PASS 24h case studies / no missing report / six Windows takes every 30 min / separate end screens");
            }

            if(lib.Menus.Items.Any())Console.WriteLine("PASS 288 menu slots / 48 cycles / silent, three full screens each");
            Console.WriteLine("PASS 24h illustrated pairs / 20 distinct cards in 50 min / future repeats only");
        }
        if(rotation.WithOpenings){
            var rehearsal=new Rundown(lib,gate,null,rotation with{WithOpenings=false});
            rehearsal.Advance(t);
            var preserved=rehearsal.Slots.ToArray();
            var campaign=new Rundown(lib,gate,rehearsal.State,rotation);
            campaign.Advance(t);
            Check(campaign.Slots.SequenceEqual(preserved),"Opening handover overwrote queue");
            var playedCuts=new HashSet<string>();var aired=new HashSet<string>();int breaks=0;
            for(int step=0;step<288;step++){
                long now=t+step*300;
                campaign.Advance(now);campaign.Validate();
                var current=campaign.View(now*1000).Slides.TakeWhile(x=>x.Start<now+300).ToArray();
                Check(current.Sum(x=>x.Seconds)==300 && current.Count(x=>x.Proof.Mips!=null)==2 && current.Count(x=>x.Card!=null)==2,"Opening budget");
                var starts=current.Where(x=>x.Proof.Opening!=null).ToArray();
                Check(step==2?starts.Length==6:starts.Length is 0 or 3,"Missing premiere or repeated premiere");
                foreach(var s in current){
                    var p=s.Proof;
                    if(lib.Media.ContainsKey(s.Id)){Check(playedCuts.Add(s.Id),"Lost regular cursor");if(playedCuts.Count==30)playedCuts.Clear();}
                    if(p.Opening is not {} o)continue;
                    Check(aired.Add(s.Id)&&s.Basis=="Recorded"&&s.Date==new DateOnly(2026,12,18)&&p.IsVideo&&
                        p.Platform.App=="DuckStation"&&p.Platform.Method=="Emulation"&&p.HasAudio==o.Sound&&
                        s.Seconds-o.VideoSeconds>4.9 && s.Seconds-o.VideoSeconds<=10&&File.Exists(lib.Playable(s.Id))&&
                        s.First==null&&s.Second==null&&p.TrimDb<=12,"Invalid opening");
                    if(aired.Count==6)aired.Clear();
                    breaks++;
                }
                if(step%7==2){
                    var state=JsonSerializer.Deserialize<SlideQueue>(JsonSerializer.Serialize(campaign.State));
                    var again=new Rundown(lib,gate,state,rotation);
                    again.Advance(now+1);Check(campaign.Slots.SequenceEqual(again.Slots),"Duplicated premiere");campaign=again;
                }
            }
            Check(breaks>=250 && lib.Openings.Count==6 && lib.Openings.Values.Count(x=>x.HasAudio)==5 && lib.Playable("opening-../private")==null,"Opening rotation");
            Console.WriteLine($"PASS 24h with DuckStation / {breaks} complete opening slots, six unique before repeat / preserved queue, UTC and 30-cut cursor");
            // Exercise the previous schedule independently when no opening package is selected.
            rotation=rotation with{WithOpenings=false};
        }
        var plan=new Rundown(lib,gate,null,rotation);
        var played=new HashSet<string>();
        var cards=new HashSet<string>();
        var reports=new HashSet<string>();
        var seenMips=new HashSet<string>();
        var camera=new HashSet<string>();
        int totalClips=0,inspections=0,signed=0,technical=0;
        List<Slide> samples=[];
        for(int blockIndex=0;blockIndex<288;blockIndex++){
            long at=t+300*blockIndex;
            plan.Advance(at);
            if(blockIndex%29==5){
                var restored=new Rundown(lib,gate,JsonSerializer.Deserialize<SlideQueue>(JsonSerializer.Serialize(plan.State)),rotation);
                restored.Advance(at);
                Check(plan.Slots.SequenceEqual(restored.Slots),"Restart changed schedule");
                plan=restored;
            }
            plan.Validate();
            var block=plan.View(at*1000).Slides.TakeWhile(s=>s.Start<at+300).ToArray();
            Check(block[0].Start==at&&block.Sum(s=>s.Seconds)==300&&block.Length==(variety?14:12),"Bad visual clock");
            if(pictures)Check(block.Count(x=>x.Proof.Mips!=null)==2 && block.Where(x=>x.Proof.Mips!=null).DistinctBy(x=>x.Game).Count()==2,"Mip game rotation");
            for(int i=0;i<block.Length;i++){
                var s=block[i];var p=s.Proof;samples.Add(s);
                if(variety){
                    if(i==0)Check(p.HasAudio,"Expected audible opening");
                    if(p.HasAudio)Check(i==0||!block[i-1].Proof.HasAudio,"Adjacent runs");
                    else Check(block.Take(i+1).Reverse().TakeWhile(x=>!x.Proof.HasAudio).Sum(x=>x.Seconds)<=30,"Long silence");
                }
                if(!variety&&expanded&&!p.HasAudio)Check(i>0 && i<block.Length-1&&block[i-1].Proof.HasAudio&&block[i+1].Proof.HasAudio,"Two consecutive silent programmes");
                if(s.Card!=null){
                    signed++;
                    Check(cards.Add(s.Id)&&s.Basis=="Reviewed"&&!p.HasAudio,"Explanation repeated before cycle");
                    if(cards.Count==5)cards.Clear();
                }else if(p.Camera!=null){
                    inspections++;
                    Check(!p.HasAudio&&p.IsVideo&&p.Seconds==30&&s.Basis=="Recorded"&&s.First==null&&s.Second==null&&
                        block[i-1].Proof.HasAudio&&block[i+1].Proof.HasAudio&&camera.Add(p.Id),"Camera isolation");
                    if(camera.Count==2)camera.Clear();
                }else if(p.IsVideo){
                    Check(played.Add(s.Id)&&p.HasAudio&&s.Basis=="Recorded","Replay repeated before complete round "+s.Id);
                    totalClips++;if(played.Count==30)played.Clear();
                }else{
                    technical++;
                    var pool=p.Mips!=null?seenMips:reports;
                    Check(pool.Add(s.Id)&&s.Basis=="Verified"&&!p.HasAudio,"Report repeated before cycle");
                    if(pool.Count==(p.Mips!=null?12:rotation.Reports.Length-(pictures?12:0)))pool.Clear();
                }
            }
        }
        if(variety){
            var previous=rotation with{Reports=rotation.Reports.Where(id=>lib.Find(id).Mips==null && (pictures||lib.Find(id).Flow==null)).ToArray()};
            var old=new Rundown(lib,gate,null,previous);
            for(int i=0;i<60;i++){
                long now=t+300*i;
                old.Advance(now);
                var saved=JsonSerializer.Deserialize<SlideQueue>(JsonSerializer.Serialize(old.State))!;
                var promoted=new Rundown(lib,gate,saved,rotation);
                promoted.Advance(now);
                Check(old.Slots.SequenceEqual(promoted.Slots),"Announced slots changed");
                var history=(old.State.Recent??[]).Where(lib.Media.ContainsKey).TakeLast(old.State.ReplayCursor).ToList();
                for(int b=0;b<10;b++){
                    promoted.Advance(now+b*300);promoted.Validate();
                    foreach(var s in promoted.Slots.TakeWhile(x=>x.Block==promoted.Slots[0].Block).Where(x=>lib.Media.ContainsKey(x.Id))){
                        Check(!history.Contains(s.Id),$"Replay lost at handover {i} block {b} slot {s.Id} old cursor {old.State.ReplayCursor} new {promoted.State.ReplayCursor}");history.Add(s.Id);
                        if(history.Count==30)history.Clear();
                    }
                }
            }
            Console.WriteLine("PASS 60 previous version handovers and 600 blocks with original notices and clip cursor");
            var runs=samples.Where(s=>s.Proof.HasAudio).ToArray();
            Check(runs.Zip(runs.Skip(1)).All(pair=>pair.First.Proof.Scene!=pair.Second.Proof.Scene),"Same scene on two ports");
            Check(runs.Chunk(30).Where(x=>x.Length==30).Select(x=>string.Join(",",x.Select(y=>y.Id))).Distinct().Count()==52,"Repeated playlist");
            Check(samples.Count(s=>s.Proof.Flow!=null)==(pictures?384:576),"Diagram quota");
        }
        Check(technical==(variety?1728:expanded?576:288)&&signed==(expanded?576:864)&&inspections==144&&totalClips==(variety?1584:2160),"Unexpected 24h visual mix");
        Console.WriteLine($"PASS 24h / {totalClips} audible replays in {totalClips/30} full rounds / {inspections} silent camera shots / {technical} dated reports / {signed} approved slides");
        for(int n=0;n<=6;n++){
            Set(n);plan=new(lib,gate,null,rotation);plan.Advance(t);
            Check(plan.View(t*1000).Slides.TakeWhile(s=>s.Start<t+300).Sum(s=>s.Seconds)==300,"Sparse approvals");
        }
        Set(6);plan=new(lib,gate,null,rotation);plan.Advance(t);
        var target=plan.Slots.First(x=>x.CardId!=null);plan.Advance(target.Start);
        var kept=plan.Slots.Take(2).ToArray();string banned=target.CardId!;
        gate.Use(new(10,"reject",null,DateTimeOffset.UtcNow,approved.Where(a=>a.Copy.Id!=banned).ToArray()));
        plan.Advance(target.Start+1);
        var withdrawn=plan.View((target.Start+1)*1000);
        Check(plan.Slots.Take(2).SequenceEqual(kept)&&withdrawn.Slides[0].Card==null&&withdrawn.Slides[0].Proof.Data!=null&&
            withdrawn.Slides.All(s=>s.Id!=banned),"Withdrawal left a visible announcement");
        for(int i=1;i<=24;i++){
            plan.Advance(t+i*300);
            var feed=plan.View((t+i*300)*1000);
            Check(feed.Slides.All(s=>s.Id!=banned),"Returned retired title");
            var editorial=feed.Slides.Where(s=>s.Card!=null).Select(s=>s.Id).ToArray();
            Check(editorial.Zip(editorial.Skip(1)).All(pair=>pair.First!=pair.Second),"Repeated after withdrawal");
        }
        Set(5);plan=new(lib,gate,null,rotation);plan.Advance(t);
        var anchors=plan.Slots.Take(2).ToArray();
        var request=plan.Insert(new(Guid.NewGuid().ToString("N"),tour.Id,t),t);
        Check(request.Accepted && request.Scheduled==anchors[^1].End && anchors.SequenceEqual(plan.Slots.Take(2)),"Emergency tour");
        var follow=plan.Slots[3].Id;
        plan.Advance(request.Scheduled);plan.Validate();
        var first=plan.View(request.Scheduled*1000).Slides[0];
        Check(first.Priority&&first.Seconds==52&&!first.Proof.HasAudio,"Full silent slot");
        plan.Advance(request.Scheduled+52);Check(plan.Slots[0].Id==follow,"Displaced programme lost");
        Console.WriteLine("PASS withdrawal while visible / no retired title in announcements / 52s +2 special / resume");
    }
}
