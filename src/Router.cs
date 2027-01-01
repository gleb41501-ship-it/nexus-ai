using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading.Tasks;

// Keep the managed policy as an independent safety check for the pilot.
internal sealed class Router {
    readonly string executable;
    public bool Required;
    public void EnsureCore(){if(Required&&!Active)throw new InvalidDataException("Ядро Blood недоступно. Работа остановлена. Перезапусти NEXUS.");}
    public bool Active { get; private set; }
    public string Name { get { return Active ? "Blood 0.0.28" : "C#"; } }
    public bool Fallback { get; private set; }
    public Router(string path, bool optIn) {
        executable = path;
        if (!optIn) return;
        try {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create()) {
                string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                Active = String.Equals(hash, File.ReadAllText(path + ".sha256").Trim(), StringComparison.OrdinalIgnoreCase);
            }
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
        Fallback = !Active;
    }
    public static string Reference(string stage, string verdict, string attempt) {
        if (attempt != "first" && attempt != "last") return "invalid";
        if (stage == "review") {
            if (verdict == "fix" && attempt == "first") return "write";
            return verdict == "pass" || verdict == "fix" || verdict == "unknown" ? "record" : "invalid";
        }
        if (verdict != "none") return "invalid";
        switch(stage) {
            case "start": return "brief";
            case "brief": return "design";
            case "design": return "write";
            case "write": return "testplan";
            case "testplan": return "review";
            case "record": return "report";
            case "report": return "done";
            default: return "invalid";
        }
    }
    public int NativeCalls {get; private set;}
    public void Disable(){Active=false; Fallback=true;}
    public string Call(string args,string payload=null) {
        if(!Active)return null;
        try {
            var utf=new UTF8Encoding(false,true);
            var info=new ProcessStartInfo(executable,args) {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,StandardOutputEncoding=utf
            };
            using(var p=Process.Start(info)){
                var result=p.StandardOutput.ReadToEndAsync();
                var bytes=utf.GetBytes(payload??"");
                var write=Task.Run(async ()=>{
                    using(var s=p.StandardInput.BaseStream) {
                        if(bytes.Length>0)await s.WriteAsync(bytes,0,bytes.Length);
                    }
                });
                if(!p.WaitForExit(3500)){
                    try{p.Kill();}catch(InvalidOperationException){}
                    throw new TimeoutException();
                }
                write.GetAwaiter().GetResult();
                string answer=result.GetAwaiter().GetResult().Replace("\r\n","\n").TrimEnd('\n','\r');
                if(p.ExitCode!=0 || answer=="" || answer=="invalid")throw new InvalidDataException();
                NativeCalls++;
                return answer;
            }
        } catch(Exception){Disable();return null;}
    }
    public void LoadProfiles(){
        if(!Active)return;
        var rows=Call("registry");
        if(rows==null || !Agent.Install(rows))Disable();
    }
    public static string Run(string path, string stage, string verdict, string attempt) {
        var info = new ProcessStartInfo(path, stage+" "+verdict+" "+attempt) {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true
        };
        using (var p = Process.Start(info)) {
            if (!p.WaitForExit(3000)) {
                try { p.Kill(); } catch(InvalidOperationException) {}
                throw new TimeoutException("Время ожидания маршрута истекло.");
            }
            if (p.ExitCode != 0) throw new InvalidDataException("Сбой маршрутизатора.");
            return p.StandardOutput.ReadToEnd().Trim();
        }
    }
    public async Task<string> Next(string stage, string verdict, bool revision) {
        string attempt = revision ? "last" : "first";
        string expected = Reference(stage, verdict, attempt);
        if (expected == "invalid") throw new InvalidDataException("Недопустимый этап.");
        if (Active) {
            try {
                string result = await Task.Run(() => Run(executable, stage, verdict, attempt));
                if (result == expected) return result;
            } catch (Exception) { /* Fall back to the checked local route. */ }
            Active=false; Fallback=true;
        }
        return expected;
    }
}
