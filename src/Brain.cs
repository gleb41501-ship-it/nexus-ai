using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class Brain : Control {
    struct Dot {public double x,y,z; public int power;}
    readonly List<Dot> cloud=new List<Dot>();
    readonly Random rng=new Random(41);
    readonly int[] agents={1,8,2,7,3,9,10,11,4,12,5,14,6,15,13};
    readonly Rectangle[] labels=new Rectangle[17];
    readonly Dot[] hubs=new Dot[17];
    readonly PointF[] nodes=new PointF[17];
    readonly Timer timer=new Timer{Interval=40};
    readonly Font brand=Ui.Font(22,true), normal=Ui.Font(14,true), small=Ui.Font(13);
    public Action<int> Open;
    internal Router Policy;
    public Func<string> Connection;
    public int Selected=2;
    int hover,active,previous;
    double angle,tilt,time,zoom=1,signal;
    bool flat,paused,drag;
    Point last;
    Bitmap frame;
    int[] buf;
    double ca,sa,ct,st,scale,ox,oy;
    double R(){return rng.NextDouble();}
    public Brain(){
        DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(3,8,17);
        for(int i=0;i<agents.Length;i++){
            int side=i<8?-1:1;
            double y=-.48+(i%8)*.111;
            hubs[agents[i]]=new Dot{x=side*(.25+R()*.315),y=y,z=.24+R()*.18};
        }
        for(int i=0;i<96000;i++){
            double a=R()*Math.PI*2,b=R()*2-1,k=Math.Sqrt(1-b*b);
            double x=k*Math.Cos(a),z=k*Math.Sin(a),y=b;
            double f=Math.Sin(12*x+3*Math.Sin(y*5+z*4))+Math.Sin(14*y+2*Math.Cos(9*x+z*5))+Math.Cos(z*17+x*4);
            double g=Math.Abs(f),fold=Math.Exp(-g*g*7);
            double r=1-.093*fold+.015*Math.Sin(26*x+11*y)-.027*R();
            double Y=y*.645*r-.125+.07*x+.10*x*x;
            if(y>0)Y-=.16*Math.Exp(-Math.Pow((x+.48)*5,2))*y;
            double Z=z*.63*r;
            Y+=.115*Math.Exp(-Z*Z*160)*Math.Max(0,-y);
            var p=new Dot{x=x*r,y=Y,z=Z,power=(int)((.15+R()*R())*(.23+1.6*Math.Exp(-Math.Pow((g-.66)*2.4,2)))*212)};
            if(i%6==0){double s=R();p.x*=s;p.y*=s;p.z*=s;p.power=30;}
            cloud.Add(p);
        }
        for(int i=0;i<17000;i++){
            double a=R()*6.283,b=R()*2-1,k=Math.Sqrt(1-b*b),r=1+.035*Math.Sin(57*b);
            cloud.Add(new Dot{x=.47+.31*k*Math.Cos(a)*r-.08*b,y=.445+.20*b,z=.35*k*Math.Sin(a)*r,power=(int)(R()*150)});
        }
        for(int i=0;i<6000;i++){
            double a=R()*6.283,t=R(),r=.085+.12*Math.Pow(1-t,4);
            cloud.Add(new Dot{x=.08+t*.14+r*Math.Cos(a),y=.32+.52*t,z=r*Math.Sin(a),power=(int)(R()*110)});
        }
        timer.Tick+=(s,e)=>{
            if(!Visible){timer.Stop();return;}if(FindForm()!=null && FindForm().WindowState==FormWindowState.Minimized)return;
            if(!paused)time+=.04;
            if(!flat&&!paused&&!drag&&hover==0)angle+=.002;
            if(signal>0)signal-=.035;
            if(!paused||signal>0)Invalidate();
        };
        VisibleChanged+=(s,e)=>{timer.Enabled=Visible;if(Visible){hover=0;drag=false;Invalidate();}};
    }
    public void Activity(int id){
        if(active!=id){previous=active;active=id;signal=1;}
        Invalidate();
    }
    PointF Project(Dot d){
        double x=d.x*ca-d.z*sa,z=d.x*sa+d.z*ca;
        return new PointF((float)(ox+scale*x),(float)(oy+scale*(d.y*ct-z*st)));
    }
    void Add(int i,int v){
        int c=buf[i];
        buf[i]=(Math.Min(255,(c>>16)+v*6/10)<<16)|(Math.Min(255,((c>>8)&255)+v*8/10)<<8)|Math.Min(255,(c&255)+v*14/10);
    }
    void DrawCloud(Graphics g){
        int w=Width,h=Height;
        if(frame==null||frame.Width!=w||frame.Height!=h){
            if(frame!=null)frame.Dispose();
            frame=new Bitmap(w,h,PixelFormat.Format32bppRgb);buf=new int[w*h];
        }
        for(int y=0;y<h;y++){
            double t=(y-h*.45)/h;
            int c=0x030711+(int)(11*Math.Exp(-t*t*10))*0x102;
            for(int j=y*w;j<(y+1)*w;j++)buf[j]=c;
        }
        ca=Math.Cos(flat?0:angle);sa=Math.Sin(flat?0:angle);
        ct=Math.Cos(flat?0:tilt);st=Math.Sin(flat?0:tilt);
        scale=Math.Min(w*.332,(h-170)*.59)*zoom;
        ox=w*.5;oy=h*.50;
        foreach(var d in cloud){
            var p=Project(d);int x=(int)p.X,y=(int)p.Y;
            if(x<2||y<79||x>=w-2||y>=h-81)continue;
            double depth=(d.x*sa+d.z*ca)*ct+d.y*st;
            int v=(int)(d.power*(.57+.86*depth)*(.92-.36*d.x-.32*d.y));
            if(v<2)continue;
            int n=y*w+x;Add(n,v);v/=4;
            Add(n-1,v);Add(n+1,v);Add(n-w,v);Add(n+w,v);
        }
        var data=frame.LockBits(ClientRectangle,ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
        Marshal.Copy(buf,0,data.Scan0,buf.Length);frame.UnlockBits(data);
        g.DrawImageUnscaled(frame,0,0);
    }
    void Glow(Graphics g,PointF p,float r){
        using(var path=new GraphicsPath()){
            path.AddEllipse(p.X-r,p.Y-r,2*r,2*r);
            using(var b=new PathGradientBrush(path)){
                b.CenterColor=Color.FromArgb(220,0,139,255);b.SurroundColors=new[]{Color.FromArgb(0,0,93,255)};
                g.FillPath(b,path);
            }
        }
        g.FillEllipse(Brushes.White,p.X-3,p.Y-3,6,6);
    }
    Rectangle Box(int id){
        switch(id){
            case 20:return new Rectangle(192,19,108,36);
            case 21:return new Rectangle(307,19,161,36);
            case 22:return new Rectangle(476,19,116,36);
            case 23:return new Rectangle(Width-211,19,55,36);
            case 24:return new Rectangle(Width-150,19,55,36);
            case 25:return new Rectangle(Width-89,19,64,36);
            default:return new Rectangle(Width/2-178,Height-69,356,44);
        }
    }
    void Chip(Graphics g,Rectangle b,string text,bool on,bool off){
        using(var fill=new SolidBrush(on?Color.FromArgb(12,66,119):Color.FromArgb(8,19,34)))
        using(var pen=new Pen(on?Color.FromArgb(74,199,255):Color.FromArgb(43,70,99))){
            using(var path=new GraphicsPath()){
                int d=20;
                path.AddArc(b.X,b.Y,d,d,180,90);path.AddArc(b.Right-d,b.Y,d,d,270,90);
                path.AddArc(b.Right-d,b.Bottom-d,d,d,0,90);path.AddArc(b.X,b.Bottom-d,d,d,90,90);path.CloseFigure();
                g.FillPath(fill,path);g.DrawPath(pen,path);
            }
        }
        TextRenderer.DrawText(g,text,normal,b,off?Ui.Gray:on?Color.White:Ui.Blue,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Width<850||Height<490)return;
        var g=e.Graphics;DrawCloud(g);g.SmoothingMode=SmoothingMode.AntiAlias;
        for(int i=0;i<15;i++){
            int id=agents[i];nodes[id]=Project(hubs[id]);
            labels[id]=new Rectangle(i<8?32:Width-158,92+(Height-217)*(i%8)/(i<8?7:6),126,32);
        }
        using(var pen=new Pen(Color.FromArgb(90,83,165,248))){
            for(int i=0;i<15;i++){
                var a=nodes[agents[i]];
                for(int j=i+1;j<15;j++){
                    var b=nodes[agents[j]];
                    if(Math.Abs(a.Y-b.Y)<scale*.31)g.DrawLine(pen,a,b);
                }
            }
        }
        if(previous>0&&active>0&&signal>0){
            var a=nodes[previous];var b=nodes[active];g.DrawLine(Pens.DeepSkyBlue,a,b);
            Glow(g,new PointF((float)(b.X+(a.X-b.X)*signal),(float)(b.Y+(a.Y-b.Y)*signal)),24);
        }
        foreach(int id in agents){
            bool on=id==hover||id==active||id==Selected;
            var b=labels[id];var p=nodes[id];
            {
                using(var pen=new Pen(on?Color.DeepSkyBlue:Color.FromArgb(110,157,200,248)))
                    g.DrawLine(pen,b.X<Width/2?b.Right:b.Left,b.Y+16,p.X,p.Y);
                Chip(g,b,Agent.Name(id)+(id==13?"  Ⅱ":""),on,id==13);
            }
            Glow(g,p,(float)((id==active?38:on?26:12)+4*Math.Sin(time*3+id)));
        }
        Ui.Text(g,"N E X U S   AI",brand,Ui.White,30,12,160,50);
        string[] nav={"Общий чат","Командная задача","К чатам","2D","3D",paused?"Старт":"Пауза"};
        for(int i=0;i<nav.Length;i++)Chip(g,Box(i+20),nav[i],hover==20+i||(flat?23:24)==20+i,false);
        int target=hover>0&&hover<16?hover:Selected;
        Chip(g,Box(26),target==13?"ORACLE   /   На паузе":Agent.Name(target)+"    /    "+Agent.Role(target)+"    →",true,false);
        Ui.Text(g,Connection(),small,Ui.Mint,28,Height-70,Width/2-215,23);
        Ui.Text(g,active>0?"В работе   •   "+Agent.Name(active):"Карта агентов   /   15",small,Ui.Gray,28,Height-46,245,21);
        Ui.Text(g,"Мышь  •  поворот",small,Ui.Gray,Width-194,Height-70,180,23);
        Ui.Text(g,"Колесо  •  масштаб",small,Ui.Gray,Width-194,Height-46,180,21);
    }
    int Hit(Point p){
        for(int i=20;i<=26;i++)if(Box(i).Contains(p))return i;
        foreach(int id in agents)if(labels[id].Contains(p))return id;
        int result=0;double best=225;
        foreach(int id in agents){double x=nodes[id].X-p.X,y=nodes[id].Y-p.Y;if(x*x+y*y<best){best=x*x+y*y;result=id;}}
        return result;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(drag&&!flat){angle+=(e.X-last.X)*.009;tilt=Math.Max(-1,Math.Min(1,tilt+(last.Y-e.Y)*.008));last=e.Location;}
        hover=Hit(e.Location);Cursor=hover==0?Cursors.SizeAll:Cursors.Hand;Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){hover=0;Invalidate();}
    protected override void OnMouseWheel(MouseEventArgs e){zoom=Math.Max(.6,Math.Min(1.45,zoom+e.Delta/1200.0));Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){drag=false;Capture=false;}
    protected override void OnMouseDown(MouseEventArgs e){
        Focus();if(e.Button!=MouseButtons.Left)return;
        int id=Hit(e.Location);
        string mode=Policy==null?null:Policy.Call("nav "+id);
        if(mode==null)mode=id==0?"drag":id<16?"avatar":id==26?"selected":new[]{"general","team","back","flat","spatial","pause"}[id-20];
        switch(mode){
            case "drag":drag=true;last=e.Location;Capture=true;return;
            case "selected":Open(Selected);break;
            case "avatar":Open(id);break;
            case "general":Open(0);break;
            case "team":Open(16);break;
            case "back":Open(-1);break;
            case "pause":paused=!paused;break;
            case "flat":case "spatial":flat=mode=="flat";angle=tilt=0;zoom=1;break;
        }
        Invalidate();
    }
    internal void ClickTest(int id){
        var b=id>=20?Box(id):labels[id];OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,b.X+4,b.Y+4,0));
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();if(frame!=null)frame.Dispose();brand.Dispose();normal.Dispose();small.Dispose();}
        base.Dispose(disposing);
    }
}
