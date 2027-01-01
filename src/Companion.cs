using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;

internal sealed partial class Companion:Control {
    internal static readonly int[] Pick={0,5,3,5,5,2,5,2,2,1,1,5,4,1,2,1};
    readonly int[] palette={0,0x459aff,0xff630c,0x26e6a8,0xff163a,0xc45aff,0x12bbff,0xff202d,0x21ec61,0xff8a0f,0x6ab5ff,0x235cff,0x9e76ff,0xb02aff,0xff398b,0x16e9f4};
    readonly Timer tick=new Timer{Interval=50};
    readonly Stopwatch clock=new Stopwatch();
    readonly Font label=Ui.Font(14,true);
    int agent,N,Hue; bool busy,covered;
    internal bool Animated{get{return busy&&tick.Enabled;}}
    internal int Identity{get{return agent;}}
    double finish=-1,t; Bitmap frame;int[] pixels;float[] energy;
    uint seed;
    const double P=Math.PI,T=2*P;
    static double C(double x){return Math.Cos(x);}
    static double S(double x){return Math.Sin(x);}
    double R(){seed=unchecked(seed*1664525u+1013904223u);return (seed>>8)/16777216.0;}
    struct V{
        public double x,y,z;
        public V(double a,double b,double c=0){x=a;y=b;z=c;}
        public static V operator +(V a,V b){return new V(a.x+b.x,a.y+b.y,a.z+b.z);}
        public static V operator -(V a,V b){return new V(a.x-b.x,a.y-b.y,a.z-b.z);}
        public static V operator *(V a,double b){return new V(a.x*b,a.y*b,a.z*b);}
        public V Turn(double a){return new V(x*C(a)-y*S(a),x*S(a)+y*C(a),z);}
        public V Spin(double a){return new V(x*C(a)-z*S(a),y,x*S(a)+z*C(a));}
        public V Tilt(double a){return new V(x,y*C(a)-z*S(a),y*S(a)+z*C(a));}
    }
    static V O=new V();
    static V U(double a,double r=1){return new V(C(a)*r,S(a)*r);}
    public Companion(){
        BackColor=Ui.Bg;DoubleBuffered=true;ResizeRedraw=true;TabStop=false;
        tick.Tick+=(s,e)=>{
            if(!busy&&clock.Elapsed.TotalSeconds-finish>.85){tick.Stop();finish=-1;}
            if(FindForm()==null||FindForm().WindowState!=FormWindowState.Minimized)Invalidate();
        };
    }
    internal void Present(int id,bool running,bool hidden){
        bool change=agent!=id;
        if(change||busy!=running){
            if(change||running){clock.Restart();finish=-1;}
            agent=id;busy=running;Invalidate();
        }
        covered=hidden;Visible=id>0;tick.Enabled=id>0&&!covered&&(busy||finish>=0);
    }
    internal void Completed(){if(agent>0){finish=clock.Elapsed.TotalSeconds;tick.Enabled=!covered;Invalidate();}}
    void Dot(V p,double l=1,double radius=0){
        double k=N*.42*(1+.055*p.z),x=N*.5+k*p.x,y=N*.5+k*p.y;
        int i=(int)x,j=(int)y;if(i<2||j<2||i>=N-2||j>=N-2)return;
        double f=Math.Min(1,Math.Abs(p.z-.12)*.75);
        l*=1+.24*p.z;
        if(radius>0){
            double r=Math.Max(1,radius*N*.42);int a=(int)(r*2)+1;
            for(int dy=-a;dy<=a;dy++)for(int dx=-a;dx<=a;dx++){
                if(i+dx<0||i+dx>=N||j+dy<0||j+dy>=N)continue;
                double d=(dx*dx+dy*dy)/(r*r);
                energy[(j+dy)*N+i+dx]+=(float)(l/(1+d*4)/(1+d));
            }return;
        }
        int n=j*N+i;double u=x-i,v=y-j;float b=(float)(l*(1-f*.62));
        energy[n]+=(float)(b*(1-u)*(1-v));energy[n+1]+=(float)(b*u*(1-v));
        energy[n+N]+=(float)(b*(1-u)*v);energy[n+N+1]+=(float)(b*u*v);
        float a1=(float)(l*f*.15);energy[n-1]+=a1;energy[n-N]+=a1;energy[n+N]+=a1;energy[n+1]+=a1;
    }
    void Line(V a,V b,double l=1){
        V d=b-a;int steps=1+(int)(Math.Sqrt(d.x*d.x+d.y*d.y)*N*.63);
        for(int i=0;i<steps;i++)Dot(a+d*((double)i/steps),l);
    }
    void Curve(Func<double,V> fn,int count,double l=1){
        V a=fn(0);for(int i=1;i<=count;i++){V b=fn((double)i/count);Line(a,b,l);a=b;}
    }
    void Ring(V o,double r,double h,double l=1,double angle=0){
        Curve(a=>o+new V(r*C(a*T),h*S(a*T)).Turn(angle),90,l);
    }
    void Face(V a,V b,V c,int n,double l=.46){
        for(int i=0;i<n;i++){double u=R(),v=R();if(u+v>1){u=1-u;v=1-v;}Dot(a+(b-a)*u+(c-a)*v,l*(.4+R()));}
    }
    void Quad(V a,V b,V c,V d,int n,double l=1){
        Face(a,b,c,n);Face(a,c,d,n);Line(a,b,l);Line(b,c,l);Line(c,d,l);Line(d,a,l);
    }
    void Gem(V p,double r){
        Ring(p,r,r,1.35);Dot(p,2,r*.76);
        for(int j=0;j<90;j++)Dot(p+U(R()*T,r*R()),.45);
    }
    void Halo(double radius,double angle){
        for(int i=0;i<450;i++){
            double a=R()*T;Dot(new V(C(a)*radius,S(a)*.27).Turn(angle),R()*.7);
        }
        Dot(new V(C(t+angle)*radius,S(t+angle)*.27).Turn(angle),5,.03);
    }
    int Channel(int c,double v){return Math.Min(255,(int)(c*v+Math.Max(0,v-1.05)*52));}
    internal Bitmap RenderArt(int id,int size,double seconds,double pulse){
        if(frame==null||size!=N){
            if(frame!=null)frame.Dispose();N=size;frame=new Bitmap(N,N,PixelFormat.Format32bppRgb);energy=new float[N*N];pixels=new int[N*N];
        }
        Array.Clear(energy,0,energy.Length);seed=(uint)(129+id);Hue=palette[id];t=seconds;
        for(int i=0;i<1450;i++){var p=U(R()*T,.25+.85*R());Dot(p,R()*R()*.32);}
        Shape(id);
        if(pulse>=0&&pulse<1)Ring(O,.25+pulse*.84,.25+pulse*.84,2*(1-pulse));
        for(int j=0;j<N;j++)for(int i=0;i<N;i++){
            int n=j*N+i;double light=energy[n];
            if(i>4&&j>4&&i<N-5&&j<N-5){
                foreach(int d in offsets){
                    int y=d*N;
                    light+=(energy[n+d]+energy[n-d]+energy[n+y]+energy[n-y]+.55*(energy[n+y+d]+energy[n+y-d]+energy[n-y+d]+energy[n-y-d]))*(.18/d);
                }
            }
            double v=light*(.88+.12*C(t*3));
            pixels[n]=(Math.Min(255,5+Channel(Hue>>16,v))<<16)|(Math.Min(255,12+Channel((Hue>>8)&255,v))<<8)|Math.Min(255,23+Channel(Hue&255,v));
        }
        var data=frame.LockBits(new Rectangle(0,0,N,N),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
        Marshal.Copy(pixels,0,data.Scan0,pixels.Length);frame.UnlockBits(data);
        return frame;
    }
    static readonly int[] offsets={1,2,4};
    protected override void OnPaint(PaintEventArgs e){
        int w=Width,h=Height,size=Math.Min(w,h-44);if(agent==0||size<48)return;
        double now=clock.Elapsed.TotalSeconds;
        int top=(h-size-36)/2;
        var image=RenderArt(agent,Math.Min(420,size),busy?now:0,finish<0?-1:(now-finish)/.85);
        e.Graphics.DrawImage(image,(w-size)/2,top,size,size);
        TextRenderer.DrawText(e.Graphics,Agent.Name(agent)+(busy?"   •   В работе":""),label,new Rectangle(0,top+size,w,30),Color.FromArgb(Hue>>16,(Hue>>8)&255,Hue&255),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
    protected override void Dispose(bool disposing){if(disposing){tick.Dispose();label.Dispose();if(frame!=null)frame.Dispose();}base.Dispose(disposing);}
}
