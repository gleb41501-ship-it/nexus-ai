using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Windows.Forms;
using System.Security.Cryptography;

internal sealed class Tests {
    static int checks;
    static void Assert(bool condition,string test) {
        if(!condition)throw new Exception(test);
        Console.WriteLine("OK  "+test); checks++;
    }
    static void Reject(Action action, string test) {
        try{action();}catch(ArgumentException){Assert(true,test);return;}
        throw new Exception(test);
    }
    sealed class Fake : IModel {
        public readonly List<List<Turn>> Calls=new List<List<Turn>>();
        public string LabCode,Advice;
        public bool Collision,BadAdvice,BadPeer;
        public int Attempts;
        public string Review="PASS",Audit="MATCH",Brief="TASK\n";
        public int Active,Peak;
        public bool WaitOnce,FailOnce;
        public TaskCompletionSource<bool> Gate=new TaskCompletionSource<bool>();
        public async Task<string> Generate(List<Turn> context,int n,CancellationToken stop) {
            Calls.Add(context);
            Peak=Math.Max(Peak,++Active);
            try {
                if(context[0].content.Contains("Сопоставь исходную"))return "ДА|Сравниваем контрольный сценарий до и после изменения по общей методике.";
                if(context[0].content.Contains("Независимо оцени приоритет"))return "СПОР|Есть риск потери данных при аварии. Проверь восстановление из резервной копии.";
                if(context[0].content.Contains("номер|обоснование")){
                    if(context[1].content.Contains("/принять"))throw new Exception("control leaked to model");
                    if(BadAdvice)return "Принять 1 — сохранить решение.";
                    if(context[0].content.StartsWith("Ты GUARDIAN"))return "1|Нужна защита данных. Исключи секретные поля из диагностических записей.";
                    if(context[0].content.StartsWith("Ты SYSTEM"))return "1|Память компьютера ограничена. Измерь пиковое потребление ресурсов.";
                    if(context[0].content.StartsWith("Ты ARGUS"))return "1|Возможны повторы при сбое. Добавь идентификатор операции.";
                    return "1|Это сократит время проверки. Сравни результаты двух запусков.";
                }
                if(context[0].content.Contains("Проведи взаимную проверку")){
                    if(BadPeer)return "без исправления";
                    int target=Calls.Count(c=>c[0].content.Contains("Проведи взаимную проверку"));
                    return "Не указан критерий приёмки|result-"+target+" — измерение"+target+" замеры"+target+" сценарий"+target+" сравнение"+target+" повторение"+target;
                }
                if(Collision&&Calls.Count<=2)return "Redis для кэширования запросов пользователей";
                if(context[0].content.Contains("обычным регистром"))return "result-"+Calls.Count+" — Идея"+Calls.Count+" проверка"+Calls.Count+" пример"+Calls.Count+" результат"+Calls.Count+" отладка"+Calls.Count;

                if(LabCode!=null && context[0].content.StartsWith("Ты FORGE."))return ++Attempts==1?"import os":LabCode;
                if(LabCode!=null && context[0].content.StartsWith("Ты VECTOR."))return "[[\"sqrt\",2]]";
                if(LabCode!=null && context[0].content.StartsWith("Ты ARGUS."))return Review;
                if(Advice!=null&&context[0].content.Contains("обсуждает идею"))return Advice;
                if(context[0].content.Contains("Составь план разработки"))return "1. Импорт\n2. Разметка\n3. Голос\n4. Экспорт"; if(WaitOnce){
                    WaitOnce=false;
                    using(stop.Register(()=>Gate.TrySetCanceled()))await Gate.Task;
                }
                if(FailOnce){FailOnce=false;throw new HttpRequestException();}
                if(context[0].content.StartsWith("Сверка результата"))return Audit;
                if(context[0].content.Contains("строго TASK"))return Brief+"result-"+Calls.Count;
                if(context[0].content.Contains("Ты ARGUS,"))return Review+"\nreview text";
                return "result-"+Calls.Count;
            } finally{Active--;}
        }
    }
    sealed class Server : HttpMessageHandler {
        public string Content="",Body="";
        public Uri Target;
        public HttpStatusCode Code=HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken stop) {
            Target=req.RequestUri;
            if(req.Content!=null)Body=await req.Content.ReadAsStringAsync();
            if(Body.Contains("Сверка результата"))Content=@"{""message"":{""content"":""MATCH""}}";
            else if(Body.Contains("Ты ARGUS,"))Content=@"{""message"":{""content"":""PASS""}}";
            return new HttpResponseMessage(Code) {Content=new StringContent(Content,Encoding.UTF8,"application/json")};
        }
    }
    sealed class Pupil:IModel {
        public int Count;
        public List<string> Rules=new List<string>();
        public CancellationTokenSource Cancel;
        public Task<string> Generate(List<Turn> input,int n,CancellationToken stop){
            Rules.Add(input[0].content);Count++;
            if(Cancel!=null)Cancel.Cancel();
            if(Count%6==0){
                var values=System.Text.RegularExpressions.Regex.Matches(input[1].content,@"\d+");
                return Task.FromResult((Int32.Parse(values[0].Value)*Int32.Parse(values[1].Value)).ToString());
            }
            return Task.FromResult(Count%6==1?"мне кажется, 1":"99999");
        }
    }
    static void SchoolTests(string root){
        var r=new Router(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NexusRoute.exe"),true);
        r.Required=true;r.LoadProfiles();
        var ai=new Pupil();var h=new History(root,r);
        var d=new Dispatch(ai,h,r);var a=d.School;
        foreach(int id in Enumerable.Range(1,15).Where(Agent.Enabled)){
            var x=Academy.Role(id,0,false,2);var y=Academy.Role(id,0,true,3);
            Assert(x.Question!=y.Question&&x.Answer=="1"&&y.Answer=="2"&&x.Tip==y.Tip,"independent exam "+Agent.Name(id));
            a.Study(id,CancellationToken.None,t=>{}).GetAwaiter().GetResult();
            Assert(a.Rows.Last().Learn==0&&a.Rows.Last().Score==1&&a.Rows.Last().Tries==2&&ai.Rules.Last()==Academy.Instruction(id,false,"")&&ai.Rules[ai.Count-2]==Academy.Instruction(id,true,"")&&a.Tips(id).Contains(x.Tip),"grade and correction "+Agent.Name(id));
        }
        Assert(ai.Count==84&&a.Rows.Count==14&&r.Active,"14 active profiles with retries");
        string data=Path.Combine(root,"train.jsonl");a.Export(data);
        var lines=File.ReadAllLines(data);
        Assert(lines.Length==1050&&lines.Distinct().Count()==1050,"1050 distinct training examples");
        var questions=new HashSet<string>(Academy.Agents().SelectMany(id=>Academy.Practice(id)).Select(x=>x.Question));
        Assert(questions.Count==1050,"unique exercises");
        foreach(int id in Academy.Agents()){
            for(int i=0;i<6;i++)for(int j=0;j<12;j++){
                if(questions.Contains(Academy.Calc(id,i,j,true).Question))throw new Exception("exam leak");
                if(i<3&&questions.Contains(Academy.Role(id,i,true,j).Question))throw new Exception("role leak");
            }
        }
        Assert(a.NextLevel(new[]{new Academy.Result{Level=1,Score=2},new Academy.Result{Level=1,Score=2}})==2,"promotion");
        Assert(a.NextLevel(new[]{new Academy.Result{Level=2,Score=0},new Academy.Result{Level=2,Score=0}})==1,"remediation");
        Assert(a.Diagnose(new Academy.Quiz{A=19,B=12,Op=0,Answer="228"},"31","miss").StartsWith("Сложение"),"detect incorrect operation");
        Assert(a.Ranking().Contains("ATLAS")&&!a.Ranking().Contains("ORACLE"),"ranking");
        d.Studying=true;Assert(!d.Enqueue(One(0,"test")),"exclusive model access");d.Studying=false;
        var copy=new Dispatch(ai,h,r);
        Assert(copy.School.Rows.Count==14&&copy.School.Tips(2)==a.Tips(2),"persist and restore");
        ai.Cancel=new CancellationTokenSource();
        try{a.Study(1,ai.Cancel.Token,t=>{}).GetAwaiter().GetResult();throw new Exception("cancel missed");}catch(OperationCanceledException){}
        Assert(a.Rows.Count==14,"discard interrupted exam");
        using(var window=new AcademyWindow(copy)){
            window.Show();Application.DoEvents();
            Assert(window.Controls.OfType<ComboBox>().Any(b=>b.Items.Count==14)&&window.Controls.OfType<TextBox>().Single().Text.Contains("Эталон"),"academy window and report");
            ai.Cancel=null;ai.Count=0;
            window.Controls.OfType<ComboBox>().Single(b=>b.Items.Count==3).SelectedIndex=2;
            window.Controls.OfType<Button>().Single(b=>b.Text=="Начать").PerformClick();
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while(!window.Controls.OfType<Label>().Any(l=>l.Text.Contains("Следующий в"))&&timer.Elapsed.TotalSeconds<100){
                Application.DoEvents();Thread.Sleep(10);
            }
            Assert(copy.School.Rows.Count==28&&!copy.Studying&&window.Controls.OfType<Label>().Any(l=>l.Text.Contains("Следующий в")),"night first round and chat availability");
            window.Controls.OfType<Button>().Single(b=>b.Text=="Остановить").PerformClick();
            for(int n=0;n<100;n++){Application.DoEvents();Thread.Sleep(2);}
            Assert(window.Controls.OfType<Button>().Single(b=>b.Text=="Начать").Enabled&&copy.School.Rows.Count==28,"cancel night while waiting");
            Assert(Directory.GetFiles(root,"morning-*.txt").Length==1&&copy.School.Latest(true).Contains("Профилей: 14"),"morning report");
            window.Close();
        }
        File.WriteAllText(Path.Combine(root,"academy.json"),"{broken");
        Assert(new Academy(root,r,ai).Problem!="","invalid journal protected");
    }
    static Job One(int room,string name){return new Job(room,room==0||room==16?6:room,name);}
    static async Task KnowledgeTests(string root){
        var route=new Router(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NexusRoute.exe"),true);
        route.Required=true;route.LoadProfiles();
        var h=new History(root,route);
        var fake=new Fake();
        var d=new Dispatch(fake,h,route);
        d.Enqueue(One(1,"/запомни Озвучка проекта Лотос — маркер ZQ897"));await d.Idle;
        Assert(Russian.Lesson("FORGE","Перед предложением новой функции проверь, реализована ли она уже.").Contains("я сверюсь"),"FORGE acknowledges in first person");
        Assert(Russian.Lesson("ARGUS","Не пересказывай чужую идею. Найди конкретную ошибку, объясни последствия и предложи исправление.").StartsWith("Я разберу"),"ARGUS explains intent");
        Assert(Russian.Display(new Entry{Stage="single",Body="print(123)"})=="print(123)","preserve code");
        Assert(Russian.Display(new Entry{Stage="assessment",Body="№3 · ARGUS — текст\nидеи\nЯ вижу риск.\n1,00 с"})=="№3 · Я вижу риск.\n1,00 с","no repeated quotation");
        Assert(h.Read(1).Last().Body.Contains("#1"),"shared insert");
        d.Enqueue(One(2,"/запомни озвучка проекта лотос — маркер ZQ897"));await d.Idle;
        Assert(h.Read(2).Last().Body.Contains("Уже есть"),"deduplicate across agents");
        h.Clear(1);
        h=new History(root,route);d=new Dispatch(fake,h,route);
        d.Enqueue(One(3,"/найти ЛОТОС"));await d.Idle;
        Assert(h.Read(3).Last().Body.Contains("ZQ897")&&fake.Calls.Count==0,"search after restart and clear without model");
        d.Enqueue(One(0,"/урок FORGE Укажи тест XZ902"));await d.Idle;
        d.Enqueue(One(0,"/все Как улучшить проект Лотос?"));await d.Idle;
        Assert(fake.Calls.Count==47&&fake.Calls.All(c=>c.Last().content.Contains("ZQ897")),"all profiles and reviewers receive knowledge");
        Assert(fake.Calls.Take(14).All(c=>c[0].content.Contains("от первого лица")),"all authors have first-person instructions");
        Assert(fake.Calls[1][0].content.Contains("XZ902")&&!fake.Calls[0][0].content.Contains("XZ902"),"personal lesson");
        Assert(h.Read(0).Last().Body.Contains("оспорен")&&h.Read(0).Count(e=>e.Stage=="audit")==14,"challenge and independent audits");
        var peers=h.Read(0).Where(x=>x.Stage=="peer").ToArray();
        Assert(peers.Length==14&&peers.All(e=>!e.Body.Split('\n')[0].EndsWith(e.Who))&&h.Read(0).Last().Ideas.All(x=>x.Contains(" + ")),"no self review and revised summary");
        d.Enqueue(One(0,"/вбазу 1"));await d.Idle;
        Assert(h.Read(0).Last().Body.Contains("ATLAS +")&&h.Read(0).Last().Body.Contains("#2"),"publish revised idea");
        d.Enqueue(One(4,"/забыть 1"));await d.Idle;
        d.Enqueue(One(5,"/найти Лотос"));await d.Idle;
        Assert(h.Read(5).Last().Body=="Совпадений нет.","delete across chats");
        fake.BadPeer=true;
        d.Enqueue(One(0,"/все Как улучшить проект Лотос?"));await d.Idle;
        Assert(h.Read(0).Last().Ideas.Length==14&&h.Read(0).Last().Ideas.All(x=>!x.Contains(" + ")),"bad edits preserve original ideas");
        Assert(fake.Calls.Count==80&&!fake.Calls.Last().Last().content.Contains("ZQ897"),"invalidation after removal");
        d.Enqueue(One(0,"/рейтинг"));await d.Idle;
        Assert(h.Read(0).Last().Body.Contains("правки 1/2"),"rating");
        d.Enqueue(One(0,"/ошибки"));await d.Idle;
        Assert(h.Read(0).Last().Body.Contains("Отклонено"),"rejection memory");
        d.Enqueue(One(0,"/урок FORGE -"));await d.Idle;
        d.Enqueue(One(0,"/уроки"));await d.Idle;
        Assert(!h.Read(0).Last().Body.Contains("XZ902"),"reset lesson");
        d.Enqueue(One(0,"/ядро"));await d.Idle;
        Assert(h.Read(0).Last().Body.Contains("knowledge.json")&&fake.Calls.Count==80,"inspect facts without generation");
        d.Enqueue(One(0,"/речь"));await d.Idle;
        Assert(h.Read(0).Where(e=>e.Stage=="sample").Select(e=>e.Body).Distinct().Count()==14&&fake.Calls.Count==80,"14 local samples");
        File.WriteAllText(h.BookPath,"{broken");
        d.Enqueue(One(5,"/запомни другая запись"));await d.Idle;
        Assert(File.ReadAllText(h.BookPath)=="{broken"&&route.Active,"corruption preserved");
    }
    static async Task Run(string root,bool native) {
        var route=new Router(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NexusRoute.exe"),native);
        if(native){
            route.LoadProfiles();
            Assert(route.Active && route.NativeCalls==1 && Agent.Role(7)=="Инженер безопасности" && !Agent.Enabled(13),"native profiles and pause");
            Assert(route.Call("verdict","**FIX**\nОшибка")=="fix" && route.Call("verdict","PASS extra")=="unknown","native verdict rules");
            string q=String.Join("\u001e",new[]{"Вопрос","Тезис","План","Код","Тест","Ошибка","Заметка","fix"});
            string design=route.Call("team design first",q);
            Assert(design.Contains("Вопрос") && design.Contains("Тезис") && !design.Contains("Код"),"UTF-8 and stage isolation");
            string write=route.Call("team write last",q);
            Assert(write.Contains("Исправь") && write.Contains("Ошибка") && write.Contains("Код") && !write.Contains("Заметка"),"native revision prompt");
            Assert(route.Call("queue push i a,b,c,d,e,f,g,h")=="full","native capacity");
        }
        if(native){
            Assert(route.Call("connect auto 0 error")=="start" && route.Call("connect auto 3 error")=="retry" && route.Call("connect auto 4 error")=="offline","server recovery");
            Assert(route.Call("connect manual 0 error")=="offline" && route.Call("connect manual 0 ready")=="online" && route.Call("connect auto 1 missing")=="install","manual connection");
            Assert(route.Call("context",new string('x',13999)+"|question:single:same:x|question:single:same:y")=="take,1","context boundary");
            Assert(route.Call("journal clear locked")=="deny","protect damaged history");
        }
        if(native){
            Assert(route.Call("dispatch failure empty other")=="stash" && route.Call("dispatch failure filled same")=="keep","draft recovery without overwrite");
            Assert(route.Call("dispatch planning TASK empty")=="clarify" && route.Call("dispatch planning ASK question")=="ask","planning guards");
            Assert(route.Call("dispatch audit unknown MATCH")=="draft" && route.Call("dispatch audit pass MATCH")=="publish","release requires review and audit");
            Assert(route.Call("nav 26")=="selected" && route.Call("nav 25")=="pause" && route.Call("nav 22")=="back","map controls");
            Assert(route.Call("screen 0,0,1,1,1,1,0,9")=="1|0|0|0|В очередь|20000|9|0","busy room and speaker");
            Assert(route.Call("screen 2,1,0,0,0,1,0,6")=="0|0|0|1|Отправить|20000|2|1","locked UI");
        }
        var h=new History(root,route);
        Assert(Enumerable.Range(1,15).Select(Agent.Name).Distinct().Count()==15,"15 unique profiles");
        Reject(()=>One(13,"x"),"paused personal room blocked");
        Reject(()=>new Job(0,13,"x"),"paused speaker blocked in lobby");
        Reject(()=>new Job(1,2,"x"),"mismatched room blocked");
        Reject(()=>One(16,new string('x',20001)),"oversized team question rejected");
        Reject(()=>One(1,"  "),"empty prompt rejected");
        var fake=new Fake();
        var d=new Dispatch(fake,h,route);
        foreach(var pair in new[]{
            new[]{"12-12-3+4+5+67+++8+8+8","97"},new[]{"0%","0"},new[]{"-5","-5"},new[]{"1/0","На ноль делить нельзя."},
            new[]{"(2+3)*4","20"},new[]{"100%","1"},new[]{"2x + 3 = 7","x = 2"},new[]{"5x - 4 = 16","x = 4"},
            new[]{"2+3*4","14"},new[]{"0,1+0.2","0,3"},new[]{"1/3*3","1"},new[]{"15% от 200","30"},new[]{"√81","9"},
            new[]{"sqrt(2)","≈ 1,414213562373095048"},new[]{"2^3^2","512"},new[]{"-2^2","-4"},new[]{"2^-3","0,125"},
            new[]{"x=x","Бесконечно много решений."},new[]{"x=x+1","Решений нет."}}){
            string a=Sigma.Answer(pair[0]);Assert(a==pair[1],"SIGMA "+pair[0]+" -> "+a);
        }
        Assert(Sigma.Answer("Объясни теорему Пифагора")==null,"natural language uses model");
        d.Enqueue(One(12,"12-12-3+4+5+67+++8+8+8+"));await d.Idle;
        Assert(h.Read(12).Last().Body.Contains("результат 97.") && fake.Calls.Count==0,"unfinished input offline");
        d.Enqueue(One(12,"йцайца йцайц +9"));await d.Idle;
        Assert(h.Read(12).Last().Body.StartsWith("Уточни")&&fake.Calls.Count==0,"noise cannot invent 18");
        d.Enqueue(new Job(0,12,"2+2"));await d.Idle;
        Assert(h.Read(0).Last().Body=="4"&&fake.Calls.Count==0,"lobby calculation");h.Clear(0);
        d.Enqueue(One(6,"/лично PRIVATE-ALPHA"));await d.Idle;
        d.Enqueue(One(0,"SHARED-BETA"));await d.Idle;
        d.Enqueue(One(6,"/лично next"));await d.Idle;
        Assert(fake.Calls[2].Any(t=>t.content=="/лично PRIVATE-ALPHA") && !fake.Calls[2].Any(t=>t.content.Contains("SHARED-BETA")),"private memory isolated from lobby");
        fake.Calls.Clear();
        d.Enqueue(One(16,"Реши Gamma"));await d.Idle;
        Assert(fake.Calls.Count==8,"seven turns on normal route");
        Assert(String.Join("/",h.Read(16).Select(e=>e.Who))=="Вы/NEXUS/ATLAS/FORGE/VECTOR/ARGUS/MEMORY/NEXUS","six-role collaboration order");
        Assert(fake.Calls[3][1].content.Contains("result-3") && fake.Calls[6][1].content.Contains("result-6"),"handoff to tester and final report");
        Assert(fake.Calls.All(turns=>turns.Count==2 && !turns.Last().content.Contains("/лично PRIVATE-ALPHA")&&!turns.Last().content.Contains("SHARED-BETA")),"team cannot see other chats");
        fake.Review="FIX";fake.Calls.Clear();
        d.Enqueue(One(16,"Реши delta"));await d.Idle;
        Assert(fake.Calls.Count==11 && fake.Calls[5][1].content.Contains("review text"),"one bounded revision with review context");
        Assert(h.Read(16).Any(x=>x.Stage=="warning") && h.Read(16).Last().Stage=="draft","unresolved FIX explicitly flagged");
        Assert(fake.Calls.All(c=>!c.Last().content.Contains("Gamma")),"no context bleed between tasks");
        fake.Review="PASS probably";fake.Calls.Clear();
        d.Enqueue(One(16,"Реши epsilon"));await d.Idle;
        Assert(fake.Calls.Count==8 && h.Read(16).Count(x=>x.Stage=="warning")==2,"ambiguous verdict cannot approve");
        fake.Calls.Clear();
        foreach(string t in new[]{"приа","ПРИВЕТ!!!","Ghbdtn","...","сделай это","помоги мне"}){
            d.Enqueue(One(16,t));await d.Idle;
            Assert(fake.Calls.Count==0 && h.Read(16).Last().Stage==(t=="ПРИВЕТ!!!"?"hello":"clarify"),"no invented task: "+t);
        }
        fake.Brief="ASK\n";d.Enqueue(One(16,"Сделай по документу"));await d.Idle;
        Assert(fake.Calls.Count==1 && h.Read(16).Last().Stage=="clarify","missing input stops before ATLAS");
        fake.Brief="Unexpected";d.Enqueue(One(16,"Это как"));await d.Idle;
        Assert(fake.Calls.Count==2 && h.Read(16).Last().Stage=="clarify","invalid planning format fails closed");
        fake.Brief="TASK\n";fake.Audit="MISMATCH\nНе та тема";fake.Review="PASS";
        d.Enqueue(One(16,"Привет, спроектируй очередь"));await d.Idle;
        Assert(h.Read(16).Last().Stage=="draft" && fake.Calls.Last()[1].content.Contains("спроектируй очередь"),"mismatch blocks report despite PASS");
        var persisted=new History(root,route);
        Assert(persisted.Read(16).Count==h.Read(16).Count && persisted.Read(6)[0].Body=="/лично PRIVATE-ALPHA","history survives restart");
        h.Clear(6);Assert(new History(root,route).Read(6).Count==0 && new History(root,route).Read(0).Count==2,"clear affects one room");
        File.WriteAllText(Path.Combine(root,"room-11.json"),"{damaged");
        var bad=new History(root,route);
        Assert(bad.Locked(11)&&!bad.Locked(0)&&!new Dispatch(fake,bad,route).Enqueue(One(11,"skip")),"damaged history locked");
        Assert(File.ReadAllText(Path.Combine(root,"room-11.json"))=="{damaged","damaged file not overwritten");
        fake=new Fake{WaitOnce=true};d=new Dispatch(fake,h,route);
        d.Enqueue(One(1,"first"));d.Enqueue(One(1,"second"));var remove=One(1,"third");
        d.Enqueue(remove);d.Enqueue(One(1,"fourth"));
        Assert(fake.Calls.Count==1 && d.Waiting==3 && d.Busy(1),"one active request");
        d.CancelPending(remove.Id);fake.Gate.SetResult(true);await d.Idle;
        Assert(String.Join("/",fake.Calls.Select(x=>x.Last().content))=="first/second/fourth" && fake.Peak==1,"FIFO and targeted cancellation");
        fake=new Fake{WaitOnce=true};d=new Dispatch(fake,h,route);
        d.Enqueue(One(2,"cancel"));d.Enqueue(One(2,"survivor"));d.Stop(false);await d.Idle;
        Assert(fake.Calls.Count==2 && h.Read(2).Last().Stage=="single" && h.Read(2)[1].Stage=="error","cancel active and advance");
        Assert(!fake.Calls[1].Any(t=>t.content=="cancel"),"cancelled prompt excluded from context");
        fake=new Fake{WaitOnce=true};d=new Dispatch(fake,h,route);
        d.Enqueue(One(16,"cancel-all"));for(int i=0;i<8;i++)d.Enqueue(One(3,"cancelled"));
        Assert(!d.Enqueue(One(3,"overflow")) && d.Waiting==8,"queue bounded");
        d.Stop(true);await d.Idle;
        Assert(d.Waiting==0 && d.Running==null && fake.Calls.Count==1,"stop all");
        fake=new Fake{FailOnce=true,WaitOnce=true};d=new Dispatch(fake,h,route);
        d.Enqueue(One(4,"broken"));d.Enqueue(One(4,"works"));fake.Gate.SetResult(true);await d.Idle;
        Assert(h.Read(4)[1].Stage=="error" && h.Read(4).Last().Stage=="single" && h.Read(4).Last().Body=="PASS\nreview text","model failure does not stall queue");
        var server=new Server();
        using(var model=new LocalModel(server)) {
            model.Policy=route;
            var stop=CancellationToken.None;
            server.Content="{\"models\":[{\"name\":\""+LocalModel.Model+"-other\"}]}";
            Assert(!await model.Check(stop),"reject partial model name");
            server.Content="{\"models\":[{\"name\":\""+LocalModel.Model+"\"}]}";
            Assert(await model.Check(stop)&&server.Target.ToString()=="http://127.0.0.1:11434/api/tags","local model check contract");
            server.Content="{\"message\":{\"content\":\"Привет\"}}";
            var turns=new List<Turn>{new Turn("user","тест")};
            string answer=await model.Generate(turns,480,stop);
            Assert(answer=="Привет" && server.Target.ToString()=="http://127.0.0.1:11434/api/chat" &&
                server.Body.Contains("\"num_ctx\":4096")&&server.Body.Contains("\"stream\":false") && server.Body.Contains(LocalModel.Model),"local chat contract and UTF-8");
            if(native){
                string longText=new string('Я',19995)+"FINAL";
                await model.Generate(new List<Turn>{new Turn("user",longText)},750,stop);
                Assert(server.Body.Contains("FINAL")&&server.Body.Contains("\"num_ctx\":32768"),"long context HTTP transport");
                Assert(new Job(6,6,longText).Question.Length==20000,"exactly 20000 accepted");
            }
            server.Content="{\"message\":{\"content\":\"\"}}";
            bool caught=false;
            try{await model.Generate(turns,480,stop);}catch(InvalidDataException){caught=true;}
            Assert(caught,"empty answer rejected");
            server.Content=@"{""message"":{""content"":""A""},""done_reason"":""length""}";
            Assert((await model.Generate(turns,480,stop)).Contains("лимиту"),"truncated answer");
            server.Code=HttpStatusCode.ServiceUnavailable;caught=false;
            try{await model.Generate(turns,480,stop);}catch(InvalidDataException){caught=true;}
            Assert(caught,"HTTP errors handled");
        }
        int[] ids={2,3,7,8,9,10,11,12,14,15};
        int pos=0;
        foreach(string q in new[]{"напиши функцию","составь 6 тестов калькулятора sigma","защита данных","сравни варианты","ускорь цикл","объясни рекурсию","настрой windows","реши уравнение","монтаж видео","расписание встреч"}){
            int id=ids[pos++];
            Assert(Dispatch.Writer(q)==id&&(!native||route.Call("director",q)==id.ToString()),"director "+Agent.Name(id));
        }
        fake=new Fake{Brief="**TASK:** ",Audit="**MATCH**"}; d=new Dispatch(fake,h,route);
        d.Enqueue(One(16,"Составь 6 тестов калькулятора SIGMA"));await d.Idle;
        Assert(h.Read(16).Last().Stage=="report"&&fake.Calls[2][0].content.Contains("Ты VECTOR")&&fake.Calls[3][0].content.Contains("Ты FORGE"),"specialist and separate tester");
        fake.Brief="Unexpected";
        d.Enqueue(One(16,"Спроектируй локальную очередь задач с отменой и предложи три теста."));await d.Idle;
        Assert(h.Read(16).Last().Stage=="report","recover clear request");
        d.Enqueue(One(16,"Напиши код по документу из вложения"));await d.Idle;
        Assert(h.Read(16).Last().Stage=="clarify","missing attachment");
        fake.Brief="TASK: ";fake.Audit="MATCH\nMISMATCH";
        d.Enqueue(One(16,"Объясни рекурсию"));await d.Idle;
        Assert(h.Read(16).Last().Stage=="draft","ambiguous audit held");
        fake=new Fake(); d=new Dispatch(fake,h,route);
        int oldSize=h.Read(16).Count;
        d.Enqueue(One(6,"Составь 6 тестов калькулятора SIGMA"));await d.Idle;
        Assert(fake.Calls.Count==8 && h.Read(6).Last().Stage=="report"&&h.Read(6).Last(x=>x.Stage=="write").Who=="VECTOR"&&h.Read(6).Last(x=>x.Stage=="testplan").Who=="FORGE","NEXUS private delegation");
        Assert(h.Read(16).Count==oldSize&&!fake.Calls.Any(c=>c.Last().content.Contains("PRIVATE-ALPHA")),"director history isolation");
        d.Enqueue(One(6,"Привет"));await d.Idle;
        Assert(h.Read(6).Last().Stage=="hello"&&fake.Calls.Count==8,"director greeting");
        d.Enqueue(One(6,"/лично Кто ты?"));await d.Idle;
        Assert(h.Read(6).Last().Stage=="single"&&fake.Calls.Count==9,"director personal mode");
        fake.Review="FIX";
        d.Enqueue(One(6,"Оптимизируй цикл обработки данных"));await d.Idle;
        Assert(h.Read(6).Last().Stage=="draft"&&h.Read(6).Last(x=>x.Stage=="write").Who=="TURBO","director revision and draft");
        fake=new Fake{Brief="ASK: "};d=new Dispatch(fake,h,route);
        string example="Спроектируй модуль калькулятора на Python с поддержкой процентов, квадратных корней и уравнений. Напиши код, подготовь 10 тестов и проверь решение на ошибки.";
        fake.LabCode="import math\ndef percent(a,b): return a*b/100\ndef sqrt(x): return math.sqrt(x)\ndef solve(a,b):\n if a==0: raise ValueError()\n return -b/a";
        d.LabRoot=root;d.EnableCalculatorLab=true;
        foreach(string unsafeCode in new[]{"import os","def percent(a,b): return open('x')","def percent(a,b): return a**b","def percent(a,b): return math.sin(a)","def percent(a,b): return a.__class__"}){
            string altered=unsafeCode.StartsWith("import")?unsafeCode:fake.LabCode.Replace("def percent(a,b): return a*b/100",unsafeCode);
            Assert(Dispatch.Verify(altered,"[]",CancellationToken.None).StartsWith("REJECT"),"blocked "+unsafeCode);
        }
        foreach(string mode in new[]{"ok","bug","review"}){
            fake.Attempts=0;fake.Review=mode=="review"?"FIX":"PASS";
            if(mode=="bug")fake.LabCode=fake.LabCode.Replace("/100","/10");
            var task=One(6,example);var dir=Path.Combine(root,task.Id);
            try{
                d.Enqueue(task);await d.Idle;
                Assert(fake.Attempts==2 && File.Exists(Path.Combine(dir,"report-2.txt")),"real Python retry "+mode+" "+h.Read(6).Last().Stage);
                Assert(File.Exists(Path.Combine(dir,"calculator.py"))==(mode=="ok")&&h.Read(6).Last().Stage==(mode=="ok"?"report":"draft"),"release gate "+mode);
                if(mode=="ok")Assert(File.ReadAllLines(Path.Combine(dir,"report-2.txt")).Length==12&&fake.Calls[0][0].content.Contains("ATLAS")&&fake.Calls[1][0].content.Contains("SIGMA"),"ten tests plus VECTOR case and math specialist");
            }finally{
                if(Directory.Exists(dir)){foreach(string file in Directory.GetFiles(dir))File.Delete(file);Directory.Delete(dir);}
            }
            fake.LabCode=fake.LabCode.Replace("/10\n","/100\n");
        }
        Assert(!Dispatch.ReadyBrief("создай модуль для работы по документу из вложения"),"attachment guard");
        Assert(Dispatch.ClaimsRun("все 10 тесты проходят без исключений")&&Dispatch.ClaimsRun("Все тесты пройдены")&&!Dispatch.ClaimsRun("Тесты не запускались"),"unsupported test claims");
        fake=new Fake{Review="PASS\nВсе тесты прошли"};d=new Dispatch(fake,h,route);
        d.Enqueue(One(6,"Разработай план задачи"));await d.Idle;
        Assert(h.Read(6).Last().Stage=="draft","no unsupported release despite PASS");
        fake=new Fake{Advice="ASK: Уточни"};d=new Dispatch(fake,h,route);
        d.Enqueue(One(6,"хочу сделать игру на своем пк\nчто мне для этого нужно?"));await d.Idle;
        Assert(h.Read(6).Last().Stage=="advice"&&h.Read(6).Last().Body.Contains("Godot")&&fake.Calls.Count==2,"game advice without team review");
        fake.Advice="Создай сцену с камерой и персонажем. Добавь пол, настрой управление и проверь, что персонаж не проваливается при движении.";
        d.Enqueue(One(6,"3D"));await d.Idle;
        Assert(fake.Calls.Last().Count==4&&fake.Calls.Last()[1].content.Contains("игру")&&h.Read(6).Last().Who=="ATLAS","short follow up");
        fake.Advice="Пришли полную задачу";
        d.Enqueue(One(6,"хочу сделать приложение которое будет с комиксов делать видео плюс озвучивать"));await d.Idle;
        Assert(h.Read(6).Last().Who=="CINEMA"&&h.Read(6).Last().Body.Contains("FFmpeg")&&fake.Calls.Last().Count==2,"comic voice advice isolated topic");
        Assert(Dispatch.AdviceRequest("как мне сделать свой сайт")&&!Dispatch.AdviceRequest("хочу приложение напиши код"),"advice versus implementation");
        fake=new Fake{Review="FIX. Есть ошибки"};d=new Dispatch(fake,h,route);
        d.Enqueue(One(6,"Спроектируй очередь"));await d.Idle;
        Assert(fake.Calls.Count==11&&h.Read(6).Last().Stage=="draft","punctuated FIX retries once");
        fake=new Fake{Advice="Задачи распределены. Начинаем с генерации изображений и озвучки."};d=new Dispatch(fake,h,route);
        d.Enqueue(new Job(0,6,"хочу сделать приложение которое с комиксов будет делать видео и озвучивать их"));await d.Idle;
        Assert(h.Read(0).Last().Who=="CINEMA"&&h.Read(0).Last().Stage=="advice"&&!h.Read(0).Last().Body.Contains("распределены"),"lobby consultation without fake assignment");
        fake.Advice="Собери эпизод из трёх панелей, добавь движение камеры и озвучку, затем проверь длительность перед сохранением файла на ПК.";
        d.Enqueue(new Job(0,6,"1 скачать на ПК\n2 любые\n3 анимация\n4 до 5 минут\n5 АИ голос"));await d.Idle;
        Assert(fake.Calls.Last().Count==4&&fake.Calls.Last()[1].content.Contains("комиксов")&&h.Read(0).Last().Who=="CINEMA","numbered follow-up in lobby");
        fake.Advice=null;fake.Review="PASS";
        Assert(!Dispatch.AdviceRequest("напиши код приложения"),"explicit development command");
        if(native){
            fake=new Fake();d=new Dispatch(fake,h,route);
            fake=new Fake();d=new Dispatch(fake,h,route);
            var cards=new Job(0,6,"что вы вместе можете сделать, какие задачи выполняете? ответ дайте каждый");
            d.Enqueue(cards);await d.Idle;
            var shown=h.Read(0).Where(x=>x.Job==cards.Id&&x.Stage=="card").ToList();
            Assert(shown.Count==15&&shown.Select(x=>x.Who).Distinct().Count()==14&&!shown.Any(x=>x.Who=="ORACLE")&&fake.Calls.Count==0,"exact user question all active capability cards");
            var round=new Job(0,6,"/все Как улучшить озвучку?");
            d.Enqueue(round);await d.Idle;
            Assert(fake.Calls.Count==47&&h.Read(0).Count(x=>x.Job==round.Id&&x.Stage=="round")==14,"fourteen contributors, peer revisions and four reviews");
            Assert(!fake.Calls[1][1].content.Contains("result-1")&&fake.Calls[45][1].content.Contains("GUARDIAN")&&h.Read(0).Last().Ideas.Length==14,"independent proposals and final review");
            d.Enqueue(new Job(0,6,"/все Как улучшить озвучку?"));await d.Idle;
            Assert(fake.Calls.Count==47&&h.Read(0).Last().Stage=="cache","local cache hit");
            d.Enqueue(new Job(0,6,"/принять 1"));await d.Idle;
            Assert(h.Read(0).Last().Stage=="decision"&&new History(root).Read(0).Last().Body.Contains("result-1"),"owner decision persisted");
            d.Enqueue(new Job(0,6,"/принять 0"));await d.Idle;
            Assert(h.Read(0).Last().Stage=="note","no invalid selection");
            fake=new Fake{Collision=true};d=new Dispatch(fake,h,route);
            d.Enqueue(new Job(0,6,"/заново Как улучшить озвучку?"));await d.Idle;
            Assert(fake.Calls.Count==48&&fake.Calls[2][0].content.Contains("отклонён")&&fake.Calls[0][1].content.Contains("result-1"),"retry duplicate once and remember owner choice");
            Assert(!h.Read(0).Last().Body.Contains("Принять 1")&&h.Read(0).Last().Body.Contains("№1 · ATLAS"),"validated recommendation");
            fake=new Fake{BadAdvice=true};d=new Dispatch(fake,h,route);
            var echo=new Job(0,6,"/заново Проверка вывода");
            d.Enqueue(echo);await d.Idle;
            Assert(fake.Calls.Count==50&&h.Read(0).Last().Body.Contains("Выбор не сделан")&&!h.Read(0).Any(x=>x.Job==echo.Id&&x.Stage=="decision"),"invalid reviews never select");
            Assert(route.Call("debate assess","rtx 2060\u001eиспользуй nvlink")!="ok"&&route.Call("debate assess","pc\u001eredis\u001eкэш запросов")!="ok","hardware and topic guard");

            d.Enqueue(One(14,"что ты умеешь?"));await d.Idle;
            Assert(h.Read(14).Last().Stage=="card"&&h.Read(14).Last().Body.Contains("FFmpeg"),"personal capability");
            Assert(route.Call("evidence","проверяю звук")=="unverified","no imaginary audio check");
            fake=new Fake{Advice="Сначала разметь панели, затем выбери голос. Добавь дорожку с репликами, настрой длительность каждой сцены и сохрани результат."};
            d=new Dispatch(fake,h,route);d.PC="RTX 2060, 6 GB";
            d.Enqueue(One(6,"хочу делать видео из комиксов"));await d.Idle;
            fake.Advice="Прототип за 3–5 недель при 10 часах в неделю.\nИмпорт 10–15 часов.\nОзвучка 10–15 часов.\nСборка 10–20 часов.";
            d.Enqueue(One(6,"сколько нужно времени для реализации отдельного такого приложения"));await d.Idle;
            Assert(h.Read(6).Last().Stage=="estimate"&&fake.Calls.Last()[0].content.Contains("RTX 2060")&&fake.Calls.Last()[1].content.Contains("комиксов"),"timing remembers topic and PC");
            fake=new Fake();d=new Dispatch(fake,h,route); d.Enqueue(One(6,"/комиксы"));await d.Idle;
            d.Enqueue(One(6,"Озвучка на русском"));await d.Idle;
            d.Enqueue(One(6,"/старт"));await d.Idle;
            Assert(fake.Calls.Count==0&&h.Read(6).Last().Stage=="note","Blood stops unplanned run");
            d.Enqueue(One(6,"/план"));await d.Idle;
            Assert(h.Read(6).Last().ProjectState=="ready"&&fake.Calls.Last()[1].content.Contains("5 минут"),"Blood project preview");
            d.Enqueue(One(6,"Добавь субтитры"));await d.Idle;
            Assert(h.Read(6).Last().ProjectState=="spec"&&h.Read(6).Last().WorkPlan=="","changed requirements invalidate approval");
            d.Enqueue(One(6,"/пауза"));await d.Idle;
            var recovered=new History(root,route);d=new Dispatch(fake,recovered,route);
            d.Enqueue(One(6,"/вернуться"));await d.Idle;
            Assert(recovered.Read(6).Last().Requirements.Contains("субтитры"),"project restored after restart");
            d.Enqueue(One(6,"/план"));await d.Idle;
            d.Enqueue(One(6,"/старт"));await d.Idle;
            Assert(recovered.Read(6).Last().Stage=="report"&&fake.Calls.Last()[1].content.Contains("субтитры"),"first step sent with approved requirements");
            int runCount=fake.Calls.Count;
            d.Enqueue(One(6,"/старт"));await d.Idle;
            Assert(fake.Calls.Count==runCount,"double launch blocked");
            fake.Advice="План на 4 недели при 10 часах в неделю. Учти видеопамять.\nИмпорт 10 часов.\nЗвук 15 часов.\nМонтаж 15 часов."; d.Enqueue(One(6,"/сроки"));await d.Idle; Assert(recovered.Read(6).Last().Stage=="estimate"&&fake.Calls.Last()[1].content.Contains("субтитры"),"project estimate command with restored requirements");
        }
        if(native)Assert(route.Active && !route.Fallback && route.NativeCalls>50,"native suite without fallback, calls "+route.NativeCalls);
        var missing=new Router(Path.Combine(root,"missing.exe"),true);
        Assert(missing.Fallback && (await missing.Next("review","fix",false))=="write","fallback when sidecar missing");
        missing.Required=true; var stopped=new Fake();var offline=new Dispatch(stopped,h,missing); offline.Enqueue(One(6,"/проект проверка"));await offline.Idle; Assert(stopped.Calls.Count==0&&h.Read(6).Last().Stage=="error","required core fail closed"); var wrong=Path.Combine(root,"incorrect.exe");
        File.Copy(Application.ExecutablePath,wrong);
        File.WriteAllText(wrong+".sha256","bad");
        Assert(new Router(wrong,true).Fallback,"checksum mismatch disables sidecar");
        using(var sha=SHA256.Create()) File.WriteAllText(wrong+".sha256",BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(wrong))).Replace("-",""));
        var err=new Router(wrong,true);
        Assert(err.Active && (await err.Next("start","none",false))=="brief" && err.Active,"sidecar accepts valid route");
        Assert(err.Active && (await err.Next("review","fix",true))=="record" && err.Fallback,"bad route falls back to local policy");
    }
    static async Task Integration(string root) {
        string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NexusRoute.exe");
        var router=new Router(file,true);
        Assert(router.Active,"Blood route binary and checksum present");
        var log=new History(root,router);
        var fake=new Fake{Review="FIX"};
        var d=new Dispatch(fake,log,router);
        d.Enqueue(One(16,"Реши revision"));await d.Idle;
        Assert(fake.Calls.Count==11 && log.Read(16).Last().Stage=="draft" &&
            router.Active && !router.Fallback,"Blood + Core: ten responses with capped revision, no fallback");
        fake.Review="PASS";fake.Calls.Clear();
        d.Enqueue(One(16,"Реши normal"));await d.Idle;
        Assert(fake.Calls.Count==8 && log.Read(16).Last().Stage=="report" &&
            router.Active && !router.Fallback,"Blood + Core: seven responses, no fallback");
    }
    static void Parity(string file) {
        int n=0;
        foreach(string step in new[]{"start","brief","design","write","testplan","review","record","report","bad"})
        foreach(string verdict in new[]{"none","pass","fix","unknown","bad"})
        foreach(string attempt in new[]{"first","last","bad"}){
            string expected=Router.Reference(step,verdict,attempt);
            if(Router.Run(file,step,verdict,attempt)!=expected)throw new Exception("Policy mismatch: "+step+"/"+verdict+"/"+attempt);
            n++;
        }
        Assert(n==135,"route parity across 135 combinations");
    }
    static async Task Probe(){
        using(var model=new LocalModel()){
            Assert(await model.Check(CancellationToken.None),"local Nemotron listing");
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var result=await model.Generate(new List<Turn>{new Turn("user","Ответь одним словом на русском языке: готов.")},128,CancellationToken.None);
            Assert(result.Length>0,"local model returned text in "+watch.ElapsedMilliseconds+" ms");
        }
    }
    [STAThread] public static int Main(string[] args) {
        if(args.Length==3 && args[0]=="start") {Console.Write("brief");return 0;}
        if(args.Length==3 && args[0]=="review") {Console.Write("wrong");return 0;}
        Console.OutputEncoding=Encoding.UTF8;
        try {
            if(args.Length==2 && args[0]=="--parity"){Parity(Path.GetFullPath(args[1]));return 0;}
            if(args.Contains("--probe")){Probe().GetAwaiter().GetResult();return 0;}
            string root=Path.Combine(Path.GetTempPath(),"Nexus-Test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try {
                if(args.Contains("--academy")){SchoolTests(root);return 0;}
                if(args.Contains("--knowledge")){KnowledgeTests(root).GetAwaiter().GetResult();return 0;}
                if(args.Contains("--integration")){Integration(root).GetAwaiter().GetResult();return 0;}
                Run(root,args.Contains("--native")).GetAwaiter().GetResult();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using(var api=new LocalModel(new Server{Content=@"{""message"":{""content"":""TASK\nQueue""}}"}))
                using(var win=new Nexus(Path.Combine(root,"ui"),api,new Router(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NexusRoute.exe"),args.Contains("--native")),false)){
                    win.ClientSize=new System.Drawing.Size(1160,788);
                    win.ShowInTaskbar=false;
                    win.Opacity=0;
                    win.StartPosition=FormStartPosition.Manual;
                    win.Location=new System.Drawing.Point(-13000,-13000);
                    win.Show();
                    Application.DoEvents();
                    win.Exercise(args.Length==2 && args[0]=="--render" ? args[1] : null);
                    Assert(true,"WinForms, 17 rooms, pause, drafts, typo, greeting, queue report");
                }
            } finally {
                foreach(string folder in new[]{Path.Combine(root,"ui"),root}){
                    if(!Directory.Exists(folder))continue;
                    foreach(string file in Directory.GetFiles(folder))File.Delete(file);
                    Directory.Delete(folder);
                }
            }
            Console.WriteLine("OFFLINE PASS: "+checks+" checks");return 0;
        }catch(Exception e){Console.Error.WriteLine(e.ToString());return 1;}
    }
}
