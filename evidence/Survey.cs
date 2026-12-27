using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Helen.Air;

static class Survey
{
    // Only the child process decodes packages. Keep the previous limit reproducible in the private receipts.
    static int heapMiB=1536;
    static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
    static string Hash(string path){
        using var input=File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(input));
    }
    internal static (int Status,string Output) Invoke(string cli,params string[] command){
        var info=new ProcessStartInfo("dotnet"){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true};
        info.ArgumentList.Add(cli);
        foreach(string arg in command)info.ArgumentList.Add(arg);
        info.Environment["DOTNET_PROCESSOR_COUNT"]="1";
        info.Environment["DOTNET_GCHeapHardLimit"]="0x"+((long)heapMiB*1024*1024).ToString("X");
        using var job=Process.Start(info)??throw new InvalidOperationException("Harness unavailable");
        var response=job.StandardOutput.ReadToEnd();job.WaitForExit();
        Check(job.ExitCode is 0 or 2,"Unexpected harness result "+job.ExitCode);
        return(job.ExitCode,response.Trim());
    }
    public static void Run(string installs,string harness,string head,int memoryMiB=1536){
        Check(memoryMiB is >=256 and <=2048,"Heap limit outside tested range");
        heapMiB=memoryMiB;
        var output=Path.GetDirectoryName(Path.GetFullPath(installs))!;
        Check(head.Length==40&&head.All(char.IsAsciiHexDigit),"Use an exact source commit");
        var cli=Path.Combine(harness,"ue3-harness.dll");
        var reader=Path.Combine(harness,"Unreal3.dll");
        string appSha256=Hash(cli),librarySha256=Hash(reader);
        using var ledger=JsonDocument.Parse(File.ReadAllBytes(installs));
        var data=ledger.RootElement;
        Check(data.GetProperty("query").GetString()=="steam"&&data.GetProperty("complete").GetBoolean()&&
            data.GetProperty("errors").GetInt32()==0,"Manifest check failed");
        var matches=data.GetProperty("matches").EnumerateArray().ToArray();
        string appList=string.Join(",",matches.Select(x=>Target.ById(x.GetProperty("appId").GetInt32()).SteamId));
        var second=Path.Combine(output,"independent-installs.json");
        Check(!File.Exists(second),"Use a new survey directory");
        var check=Invoke(cli,"steam","--app",appList,"--limite","1","--saida",second);
        Check(check.Status==0&&Hash(second)==Hash(installs),"Steam source selection changed");
        foreach(var item in matches){
            var game=Target.ById(item.GetProperty("appId").GetInt32());
            Check(item.GetProperty("ready").GetBoolean()&&item.GetProperty("present").GetBoolean()&&
                item.GetProperty("name").GetString()==game.Name,"Unverified title or installation");
            string root=Path.GetFullPath(Path.Combine(item.GetProperty("path").GetString()!,game.Packages));
            foreach(var ext in game.Extensions){
                string prefix=Path.Combine(output,game.Key+"-"+ext);
                string report=prefix+".json",receipt=prefix+".receipt.json";
                Check(!File.Exists(report)&&!File.Exists(receipt),"Choose a fresh audit directory");
                var args=new List<string>{"conferir","--raiz",root,"--arquivo","*."+ext,"--saida",report,"--limite","1"};
                if(ext=="xxx")args.AddRange(["--lzo","*.xxx"]);
                var start=DateTimeOffset.UtcNow;
                var (status,_)=Invoke(cli,args.ToArray());
                var finish=DateTimeOffset.UtcNow;
                var (summaryStatus,totals)=Invoke(cli,"resumo","--relatorio",report);
                Check(summaryStatus==status && Hash(cli)==appSha256 && Hash(reader)==librarySha256,"Report or binary changed");
                using var result=JsonDocument.Parse(totals);
                var summary=result.RootElement;
                var body=new{id=game.Key,app=game.SteamId,ext,command=args,start,finish,status,heapMiB,sourceHead=head,
                    appSha256,librarySha256,reportSha256=Hash(report),summary};
                using var file=new FileStream(receipt,FileMode.CreateNew,FileAccess.Write);
                JsonSerializer.Serialize(file,body);file.Flush(true);
                Console.WriteLine($"{game.Key} .{ext} tables={summary.GetProperty("valid")}/{summary.GetProperty("examined")} diagnostics={summary.GetProperty("errors")} memory={summary.GetProperty("memoryFailures")}");
            }
        }
    }
}