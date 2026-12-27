var root=Path.GetFullPath(args[0]);
var station=new Station(root);
if(args.Contains("--test")){station.Test();return;}
var builder=WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath=root,Args=[] });
builder.WebHost.UseUrls("http://127.0.0.1:8798");
builder.Logging.SetMinimumLevel(LogLevel.Warning);
var app=builder.Build();
var channel=Path.Combine(root,"channel");
app.Use(async (context,next)=>{
    context.Response.Headers.CacheControl="no-store";
    context.Response.Headers.XContentTypeOptions="nosniff";
    await next();
});
foreach(var (name,mime) in new (string,string)[]{
    ("index.html","text/html; charset=utf-8"),("playout.js","text/javascript; charset=utf-8"),
    ("studio.css","text/css"),("barlow-web.woff2","font/woff2"),("helengine.png","image/png"),
    ("helen.png","image/png"),("lilita-one.woff2","font/woff2")})
    app.MapGet(name=="index.html"?"/":"/"+name,()=>Results.File(Path.Combine(channel,name),mime));
foreach (var port in new[]{"ps1","ps2","ps3","psp","n64","windows","xbox","x360","dc","gc"}) {
    var logo=Path.Combine(channel,"logos",port+".svg");
    if (!File.Exists(logo)) throw new FileNotFoundException(logo);
    app.MapGet("/logos/"+port+".svg",()=>Results.File(logo,"image/svg+xml"));
}
app.MapGet("/media/{id}.mp4",(string id)=>station.Approved(id)
    ?Results.File(Path.Combine(channel,"media",id+".mp4"),"video/mp4",enableRangeProcessing:true):Results.NotFound());
app.MapGet("/minute.json",()=>station.Get(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
var cancellation=app.Lifetime.ApplicationStopping;
async Task Clock(){
    while(!cancellation.IsCancellationRequested){
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        station.Get(now);
        await Task.Delay((int)(60000-now%60000),cancellation);
    }
}
var clock=Clock();
await app.RunAsync();