namespace Helen.Air;

/// <summary>File cadence is taken from the verified container. The second clock always has an explicit source.</summary>
record VideoMeter(double FileFps,double? RenderFps,string Hardware,string Api,string Label)
{
    const string Rig="RTX 4090 · Ryzen 7 9800X3D";
    const string EarlierPc="PC · GPU unrecorded";
    const string D3D11="Windows · DirectX 11";

    // The 6 paced DX11 captures are pinned by CaseLibrary.PlayReceipt.
    // These timings include waits. They are not unrestricted GPU throughput.
    static double? Paced(string? key)=>key switch {
        "playasilo"=>30.1656283,"playchuvadebala"=>30.0000461,
        "playdesonrado"=>30.000056,"playespeciais"=>30.0450209,
        "playfio"=>30.040429,"playinfinito"=>30.0000437,_=>null
    };

    // Only target hardware is named for emulated footage, following the engine's per-target profiles.
    static string Target(Platform p)=>p.Key switch {
        "psp"=>"PSP · Allegrex + GE","ps3"=>"PS3 · Cell + RSX","x360"=>"Xbox 360 · Xenon + Xenos",
        "n64"=>"N64 · VR4300 + RDP","ps1"=>"PlayStation · R3000A",
        "ps2"=>"PS2 · EE + GS","dc"=>"Dreamcast · SH4 + PowerVR2",
        "gc"=>"GameCube · Gekko + Flipper","xbox"=>"Xbox · Pentium III + NV2A",
        _=>p.Name
    };

    public static VideoMeter? Read(Proof p){
        if(!p.IsVideo)return null;
        if(CaseLibrary.Fresh(p)&&p.Study is { Frames:900 } take)
            return p.ExportSeconds is double seconds
                ? new(30,take.Frames/seconds,Rig,"Windows · DirectX 9.0c","EXPORT")
                : new(30,null,Rig,"Windows · DirectX 9.0c","PLAYBACK");
        if(p.Opening is {} opening){
            double rate=p.Id=="opening-bioshock-59027406e0c1"?60000d/1001:60;
            return new(rate,opening.Fps,Target(p.Platform),"DuckStation · Emulation","PRESENT");
        }
        if(p.Camera is {} cam)
            return new(30,30d*cam.Duration/cam.RenderSeconds,EarlierPc,D3D11,"CAPTURE");
        if(Paced(p.Study?.Key) is double wall)
            return new(30,900d/wall,Rig,D3D11,"CAPTURE");
        if(p.Platform.Method=="Emulation")
            return new(30,null,Target(p.Platform),p.Platform.App+" · Emulation","PLAYBACK");
        return new(30,null,EarlierPc,D3D11,"PLAYBACK");
    }

    public static void Test(Library lib) {
        var selection=Selection.Load(lib);
        IEnumerable<Proof> cameras=selection?.Visuals is {} shots?shots.Cameras.Append(shots.Tour).Select(lib.Find):[];
        var all=lib.Media.Values.Concat(lib.Openings.Values).Concat(cameras).Concat(lib.Studies.Items).Concat(lib.Menus.Items).ToArray();
        foreach(var p in all.Concat(lib.Studies.Archived)){
            var m=p.Meter;
            if(!p.IsVideo&&m==null)continue;
            if(!p.IsVideo||m==null||m.Hardware.Length is <2 or >42||m.Api.Length is <2 or >42||
                (m.Label=="PLAYBACK")!=!m.RenderFps.HasValue||m.RenderFps is <=0||
                (m.Label=="EXPORT")!=lib.Studies.ArchivedId(p.Id)||(m.Label=="PRESENT")!=(p.Opening!=null)||
                (m.FileFps>30)!=(p.Opening!=null))throw new InvalidDataException("Video meter mismatch "+p.Id);
        }
        var films=all.Where(p=>p.IsVideo).ToArray();
        if(films.Any(CaseLibrary.Fresh)&&(films.Length!=60||lib.Studies.Archived.Count(p=>p.Meter!.Label=="EXPORT")!=7||
            films.Count(p=>p.Meter!.Label=="CAPTURE")!=9||films.Count(p=>p.Meter!.Label=="PLAYBACK")!=45||
            films.Count(p=>p.Meter!.FileFps==60)!=5||films.Count(p=>p.Meter!.FileFps==60000d/1001)!=1))
            throw new InvalidDataException("Incomplete meter set");
        Console.WriteLine("PASS video meters / "+films.Length+" videos / explicit timing source / hidden on stills");
    }
}
