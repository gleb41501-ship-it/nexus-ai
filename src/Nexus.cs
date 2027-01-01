using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Diagnostics;
using System.Reflection;

[assembly:AssemblyTitle("NEXUS AI · Core")]
[assembly:AssemblyVersion("0.23.1")]

internal sealed partial class Nexus : Form {
    readonly History history;
    readonly Router router;
    readonly LocalModel model;
    readonly Dispatch queue;
    readonly CancellationTokenSource life=new CancellationTokenSource();
    readonly string[] drafts=new string[17];
    readonly int[] ids=new[]{16,0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15};
    readonly int[] speakers=Enumerable.Range(1,15).Where(Agent.Enabled).ToArray();
    readonly Font nameFont=Ui.Font(13,true),smallFont=Ui.Font(13),textFont=Ui.Font(16),labelFont=Ui.Font(14,true);
    int room=16;
    bool checking, closing;
    Companion portrait; Brain brain; Button mapButton; AcademyWindow academy;
    Panel side, paper, tray, bottom;
    Label title, hint, status, online, route, counter, current, version;
    ListBox rooms,pending;
    Button send, stop, clear, check, toggle, unqueue, stopAll;
    ComboBox speaker;
    sealed class ChatHistory:RichTextBox {
        int remainder;
        protected override void WndProc(ref Message m){
            if(m.Msg==0x20A && (m.WParam.ToInt64()&8)==0){
                int lines=SystemInformation.MouseWheelScrollLines;
                if(lines<0)lines=Math.Max(1,ClientSize.Height/Font.Height-1);
                remainder+=(short)(m.WParam.ToInt64()>>16)*lines;
                int move=remainder/120;remainder%=120;
                if(move!=0)SendMessage(Handle,0xB6,IntPtr.Zero,(IntPtr)(-move));
                m.Result=IntPtr.Zero;return;
            }
            base.WndProc(ref m);
        }
    }
    RichTextBox log;
    StartPanel intro;
    TextBox input;
    ToolTip tips=new ToolTip();
    internal Nexus(string path,LocalModel ai, Router policy, bool live) {
        policy.LoadProfiles();history=new History(path,policy); model=ai; ai.Policy=policy; router=policy; queue=new Dispatch(ai,history,router);
        Text="NEXUS AI Community   /   Core 0.23.1   ·   Локальная команда";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font=Ui.Font(14); ForeColor=Ui.White;BackColor=Ui.Bg; AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(960,650);
        var area=Screen.PrimaryScreen.WorkingArea;
        ClientSize=new Size(Math.Min(1180,area.Width-45),Math.Min(796,area.Height-65));
        DoubleBuffered=true;
        side=Add<Panel>(this);side.BackColor=Ui.Bar;
        var word=LabelFor(side,"NEXUS",Ui.Font(24,true),Ui.White);word.AutoEllipsis=false;word.AutoSize=true;word.Location=new Point(16,19);
        var aiTag=LabelFor(side,"AI",Ui.Font(24,true),Ui.Mint);aiTag.AutoSize=true;aiTag.Location=new Point(word.Right,19);
        version=LabelFor(side,"CORE 0.23.1",nameFont,Ui.Gray);version.SetBounds(156,20,102,31);version.TextAlign=ContentAlignment.MiddleRight;
        rooms=Add<ListBox>(side);rooms.IntegralHeight=false;rooms.BorderStyle=BorderStyle.None;
        rooms.DrawMode=DrawMode.OwnerDrawFixed;rooms.ItemHeight=38;rooms.BackColor=Ui.Bar;
        rooms.HandleCreated+=(s,e)=>Dark.SetWindowTheme(rooms.Handle,"DarkMode_Explorer",null);
        rooms.DrawItem+=PaintItem;
        foreach(int i in ids)rooms.Items.Add(i==0?"Общий чат":Agent.Name(i));
        rooms.SelectedIndexChanged+=(s,e)=>SwitchRoom();
        online=LabelFor(side,"Проверяю Ollama…",labelFont,Ui.Gray);
        route=LabelFor(side,"",smallFont,Ui.Gray);
        title=LabelFor(this,"",Ui.Font(22,true),Ui.White);
        hint=LabelFor(this,"",smallFont,Ui.Gray);
        check=ButtonFor(this,"Связь",Ui.Layer,Ui.White); clear=ButtonFor(this,"Очистить",Ui.Layer,Ui.White);
        toggle=ButtonFor(this,"Очередь  0",Ui.Active,Ui.Mint);
        speaker=Add<NightBox>(this);speaker.DropDownStyle=ComboBoxStyle.DropDownList;
        speaker.BackColor=Ui.Layer;speaker.ForeColor=Ui.White;speaker.FlatStyle=FlatStyle.Flat;
        foreach(int i in speakers)speaker.Items.Add(Agent.Name(i));
        speaker.SelectedIndex=Array.IndexOf(speakers,6);
        intro=Add<StartPanel>(this);
        intro.Choose=text=>{if(input.TextLength==0)input.Text=text;input.Focus();input.SelectionStart=input.TextLength;};
        log=Add<ChatHistory>(this);log.ScrollBars=RichTextBoxScrollBars.None;log.BackColor=Ui.Bg;log.ForeColor=Ui.White;log.Font=textFont;
        log.ReadOnly=true;log.BorderStyle=BorderStyle.None;log.DetectUrls=false;log.HideSelection=false;
        paper=Add<Panel>(this);paper.BackColor=Ui.Layer;
        input=Add<TextBox>(paper);input.Multiline=true;input.BorderStyle=BorderStyle.None;
        input.Font=textFont;input.ForeColor=Ui.White;input.BackColor=Ui.Layer;input.ScrollBars=ScrollBars.None;
        input.MaxLength=0;
        input.TextChanged+=(s,e)=>Count();
        input.KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.Enter && !e.Shift){e.SuppressKeyPress=true;if(send.Enabled)send.PerformClick();}
        };
        send=ButtonFor(paper,"Запустить",Ui.Mint,Ui.Bg);
        counter=LabelFor(paper,"",smallFont,Ui.Gray);
        bottom=Add<Panel>(this);bottom.BackColor=Ui.Bg;
        status=LabelFor(bottom,"",smallFont,Ui.Gray);
        stop=ButtonFor(bottom,"Остановить",Ui.Layer,Ui.Red);
        tray=Add<Panel>(this);tray.BackColor=Ui.Layer;tray.Visible=false;
        var trayTitle=LabelFor(tray,"Очередь задач",Ui.Font(19,true),Ui.White);trayTitle.SetBounds(18,9,248,42);
        var close=ButtonFor(tray,"Закрыть",Ui.Bar,Ui.White);close.SetBounds(400,12,94,34);
        close.Click+=(s,e)=>tray.Visible=false;
        current=LabelFor(tray,"",labelFont,Ui.Mint);current.SetBounds(18,53,475,36);
        pending=Add<ListBox>(tray);pending.BorderStyle=BorderStyle.None;pending.IntegralHeight=false;
        pending.HandleCreated+=(s,e)=>Dark.SetWindowTheme(pending.Handle,"DarkMode_Explorer",null);
        pending.BackColor=Ui.Bar;pending.ForeColor=Ui.White;pending.Font=Ui.Font(15);
        pending.SetBounds(18,99,476,198);
        unqueue=ButtonFor(tray,"Снять выбранную",Ui.Bar,Ui.White);unqueue.SetBounds(18,310,175,40);
        stopAll=ButtonFor(tray,"Остановить всё",Ui.Bar,Ui.Red);stopAll.SetBounds(318,310,176,40);
        tray.BringToFront();
        pending.SelectedIndexChanged+=(s,e)=>unqueue.Enabled=pending.SelectedItem is Job;
        unqueue.Click+=(s,e)=>{var job=pending.SelectedItem as Job;if(job!=null)queue.CancelPending(job.Id);};
        stopAll.Click+=(s,e)=>{if(Confirm("Остановить текущую задачу и удалить все ожидающие?")) queue.Stop(true);};
        clear.Click+=(s,e)=>{
            if(queue.Busy(room) || !Confirm("Удалить историю и сохранённый проект этого чата?"))return;
            try {history.Clear(room);Render();}catch(Exception ex){Error(ex.Message);}
        };
        stop.Click+=(s,e)=>queue.Stop(false);
        check.Click+=async(s,e)=>await Connect(false);
        toggle.Click+=(s,e)=>{tray.Visible=!tray.Visible;RefreshQueue();};
        send.Click+=(s,e)=>Submit();
        tips.SetToolTip(toggle,"Посмотреть и отменить ожидающие задачи");
        tips.SetToolTip(check,"Проверить модель в локальной Ollama");
        tips.SetToolTip(stop,"Остановить текущую задачу и перейти к следующей");
        tips.SetToolTip(online,LocalModel.Model);
        mapButton=ButtonFor(side,"◈   Карта агентов",Ui.Active,Ui.Mint);
        mapButton.Text="Карта агентов";mapButton.SetBounds(14,59,119,34);
        var learn=ButtonFor(side,"Академия",Ui.Active,Ui.Mint);learn.SetBounds(139,59,109,34);
        learn.Click+=(s,e)=>{
            if(academy==null||academy.IsDisposed){academy=new AcademyWindow(queue);academy.Show(this);}
            else{academy.WindowState=FormWindowState.Normal;academy.Activate();}
        };
        portrait=Add<Companion>(this);portrait.Visible=false;
        brain=new Brain{Policy=router,Dock=DockStyle.Fill,Visible=false};
        Controls.Add(brain);
        brain.Connection=()=>online.Text+"   /   "+router.Name;
        brain.Open=id=>{
            if(id>=0)rooms.SelectedIndex=Array.IndexOf(ids,id);
            brain.Visible=false;LayoutChat();
            if(input.Enabled)input.Focus();else rooms.Focus();
        };
        mapButton.Click+=(s,e)=>ShowMap();
        KeyPreview=true;
        KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.F2 || (e.KeyCode==Keys.Escape && brain.Visible)){
                if(brain.Visible)brain.Open(-1);else ShowMap();
                e.SuppressKeyPress=true;
            }
        };
        queue.Changed=(job,changed)=>{
            if(!closing){
                var run=queue.Running;
                brain.Activity(run==null?0:(run.TeamMode||run.Stage=="round") && run.Stage!="start"?run.ActiveAgent:run.Speaker);
            }
            if(closing)return;
            if(changed && job!=null && job.Room==room){
                Render();
                string lastStage=history.Read(room).Last().Stage;
                if(lastStage=="single"||lastStage=="report")portrait.Completed();
            }
            RefreshQueue();
        };
        queue.Failed=(job,reason)=>{
            if(closing)return;
            bool same=job.Room==room,empty=same?input.TextLength==0:String.IsNullOrEmpty(drafts[job.Room]);
            var recovery=queue.Decide("failure",empty?"empty":"filled",same?"same":"other",()=>empty?(same?"restore":"stash"):"keep");
            if(recovery=="restore")input.Text=job.Question;
            if(recovery=="stash")drafts[job.Room]=job.Question;
        };
        Frame();Resize+=(s,e)=>Arrange();
        FormClosing+=(s,e)=>{
            if(e.CloseReason==CloseReason.UserClosing && queue.Running!=null &&
                !Confirm("Остановить работу и закрыть Core? Ожидающие задачи будут сняты.")){e.Cancel=true;return;}
            closing=true; if(academy!=null)academy.Halt(); life.Cancel();queue.Stop(true);
        };
        if(live)Shown+=async(s,e)=>{ShowMap();await Connect(true);brain.Invalidate();};
        Arrange();rooms.SelectedIndex=0;
    }
    T Add<T>(Control parent) where T:Control,new() {
        var c=new T();parent.Controls.Add(c);return c;
    }
    Label LabelFor(Control p,string text,Font f,Color color) {
        var l=Add<Label>(p);l.Text=text;l.Font=f;l.ForeColor=color;l.TextAlign=ContentAlignment.MiddleLeft;
        l.AutoEllipsis=true;l.UseMnemonic=false;return l;
    }
    Button ButtonFor(Control p,string t,Color bg,Color fg) {
        var b=Add<ActionButton>(p);b.Text=t;b.BackColor=bg;b.ForeColor=fg;b.FlatStyle=FlatStyle.Flat;
        b.FlatAppearance.BorderSize=0;b.Font=labelFont;b.Cursor=Cursors.Hand;return b;
    }
    bool Confirm(string message) {
        return MessageBox.Show(this,message,"NEXUS AI",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void Error(string message){MessageBox.Show(this,message,"NEXUS AI",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void ShowMap(){
        if(room>0 && room<16)brain.Selected=room;
        tray.Visible=false;brain.Visible=true;brain.BringToFront();brain.Focus();LayoutChat();
    }
    void Arrange() {
        int w=stage.Width,h=stage.Height;
        if(w<900 || h<550)return;
        int left=290, width=w-left-27;
        side.SetBounds(0,0,262,h);
        rooms.SetBounds(10,99,242,h-177);
        rooms.ItemHeight=Math.Max(24,Math.Min(40,(h-177)/17));
        online.SetBounds(18,h-65,232,26);route.SetBounds(18,h-39,233,24);
        title.SetBounds(left,13,width-320,38);
        hint.SetBounds(left,50,width-2,26);
        speaker.SetBounds(left+146,20,Math.Min(width-460,161),32);
        check.SetBounds(w-332,15,76,37);clear.SetBounds(w-247,15,93,37);toggle.SetBounds(w-145,15,118,37);
        LayoutChat();
        paper.SetBounds(left,h-148,width,93);input.SetBounds(13,11,width-182,53);
        send.SetBounds(width-154,12,142,68);counter.SetBounds(12,65,width-173,23);
        bottom.SetBounds(left,h-48,width,43);status.SetBounds(0,0,width-135,37);stop.SetBounds(width-126,2,126,34);
        tray.SetBounds(w-540,64,513,368);
        intro.Invalidate();
    }
    void LayoutChat(){
        int width=stage.Width-317,height=stage.Height-250;
        if(width<460||height<150)return;
        var job=queue.Running;
        int role=job==null?0:(job.TeamMode||job.Stage=="round")&&job.Stage!="start"?job.ActiveAgent:job.Speaker;
        int id=room==6&&job!=null&&job.Room==6?role:useAvatar?room:job!=null&&room==job.Room?role:0;
        int margin=id==0?0:Math.Min(490,Math.Min(width-380,(int)(width*.39)));
        if(margin<130){margin=0;id=0;}
        intro.SetBounds(290,89,width-margin,height);log.Bounds=intro.Bounds;
        portrait.SetBounds(290+width-margin,89,margin,height);
        portrait.Present(id,id!=0&&role==id,brain.Visible);
    }
    void PaintItem(object sender,DrawItemEventArgs e) {
        if(e.Index<0)return;
        int id=ids[e.Index];bool selected=rooms.SelectedIndex==e.Index;
        var r=e.Bounds;var g=e.Graphics;
        using(var brush=new SolidBrush(selected?Ui.Active:Ui.Bar))g.FillRectangle(brush,r);
        if(selected) using(var brush=new SolidBrush(Ui.Mint))g.FillRectangle(brush,r.X,r.Y+4,3,r.Height-8);
        var color=selected?Ui.Mint:id==13?Ui.Gray:Ui.White;
        string name=id==0?"Общий чат":Agent.Name(id);
        Ui.Text(g,name,id==16||id==0?labelFont:nameFont,color,11,r.Y,id==16?202:id==0?164:89,r.Height);
        if(id!=0 && id!=16) {
            string role=id==7?"Безопасность":id==11?"Администратор":id==13?"На паузе":Agent.Role(id);
            Ui.Text(g,role,smallFont,id==13?Ui.Gold:Ui.Gray,101,r.Y,r.Width-115,r.Height);
        }
        if(queue.Busy(id))using(var b=new SolidBrush(Ui.Mint))g.FillEllipse(b,r.Width-11,r.Y+r.Height/2-3,6,6);
    }
    void SwitchRoom() {
        if(rooms.SelectedIndex<0)return;
        drafts[room]=input.Text;room=ids[rooms.SelectedIndex];input.Text=drafts[room]??"";
        speaker.Visible=room==0; tray.Visible=false;
        title.Text=room==16?"Командная задача":room==0?"Общий чат":Agent.Name(room);
        hint.Text=room==6?"/проект · /комиксы · /сроки · /план · /старт · /пауза · /пк":room==12?"Калькулятор   /   15% от 200   ·   √81   ·   2^8   ·   2x+3=7":room==16?"Автовыбор исполнителя    /    Одна попытка исправления    /    Без доступа к файлам":
            room==0?"/команда  ·  /все вопрос  ·  /знания  ·  /уроки  ·  /речь  ·  /рейтинг":Agent.Role(room)+"    /    Отдельный чат";
        if(history.Locked(room)){hint.Text="Не удалось прочитать историю. Файл сохранён без изменений.";hint.ForeColor=Ui.Red;}
        else hint.ForeColor=Ui.Gray;
        Render();RefreshQueue();
    }
    void Count() {
        int max=questionLimit;
        counter.Text=room==13?"Профиль отключён": "Enter   отправить      Shift + Enter   новая строка                     "+input.TextLength+" / "+max;
        counter.ForeColor=input.TextLength>max?Ui.Red:Ui.Gray;
    }
    void Line(string text,Font f,Color color) {
        log.SelectionStart=log.TextLength;log.SelectionLength=0;log.SelectionFont=f;log.SelectionColor=color;
        log.AppendText(text+"\n");
    }
    int renderedRoom=-1,renderedCount=0;
    Entry renderedLast;
    void Render() {
        var entries=history.Read(room);
        log.Visible=entries.Count!=0;intro.Visible=entries.Count==0;intro.Room=room;intro.Invalidate();
        bool append=room==renderedRoom && entries.Count<=130 && renderedCount>0 &&
                entries.Count==renderedCount+1 && entries[renderedCount-1]==renderedLast;
        if(!append)log.Clear();
        int offset=append?renderedCount:Math.Max(0,entries.Count-130);
        renderedRoom=room;renderedCount=entries.Count;renderedLast=entries.LastOrDefault();
        foreach(var m in entries.Skip(offset)){
            string titleText=Dispatch.Title(m.Stage);
            bool error=m.Stage=="draft"||m.Stage=="warning"||m.Stage=="error";
            Line(m.Who+(titleText==""?"":"   /   "+titleText)+"     ·     "+m.Time,labelFont,
                error?Ui.Red:m.Stage=="question"?Ui.Blue:Ui.Mint);
            Line(Russian.Display(m)+"\n",textFont,m.Stage=="note"?Ui.Gray:Ui.White);
        }
        if(log.Visible && Opacity>0){log.SelectionStart=log.TextLength;log.ScrollToCaret();}
    }
    int questionLimit=20000,chosenSpeaker=6;
    bool useAvatar;
    string cachedKey;
    string[] cachedView;
    void ApplyView(bool running){
        bool locked=history.Locked(room),busy=queue.Busy(room),any=history.Read(room).Count>0,full=queue.Waiting>=Dispatch.Limit;
        int choice=speaker.SelectedIndex<0?6:speakers[speaker.SelectedIndex];
        string key=room+","+String.Join(",",new[]{locked,running,full,busy,any,checking}.Select(b=>b?"1":"0"))+","+choice;
        if(key!=cachedKey || !router.Active){
            string reply=router.Call("screen "+key);
            cachedView=reply==null?null:reply.Split('|');cachedKey=key;
            if(cachedView!=null && cachedView.Length!=8){router.Disable();cachedView=null;}
        }
        var state=cachedView;
        if(state!=null){
            input.Enabled=state[0]=="1";send.Enabled=state[1]=="1";clear.Enabled=state[2]=="1";check.Enabled=state[3]=="1";
            send.Text=state[4];questionLimit=int.Parse(state[5]);chosenSpeaker=int.Parse(state[6]);useAvatar=state[7]=="1";
            return;
        }
        questionLimit=20000;chosenSpeaker=room==16?6:room==0?choice:room;
        useAvatar=room>0&&room<16;input.Enabled=room!=13&&!locked;send.Enabled=input.Enabled&&!full;
        clear.Enabled=!locked&&!busy&&any;check.Enabled=!checking&&!running;
        send.Text=room==13?"На паузе":running?"В очередь":room==16?"Запустить":"Отправить";
    }
    void RefreshQueue() {
        bool running=queue.Running!=null;
        route.Text="Ядро  /  "+router.Name+(router.Fallback?"  ·  резерв":router.Active?"  ·  "+router.NativeCalls:"");
        status.Text=queue.Status;tips.SetToolTip(status,status.Text);
        stop.Visible=running;
        toggle.Text="Очередь   "+queue.Waiting;
        ApplyView(running);LayoutChat();
        Count();rooms.Invalidate();
        var was=pending.SelectedItem;
        pending.BeginUpdate();pending.Items.Clear();
        foreach(var item in queue.Pending())pending.Items.Add(item);
        if(pending.Items.Count==0)pending.Items.Add("  Нет ожидающих задач");
        if(was is Job && pending.Items.Contains(was))pending.SelectedItem=was;
        pending.EndUpdate();
        current.Text=running?queue.Running.Label+"   /   "+queue.Status:"Сейчас ничего не выполняется";
        unqueue.Enabled=pending.SelectedItem is Job;stopAll.Enabled=running;
    }
    void Submit() {
        if(queue.Studying){Error("Академия заняла модель. Останови тренировку или дождись паузы.");return;}
        if(String.IsNullOrWhiteSpace(input.Text)){input.Focus();return;}
        try {
            ApplyView(queue.Running!=null);if(!send.Enabled)return;
            var j=new Job(room,chosenSpeaker,input.Text);
            input.Clear(); tray.Visible=false;
            if(!queue.Enqueue(j)){input.Text=j.Question;Error("Очередь заполнена или история недоступна.");}
            input.Focus();
        } catch(ArgumentException ex){Error(ex.Message);}
    }
    async Task Connect(bool start) {
        if(checking || closing)return;
        checking=true;check.Enabled=false;online.Text="Проверяю Ollama…";online.ForeColor=Ui.Gray;
        try {
            for(int i=0;i<5;i++){
                string status="error";
                try{status=await model.Check(life.Token)?"ready":"missing";}
                catch(Exception){if(closing)return;}
                if(closing)return;
                string decision=await Task.Run(()=>router.Call("connect "+(start?"auto":"manual")+" "+i+" "+status))
                    ??(status=="ready"?"online":status=="missing"?"install":!start||i==4?"offline":i==0?"start":"retry");
                if(closing)return;
                if(decision=="offline")break;
                if(decision=="online"||decision=="install"){
                    bool ok=decision=="online";
                    online.Text=ok?"●  Nemotron 3 Nano 4B":"Модель не найдена";online.ForeColor=ok?Ui.Mint:Ui.Gold;
                    return;
                }
                {
                    if(decision=="start") {
                        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Ollama","ollama.exe");
                        if(File.Exists(exe)) try{Process.Start(new ProcessStartInfo(exe,"serve"){UseShellExecute=false,CreateNoWindow=true});}catch(Exception){}
                    }
                }
                if(start && i<4)await Task.Delay(900,life.Token);
            }
            if(!closing){online.Text="Нет связи с Ollama";online.ForeColor=Ui.Red;}
        }catch(OperationCanceledException){}finally{checking=false;if(!closing)RefreshQueue();}
    }
    protected override void Dispose(bool disposing) {
        if(disposing){tips.Dispose();life.Dispose();nameFont.Dispose();smallFont.Dispose();textFont.Dispose();labelFont.Dispose();}
        base.Dispose(disposing);
    }
    internal void Exercise(string screenshot) {
        log.Visible=true;
        log.Text=String.Join("\n",Enumerable.Range(1,180).Select(i=>"Scroll test "+i));
        log.Select(0,0);log.ScrollToCaret();
        Func<int> firstLine=()=>SendMessage(log.Handle,0xCE,IntPtr.Zero,IntPtr.Zero).ToInt32();
        Action<int> wheel=delta=>SendMessage(log.Handle,0x20A,(IntPtr)(delta<<16),IntPtr.Zero);
        if((GetWindowLong(log.Handle,-16)&0x300000)!=0)throw new Exception("Native scroll bar visible");
        int top=firstLine();wheel(-120);int lower=firstLine();
        if(lower<=top)throw new Exception("Wheel down");
        wheel(120);if(firstLine()>=lower)throw new Exception("Wheel up");
        SendMessage(log.Handle,0x100,(IntPtr)34,IntPtr.Zero);
        if(firstLine()<=top)throw new Exception("PageDown");
        SendMessage(log.Handle,0x100,(IntPtr)33,IntPtr.Zero);
        if(firstLine()!=top)throw new Exception("PageUp");
        log.Clear();Render();
        Console.WriteLine("OK  Hidden scrollbar, mouse wheel and PageUp/PageDown");
        for(int i=0;i<ids.Length;i++) {
            rooms.SelectedIndex=i;
            if(log.ScrollBars!=RichTextBoxScrollBars.None||room!=ids[i]||send.Enabled==(room==13))throw new Exception("Room selector");
        }
        rooms.SelectedIndex=0;input.Text="Черновик";rooms.SelectedIndex=1;rooms.SelectedIndex=0;
        if(input.Text!="Черновик")throw new Exception("Draft");
        input.Clear();
        bool native=router.Active;
        foreach(var q in new[]{"приа","Привет!","Спроектируй очередь задач на Python"}){
            input.Text=q;send.PerformClick();
            var until=DateTime.UtcNow.AddSeconds(120);
            while(!queue.Idle.IsCompleted && DateTime.UtcNow<until){
                Application.DoEvents();System.Threading.Thread.Sleep(5);
            }
            var last=history.Read(16).Last();
            if(!queue.Idle.IsCompleted || last.Stage!=(q=="приа"?"clarify":q=="Привет!"?"hello":"report"))
                throw new Exception("Submit: "+q+" / "+last.Stage);
        }
        if(native&&!router.Active)throw new Exception("UI fallback");
        ShowMap();
        using(var view=new Bitmap(brain.Width,brain.Height)){
            brain.DrawToBitmap(view,brain.ClientRectangle);
            if(screenshot!=null)view.Save(screenshot+".map.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        brain.ClickTest(23);
        for(int i=1;i<=15;i++){
            brain.ClickTest(i);
            if(portrait.Identity!=i||!portrait.Visible||portrait.Left<log.Right)throw new Exception("Portrait layout "+i);
            if(room!=i || brain.Visible || send.Enabled==(i==13))throw new Exception("Map "+i);
            ShowMap();
        }
        brain.ClickTest(20);if(room!=0)throw new Exception("General");
        ShowMap();brain.ClickTest(24);brain.ClickTest(2);
        if(brain.Visible || room!=2)throw new Exception("3D transition");
        portrait.Present(2,true,false);
        if(!portrait.Animated)throw new Exception("Animation did not start");
        portrait.Present(2,false,false);
        if(portrait.Animated)throw new Exception("Animation did not stop");
        Console.WriteLine("OK  Instant chats, 15 portraits and animation state");
        ShowMap();brain.ClickTest(21);if(room!=16)throw new Exception("Team");
        if(native&&!router.Active)throw new Exception("Map fallback");
        Console.WriteLine("OK  Neural map: 15 agents, ORACLE paused, general, team, 2D and 3D");
        if(screenshot!=null) {
            online.Text="Автономная проверка";
            using(var bmp=new Bitmap(ClientSize.Width,ClientSize.Height)){
                using(var all=new Bitmap(Width,Height)){
                    DrawToBitmap(all,new Rectangle(0,0,Width,Height));
                    var offset=PointToScreen(Point.Empty);
                    using(var g=Graphics.FromImage(bmp))g.DrawImageUnscaled(all,Left-offset.X,Top-offset.Y);
                }
                bmp.Save(screenshot,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
    [STAThread] static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using(var mutex=new Mutex(true,@"Local\NexusAICommunity_23",out first)) {
            if(!first){MessageBox.Show("NEXUS AI Core 0.23.1 уже открыт.");return;}
            try {
                string app=AppDomain.CurrentDomain.BaseDirectory;
                string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NexusAI-Community","v23");
                var router=new Router(Path.Combine(app,"NexusRoute.exe"),true);
                router.Required=true;
                if(!router.Active)throw new InvalidDataException("Проверь NexusRoute.exe и контрольную сумму Blood.");
                using(var model=new LocalModel())
                using(var window=new Nexus(home,model,router,true))Application.Run(window);
            }catch(Exception e){MessageBox.Show(e.Message,"NEXUS AI Core");}
        }
    }
}
