using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Dark {
    [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] internal static extern int SetWindowTheme(IntPtr h,string name,string list);
    internal static void Header(Form f,bool minimize){
        f.FormBorderStyle=FormBorderStyle.None;
        var bar=new Panel{Bounds=new Rectangle(0,0,f.ClientSize.Width,36),Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top,BackColor=Ui.Bar};
        f.Controls.Add(bar);
        bar.Paint+=(s,e)=>Ui.Text(e.Graphics,f.Text,f.Font,Ui.Mint,20,0,bar.Width-130,36);
        bar.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(f.Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};
        for(int i=0;i<(minimize?2:1);i++){
            bool close=i==0;
            var b=new Button{Text=close?"×":"—",AccessibleName=close?"Закрыть":"Свернуть",FlatStyle=FlatStyle.Flat,
                Bounds=new Rectangle(bar.Width-46*(i+1),0,46,36),Anchor=AnchorStyles.Top|AnchorStyles.Right,
                BackColor=Ui.Bar,ForeColor=close?Ui.Red:Ui.Blue,Font=Ui.Font(18)};
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Ui.Active;
            b.Click+=(s,e)=>{if(close)f.Close();else f.WindowState=FormWindowState.Minimized;};
            bar.Controls.Add(b);
        }
        f.Paint+=(s,e)=>{using(var p=new Pen(Ui.Line))e.Graphics.DrawRectangle(p,0,0,f.ClientSize.Width-1,f.ClientSize.Height-1);};
        bar.BringToFront();
    }
}
internal sealed class NightBox:ComboBox {
    [StructLayout(LayoutKind.Sequential)]struct Info {
        public int size;public Rectangle item,button;public int state;public IntPtr combo,edit,list;
    }
    [DllImport("user32.dll")]static extern bool GetComboBoxInfo(IntPtr h,ref Info i);
    public NightBox(){
        DrawMode=DrawMode.OwnerDrawFixed;DropDownStyle=ComboBoxStyle.DropDownList;FlatStyle=FlatStyle.Flat;
        ItemHeight=25;BackColor=Ui.Layer;ForeColor=Ui.White;MaxDropDownItems=14;
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        var i=new Info{size=Marshal.SizeOf(typeof(Info))};
        if(GetComboBoxInfo(Handle,ref i)&&i.list!=IntPtr.Zero)Dark.SetWindowTheme(i.list,"DarkMode_Explorer",null);
    }
    protected override void OnDrawItem(DrawItemEventArgs e){
        bool highlight=(e.State&DrawItemState.Selected)!=0;
        using(var fill=new SolidBrush(highlight?Ui.Active:Ui.Layer))e.Graphics.FillRectangle(fill,e.Bounds);
        if(e.Index>=0&&e.Index<Items.Count)Ui.Text(e.Graphics,GetItemText(Items[e.Index]),Font,highlight?Ui.Mint:Ui.White,e.Bounds.X+8,e.Bounds.Y,e.Bounds.Width-16,e.Bounds.Height);
    }
    void Face(Graphics g){
        int w=ClientSize.Width,h=ClientSize.Height,cy=h/2;
        if(w<30||h<5)return;
        using(var fill=new SolidBrush(Ui.Layer))g.FillRectangle(fill,0,0,w,h);
        using(var p=new Pen(Focused?Ui.Mint:Ui.Line))g.DrawRectangle(p,0,0,w-1,h-1);
        Ui.Text(g,Text,Font,Enabled?Ui.White:Ui.Gray,10,0,w-37,h);
        using(var p=new Pen(Enabled?Ui.Mint:Ui.Gray,1.6f))g.DrawLines(p,new[]{new Point(w-21,cy-2),new Point(w-16,cy+3),new Point(w-11,cy-2)});
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg==15&&IsHandleCreated){using(var g=Graphics.FromHwnd(Handle))Face(g);}
        if((m.Msg==0x318||m.Msg==0x317)&&m.WParam!=IntPtr.Zero){using(var g=Graphics.FromHdc(m.WParam))Face(g);}
        if(m.Msg==7||m.Msg==8||m.Msg==10)Invalidate();
    }
}
internal sealed class NightText:TextBox {
    int delta;
    public NightText(){Multiline=true;ReadOnly=true;BorderStyle=BorderStyle.None;ScrollBars=ScrollBars.None;BackColor=Ui.Layer;ForeColor=Ui.White;}
    public int First {get{return (int)Dark.SendMessage(Handle,0xCE,IntPtr.Zero,IntPtr.Zero);}}
    public void Scroll(int lines){Dark.SendMessage(Handle,0xB6,IntPtr.Zero,(IntPtr)lines);}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x20A){
            delta+=(short)(m.WParam.ToInt64()>>16);
            int n=SystemInformation.MouseWheelScrollLines;
            Scroll(-(delta/120)*(n<0?Height/Font.Height:n));delta%=120;return;
        }
        base.WndProc(ref m);
        if(m.Msg==0xB6||m.Msg==0x100||m.Msg==0x115||m.Msg==15){if(Track!=null)Track.Invalidate();}
    }
    public Panel Track;
    public void Attach(Form f,Rectangle area){
        Bounds=new Rectangle(area.X,area.Y,area.Width-16,area.Height);
        Track=new Panel{BackColor=Ui.Layer,Bounds=new Rectangle(Right,Top,16,Height),Cursor=Cursors.Hand};
        f.Controls.Add(Track);
        Track.Paint+=(s,e)=>{
            int count=(int)Dark.SendMessage(Handle,0xBA,IntPtr.Zero,IntPtr.Zero);
            int page=Math.Max(1,Height/Font.Height);
            if(count<=page)return;
            int len=Math.Max(22,Height*page/count);
            int y=(Height-len)*Math.Min(First,count-page)/Math.Max(1,count-page);
            using(var b=new SolidBrush(Color.FromArgb(53,99,136)))e.Graphics.FillRectangle(b,5,y,5,len);
        };
        MouseEventHandler move=(s,e)=>{
            if(e.Button!=MouseButtons.Left)return;
            int count=(int)Dark.SendMessage(Handle,0xBA,IntPtr.Zero,IntPtr.Zero);
            int page=Math.Max(1,Height/Font.Height);
            int target=Math.Max(0,Math.Min(count-page,(int)((double)e.Y/Height*count)-page/2));
            Scroll(target-First);
        };
        Track.MouseDown+=move;Track.MouseMove+=move;
        Track.MouseWheel+=(s,e)=>Scroll(-3*e.Delta/120);
    }
}
