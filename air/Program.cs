using Helen.Air;

var root=Path.GetFullPath(args[0]);
var lib=new Library(root);
PlaybackLevels.Apply(lib);
if(args.Contains("--check-queue")){
    if(args is not [_, "--check-queue", var queue]){Console.Error.WriteLine("Expected --check-queue <queue.json>");Environment.ExitCode=1;return;}
    try{WindowsChecks.VerifyQueue(lib,queue);}
    catch(Exception ex){Console.Error.WriteLine(ex.Message);Environment.ExitCode=1;}
    return;
}
if(args is [_, "--urgent",var id]){StudioClock.Enqueue(lib,id);return;}
if(args is [_, "--proofs"]){
    var current=Selection.Load(lib)??throw new InvalidDataException("Missing rotation");
    var ids=current.Reports.Append(current.Reserve);
    if(current.Visuals is { } active)ids=ids.Concat(active.Cameras).Append(active.Tour);
    var catalog=lib.Media.Values.Concat(ids.Select(lib.Find)).Concat(lib.Openings.Values).Concat(lib.Menus.Items).Concat(lib.Studies.Items);
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(catalog,System.Text.Json.JsonSerializerOptions.Web));
    return;
}
if(args.Contains("--test")){try{PlaybackLevels.Test(lib);VideoMeter.Test(lib);Tests.Run(lib);}catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}return;}
bool preview=args.Contains("--preview");
bool rehearsal=args.Contains("--rehearsal");
string work=preview?Path.GetFullPath(args[2]):root;
if(preview && (!OperatingSystem.IsWindows()||!work.StartsWith(@"C:\sweet-temp\",StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException("A preview must use its Sweet Storage lease");
if(rehearsal)work=Path.Combine(root,"review","rehearsals","air10-variety");
var station=new StudioClock(lib,work);
var appRoot=AppContext.BaseDirectory;
var builder=WebApplication.CreateBuilder(new WebApplicationOptions{ContentRootPath=appRoot,Args=[]});
builder.WebHost.UseUrls(preview?"http://127.0.0.1:8817":rehearsal?"http://127.0.0.1:8801":"http://127.0.0.1:8798");
builder.Logging.SetMinimumLevel(LogLevel.Warning);
var app=builder.Build();
app.Use(async (context,next)=>{
    context.Response.Headers.CacheControl="no-store";
    context.Response.Headers.XContentTypeOptions="nosniff";
    context.Response.Headers["Referrer-Policy"]="no-referrer";
    await next();
});
foreach(var (name,mime) in new (string,string)[]{
    ("index.html","text/html; charset=utf-8"),("playout.js","text/javascript; charset=utf-8"),
    ("art.js","text/javascript; charset=utf-8"),
    ("studio.css","text/css"),("barlow-web.woff2","font/woff2"),("helen.png","image/png"),("lilita-one.woff2","font/woff2")})
{
    var path=File.Exists(Path.Combine(appRoot,"screen",name))?Path.Combine(appRoot,"screen",name):Path.Combine(root,"channel",name);
    if(!File.Exists(path))throw new FileNotFoundException(name);
    app.MapGet(name=="index.html"?"/":"/"+name,()=>Results.File(path,mime));
}
foreach(var platform in Library.Ports){
    var path=Path.Combine(root,"channel","logos",platform.Key+".svg");
    if(!File.Exists(path))throw new FileNotFoundException(path);
    app.MapGet("/logos/"+platform.Key+".svg",()=>Results.File(path,"image/svg+xml"));
}
app.MapGet("/media/{clip}.mp4",(string clip)=>lib.Playable(clip) is string verified?
    Results.File(verified,"video/mp4",enableRangeProcessing:true):Results.NotFound());
app.MapGet("/stills/{digest}.png",(string digest)=>(lib.Boards.Image(digest)??lib.Samples.Image(digest)??lib.Menus.Image(digest)??lib.Studies.Image(digest)) is byte[] png?
    Results.File(png,"image/png"):Results.NotFound());
app.MapGet("/lineup.json",()=>station.Tick());
// Compatibility for read-only monitoring and the already-open metadata-only studio.
app.MapGet("/minute.json",()=>{
    var f=station.Tick();var clips=f.Slides.Where(s=>lib.Media.ContainsKey(s.Proof.Id)).ToArray();
    object Pair(int i)=>new{start=clips.ElementAtOrDefault(i)?.Start??f.Slides[^1].Start+f.Slides[^1].Seconds,slots=clips.Skip(i).Take(2).Select(s=>new{
       story=new{clip=s.Proof.Clip},platform=s.Proof.Platform.Name,method=s.Proof.Platform.Method+" / "+s.Proof.Platform.App})};
    return new{f.NowMs,current=Pair(0),next=Pair(2),f.Holding};
});
var stop=app.Lifetime.ApplicationStopping;
async Task RunClock(){
    using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(400));
    while(!stop.IsCancellationRequested){
        try{station.Tick();}
        catch(Exception e){Console.Error.WriteLine("Clock retry "+e.GetType().Name);}
        try { if(!await timer.WaitForNextTickAsync(stop))break; }catch(OperationCanceledException){break;}
    }
}
var clock=RunClock();
await app.RunAsync();
await clock;
