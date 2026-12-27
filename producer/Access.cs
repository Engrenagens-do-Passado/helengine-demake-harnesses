using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Helen;
public sealed class Access(string root)
{
    public const string CookieName = "HelenReview";
    static string Hash(string x) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(x)));
    readonly object gate = new();
    readonly Queue<DateTimeOffset> recent = new();
    readonly Dictionary<string, Queue<DateTimeOffset>> attempts = new();
    string Invites => Directory.CreateDirectory(Path.Combine(root,"access","invitations")).FullName;
    string Sessions => Directory.CreateDirectory(Path.Combine(root,"access","sessions")).FullName;

    // Pairing is a local operator command. Neither the code nor the QR is served by the network API.
    public string Issue()
    {
        string code=RandomNumberGenerator.GetInt32(1_000_000_000).ToString("D9");
        string file=Path.Combine(Invites,Hash(code));
        using var fs=new FileStream(file, FileMode.CreateNew, FileAccess.Write,FileShare.None);
        fs.Write("pair"u8);
        return code;
    }
    public static string PairingPage(string code,string origin,bool tail)
    {
        string link=origin+"/#"+code;
        var psi=new ProcessStartInfo("/usr/bin/qrencode")
        {
            UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardInput=true,
            ArgumentList={"-s","9","-m","4","-l","M","-t","PNG","-o","-"}
        };
        using var qr=Process.Start(psi)!;
        qr.StandardInput.Write(link);
        qr.StandardInput.Close();
        using var bytes=new MemoryStream();
        qr.StandardOutput.BaseStream.CopyTo(bytes);
        qr.WaitForExit();
        if (qr.ExitCode!=0 || bytes.Length<100) throw new IOException("QR unavailable");
        return $$"""
<!doctype html><html lang="pt-BR"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="referrer" content="no-referrer"><title>Helen of Code • Parear celular</title>
<style>body{background:#1a102a;color:#fff7e4;font:18px/1.45 system-ui;margin:0}main{max-width:510px;margin:5vh auto;text-align:center;padding:20px}b,a{color:#dcff66}img{display:block;margin:24px auto;width:min(310px,94%);image-rendering:pixelated}strong{display:block;letter-spacing:.09em;font-size:32px}small{display:block;color:#f4cde8;margin:24px 0}</style>
<main><b>HELEN OF CODE</b><h1>Revisão no celular</h1>
<p>{{(tail?"Ative a Tailscale no celular. Este convite funciona somente pelo endereço da Tailscale.":"No Wi-Fi de casa, aponte a câmera do celular para este código e abra o endereço.")}}</p>
<img src="data:image/png;base64,{{Convert.ToBase64String(bytes.ToArray())}}" alt="QR para o celular">
<p>Se preferir, abra <a href="{{origin}}/" rel="noreferrer">{{origin}}</a> no celular e digite</p>
<strong>{{code[..3]}} {{code[3..6]}} {{code[6..]}}</strong>
<small>Um único uso, até {{DateTimeOffset.UtcNow.AddHours(24):dd/MM/yyyy HH:mm}} UTC. Guarde esta tela em privado. Depois de entrar, salve o endereço sem o código nos favoritos.</small>
</main></html>
""";
    }
    public bool Session(HttpContext ctx)
    {
        string id=ctx.Request.Cookies[CookieName] ?? "";
        if(id.Length!=64||!id.All(char.IsAsciiHexDigit))return false;
        var file=Path.Combine(Sessions,Hash(id));
        return File.Exists(file) && File.GetLastWriteTimeUtc(file).AddDays(30)>DateTime.UtcNow;
    }
    public void Disconnect(HttpContext ctx)
    {
        if(Session(ctx))
        {
            var name=Path.Combine(Sessions,Hash(ctx.Request.Cookies[CookieName]!));
            lock(gate) if(File.Exists(name)) File.Move(name,name+".closed");
        }
        ctx.Response.Cookies.Delete(CookieName,new CookieOptions{Path="/api", SameSite=SameSiteMode.Strict});
    }
    public int Pair(HttpContext ctx, string? code)
    {
        lock(gate)
        {
            var ip=ctx.Connection.RemoteIpAddress!.ToString();
            var now=DateTimeOffset.UtcNow;
            if(!attempts.TryGetValue(ip,out var local))attempts[ip]=local=new();
            foreach(var q in new[]{recent, local})while(q.Count>0&&q.Peek()<now.AddMinutes(-5))q.Dequeue();
            if(local.Count>=8 || recent.Count>=32)return 429;
            if(code?.Length!=9||!code.All(char.IsAsciiDigit))return 400;
            var file=Path.Combine(Invites,Hash(code));
            if (!File.Exists(file)||File.GetLastWriteTimeUtc(file).AddHours(24)<DateTime.UtcNow)
            {
                local.Enqueue(now);recent.Enqueue(now);
                return 401;
            }
            File.Move(file,file+".used");
            string id=Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            using(var session=new FileStream(Path.Combine(Sessions,Hash(id)),FileMode.CreateNew,FileAccess.Write,FileShare.None))
                session.Write("session"u8);
            ctx.Response.Cookies.Append(CookieName,id,new CookieOptions{
                HttpOnly=true,SameSite=SameSiteMode.Strict,Path="/api",MaxAge=TimeSpan.FromDays(30),IsEssential=true
            });
            return 204;
        }
    }
}