using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

internal sealed partial class Academy {
    internal int NextLevel(Result[] previous){
        if(previous.Length==0)return 1;
        var last=previous.Last();
        if(previous.Length<2||previous[previous.Length-2].Level!=last.Level)return last.Level;
        string mode=router.Call("debate level",previous[previous.Length-2].Score.ToString()+last.Score);
        router.EnsureCore();
        return Math.Min(3,Math.Max(1,last.Level+(mode=="up"?1:mode=="down"?-1:0)));
    }
    internal string Diagnose(Quiz q,string response,string grade){
        if(grade=="format"||grade=="malformed")return "Формат";
        if(q.Op<0)return "Выбор решения";
        if(q.Op!=0)return "Расчёт в несколько действий";
        var type=router.Call("debate diagnosis",String.Join("|",new object[]{response,q.Answer,q.A+q.B,q.A,q.B}));
        router.EnsureCore();
        if(type=="sum")return "Сложение вместо умножения";
        if(type=="operand")return "Повтор исходного числа";
        return "Неверный результат";
    }
    internal static string Instruction(int id,bool role,string hint){
        return "Ты "+Agent.Name(id)+", "+Agent.Role(id)+". "+(role?"Выбери один вариант. Верни только номер варианта.":"Вычисли ответ. Верни только целое число.")+" Без пояснений."+(hint==""?"":"\n"+hint);
    }
    async Task<bool> Ask(Result row,Quiz q,string phase,string hint,CancellationToken stop){
        stop.ThrowIfCancellationRequested();router.EnsureCore();
        var input=new List<Turn>{new Turn("system",Instruction(row.Id,q.Op<0,hint)),new Turn("user",q.Question)};
        var text=(await model.Generate(input,64,stop)).Trim();
        stop.ThrowIfCancellationRequested();
        string grade=router.Call("debate grade",q.Answer+"\u001e"+text);
        if(grade!="pass"&&grade!="miss"&&grade!="format"&&grade!="malformed")throw new InvalidDataException("Нет оценки Blood.");
        bool ok=grade=="pass";
        string error=ok?"Верно":Diagnose(q,text,grade);
        if(!ok&&phase=="Экзамен")row.Errors+=error+"|";
        row.Details+=phase+"   ·   "+error+"\r\n"+q.Question.Replace("\n","\r\n")+"\r\nОтвет: "+Job.Clip(text,70)+"   /   Эталон: "+q.Answer+"\r\n"+(ok?"":q.Tip+"\r\n")+"\r\n";
        return ok;
    }
    public async Task Study(int id,CancellationToken stop,Action<string> progress,string session=null,bool night=false){
        if(Problem!=""||!Agent.Enabled(id))throw new InvalidDataException("Проверь журнал Академии и профиль.");
        var past=Rows.Where(x=>x.Id==id&&x.Level>0).ToArray();
        int level=NextLevel(past),number=past.Length==0?0:past.Last().Number+1;
        int topic=number%3,op=2*(level-1)+past.Count(x=>x.Level==level)%2;
        var row=new Result{Id=id,Number=number,Level=level,Topic=topic,Pattern=op,Variant=past.Count(x=>x.Pattern==op)%12,Session=session??Guid.NewGuid().ToString("N"),Night=night,Time=DateTime.Now.ToString("dd.MM.yyyy HH:mm"),Details="",Errors=""};
        string hints=Tips(id);
        for(int k=0;k<4;k++){
            bool exam=k>=2,role=k%2==0;
            string phase=exam?"Экзамен":"Практика";
            string prefix=Agent.Name(id)+"   ·   Уровень "+level+"   ·   ";
            progress(prefix+phase+" "+(k%2+1)+"/2");
            var q=role?Role(id,topic,exam,randomSeed()):Calc(id,op,row.Variant,exam);
            bool ok=await Ask(row,q,phase,exam?"":hints,stop);
            if(ok&&exam){row.Score++;row.ExamBits|=role?1:2;}
            if(ok&&!exam)row.Learn++;
            if(!ok){
                row.Miss|=role?1:2;
                if(!exam){
                    progress(prefix+"Работа над ошибкой");
                    row.Tries++;
                    var retry=role?Role(id,topic,false,randomSeed()):Calc(id,op,(row.Variant+5)%12,false);
                    if(await Ask(row,retry,"Повтор",q.Tip+" Ответь только цифрами.",stop))row.Recovered++;
                }
            }
        }
        stop.ThrowIfCancellationRequested();Commit(row);
    }
    readonly Random rng=new Random();
    int randomSeed(){return rng.Next(2);}
}
