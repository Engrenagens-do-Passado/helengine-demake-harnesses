using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using Helen;

if (args.Length == 0) throw new ArgumentException("Production root is required.");
var root=Path.GetFullPath(args[0]);
bool local=args.Contains("--local");
if(local && (!OperatingSystem.IsWindows() || !root.StartsWith(@"C:\sweet-temp\",StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException("Use a private Sweet Storage test directory.");
if(!local && !OperatingSystem.IsLinux())throw new InvalidOperationException("The home desk runs only on the Linux host.");
var folder=Path.Combine(root,"review","editor");
Directory.CreateDirectory(folder);
const int port=8799;
var addresses = local
    ? new Dictionary<string, string> { ["lan"] = "127.0.0.1", ["tailnet"] = "127.0.0.2" }
    : JsonSerializer.Deserialize<Dictionary<string, string>>(
        File.ReadAllBytes(Path.Combine(root, "producer", "addresses.local.json")))
        ?? throw new InvalidDataException("Missing private producer addresses.");
string Address(bool tail)
{
    var value = addresses[tail ? "tailnet" : "lan"];
    if (local) return value;
    var bytes = IPAddress.Parse(value).GetAddressBytes();
    bool valid = tail ? bytes is [100, >= 64 and <= 127, _, _] : bytes is [192, 168, 15, > 0 and < 255];
    return valid ? value : throw new InvalidDataException("Unexpected producer address.");
}
string Origin(bool tail)=>$"http://{Address(tail)}:{port}";
Access Credentials(bool tail)=>new(tail?Path.Combine(folder,"tailnet"):folder);
bool Available()=>local||NetworkInterface.GetAllNetworkInterfaces().Any(n=>n.Name=="tailscale0" &&
    n.GetIPProperties().UnicastAddresses.Any(x=>x.Address.ToString()==Address(true)));
if(args.Contains("--pair")||args.Contains("--pair-tail"))
{
    bool tail=args.Contains("--pair-tail");
    if(tail&&!Available())throw new InvalidOperationException("The station is not connected to the configured tailnet address");
    var code=Credentials(tail).Issue();
    Console.Write(local?code:Access.PairingPage(code,Origin(tail),tail));
    return;
}
var appHome=Path.GetFullPath(AppContext.BaseDirectory);
Idea[] Read(string f)=>JsonSerializer.Deserialize<Idea[]>(File.ReadAllBytes(f),JsonSerializerOptions.Web)??throw new InvalidDataException();
var book=new DeskBook(folder,Read(Path.Combine(appHome,"desk.json")));
var receiveLock=new object();
WebApplication Listener(bool tail){
var address=Address(tail);
var origin=Origin(tail);
var access=Credentials(tail);
var builder=WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath=appHome,Args=[] });
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(o=>{
    o.AddServerHeader=false;
    o.Limits.MaxRequestBodySize=8192;
    o.Limits.MaxConcurrentConnections=48;
    o.Limits.RequestHeadersTimeout=TimeSpan.FromSeconds(10);
    o.Listen(IPAddress.Parse(address),port);
});
var app=builder.Build();
app.Use(async (ctx,next)=>{
    var res=ctx.Response;
    var req=ctx.Request;
    res.Headers.CacheControl="no-store";
    res.Headers["X-Content-Type-Options"]="nosniff";
    res.Headers["X-Frame-Options"]="DENY";
    res.Headers["Referrer-Policy"]="no-referrer";
    res.Headers["Cross-Origin-Resource-Policy"]="same-origin";
    res.Headers["Permissions-Policy"]="camera=(),microphone=(),geolocation=()";
    res.Headers["Content-Security-Policy"]="default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; img-src 'self'; font-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
    var ip=ctx.Connection.RemoteIpAddress?.MapToIPv4().GetAddressBytes();
    bool permitted=local ? IPAddress.IsLoopback(ctx.Connection.RemoteIpAddress!) :
        tail?ip is [100,>=64 and <=127,_,_] : ip is [192,168,15,>0 and <255];
    if (!permitted || ctx.Connection.LocalIpAddress?.ToString()!=address || req.Host.Value!=$"{address}:{port}") { res.StatusCode=403;return; }
    if (req.Method!="GET" && req.Method!="POST") { res.StatusCode=405;return; }
    if (req.Path.StartsWithSegments("/api"))
    {
        if (req.Headers["X-Helen-Desk"]!="1" || req.QueryString.HasValue ||
            (req.Method=="POST" && (req.Headers.Origin!=origin || !req.HasJsonContentType())))
        {res.StatusCode=403;return;}
        if (req.Path!="/api/pair" && !access.Session(ctx)) {res.StatusCode=401;return;}
    }
    try { await next(); }
    catch (Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException)
    { if(!res.HasStarted){res.StatusCode=503;await res.WriteAsJsonAsync(new {message="A gravação falhou. Atualize a fila antes de tentar de novo."});} }
});
foreach (var (url,file,mime) in new (string,string,string)[]{
    ("/","index.html","text/html; charset=utf-8"),("/desk.css","desk.css","text/css; charset=utf-8"),
    ("/desk.js","desk.js","text/javascript; charset=utf-8"),("/mark.png","mark.png","image/png"),
    ("/lilita.woff2","lilita.woff2","font/woff2"),("/barlow.woff2","barlow.woff2","font/woff2")})
{
    string asset=Path.Combine(appHome,"web",file);
    if(!File.Exists(asset))throw new FileNotFoundException(file);
    app.MapGet(url,()=>Results.File(asset,mime));
}
app.MapPost("/api/pair",(HttpContext ctx,PairLogin pair)=>Results.StatusCode(access.Pair(ctx,pair.Code)));
app.MapPost("/api/logout",(HttpContext ctx)=>{access.Disconnect(ctx);return Results.NoContent();});
app.MapGet("/api/book",()=>Results.Json(book.View()));
app.MapPost("/api/decision",(Decision decision)=>{
    var result=book.Apply(decision);
    return Results.Json(result,statusCode:result.Status);
});
// Only a local operator can add unapproved proposals. Existing IDs, refusals and edits always win.
app.MapGet("/api/air",()=>{
    var path=Path.Combine(root,"review","guide","current.json");
    if (!File.Exists(path) || File.GetLastWriteTimeUtc(path)<DateTime.UtcNow.AddSeconds(-45)) return Results.NoContent();
    try {
        using var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete);
        var guide=JsonSerializer.Deserialize<GuideStatus>(fs,JsonSerializerOptions.Web);
        if(guide?.List is not {Length:>0 and <=16} || guide.Version!=book.View().Version)
            return Results.NoContent();
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        // The director renews the file at least every 15 seconds. Its modification time protects
        // against a stalled director. The recorded length controls the end of the current programme.
        long second=now/1000;
        if(guide.List.Any(x=>x==null||x.Seconds is <1 or >300||x.Start<second-300||x.Start>second+1800)
           || guide.List[0].Start>second+1 || second-guide.List[0].Start>guide.List[0].Seconds+2
           || !guide.List.Any(x=>x.Start<=second && x.Start+x.Seconds>second)
           || guide.List.Zip(guide.List.Skip(1)).Any(pair=>pair.First.Start+pair.First.Seconds!=pair.Second.Start))
            return Results.NoContent();
        return Results.Json(guide with {NowMs=now});
    }catch(JsonException){return Results.NoContent();}
});
var inbox=Directory.CreateDirectory(Path.Combine(folder,"inbox"));
app.MapGet("/api/inbox-count",()=>Results.Json(new { count=inbox.EnumerateFiles("*.json").Count() }));
// Reading the desk picks up reviewed proposals from the producer's private outbox.
// Proposals never carry a decision or a seal.
app.MapPost("/api/receive",()=>{
    lock(receiveLock){
    var count=0;
    foreach(var file in inbox.EnumerateFiles("*.json").OrderBy(f=>f.Name).Take(40))
    {
        if (file.Length>262144 || file.LinkTarget!=null)continue;
        try { count+=book.AddDrafts(Read(file.FullName)); }
        catch(Exception e) when(e is IOException or JsonException or InvalidDataException) {continue;}
        try{file.MoveTo(file.FullName+".received");}catch(IOException){}
    }
    return Results.Json(new{count});
    }
});
return app;
}

// One in-memory ledger for both transports. A disconnected tailnet must not take down the home desk.
var home=Listener(false);
async Task MaintainTail(CancellationToken stop)
{
    WebApplication? side=null;
    async Task Close(){
        if(side==null)return;
        try{await side.StopAsync(TimeSpan.FromSeconds(4));}finally{await side.DisposeAsync();side=null;}
    }
    try{
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(15));
        do{
            try{
                if(!Available()){await Close();continue;}
                if(side!=null)continue;
                side=Listener(true);
                await side.StartAsync(stop);
            }catch(Exception e) when(e is IOException or NetworkInformationException or System.Net.Sockets.SocketException){
                Console.Error.WriteLine("Private interface retry "+e.GetType().Name);
                await Close();
            }
        }while(await timer.WaitForNextTickAsync(stop));
    }catch(OperationCanceledException)when(stop.IsCancellationRequested){}
    finally {await Close();}
}
var tailService=MaintainTail(home.Lifetime.ApplicationStopping);
await home.RunAsync();
await tailService;
record PairLogin(string? Code);
record GuideStatus(string Now, string Next, long Start, long Change, long Version, string Platform, string NextPlatform, AirEntry[] List, long NowMs=0);
record AirEntry(long Start,int Seconds,string Programme,bool Priority,string Platform,DateOnly Date,
    string Section,string Id,string? Label=null,string? Basis=null,string? Game=null);