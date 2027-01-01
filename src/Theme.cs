using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class Ui {
    public static readonly Color Bg=Color.FromArgb(5,12,23), Bar=Color.FromArgb(9,20,36),
        Layer=Color.FromArgb(14,32,54), Line=Color.FromArgb(44,55,72), Active=Color.FromArgb(12,50,87),
        White=Color.FromArgb(235,240,247), Gray=Color.FromArgb(158,174,197), Mint=Color.FromArgb(75,193,255),
        Blue=Color.FromArgb(147,184,255),Gold=Color.FromArgb(247,188,121),Red=Color.FromArgb(255,144,141);
    public static Font Font(int size,bool bold=false) {
        return new Font("Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
    }
    public static void Text(Graphics g,string value,Font font,Color color,int x,int y,int w,int h) {
        TextRenderer.DrawText(g,value,font,new Rectangle(x,y,Math.Max(1,w),h),color,
            TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|
            TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
    }
}
internal sealed class ActionButton : Button {
    protected override void OnPaint(PaintEventArgs e) {
        if(Enabled){base.OnPaint(e);return;}
        e.Graphics.Clear(BackColor);
        TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Ui.Gray,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
    }
}
internal sealed class StartPanel : Control {
    public int Room=16;
    public Action<string> Choose;
    readonly Font head=Ui.Font(26,true),normal=Ui.Font(15),sm=Ui.Font(13,true),number=Ui.Font(14,true);
    public StartPanel(){DoubleBuffered=true;BackColor=Ui.Bg;TabStop=false;}
    protected override void Dispose(bool disposing) {
        if(disposing){head.Dispose();normal.Dispose();sm.Dispose();number.Dispose();}
        base.Dispose(disposing);
    }
    Rectangle Example {get{return new Rectangle(2,Math.Min(Height-60,370),Width-5,49);}}
    const string sample="Спроектируй локальную очередь задач с отменой и предложи три теста.";
    protected override void OnMouseMove(MouseEventArgs e) {
        Cursor=Room==16 && Example.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }
    protected override void OnClick(EventArgs e) {
        if(Room==16 && Example.Contains(PointToClient(Cursor.Position)) && Choose!=null) Choose(sample);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics; int w=Width;
        if(w<80 || Height<60)return;
        if(Room!=16){
            Ui.Text(g,Room==0?"ОБЩАЯ ИСТОРИЯ":Room==13?"ПРОФИЛЬ НА ПАУЗЕ":"ЛИЧНАЯ ИСТОРИЯ",sm,Room==13?Ui.Gold:Ui.Mint,3,44,w-6,20);
            Ui.Text(g,Room==0?"Выбери, кто ответит":Agent.Role(Room),head,Ui.White,2,75,w-4,38);
            string info=Room==13 ? "Работа с Trading AI приостановлена. Данные проекта не подключены." : Agent.Brief(Room);
            TextRenderer.DrawText(g,info,normal,new Rectangle(3,132,w-30,95),Ui.Gray,TextFormatFlags.WordBreak|TextFormatFlags.NoPadding);
            Ui.Text(g,"Ответы создаёт локальная модель. Содержимое других чатов ей не передаётся.",normal,Ui.Gray,3,238,w-6,30);
            return;
        }
        int offset=Height>470?24:0;
        Ui.Text(g,"6 РОЛЕЙ    /    1 ЛОКАЛЬНАЯ МОДЕЛЬ",sm,Ui.Mint,3,offset+4,w-6,22);
        Ui.Text(g,"Как работает команда",head,Ui.White,2,offset+33,w-4,40);
        Ui.Text(g,"Участники отвечают по очереди. Код и тесты остаются предложениями.",normal,Ui.Gray,3,offset+78,w-5,25);
        int start=offset+121, step=Math.Min(56,(Example.Y-start-13)/4);
        var names=new[]{"NEXUS   /   ATLAS","ИСПОЛНИТЕЛЬ","ПРОВЕРКА   /   ARGUS","MEMORY   /   NEXUS"};
        var labels=new[]{"Уточняют задачу и проектируют решение","Готовит решение и исправляет его по запросу","Предлагают тесты и проверяют логику","Сохраняют заметку и готовят итоговый ответ"};
        for(int i=0;i<4;i++){
            int y=start+i*step;
            using(var pen=new Pen(Ui.Line))g.DrawLine(pen,3,y,w-5,y);
            Ui.Text(g,"0"+(i+1),number,Ui.Mint,4,y,31,step);
            Ui.Text(g,names[i],sm,Ui.White,48,y,154,step);
            Ui.Text(g,labels[i],normal,Ui.Gray,211,y,w-217,step);
        }
        var box=Example;
        using(var b=new SolidBrush(Ui.Bar))g.FillRectangle(b,box);
        Ui.Text(g,"Пример",sm,Ui.Mint,16,box.Y,73,box.Height);
        Ui.Text(g,sample,normal,Ui.White,92,box.Y,w-132,box.Height);
        Ui.Text(g,"↗",normal,Ui.Mint,w-29,box.Y,26,box.Height);
    }
}
