using System.Security.Cryptography;
using System.Text.Json;
using System.Diagnostics;
using System.Text;
using Helen.Air;

static class CheckVisuals
{
    static string HashFile(string path)
    {
        using var input=File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(input));
    }
    static void Check(bool ok,string note)
    {
        if(!ok)throw new InvalidDataException(note);
    }
    static byte[] Read(string file)
    {
        var f=new FileInfo(file);
        Check(f.Exists&&f.LinkTarget==null&&f.Length is >0 and <16000000,"Report outside limits");
        return File.ReadAllBytes(file);
    }
    static JsonElement Parse(byte[] content)
    {
        using var doc=JsonDocument.Parse(content);
        return doc.RootElement.Clone();
    }
    static string S(this JsonElement e,string name)=>e.GetProperty(name).GetString()??throw new InvalidDataException(name);
    static int N(this JsonElement e,string name)=>e.GetProperty(name).GetInt32();
    static bool B(this JsonElement e,string name)=>e.GetProperty(name).GetBoolean();
    static (string,int) Key(JsonElement item)=>(item.S("package"),item.N("id"));
    static void Publish(string channel,Proof proof,byte[] content)
    {
        var dir=Path.Combine(channel,"review","proofs");
        Directory.CreateDirectory(dir);
        var path=Path.Combine(dir,proof.Id+".json");
        if(!File.Exists(path)){
            using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
            stream.Write(content);stream.Flush(true);
        }
        Check(File.ReadAllBytes(path).AsSpan().SequenceEqual(content),"Saved evidence mismatch");
        var validated=VisualProof.Load(channel,proof.Id);
        Check(validated==proof,"Roundtrip changed playback attributes");
        Console.WriteLine($"{proof.Id}  {proof.Label}  {proof.Date:yyyy-MM-dd}  {proof.Seconds}s");
    }
    static void Probe(string path,int frames)
    {
        var psi=new ProcessStartInfo("ffprobe"){RedirectStandardOutput=true,CreateNoWindow=true,UseShellExecute=false};
        foreach(var arg in new[]{"-v","error","-show_entries","stream=codec_type,codec_name,width,height,avg_frame_rate,nb_frames,pix_fmt,duration","-of","json",path})
            psi.ArgumentList.Add(arg);
        using var process=Process.Start(psi)??throw new InvalidOperationException();
        var result=process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Check(process.ExitCode==0,"Camera file probe failed");
        var video=Parse(Encoding.UTF8.GetBytes(result)).GetProperty("streams").EnumerateArray().Single();
        Check(video.S("codec_type")=="video"&&video.S("codec_name")=="h264"&&video.N("width")==2560&&video.N("height")==1440&&
            video.S("pix_fmt")=="yuv420p"&&video.S("avg_frame_rate")=="30/1"&&int.Parse(video.S("nb_frames"))==frames&&
            decimal.Parse(video.S("duration"),System.Globalization.CultureInfo.InvariantCulture)==frames/30,"Unknown video or audio track");
    }
    public static void Cameras(string dir,string channel)
    {
        foreach(var film in VisualProof.Archive)
        {
            bool orbit=film.Length==30;
            var folder=Path.Combine(dir,orbit?"05-orbita-video":"07-visita-video");
            var video=orbit?"prologo-editor-orbita360-1440p.mp4":"prologo-editor-visita-1440p.mp4";
            var manifest=Read(Path.Combine(folder,"video-complete.json"));
            var log=Read(Path.Combine(folder,"editor-stats.jsonl"));
            var archive=Read(Path.Combine(folder,"archive",video+".json"));
            var r=Parse(manifest);var a=Parse(archive);
            Check(r.S("source")=="unchanged-production-editor-MainForm-own-DX11-surface"&&r.S("audio")=="none"&&!r.B("streaming")&&
                r.B("sameResidentMeshReferences")&&r.N("residentMeshes")==5195&&r.N("fileFps")==30&&r.N("width")==2560&&r.N("height")==1440&&
                r.GetProperty("editorStats").B("statsVisible")&&r.S("sceneSha256")==VisualProof.Scene&&
                r.S("editorStatsHistorySha256")==TableProof.Sha(log)&&TableProof.Sha(log)==film.Stats&&r.S("mediaSha256")==film.Media,
                "Unverified editor session");
            Check(r.GetProperty("cutFrames").EnumerateArray().Select(n=>n.GetInt32()).SequenceEqual(orbit?Array.Empty<int>():new[]{270,480,780,1050,1350}),
                "Unexpected cut points");
            Check(a.S("key")=="windows/"+film.File&&a.S("sha256")==film.Media&&a.GetProperty("paths").GetArrayLength()==3&&
                a.S("linux").StartsWith(film.Media+"  ",StringComparison.Ordinal)&&
                a.S("summary")=="Footage: 1 MP4, 0 PNG. SHA-256 OK: Linux 1, PC 1, Drive 1, S: 1.","Missing archive receipt");
            Check(HashFile(Path.Combine(folder,video))==film.Media,"Unexpected native video");
            VisualProof.CheckFilm(channel,film);
            Probe(VisualProof.PathFor(channel,film),r.N("frames"));
            DateTimeOffset first=default,prev=default;
            int last=-1;
            foreach(var line in Encoding.UTF8.GetString(log).TrimStart('\uFEFF').Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)){
                var sample=Parse(Encoding.UTF8.GetBytes(line));
                var at=sample.GetProperty("observedUtc").GetDateTimeOffset();
                int frame=sample.N("frame");
                if(last<0){Check(frame==0,"Missing first frame stamp");first=at;}
                Check(frame>last&&frame<r.N("frames")&&at>=prev&&sample.GetProperty("editorStats").B("statsVisible"),"Incomplete frame log");
                last=frame;prev=at;
            }
            double wall=r.GetProperty("measuredRenderWallSeconds").GetDouble();
            Check(last>=r.N("frames")-20&&prev<=a.GetProperty("checkedUtc").GetDateTimeOffset()&&Math.Abs((prev-first).TotalSeconds-wall)<8,
                "Editor clocks disagree");
            var full=new CameraReceipt(first,film.Media,film.Stats,VisualProof.Scene,TableProof.Sha(manifest),TableProof.Sha(archive),
                r.N("frames"),r.N("encodedSeconds"),wall,r.N("residentMeshes"),0,film.Length);
            foreach(var shot in orbit?new[]{full}:new[]{full,full with{Start=9,Seconds=30}}){
                var bytes=JsonSerializer.SerializeToUtf8Bytes(shot,TableProof.Strict);
                var proof=VisualProof.Camera(VisualProof.Name("camera",first,bytes),bytes);
                Publish(channel,proof,bytes);
            }
        }
    }
    static string TexturePath(string root,string supplied,string asset,string digest)
    {
        Check(Library.Digest(digest),"Invalid texture SHA");
        var previous=Path.GetFullPath(Path.Combine(root,"prologo-verificado-580","hele",digest+".texture"));
        var current=Path.GetFullPath(Path.Combine(root,"prologo-verificado-584","hele-new",asset));
        var absolute=Path.GetFullPath(supplied);
        Check(absolute==previous || absolute==current,"Texture not in the two original archives");
        for(var dir=new FileInfo(absolute).Directory;dir!=null;dir=dir.Parent)
            Check(dir.LinkTarget==null,"Linked archive directory");
        var f=new FileInfo(absolute);
        Check(f.Exists && f.LinkTarget==null && f.Length is >100 and <=140000000,"Texture outside audit limits");
        return f.FullName;
    }
    static void Match(JsonElement sample,JsonElement row)
    {
        Check(sample.N("width")==row.N("width")&&sample.N("height")==row.N("height")&&
            sample.S("rgbaSha256")==row.S("rgbaSha256"),"Pixel report and conversion disagree");
    }
#if HAS_ENGINE
    static void CheckPixels(string file,JsonElement row)
    {
        var data=File.ReadAllBytes(file);
        Check(data.Length==row.N("bytes")&&TableProof.Sha(data)==row.S("historicalHeleSha256"),"Historical HELE changed");
        using var image=helengine.files.AssetSerializer.DeserializeFromBytes(data) as helengine.TextureAsset
            ??throw new InvalidDataException("HELE is not a texture");
        Check(image.Id==row.S("assetId")&&image.Width==row.N("width")&&image.Height==row.N("height")&&
            image.ColorFormat==helengine.TextureAssetColorFormat.Rgba32&&image.AlphaPrecision==helengine.TextureAssetAlphaPrecision.A8&&
            image.Colors.LongLength==4L*image.Width*image.Height && TableProof.Sha(image.Colors)==row.S("rgbaSha256"),
            "HELE identity or RGBA changed");
    }
#endif
    public static void Textures(string pixels,string conversion,string channel)
    {
#if !HAS_ENGINE
        throw new NotSupportedException("Build Evidence with -p:EngineRoot pointing to the official local engine for texture checks");
#else
        var project=Path.GetFullPath(Path.Combine(channel,"..","engrenagens","output","mundo","materiais"));
        var pixelBytes=Read(pixels);var convertedBytes=Read(conversion);
        var previous=Parse(pixelBytes);var r=Parse(convertedBytes);
        Check(r.N("version")==1&&r.B("passed")&&r.N("failures")==0&&r.N("textureFilesWritten")==0&&
            r.S("pixelReportSha256")==TableProof.Sha(pixelBytes)&&previous.N("version")==1&&previous.B("passed")&&
            previous.N("divergentSourceTextures")==0,"Missing or mismatched comparison");
        var original=previous.GetProperty("bindings").EnumerateArray().ToDictionary(Key);
        var results=previous.GetProperty("results").EnumerateArray().ToDictionary(Key);
        var materials=new HashSet<string>(StringComparer.Ordinal);
        var verified=new List<TextureSample>();
        Check(original.Count==r.N("textures")&&results.Count==original.Count&&original.Count==previous.N("uniqueHele")&&
            original.Count==previous.N("uniqueSourceTextures")&&original.Count==previous.N("matchedSourceTextures")&&
            original.Count==r.GetProperty("results").GetArrayLength(),"Missing historical texture");
        foreach(var row in r.GetProperty("results").EnumerateArray()){
            var key=Key(row);var (package,id)=key;
            if(!original.Remove(key,out var item)||!results.Remove(key,out var result))throw new InvalidDataException("Missing source binding");
            string asset="rooms/route/p"+TableProof.Sha(Encoding.UTF8.GetBytes(package))+"/textures/t"+id+".texture";
            Check(id>0&&row.S("status")=="match"&&result.S("status")=="match"&&row.B("binaryIdentical")&&row.S("assetId")==asset&&
                item.S("heleId")==asset&&result.N("selectedMip")==row.N("selectedMip")&&Library.Digest(row.S("packageSha256"))&&
                Library.Digest(row.S("exportSha256"))&&Library.Digest(row.S("bulkSha256"))&&
                row.S("heleSha256")==row.S("historicalHeleSha256"),"Invalid package / export identity");
            Match(item.GetProperty("expected"),row);
            Match(result.GetProperty("actual"),row);Match(result.GetProperty("expected"),row);
            int refs=0;
            foreach(var m in item.GetProperty("materials").EnumerateArray()){
                Check(m.GetString() is {Length:>0} label&&materials.Add(label),"Duplicate reference");refs++;
            }
            Check(refs==row.N("materialReferences"),"Material bindings mismatch");
            var path=TexturePath(project,item.S("hele"),asset,row.S("historicalHeleSha256"));
            CheckPixels(path,row);
            verified.Add(new(row.S("packageSha256"),id,row.N("selectedMip"),row.N("width"),row.N("height"),row.S("rgbaSha256"),
                row.S("historicalHeleSha256"),row.S("heleSha256"),refs,row.N("bytes")));
            if(verified.Count%100==0)Console.WriteLine($"Read {verified.Count} original HELE files, bytes and pixels verified");
        }
        Check(original.Count==0&&results.Count==0&&materials.Count==previous.N("materialReferences")&&
            materials.Count==previous.N("matchedMaterialReferences"),"Unmatched references");
        var proof=new TextureReceipt(DateTimeOffset.UtcNow,TableProof.Sha(convertedBytes),TableProof.Sha(pixelBytes),
            r.S("ue3ApiAssemblySha256"),r.S("heleSerializerAssemblySha256"),r.N("textures"),r.N("pixelMatches"),r.N("binaryIdentical"),
            r.N("matchedMaterialReferences"),r.GetProperty("generatedHeleBytes").GetInt64(),r.N("textureFilesWritten"),verified.ToArray());
        var bytes=JsonSerializer.SerializeToUtf8Bytes(proof,TableProof.Strict);
        var output=VisualProof.Textures(VisualProof.Name("texture",proof.Checked,bytes),bytes);
        Console.WriteLine(output.Conversion);
        Console.WriteLine("Independent HELE reader SHA-256 "+HashFile(typeof(helengine.files.AssetSerializer).Assembly.Location));
        Publish(channel,output,bytes);
#endif
    }
}