using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Helen.Air;

record Target(string Key, int SteamId, string Name, string Label, string Edition, string Packages,
    int Version, int Revision, string[] Extensions)
{
    public static readonly Target[] Games=[
        new("batman",35140,"Batman: Arkham Asylum GOTY Edition","Batman: Arkham Asylum","GOTY Edition",
            "BmGame/CookedPC",576,21,["upk","umap","u"]),
        new("infinite",8870,"BioShock Infinite: Legacy Edition","BioShock Infinite","Legacy Edition",
            "XGame/CookedPCConsole_FR",727,75,["xxx"]),
        new("mirrors-edge",17410,"Mirror's Edge","Mirror’s Edge","PC",
            "TdGame/CookedPC",536,43,["upk","me1","u"]),
        new("bulletstorm",501590,"Bulletstorm: Full Clip Edition","Bulletstorm","Full Clip Edition",
            ".",887,41,["upk"]),
        new("spec-ops",50300,"Spec Ops: The Line","Spec Ops: The Line","PC",
            ".",740,26,["upk","u"]),
        new("dishonored",205100,"Dishonored","Dishonored","PC",
            ".",801,30,["upk"])
    ];
    public bool Added=>SteamId is 501590 or 50300 or 205100;
    public bool Accept(int version,int revision)=>(version==Version&&revision==Revision)||
        (SteamId==50300 && (version,revision) is (631,19) or (737,22));
    public static Target ById(int id)=>Games.FirstOrDefault(x=>x.SteamId==id)??throw new InvalidDataException("Game outside current desk");
}

// Only hashes, dates and counts cross from the private local audits to playout.
// The editor never constructs broadcast strings from source paths or diagnostics.
record RevisionCount(int Version,int Licensee,int Files);
record TableSlice(string Ext, int Examined, int Valid, int Errors, long Imports, long Exports,
    DateTimeOffset Checked, string Digest, string ErrorDigest,RevisionCount[]? Versions=null);
record TableReceipt(int App, string Tool, string Library, string Manifest, TableSlice[] Parts);
record TableStats(string Game, string Edition, string Scope, int Version, int Revision,
    int Examined, int Valid, int Errors, long Imports, long Exports,string Revisions);

static class TableProof
{
    public static readonly JsonSerializerOptions Strict=new(JsonSerializerDefaults.Web){
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow, PropertyNameCaseInsensitive=false
    };
    public static string Sha(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
    public static string Id(TableReceipt receipt,byte[] bytes)=>
        "tables-"+receipt.Parts.Max(p=>p.Checked).UtcDateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"-"+Sha(bytes);
    public static Proof Check(string id,byte[] bytes)
    {
        var r=JsonSerializer.Deserialize<TableReceipt>(bytes,Strict)??throw new InvalidDataException();
        if(r.Parts==null || !Library.Digest(r.Tool)||!Library.Digest(r.Library)||!Library.Digest(r.Manifest))
            throw new InvalidDataException("Unverified receipts");
        var game=Target.ById(r.App);
        if(r.Parts.Length!=game.Extensions.Length || r.Parts.Any(x=>x==null) ||
           !r.Parts.Select(p=>p.Ext).SequenceEqual(game.Extensions))
            throw new InvalidDataException("Incomplete package selection");
        foreach(var part in r.Parts)
        {
            if(game.Added && part.Versions==null)throw new InvalidDataException("Missing revision counts");
            if(part.Versions is { } versions &&
               (versions.Length>3 || versions.Any(v=>v==null||!game.Accept(v.Version,v.Licensee)||v.Files<=0) ||
                versions.DistinctBy(v=>(v.Version,v.Licensee)).Count()!=versions.Length ||
                versions.Sum(v=>(long)v.Files)!=part.Valid))
                throw new InvalidDataException("Invalid revision counts");
            if(part.Examined is <=0 or >1000000 || part.Valid<0 || part.Errors<0 ||
               part.Valid+(long)part.Errors!=part.Examined || part.Imports is <0 or >999999999 ||
               part.Exports is <0 or >999999999 || part.Checked.Year<2020||part.Checked>DateTimeOffset.UtcNow.AddMinutes(1)||
               !Library.Digest(part.Digest)|| !Library.Digest(part.ErrorDigest))
                throw new InvalidDataException("Invalid package table totals");
        }
        if(r.Parts.DistinctBy(x=>x.Digest).Count()!=r.Parts.Length || Id(r,bytes)!=id)
            throw new InvalidDataException("Package report ID does not match verification date and bytes");
        var stamp=DateOnly.FromDateTime(r.Parts.Max(p=>p.Checked).UtcDateTime);
        if(stamp>DateOnly.FromDateTime(DateTime.UtcNow))throw new InvalidDataException("Future report");
        var series=r.Parts.SelectMany(x=>x.Versions??[]).GroupBy(x=>(x.Version,x.Licensee)).OrderByDescending(g=>g.Sum(v=>v.Files))
            .Select(g=>g.Key.Version+"/"+g.Key.Licensee).ToArray();
        string revisions=series.Length>0?string.Join("  ·  ",series):game.Version+"/"+game.Revision;
        var stats=new TableStats(game.Label,game.Edition,string.Join("  ",game.Extensions.Select(e=>"."+e)),
            game.Version,game.Revision,r.Parts.Sum(p=>p.Examined),r.Parts.Sum(p=>p.Valid),r.Parts.Sum(p=>p.Errors),
            r.Parts.Sum(p=>p.Imports),r.Parts.Sum(p=>p.Exports),revisions);
        if(stats.Valid==0||stats.Exports>999999999||stats.Imports>999999999)throw new InvalidDataException("No valid table set");
        return new(id,Sha(bytes),15,new(game.Key,"UE3 Harness","Offline test","PC"),4,stamp,null,stats);
    }
    public static Proof Load(string root,string id)
    {
        if(id.Length!=82||!id.StartsWith("tables-",StringComparison.Ordinal)||id[17]!='-'||!Library.Digest(id[18..])||
            !DateOnly.TryParseExact(id[7..17],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
            throw new InvalidDataException("Invalid table report ID");
        var path=new FileInfo(Path.Combine(root,"review","proofs",id+".json"));
        if(!path.Exists||path.LinkTarget!=null||path.Length is <100 or >32768)throw new InvalidDataException("Missing package report");
        return Check(id,File.ReadAllBytes(path.FullName));
    }
}