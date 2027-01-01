using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

internal sealed class AcademyWindow:Form {
    readonly Dispatch queue;
    readonly Academy school;
    readonly ComboBox agent=new NightBox(),mode=new NightBox(),runs=new NightBox();
    readonly Label state=new Label(),score=new Label();
    readonly NightText details=new NightText();
    readonly Panel graph=new Panel();
    readonly Button go=new ActionButton(),cancel=new ActionButton();
    readonly int[] ids=Enumerable.Range(1,15).Where(Agent.Enabled).ToArray();
    CancellationTokenSource life;
    bool leaving;
    void Place(Control c,int x,int y,int w,int h,string t){
        Controls.Add(c);c.SetBounds(x,y+36,w,h);c.Text=t;c.ForeColor=Ui.White;c.BackColor=Ui.Layer;
        var label=c as Label;
        if(label!=null){label.BackColor=Ui.Bg;label.TextAlign=ContentAlignment.MiddleLeft;}
        var box=c as ComboBox;if(box!=null)box.DropDownStyle=ComboBoxStyle.DropDownList;
        var btn=c as Button;if(btn!=null){btn.FlatStyle=FlatStyle.Flat;btn.FlatAppearance.BorderSize=0;}
    }
    public AcademyWindow(Dispatch d){
        queue=d;school=d.School;
        Text="NEXUS AI   /   Академия";BackColor=Ui.Bg;Font=Ui.Font(15);AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;MaximizeBox=false;StartPosition=FormStartPosition.CenterParent;
        ClientSize=new Size(850,676);Dark.Header(this,true);
        var heading=new Label();Place(heading,24,12,370,40,"Академия   /   14 профилей");heading.Font=Ui.Font(24,true);
        var report=new Button();Place(report,409,14,230,34,"Рейтинг и отчёты");report.ForeColor=Ui.Mint;
        report.Click+=(s,e)=>ViewReport();
        var export=new Button();Place(export,650,14,176,34,"Экспорт JSONL");
        export.Click+=(s,e)=>{
            using(var dlg=new SaveFileDialog{FileName="Nexus-Practice-023.jsonl",Filter="JSON Lines|*.jsonl"}){
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                try{school.Export(dlg.FileName);MessageBox.Show(this,"Сохранено 1050 эталонных примеров практики. Экзамены и чаты исключены.");}
                catch(Exception ex){MessageBox.Show(this,ex.Message);}
            }
        };
        Place(agent,24,61,200,34,"");Place(mode,236,61,296,34,"");
        foreach(int id in ids)agent.Items.Add(Agent.Name(id)+"  ·  "+Agent.Role(id));
        agent.DropDownWidth=300;
        mode.Items.AddRange(new[]{"Один агент · 4 задачи + повторы","Все агенты · 56 задач + повторы","Ночь · до 8 часов, 16 раундов"});
        mode.DropDownWidth=365;mode.SelectedIndex=0;
        Place(go,546,59,135,36,"Начать");go.BackColor=Ui.Active;go.ForeColor=Ui.Mint;
        Place(cancel,693,59,132,36,"Остановить");cancel.ForeColor=Ui.Red;cancel.Enabled=false;
        Place(state,24,101,806,32,school.Problem==""?"Ночью новый раунд начинается каждые 30 минут. Оставь программу открытой.":school.Problem);
        state.ForeColor=Ui.Gold;go.Enabled=school.Problem=="";
        Place(score,24,141,802,32,"");score.Font=Ui.Font(17,true);
        Place(graph,24,179,802,142,"");graph.Paint+=Plot;
        Place(runs,24,338,802,32,"");Place(details,24,379,802,235,"");
        details.Multiline=true;details.Attach(this,details.Bounds);details.ReadOnly=true;details.BorderStyle=BorderStyle.None;
        agent.SelectedIndexChanged+=(s,e)=>RefreshRows();
        runs.SelectedIndexChanged+=(s,e)=>ShowResult();
        go.Click+=async(s,e)=>await BeginStudy();
        cancel.Click+=(s,e)=>Halt();
        FormClosing+=(s,e)=>{leaving=true;Halt();};
        agent.SelectedIndex=0;
    }
    void ViewReport(){
        using(var f=new Form{FormBorderStyle=FormBorderStyle.None,Font=Ui.Font(15),Text="Академия   /   Результаты",ClientSize=new Size(780,570),StartPosition=FormStartPosition.CenterParent,BackColor=Ui.Bg}){
            Dark.Header(f,false);
            var box=new NightText{WordWrap=true,Font=new Font("Consolas",11),BackColor=Ui.Layer,ForeColor=Ui.White,BorderStyle=BorderStyle.None};
            var tabs=new NightBox{Bounds=new Rectangle(18,50,744,34),DropDownStyle=ComboBoxStyle.DropDownList,Font=Ui.Font(17)};
            tabs.Items.AddRange(new[]{"Рейтинг всех профилей","Последний запуск","Утренний отчёт"});
            tabs.SelectedIndexChanged+=(s,e)=>{box.Text=tabs.SelectedIndex==0?school.Ranking():school.Latest(tabs.SelectedIndex==2);box.SelectionStart=0;box.ScrollToCaret();};
            f.Controls.Add(box);box.Attach(f,new Rectangle(18,95,744,456));f.Controls.Add(tabs);tabs.SelectedIndex=0;
            f.ShowDialog(this);
        }
    }
    public void Halt(){if(life!=null)life.Cancel();}
    Academy.Result[] History(){return school.Rows.Where(r=>r.Id==ids[agent.SelectedIndex]).Reverse().ToArray();}
    void RefreshRows(){
        var rows=History();
        score.Text="Экзамен   /   "+Agent.Name(ids[agent.SelectedIndex])+"      "+(rows.Length==0?"Пока нет оценок":"Последний результат   "+rows[0].Score+"/2     ·     Раундов   "+rows.Length);
        graph.Invalidate();runs.Items.Clear();
        foreach(var r in rows)runs.Items.Add(r.Time+(r.Level==0?"   Архив 0.22":"   Ур. "+r.Level+"   Исправлено "+r.Recovered+"/"+r.Tries)+"     Практика  "+r.Learn+"/2     Экзамен  "+r.Score+"/2");
        if(rows.Length>0)runs.SelectedIndex=0;
        else details.Text="Два упражнения и два задания для проверки. В каждом блоке есть вопрос по роли и расчёт.\r\n\r\nПосле ошибки агент получает подсказку. В журнале сохраняются только завершённые раунды агента.\r\n\r\nОценка относится к этим заданиям. Веса модели не меняются.";
    }
    void ShowResult(){
        var rows=History();
        if(runs.SelectedIndex<0||runs.SelectedIndex>=rows.Length)return;
        string tips=school.Tips(ids[agent.SelectedIndex]);
        details.Text=(tips.Trim()==""?"":"Текущая подсказка   ·   "+tips+"\r\n\r\n")+rows[runs.SelectedIndex].Details;
        details.SelectionStart=0;details.ScrollToCaret();
    }
    void Plot(object sender,PaintEventArgs e){
        if(agent.SelectedIndex<0)return;
        var g=e.Graphics;var rows=History().Where(x=>x.Level>0).Take(16).Reverse().ToArray();
        using(var line=new Pen(Ui.Line))using(var pen=new Pen(Ui.Mint,2))using(var dot=new SolidBrush(Ui.Mint)){
            for(int i=0;i<3;i++){int y=103-41*i;g.DrawLine(line,50,y,780,y);Ui.Text(g,i+"/2",Font,Ui.Gray,10,y-12,40,24);}
            Point prev=Point.Empty;
            for(int i=0;i<rows.Length;i++){
                var p=new Point(62+706*i/Math.Max(1,rows.Length-1),103-41*rows[i].Score);
                if(i>0)g.DrawLine(pen,prev,p);
                g.FillEllipse(dot,p.X-4,p.Y-4,8,8);prev=p;
            }
            Ui.Text(g,rows.Length==0?"Здесь появится график экзаменов":"Без подсказок · с 0.23   ·   от ранних к поздним",Font,Ui.Gray,50,113,690,25);
        }
    }
    async Task BeginStudy(){
        if(life!=null||queue.Studying||queue.Running!=null||queue.Waiting!=0){state.Text="Дождись завершения текущей задачи.";return;}
        bool night=mode.SelectedIndex==2;
        int[] group=mode.SelectedIndex==0?new[]{ids[agent.SelectedIndex]}:ids;
        life=new CancellationTokenSource();
        var token=life.Token;
        if(night)life.CancelAfter(TimeSpan.FromHours(8));
        mode.Enabled=go.Enabled=false;cancel.Enabled=true;
        string session=Guid.NewGuid().ToString("N");
        int done=0,passed=0;string status="Готово";
        try{
            for(int round=1;round<=(night?16:1);round++){
                var next=DateTime.Now.AddMinutes(30);
                foreach(int id in group){
                    token.ThrowIfCancellationRequested();
                    while(queue.Running!=null||queue.Waiting!=0){state.Text="Жду окончания диалога…";await Task.Delay(1500,token);}
                    queue.Studying=true;
                    try{
                        await school.Study(id,token,t=>state.Text="Раунд "+round+"   /   "+t+"    ·    Завершено занятий: "+done,session,night);
                    }finally{queue.Studying=false;}
                    done++;if(night)school.SaveNight(session);passed+=school.Rows.Last().Score;if(!leaving)RefreshRows();
                    await Task.Delay(100,token);
                }
                if(!night||round==16)break;
                state.Text="Завершено раундов: "+round+"    ·    Следующий в "+next.ToString("HH:mm")+"    ·    Чат доступен";
                var delay=next-DateTime.Now;
                if(delay.TotalMilliseconds>0)await Task.Delay(delay,token);
            }
        }catch(OperationCanceledException){status=token.IsCancellationRequested?"Остановлено":"Модель не ответила вовремя";}
        catch(InvalidDataException ex){status=ex.Message;}
        catch(Exception ex){status=ex is IOException||ex is UnauthorizedAccessException?"Ошибка записи журнала":"Проверь Ollama и модель Nemotron";}
        finally{
            life.Dispose();life=null;
            if(!leaving){state.Text=status+"   ·   Завершено занятий: "+done+(done>0?"   ·   Экзамен: "+passed+"/"+(2*done):"");mode.Enabled=go.Enabled=true;cancel.Enabled=false;}
        }
    }
}
