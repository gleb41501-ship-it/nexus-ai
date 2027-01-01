using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;

internal sealed partial class Dispatch {
    internal string LabRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NexusAI-Community","Lab");
    static string Block(string text){
        var m=Regex.Match(text,@"(?s)\x60{3}(?:python|py|json)?\s*\n(.*?)\x60{3}",RegexOptions.IgnoreCase);
        return (m.Success?m.Groups[1].Value:text).Trim();
    }
    static string Enc(string s){return "base64.b64decode('"+Convert.ToBase64String(Encoding.UTF8.GetBytes(s))+"').decode('utf8')";}
    internal static string Verify(string code,string vectors,CancellationToken stop){
        stop.ThrowIfCancellationRequested();
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var exe=new[]{@"Python\pythoncore-3.12-64\python.exe",@"Programs\Python\Python312\python.exe",@"Python\pythoncore-3.13-64\python.exe",@"Programs\Python\Python313\python.exe"}.Select(x=>Path.Combine(local,x)).FirstOrDefault(File.Exists);
        if(exe==null)throw new InvalidDataException("Для проверки нужен локальный Python 3.12 или 3.13. Запуска не было.");
        string script;
        using(var reader=new StreamReader(typeof(Dispatch).Assembly.GetManifestResourceStream("checker.py")))script=reader.ReadToEnd();
        var info=new ProcessStartInfo(exe,"-I -S -B -X utf8 -"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
        using(var p=Process.Start(info)){
            var output=p.StandardOutput.ReadToEndAsync();
            var err=p.StandardError.ReadToEndAsync();
            using(stop.Register(()=>{try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}})){
                var input=Encoding.UTF8.GetBytes(script+"\nrun("+Enc(code)+","+Enc(vectors)+")\n");
                var write=p.StandardInput.BaseStream.WriteAsync(input,0,input.Length);
                if(!write.Wait(3000)){p.Kill();throw new InvalidDataException("Таймаут передачи кода.");}
                p.StandardInput.Close();
                if(!p.WaitForExit(5000)){p.Kill();throw new InvalidDataException("Таймаут проверки.");}
                stop.ThrowIfCancellationRequested();
                if(p.ExitCode!=0||err.Result.Length>0)throw new InvalidDataException("Сбой Python. Результат не подтверждён. "+Job.Clip(err.Result,180));
                return output.Result.Replace("\r","").Trim();
            }
        }
    }
    async Task<string> AskLab(Job j,int id,string stage,string rule,string data,CancellationToken stop){
        j.Stage=stage;j.ActiveAgent=id;
        Status=Agent.Name(id)+" · "+Title(stage);Changed(j,false);
        var reply=await GenerateChecked(new List<Turn>{new Turn("system","Ты "+Agent.Name(id)+". "+rule+" Не заявляй о запуске тестов."),new Turn("user",data)},900,stop);
        stop.ThrowIfCancellationRequested();return (id==1||id==12)&&ClaimsRun(reply)?"Модель не предоставила проверяемых данных.":reply.Trim();
    }
    internal bool EnableCalculatorLab=Environment.GetEnvironmentVariable("NEXUS_ENABLE_LAB")=="1";
    async Task CalculatorLab(Job j,CancellationToken stop){
        if(!EnableCalculatorLab){
            Save(j,"NEXUS","В Community запуск Python отключён. См. SECURITY.md.","note");
            return;
        }
        string path=Path.Combine(LabRoot,j.Id);
        Directory.CreateDirectory(path);
        string contract="Python. Три функции percent(base, rate), sqrt(x), solve(a, b) для ax+b=0. Для x<0 и a=0 нужен ValueError. При a=b=0 решений бесконечно, при a=0 и b!=0 решений нет.";
        Save(j,"NEXUS","ATLAS и SIGMA — условия. FORGE — код. VECTOR — тесты. ARGUS — ревью. Папка "+path,"brief");
        string plan=await AskLab(j,1,"design","Предложи краткую архитектуру в пределах контракта.",j.Question+"\n"+contract,stop);
        Save(j,"ATLAS",contract+"\nПлан модели\n"+Job.Clip(plan,350),"design");
        string sigma=await AskLab(j,12,"design","Кратко опиши граничные случаи и формулы.",contract+"\n"+j.Question,stop);
        Save(j,"SIGMA","Предложение модели\n"+Job.Clip(sigma,450),"design");
        string feedback="",vectors="",summary="",source="";
        bool ok=false;
        for(int i=1;i<=2;i++){
            string code=Block(await AskLab(j,2,"write","Только код Python без пояснений. "+contract+" Разрешены import math, def, return, if, else, raise ValueError(), math.sqrt, сравнения и + - * /. Без класса, аннотаций, docstring, присваиваний и примеров.",j.Question+"\n"+Job.Clip(plan,350)+"\n"+Job.Clip(sigma,400)+feedback,stop));
            Save(j,"FORGE","Попытка "+i+". Получено символов кода — "+code.Length+".","write");
            if(i==1)vectors=Block(await AskLab(j,3,"testplan","Предложи до пяти дополнительных входов. Только массив JSON вида [[\"percent\",80,5],[\"sqrt\",2],[\"solve\",4,7]]. Без ответов.",contract,stop));
            j.ActiveAgent=3;j.Stage="testplan";Status="VECTOR · Запуск Python";Changed(j,false);
            router.EnsureCore();
            string raw=await Task.Run(()=>Verify(code,vectors,stop));
            stop.ThrowIfCancellationRequested();
            string[] parts=raw.Split(new[]{"\n---SOURCE---\n"},StringSplitOptions.None);
            summary=parts[0];source=parts.Length==2?parts[1]:"";
            var lines=summary.Split('\n');
            bool pass=lines[0]=="PASS"&&lines.Length>=11&&lines.Skip(1).All(x=>x.StartsWith("OK "))&&source.Length>0;
            File.WriteAllText(Path.Combine(path,"report-"+i+".txt"),summary);
            if(source.Length>0)File.WriteAllText(Path.Combine(path,"attempt"+i+".py"),source);
            Save(j,"VECTOR",summary,"testplan");
            if(pass){
                string review=await AskLab(j,4,"review","Проверь код по задаче и контракту. Первая строка строго PASS или FIX. Не пересказывай результаты тестов. Затем кратко замечания.",j.Question+"\n"+contract+"\n"+source+"\n"+summary,stop);
                ok=!ClaimsRun(review)&&Verdict(review)=="pass"&&!review.Contains("[Ответ прерван");
                Save(j,"ARGUS",ok?"Ревью принято.":"Ревью не пройдено.","review");
                if(ok&&(!router.Active||router.Call("lab_gate passed pass "+(i==1?"first":"last"))=="publish"))break;
                ok=false;
                feedback="\nРецензия: "+Job.Clip(review,350);
            }else feedback="\nPython: "+Job.Clip(summary,900);
            feedback+="\nИсправь предыдущий код:\n"+Job.Clip(code,1700);
            if(router.Active&&router.Call("lab_gate "+(pass?"passed fix ":"failed unknown ")+(i==1?"first":"last"))!="retry")break;
            if(i==1)Save(j,"NEXUS","Возвращаю FORGE на исправление.","note");
        }
        stop.ThrowIfCancellationRequested();
        string result=ok?"Проверено в Python. Успешных тестов — "+(summary.Split('\n').Length-1)+".":"Черновик. Проверка или ревью не пройдены.";
        router.EnsureCore();
        if(ok)File.WriteAllText(Path.Combine(path,"calculator.py"),source+"\n");
        File.WriteAllText(Path.Combine(path,"result.txt"),j.Question+"\n"+result+"\n"+summary);
        Save(j,"MEMORY","Результат сохранён в "+path,"record");
        j.Outcome=ok?"проверено":"нужна проверка";
        Save(j,"NEXUS",result+"\n"+path+(ok?"\n\n"+source:""),ok?"report":"draft");
    }
}
