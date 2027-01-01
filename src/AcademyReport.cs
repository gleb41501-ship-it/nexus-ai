using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;

internal sealed partial class Academy {
    static string Percent(int n,int total){return total==0?"—":Math.Round(100.0*n/total,1)+"%";}
    internal string Ranking(){
        var valid=Rows.Where(x=>x.Level>0).ToArray();
        var board=Agents().Select(id=>{
            var a=valid.Where(x=>x.Id==id).Reverse().Take(16).ToArray();
            return new {Id=id,Count=a.Length,Score=a.Sum(x=>x.Score),Roles=a.Count(x=>(x.ExamBits&1)>0),Maths=a.Count(x=>(x.ExamBits&2)>0),Level=a.Length==0?1:a.First().Level};
        }).OrderByDescending(x=>x.Count==0?-1:(double)x.Score/x.Count).ThenByDescending(x=>x.Count);
        var b=new StringBuilder("ЭКЗАМЕНЫ БЕЗ ПОДСКАЗОК    /    последние 16 занятий каждого профиля\r\n\r\n");
        b.AppendLine("Агент         Балл      Занятий    По роли   Расчёты   Уровень");
        foreach(var x in board)b.AppendLine(String.Format("{0,-14}{1,-10}{2,-11}{3,-10}{4,-10}{5}",Agent.Name(x.Id),Percent(x.Score,2*x.Count),x.Count,x.Roles+"/"+x.Count,x.Maths+"/"+x.Count,x.Count==0?"—":x.Level.ToString()));
        return b.AppendLine("\r\nСложность и число попыток различаются. Оценки 0.22 исключены.").ToString();
    }
    internal string Report(string session){
        var rows=Rows.Where(x=>x.Session==session&&x.Level>0).ToArray();
        if(rows.Length==0)return "В этом запуске нет завершённых занятий.";
        var b=new StringBuilder();
        b.AppendLine((rows[0].Night?"УТРЕННИЙ ОТЧЁТ":"ОТЧЁТ О ЗАНЯТИИ")+"   /   "+rows[0].Time+" — "+rows.Last().Time);
        int n=rows.Length;
        b.AppendLine("Профилей: "+rows.Select(x=>x.Id).Distinct().Count()+"   ·   Завершено занятий: "+n);
        b.AppendLine("Практика с первой попытки: "+rows.Sum(x=>x.Learn)+"/"+(2*n)+"   ·   Исправлено: "+rows.Sum(x=>x.Recovered)+"/"+rows.Sum(x=>x.Tries));
        b.AppendLine("Экзамен: "+rows.Sum(x=>x.Score)+"/"+(2*n)+"   ·   "+Percent(rows.Sum(x=>x.Score),2*n));
        b.AppendLine("По роли: "+rows.Count(x=>(x.ExamBits&1)>0)+"/"+n+"   ·   Расчёты: "+rows.Count(x=>(x.ExamBits&2)>0)+"/"+n);
        b.AppendLine("\r\nОшибки на экзамене");
        var issues=rows.SelectMany(x=>(x.Errors??"").Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries)).GroupBy(x=>x).OrderByDescending(g=>g.Count()).ToArray();
        if(issues.Length==0)b.AppendLine("Ошибок нет.");
        foreach(var g in issues)b.AppendLine(g.Key+" — "+g.Count());
        b.AppendLine("\r\nАгент         Баллы       Первый → последний    Уровень");
        foreach(var g in rows.GroupBy(x=>x.Id).OrderByDescending(g=>g.Average(x=>x.Score))){
            b.AppendLine(String.Format("{0,-14}{1,-12}{2,-22}{3}",Agent.Name(g.Key),g.Sum(x=>x.Score)+"/"+(2*g.Count()),g.Count()==1?"—":g.First().Score+"/2 → "+g.Last().Score+"/2",g.Last().Level));
        }
        b.AppendLine("\r\nС чего начать следующий разбор");
        foreach(var g in rows.Where(x=>x.Score<2).GroupBy(x=>x.Id)){
            var x=g.Last();
            b.AppendLine(Agent.Name(x.Id)+" · "+((x.ExamBits&1)==0?Role(x.Id,x.Topic,false,0).Tip:Calc(x.Id,x.Pattern,0,false).Tip));
        }
        return b.ToString();
    }
    internal string Latest(bool night){
        var x=Rows.LastOrDefault(r=>r.Level>0&&(!night||r.Night));
        return x==null?"Пока нет завершённых занятий 0.23.":Report(x.Session);
    }
    internal string SaveNight(string session){
        if(!Rows.Any(x=>x.Session==session))return "";
        string target=Path.Combine(Path.GetDirectoryName(file),"morning-"+session+".txt");
        string tmp=target+".tmp";
        File.WriteAllText(tmp,Report(session),Encoding.UTF8);
        if(File.Exists(target))File.Replace(tmp,target,null);else File.Move(tmp,target);
        return target;
    }
    internal void Export(string dest){
        using(var writer=new StreamWriter(dest,false,new UTF8Encoding(false))){
            foreach(int id in Agents())foreach(var q in Practice(id)){
                var messages=new[]{new Turn("system",Instruction(id,q.Op<0,"")),new Turn("user",q.Question),new Turn("assistant",q.Answer)};
                writer.WriteLine(json.Serialize(new {messages=messages}));
            }
        }
    }
}
