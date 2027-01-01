using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class Turn {
    public string role {get;set;}
    public string content {get;set;}
    public Turn(string r, string text) { role=r; content=text; }
}

internal interface IModel {
    Task<string> Generate(List<Turn> context, int tokens, CancellationToken stop);
}

internal sealed class LocalModel : IModel, IDisposable {
    public const string Model="nemotron-3-nano:4b-q4_K_M";
    readonly HttpClient client;
    internal Router Policy;
    string GeneratePolicy(string status,string fallback){
        return (Policy==null?null:Policy.Call("generation "+status))??fallback;
    }
    public LocalModel() : this(new HttpClientHandler {UseProxy=false, AllowAutoRedirect=false}) {}
    internal LocalModel(HttpMessageHandler handler) {
        client=new HttpClient(handler) {
            BaseAddress=new Uri("http://127.0.0.1:11434/api/"),
            Timeout=TimeSpan.FromMinutes(4), MaxResponseContentBufferSize=2*1024*1024
        };
    }
    public sealed class Tag {public string name {get;set;} public string model {get;set;}}
    public sealed class Models {public Tag[] models {get;set;}}
    public sealed class Message {public string content {get;set;}}
    public sealed class Response {
        public Message message {get;set;}
        public string error {get;set;}
        public string done_reason {get;set;}
    }
    public async Task<bool> Check(CancellationToken stop) {
        using(var shortWait=CancellationTokenSource.CreateLinkedTokenSource(stop)) {
            shortWait.CancelAfter(3500);
            using(var response=await client.GetAsync("tags",shortWait.Token)) {
                response.EnsureSuccessStatusCode();
                var tags=new JavaScriptSerializer().Deserialize<Models>(await response.Content.ReadAsStringAsync());
                if (tags==null || tags.models==null) throw new InvalidDataException("Неверный список моделей.");
                if(Policy!=null && Policy.Active){
                    var names=tags.models.Where(t=>t!=null).SelectMany(t=>new[]{t.name,t.model})
                        .Where(n=>n!=null && !n.Contains("|")).Select(n=>n.ToLowerInvariant());
                    var found=Policy.Call("discover",String.Join("|",names));
                    if(found!=null)return found=="ready";
                }
                return tags.models.Any(x=>x!=null && (String.Equals(x.name,Model,StringComparison.OrdinalIgnoreCase)
                    || String.Equals(x.model,Model,StringComparison.OrdinalIgnoreCase)));
            }
        }
    }
    public async Task<string> Generate(List<Turn> context,int tokens,CancellationToken stop) {
        var js=new JavaScriptSerializer();
        var settings=GeneratePolicy("request",Model+"|4096|0.25|false|false").Split('|');
        if(Policy!=null&&Policy.Active){
            string size=Policy.Call("window",String.Join("\n",context.Select(t=>t.content)));
            if(size==null)throw new InvalidDataException("Нет размера контекста Blood.");
            settings[1]=size;
        }
        var body=new {model=settings[0],messages=context,stream=bool.Parse(settings[3]),think=bool.Parse(settings[4]),
            options=new {num_ctx=int.Parse(settings[1]),num_predict=tokens,temperature=double.Parse(settings[2],System.Globalization.CultureInfo.InvariantCulture)}};
        using(var data=new StringContent(js.Serialize(body),Encoding.UTF8,"application/json"))
        using(var response=await client.PostAsync("chat",data,stop)) {
            stop.ThrowIfCancellationRequested();
            string raw=await response.Content.ReadAsStringAsync();
            if(!response.IsSuccessStatusCode && GeneratePolicy("http","transport")=="transport") throw new InvalidDataException("Ollama вернула HTTP "+(int)response.StatusCode+". Проверь модель и свободную память.");
            var reply=js.Deserialize<Response>(raw);
            var empty=reply==null || !String.IsNullOrEmpty(reply.error) || reply.message==null || String.IsNullOrWhiteSpace(reply.message.content);
            var state="ok|"+(reply==null||!String.IsNullOrEmpty(reply.error)?"error":"clean")+"|"+
                (reply!=null && reply.message!=null && !String.IsNullOrWhiteSpace(reply.message.content)?"present":"absent")+"|"+
                (reply!=null && reply.done_reason=="length"?"length":"stop");
            var action=GeneratePolicy(state,empty?"reject":reply.done_reason=="length"?"truncated":"accept");
            if(action=="reject" || empty)
                throw new InvalidDataException("Нет текста ответа. Попробуй более короткий запрос.");
            return reply.message.content.Trim()+(action=="truncated" ? "\n[Ответ прерван по лимиту токенов.]" : "");
        }
    }
    public void Dispose(){ client.Dispose(); }
}

internal sealed class Entry {
    public string Who {get;set;}
    public string Body {get;set;}
    public string ProjectState {get;set;}
    public string Requirements {get;set;}
    public string WorkPlan {get;set;}
    public string CacheKey {get;set;}
    public string[] Ideas {get;set;}
    public string Stage {get;set;}
    public string Time {get;set;}
    public string Job {get;set;}
}

internal sealed class History {
    const int Rooms=17;
    readonly string folder;
    internal string BookPath {get{return Path.Combine(folder,"knowledge.json");}}
    readonly List<Entry>[] logs=new List<Entry>[Rooms];
    readonly bool[] locked=new bool[Rooms];
    readonly JavaScriptSerializer js=new JavaScriptSerializer {MaxJsonLength=16*1024*1024};
    string FileFor(int room){ return Path.Combine(folder,"room-"+room+".json"); }
    readonly Router policy;
    string Journal(string op,string state,string fallback){
        return (policy==null?null:policy.Call("journal "+op+" "+state))??fallback;
    }
    public History(string root,Router route=null) {
        policy=route;
        folder=root;
        Directory.CreateDirectory(root);
        for(int i=0;i<Rooms;i++){
            string path=FileFor(i);
            try {
                if(!File.Exists(path)){logs[i]=new List<Entry>();continue;}
                List<Entry> parsed=null;
                try{parsed=js.Deserialize<List<Entry>>(File.ReadAllText(path));}catch(ArgumentException){}catch(InvalidOperationException){}
                bool broken=parsed==null || parsed.Any(m=>m==null || m.Body==null || m.Who==null || m.Stage==null);
                if(Journal("load",broken?"broken":"valid",broken?"lock":"restore")!="restore" || broken)
                    throw new InvalidDataException();
                logs[i]=parsed;
            } catch(Exception) {
                locked[i]=true;
                logs[i]=new List<Entry>();
            }
        }
    }
    public IList<Entry> Read(int room){return logs[room].AsReadOnly();}
    public bool Locked(int room){return locked[room];}
    void Save(int room,List<Entry> copy) {
        bool exists=File.Exists(FileFor(room));
        var mode=Journal(copy.Count==0?"clear":"add",locked[room]?"locked":exists?"valid":"missing",
            locked[room]?"deny":exists?"replace":"create");
        if(locked[room] || (mode!="create" && mode!="replace")) throw new InvalidDataException("История заблокирована для защиты от перезаписи.");
        string file=FileFor(room), tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllText(tmp,js.Serialize(copy),new UTF8Encoding(false));
            if(mode=="replace") File.Replace(tmp,file,null);
            else File.Move(tmp,file);
            logs[room]=copy;
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
    public void Add(int room,Entry e) {
        var copy=new List<Entry>(logs[room]);
        copy.Add(e);
        Save(room,copy);
    }
    public void Clear(int room){ Save(room,new List<Entry>()); }
}
