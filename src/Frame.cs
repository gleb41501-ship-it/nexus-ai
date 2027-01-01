using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Linq;

internal sealed partial class Nexus {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr handle,int index);
    Panel stage;
    Button maximize;
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    static GraphicsPath Outline(int w,int h){
        var p=new GraphicsPath();int r=34;
        p.AddArc(0,0,r,r,180,90);p.AddArc(w-r,0,r,r,270,90);
        p.AddArc(w-r,h-r,r,r,0,90);p.AddArc(0,h-r,r,r,90,90);p.CloseFigure();return p;
    }
    void ToggleWindow(){
        MaximizedBounds=Screen.FromControl(this).WorkingArea;
        WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
    }
    void Frame(){
        FormBorderStyle=FormBorderStyle.None;
        BackColor=Color.FromArgb(6,15,28);
        stage=new Panel{BackColor=Ui.Bg};
        foreach(Control item in Controls.Cast<Control>().Reverse().ToArray()){stage.Controls.Add(item);item.BringToFront();}
        Controls.Add(stage);
        var close=ButtonFor(this,"×",BackColor,Ui.Red);
        maximize=ButtonFor(this,"□",BackColor,Ui.Blue);
        var min=ButtonFor(this,"—",BackColor,Ui.Blue);
        close.Click+=(s,e)=>Close();maximize.Click+=(s,e)=>ToggleWindow();
        min.Click+=(s,e)=>WindowState=FormWindowState.Minimized;
        close.AccessibleName="Закрыть";maximize.AccessibleName="Развернуть или восстановить";min.AccessibleName="Свернуть";
        foreach(var b in new[]{close,maximize,min})b.Font=Ui.Font(18);
        Action adjust=()=>{
            if(WindowState==FormWindowState.Minimized)return;
            int w=ClientSize.Width,h=ClientSize.Height;
            if(w<200||h<100)return;
            bool full=WindowState==FormWindowState.Maximized;
            using(var path=Outline(w,h)){Region=full?null:new Region(path);}
            int pad=full?0:5;
            stage.SetBounds(pad,37,w-pad*2,h-37-pad);
            min.SetBounds(w-144,5,43,29);maximize.SetBounds(w-99,5,43,29);close.SetBounds(w-54,5,43,29);
            maximize.Text=full?"❐":"□";Invalidate();
        };
        Resize+=(s,e)=>adjust();adjust();
        Paint+=(s,e)=>{
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            if(WindowState==FormWindowState.Normal)using(var path=Outline(Width-1,Height-1))using(var pen=new Pen(Color.FromArgb(37,76,114)))g.DrawPath(pen,path);
            g.FillEllipse(Brushes.DeepSkyBlue,19,15,7,7);
            Ui.Text(g,"NEURAL    /    CORE  0.23.1",smallFont,Ui.Gray,36,3,242,30);
        };
        MouseDoubleClick+=(s,e)=>{if(e.Y<37)ToggleWindow();};
        MouseDown+=(s,e)=>{
            if(e.Button!=MouseButtons.Left||WindowState!=FormWindowState.Normal||e.Clicks>1)return;
            int x=e.X,y=e.Y;
            int hit=y<5?(x<18?13:x>Width-18?14:12):y>=Height-5?(x<18?16:x>Width-18?17:15):x<5?10:x>=Width-5?11:2;
            ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)hit,IntPtr.Zero);
        };
    }
}
