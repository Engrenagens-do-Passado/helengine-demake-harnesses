using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Helen.Air;

record StillPair(string Clip,int ReferenceFrame,int ClipFrame,string ReferencePng,string DemakePng,
    string ClipHash,string TakeHash,DateOnly Recorded,DateOnly ReferenceDate);
record ScanLine(string Id,int Read,int Failed,int OtherFiles,int Exports,string Digest);
record BoardReceipt(int Version,DateOnly Verified,string SourceHash,string RouteIndex,string Summary,string Inventory,ScanLine[] Lines,StillPair[] Pairs);
record TableLine(string Title,int Read,int Errors){ public int Total=>Read+Errors; }
record PackageScan(TableLine[] Rows,int Unusual){
    public int Read=>Rows.Sum(x=>x.Read);
    public int Errors=>Rows.Sum(x=>x.Errors);
    public int Total=>Read+Errors;
}
static class BoardData
{
    // These are extracts of the supplied footage, at specific source frames. No time alignment is implied.
    public const string Reference="f4b3c5228738fa7ddbef2a7f78624dc70d7908f14fe0dd6b84c20a9034ffe95a";
    public const string Index="919ab4a67e858cfbee4bb5758e88bef015e23c58bdd6de625833b179eda3577f";
    public const string Summary="cf6e56c5415c12e263a8b20aa026e71137cf3cba1aab915e0018a729f7b2d7d3";
    public const string Inventory="f090fbdfee63d012d5a9435535bf40336414e7384c27b18a4072e93248a86b76";
    public static readonly (string Item,string Title,int Read,int Errors,int Other)[] Targets=[
        ("gears","Gears of War",1796,0,0),("mirrors-edge","Mirror’s Edge",2424,0,0),
        ("arkham-asylum","Batman: Arkham Asylum GOTY",2669,3,65),("bioshock-infinite","BioShock Infinite",2140,0,0),
        ("bulletstorm","Bulletstorm: Full Clip Edition",2036,66,0),("spec-ops","Spec Ops: The Line",2280,0,0),
        ("dishonored","Dishonored",470,0,0)];
    public static readonly (string Clip,int Source,int Cut)[] Shots=[("ps1-cell",5820,390),("psp-choice",6600,210),("x360-choice",7374,600)];
    public static string Hash(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
    public static void Need(bool condition){if(!condition)throw new InvalidDataException("Board evidence mismatch");}
    public static void Png(byte[] bytes,int w,int h){
        ReadOnlySpan<byte> png=bytes;
        Need(bytes.Length is >1000 and <10000000 && png[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) &&
            png[12..16].SequenceEqual("IHDR"u8) && BinaryPrimitives.ReadInt32BigEndian(png[16..])==w &&
            BinaryPrimitives.ReadInt32BigEndian(png[20..])==h && png[^8..^4].SequenceEqual("IEND"u8));
    }
    public static string Key(string kind,DateOnly day,string hash)=>kind+"-"+day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"-"+hash;
    public static string PairHash(string receipt,string clip)=>Hash(Encoding.UTF8.GetBytes(receipt+"/"+clip));
    public static PackageScan Check(BoardReceipt set){
        Need(set.Version==1 && set.Verified>=new DateOnly(2026,12,18) && set.Verified<=DateOnly.FromDateTime(DateTime.UtcNow)
            && set.SourceHash==Reference && set.RouteIndex==Index && set.Summary==Summary && set.Inventory==Inventory);
        Need(set.Lines.Length==Targets.Length && set.Pairs.Length==Shots.Length);
        List<TableLine> rows=[];
        foreach(var (entry,game) in set.Lines.Zip(Targets)){
            Need(entry.Id==game.Item && entry.Read==game.Read && entry.Failed==game.Errors && entry.OtherFiles==game.Other &&
                entry.Exports>0 && Library.Digest(entry.Digest));
            rows.Add(new(game.Title,entry.Read,entry.Failed));
        }
        Need(set.Lines.Sum(x=>(long)x.Exports)==20779056 && set.Lines.Select(x=>x.Digest).Distinct().Count()==Targets.Length);
        foreach(var (shot,wanted) in set.Pairs.Zip(Shots)){
            Need(shot.Clip==wanted.Clip && shot.ReferenceFrame==wanted.Source && shot.ClipFrame==wanted.Cut &&
                shot.Recorded==new DateOnly(2026,12,17)&&shot.ReferenceDate==new DateOnly(2026,12,16) &&
                Library.Digest(shot.ReferencePng)&&Library.Digest(shot.DemakePng)&&Library.Digest(shot.ClipHash)&&Library.Digest(shot.TakeHash));
        }
        Need(set.Pairs.SelectMany(x=>new[]{x.ReferencePng,x.DemakePng}).Distinct().Count()==Shots.Length*2);
        var scan=new PackageScan(rows.ToArray(),set.Lines.Sum(x=>x.OtherFiles));
        Need(scan.Total==13884 && scan.Errors==69 && scan.Read==13815 && scan.Unusual==65);
        return scan;
    }
}
