using System.Text.Json;
namespace Helen.Air;

record ClipLevel(double Integrated,double Range,double TruePeak,double Silence,double Longest);
record ClipMeter(string Id,string Hash,int Rate,int Channels,double Duration,ClipLevel Level);
record LevelReceipt(DateTimeOffset CheckedAt,string Signal,double CutoffDb,double MinSilenceSeconds,string Ffmpeg,ClipMeter[] Items);

/// <summary>Fixed level per original take. This never selects an audio source or writes media.</summary>
static class PlaybackLevels
{
    // The meter file is released with the playout build. Ties each measurement to the immutable media bytes.
    public const string Digest="d72f2ea57b46cee375f8d8d02b366b67c6562a7a3a96d68b2a20c90342581dfb";
    public const double Target=-20.5, Ceiling=-2.5;
    static void Require(bool condition){if(!condition)throw new InvalidDataException("Unverified level measurement");}
    public static double Gain(double integrated,double peak){
        Require(double.IsFinite(integrated)&&double.IsFinite(peak)&&integrated is >=-55 and <=0 && peak is >=-60 and <=3);
        return Math.Round(Math.Clamp(Math.Min(Target-integrated,Ceiling-peak),-24,12),1,MidpointRounding.ToEven);
    }
    internal static Dictionary<string,double> Verify(Library lib,LevelReceipt r){
        Require(r.Signal=="original gameplay cuts"&&r.CutoffDb==-60&&r.MinSilenceSeconds==.4&&
            r.CheckedAt.Year>=2020 && r.CheckedAt<=DateTimeOffset.UtcNow.AddMinutes(1)&&r.Items!=null&&r.Items.Length==lib.Media.Count);
        var values=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var item in r.Items!){
            if(item?.Level==null||item.Id==null||!lib.Media.TryGetValue(item.Id,out var clip))throw new InvalidDataException("Unknown media");
            Require(clip.HasAudio&&clip.IsVideo&&clip.Camera==null&&clip.Fingerprint==item.Hash&&
                item.Rate is 48000 or 44100&&item.Channels==2&&Math.Abs(item.Duration-clip.Seconds)<=.2&&
                item.Level.Longest>=0 && item.Level.Silence>=item.Level.Longest && item.Level.Silence<item.Duration);
            Require(values.TryAdd(item.Id,Gain(item.Level.Integrated,item.Level.TruePeak)));
        }
        return values;
    }
    public static string PathName=>Path.Combine(AppContext.BaseDirectory,"levels.json");
    public static LevelReceipt Read(byte[] bytes){
        Require(TableProof.Sha(bytes)==Digest);
        return JsonSerializer.Deserialize<LevelReceipt>(bytes,TableProof.Strict)??throw new InvalidDataException("Empty meter file");
    }
    public static void Apply(Library lib){
        try {
            var levels=Verify(lib,Read(File.ReadAllBytes(PathName)));
            foreach(var (id,db) in levels)lib.Media[id]=lib.Media[id] with {TrimDb=db};
        }catch(Exception e) when(e is InvalidDataException or IOException or JsonException or UnauthorizedAccessException){
            Console.Error.WriteLine("Level correction unavailable. Using the original verified sound.");
        }
    }
    public static void Test(Library lib){
        void ExpectFailure(Action action){
            try{action();}catch(InvalidDataException){return;}
            throw new InvalidOperationException("Invalid meter file accepted");
        }
        var bytes=File.ReadAllBytes(PathName);
        var r=Read(bytes);
        var levels=Verify(lib,r);
        foreach(var m in r.Items){
            var gain=levels[m.Id];
            Require(lib.Media[m.Id].TrimDb==gain && m.Level.TruePeak+gain<=Ceiling+.001 &&
                m.Level.Integrated+gain<=Target+.001 && m.Level.Integrated+gain>=Target-2);
        }
        Require(levels["ps2"]==12&&levels["dc-cell"]==-7.1&&levels["ps3-choice"]==-1.7);
        ExpectFailure(()=>Verify(lib,r with{Items=r.Items.Skip(1).ToArray()}));
        ExpectFailure(()=>Verify(lib,r with{Items=[r.Items[1],..r.Items.Skip(1)]}));
        ExpectFailure(()=>Verify(lib,r with{Items=[r.Items[0] with{Hash=r.Items[1].Hash},..r.Items.Skip(1)]}));
        ExpectFailure(()=>Verify(lib,r with{Items=[r.Items[0] with{Channels=1},..r.Items.Skip(1)]}));
        ExpectFailure(()=>Gain(double.NaN,0));
        ExpectFailure(()=>Gain(-2,double.PositiveInfinity));
        bytes[0]^=1;ExpectFailure(()=>Read(bytes));
        Console.WriteLine("PASS 30 fixed gains by SHA-256 / peak guard / invalid meter, wrong mix, duplicate and truncated data rejected");
    }
}