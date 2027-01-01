using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;

internal sealed partial class Dispatch {
    async Task<bool> Project(Job j,CancellationToken stop){
        if(j.Speaker!=6||j.Room==16)return false;
        var last=history.Read(j.Room).LastOrDefault(e=>e.ProjectState!=null);
        if(last==null&&!j.Question.StartsWith("/"))return false;
        string state=last==null?"none":last.ProjectState;
        if(!new[]{"none","spec","pause","ready"}.Contains(state))throw new InvalidDataException("Состояние проекта повреждено.");
        var fields=new[]{j.Question.ToLowerInvariant(),j.Question,last==null?"":last.Requirements??"",last==null?"":last.WorkPlan??"",""};
        if(!router.Active&&last==null&&fields[0].StartsWith("/лично "))return false;
        for(int i=0;i<2;i++){
            string data=String.Join("\u001e",fields.Select(x=>x.Replace('\u001e',' ')));
            var command=await Task.Run(()=>router.Call("session "+state,data));
            stop.ThrowIfCancellationRequested();
            if(command=="ordinary")return false;
            var res=(command??"").Split('\u001e');
            if(res.Length!=5)throw new InvalidDataException("Режим проекта требует работающего ядра Blood.");
            if(res[0]=="ask"||res[0]=="run"){
                try{j.Facts=FindFacts(ReadBook(history.BookPath),res[2]+" "+res[4]);}
                catch(InvalidDataException){j.Facts="";}
            }
            if(res[0]=="ask"){
                j.Stage="project"; j.ActiveAgent=1;Status="ATLAS · Готовлю план";Changed(j,false);
                var turns=new List<Turn>{new Turn("system",res[4]),new Turn("user",res[2])};
                fields[4]=(await GenerateChecked(turns,650,stop)).Replace("\r","").Trim();
                stop.ThrowIfCancellationRequested();
                continue;
            }
            if(res[0]=="note"){Save(j,"NEXUS",res[4],"note");return true;}
            if(!new[]{"save","preview","run"}.Contains(res[0]))throw new InvalidDataException("Неизвестный ответ Blood.");
            bool run=res[0]=="run",preview=res[0]=="preview";
            history.Add(j.Room,new Entry{Who=preview?"ATLAS":"NEXUS",Stage=preview?"projectplan":"project",Body=run?"Первый шаг передан команде. Режим текстовый. Для повторного запуска нужен новый /план.":res[4],ProjectState=res[1],Requirements=res[2],WorkPlan=res[3],Job=j.Id,Time=DateTime.Now.ToString("dd.MM · HH:mm")});
            Changed(j,true);
            if(run){
                j.Question=res[4];j.FromProject=true;j.Stage="start";
                await Team(j,stop);
            }
            return true;
        }
        throw new InvalidDataException("Пустой ответ планировщика.");
    }
}
