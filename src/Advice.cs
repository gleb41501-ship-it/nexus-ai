using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

internal sealed partial class Dispatch {
    static string ReadPC(){var path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PC.txt");return System.IO.File.Exists(path)?Job.Clip(System.IO.File.ReadAllText(path).Trim(),400):"";}
    internal string PC=ReadPC();
    bool Unverified(string answer){return router.Active&&router.Call("evidence",answer.ToLowerInvariant())=="unverified";}
    internal static bool AdviceRequest(string q){
        if(Regex.IsMatch(q,@"\b(напиши код|реализуй|спроектируй|создай|составь|подготовь|разработай|сгенерируй|исправь)\b"))return false;
        return q.Split(' ').Length>=3 && Regex.IsMatch(q,
            @"^(?:я |мы |привет |подскажи |скажи |пожалуйста )*(?:хочу|хотим|хотел бы|хотелось бы|планирую|думаю сделать|есть идея|мечтаю|интересует|как|какой|какую|какие|чем|можно ли|стоит ли|реально ли|что нужно|что мне|что потребуется|что лучше|с чего|посоветуй|подскажи|помоги выбрать|сколько стоит)\b|\bчто (?:мне |для этого )*(?:нужно|понадобится)\b");
    }
    static bool FakeAssignment(string s){
        return Regex.IsMatch(s,@"(?i)задачи\s+(уже\s+)?(распределены|назначены|переданы)|\b(я\s+)?(распределил|назначил|передал|раздал)[аи]?\s+(задач|задани|поручени)|агенты (уже )?(приступили|начали)|команда приступила|начинаем с генерации");
    }
    static bool PoorAdvice(string s){
        return FakeAssignment(s)||Regex.Matches(s,@"\?").Count>1||s.Length<100 || s.Contains("[Ответ прерван") || ClaimsRun(s) ||
            Regex.IsMatch(s,@"(?i)\b(ASK|TASK|PASS|FIX)\b|пришли полную задачу|недостаточно (данных|информации)|уточни, какой результат|критерии при[её]мки");
    }
    async Task<bool> Consult(Job job,string q,CancellationToken stop){
        if(job.Question.StartsWith("/"))q=job.Question.ToLowerInvariant();
        var log=history.Read(job.Room);
        int i=log.Count-2;
        var rule=(router.Active?router.Call("consult",q):null)??"advice\n";
        bool timing=rule.StartsWith("estimate\n");
        bool fresh=AdviceRequest(q);
        bool numbered=Regex.IsMatch(job.Question,@"^\s*1[.)\s]")&&Regex.IsMatch(job.Question,@"(?m)^\s*2[.)\s]");
        Func<Entry,bool> previous=e=>e.Stage=="advice"||e.Stage=="estimate"||((numbered||timing)&&e.Stage=="single"&&e.Who=="NEXUS");
        bool follow=i>=1&&previous(log[i])&&log[i-1].Stage=="question"&&log[i].Job==log[i-1].Job&&
            (numbered||Regex.IsMatch(q,@"^(2d|3d|два д|три д|да\b|нет\b|только|без|на |в |для |а |тогда |лучше |хочу именно |первый|второй|автоматически|вручную|один|несколько|русск|дальше|продолжай|png|pdf|jpg|godot|unity|python)"));
        if(router.Active){
            bool prior=i>=1&&previous(log[i])&&log[i-1].Stage=="question"&&log[i].Job==log[i-1].Job;
            string mode=router.Call("advice "+(prior?(numbered?"numbered":"yes"):"no"),q);
            fresh=mode=="fresh";follow=mode=="follow";
        }
        if(!fresh&&!follow)return false;
        if(Regex.IsMatch(q,@"\b(напиши код|спроектируй|реализуй|создай|исправь)\b"))return false;
        string topic=q;
        var turns=new List<Turn>();
        if(follow&&!fresh){
            for(int k=0;k<6&&i>=1&&previous(log[i])&&log[i-1].Stage=="question"&&log[i].Job==log[i-1].Job;k++,i-=2){
                turns.Insert(0,new Turn("assistant",Job.Clip(log[i].Body,800)));
                turns.Insert(0,new Turn("user",Job.Clip(log[i-1].Body,1100)));
                topic=log[i-1].Body.ToLowerInvariant()+" "+topic;
                if(AdviceRequest(log[i-1].Body.ToLowerInvariant()))break;
            }
        }
        var project=log.LastOrDefault(x=>x.ProjectState!=null);
        if(timing&&project!=null&&project.ProjectState!="pause"){
            topic=project.Requirements.ToLowerInvariant()+" "+q;
            turns.Clear();turns.Add(new Turn("user","Требования проекта\n"+project.Requirements+"\n"+project.WorkPlan));
        }
        bool video=Regex.IsMatch(topic,@"комикс|манг[ауи]|озвуч|видео|мультфильм|монтаж");
        bool game=Regex.IsMatch(topic,@"\bигр(а|ы|у|е|ой|ам|ового|овой)?\b|геймдев|godot|unity|unreal");
        int id=video?14:game?1:Writer(q);
        if(id==2)id=10;
        if(router.Active)id=int.Parse(router.Call("advisor",topic));
        string guide="Предложи подходящий инструмент, объясни выбор и покажи маленький рабочий пример или первый опыт с проверяемым результатом.";
        string backup="";
        if(video&&Regex.IsMatch(topic,@"комикс|манг[ауи]")){
            if(numbered)guide+=" Учитывай все пронумерованные ответы. Составь конкретный план реализации, включая ограничения длительности, локальное сохранение, анимацию и голос, если указаны.";
            backup="Начни с одной страницы комикса и трёх кадров. Для первой версии хватит Python, Pillow для обрезки, локального синтезатора речи Piper и FFmpeg для сборки MP4.\n\n1. Загрузи страницу и вручную выдели три панели в порядке чтения.\n2. Введи реплики и выбери голос для каждого персонажа. Сохрани каждую реплику в WAV.\n3. Показывай панель, пока звучат её реплики, добавь плавное приближение и соедини кадры со звуком.\n\nПроверь, что конец фразы не обрезается при смене кадра. Затем добавь распознавание текста с возможностью правки. На каком языке нужна озвучка?";
        }else if(game&&!video){
            backup="Для первой игры на ПК я бы выбрал Godot и GDScript. Код можно писать в редакторе движка. Для прототипа достаточно простых цветных фигур.\n\n1. Создай проект и сцену с игроком.\n2. Настрой движение стрелками и столкновения со стенами.\n3. Добавь предмет, счётчик и условие победы. Проверь, что после сбора предмет исчезает, а счёт растёт только один раз.\n\nДля 2D начни с CharacterBody2D, для 3D — с CharacterBody3D и камеры. Какую игру хочешь сделать — 2D или 3D?";
        }
        if(numbered)backup="";
        job.Stage="advice";job.ActiveAgent=id;job.Count=1;
        Status="NEXUS · Консультация · "+Agent.Name(id);Changed(job,false);
        turns.Insert(0,new Turn("system","Ты "+Agent.Name(id)+", "+Agent.Role(id)+". Ответь по-русски прямо человеку, который обсуждает идею. Дай конкретную рекомендацию сразу, затем три практических шага и способ проверить первый результат. В конце максимум один уточняющий вопрос, если нужен. Учитывай уже данные ответы. Ты только консультируешь. Не заявляй о назначении задач, запуске работ или передаче агентам. Без внутренних статусов, повторов и требований прислать полную задачу. Не утверждай, что видел ПК или запускал программы. До 180 слов. "+guide+(backup==""?"":" Возможный вариант, адаптируй под запрос: "+backup)));
        if(timing){
            turns[0].content="Ты "+Agent.Name(id)+". Отвечай на русском. "+rule.Split('\n')[1];
            backup=video&&topic.Contains("комикс")?"Ориентир для одного разработчика при 10 часах в неделю — 40–70 часов, или 4–7 недель, на прототип с простым движением панелей.\n1. Импорт и ручная разметка — 8–12 часов.\n2. Озвучка и настройка реплик — 8–14 часов.\n3. Анимация камеры и синхронизация — 12–22 часа.\n4. Экспорт и проверка эпизода — 12–22 часа.\nПолная генеративная анимация и загрузчики для разных сайтов в оценку не входят. Сначала измерь время рендера 10 секунд на своей видеокарте.":"";
        }else turns[0].content+=" "+rule;
        turns.Add(new Turn("user",job.Question));
        Func<string,bool> poor=s=>PoorAdvice(s)||Unverified(s)||(timing&&router.Call("quality",s.ToLowerInvariant())!="ok");
        string answer=(await GenerateChecked(turns,750,stop)).Trim();
        stop.ThrowIfCancellationRequested();
        if(poor(answer)){
            turns[0].content+=timing?" Повтори расчёт, укажи часы по этапам, сумму и диапазон в неделях.":" Попробуй ещё раз. Назови конкретные инструменты и действия, даже если часть деталей неизвестна. Не ограничивайся вопросом.";
            answer=(await GenerateChecked(turns,750,stop)).Trim();
            stop.ThrowIfCancellationRequested();
            if(poor(answer)){
                if(backup!=""&&(!follow||timing))answer=backup;
                else {Clarify(job,"Не удалось подготовить полезную рекомендацию. Что разберём первым — инструменты, порядок работы или пример прототипа?");return true;}
            }
        }
        Save(job,Agent.Name(id),answer,timing?"estimate":"advice");return true;
    }
}
