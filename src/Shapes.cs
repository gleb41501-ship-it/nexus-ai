using System;
internal sealed partial class Companion {
    void Shape(int id){
        switch(id){
        case 1:
            for(int i=-2;i<=2;i++){
                double x=i*.225,h=1.62-Math.Abs(i)*.27+.06*S(t+i);
                V a=new V(x-.11,.69),b=new V(x+.09,.69),u=new V(0,-h),v=new V(.11,-.08);
                Quad(a,b,b+u,a+u,600);Quad(b,b+v,b+v+u,b+u,260);
                Line(a+u,a+u+v);Line(a+u+v,b+u+v);
                for(int j=1;j<5;j++)Line(a+new V(j*.04,0),a+u+new V(j*.04,0),.22);
            }
            Ring(O+new V(0,.72),.87,.14);Ring(new V(0,.72),.99,.19,.5);
            Curve(a=>new V(.85*C(10*a+t),.66-a*1.1+.15*S(10*a+t),S(10*a+t)),180,2);break;
        case 2:
            for(int i=0;i<2;i++){
                double phase=i*P+t;
                Func<double,V> helix=a=>new V(.56*C(7*a+phase),-.79+1.58*a,.66*S(7*a+phase));
                for(int j=0;j<23;j++){double f=(double)j/22;V p=helix(f);Line(p,new V(0,p.y),.52);}
                for(int j=0;j<12000;j++){V p=helix(R());Dot(p+new V(0,.21*(R()-.5)),.53);}
                Curve(a=>helix(a)+new V(0,.105),120,1.3);Curve(a=>helix(a)-new V(0,.105),120,1.3);
            }
            Line(new V(0,-.96),new V(0,.96),1.9);Dot(new V(0,.74*S(t*2)),6,.14);Halo(.89,-.32);break;
        case 3:
            for(int i=0;i<15;i++){
                double a=(i%5-2)*.155-.38,r=.24+((i/5*.333+i%5*.113+t*.36)%1)*1.13;
                V p=new V(-.93,.38)+U(a,r*1.42);double k=.044+r*.042;
                V b=p+U(a+2.7,k*1.65),c=p+U(a-2.7,k*1.65);
                Face(p,b,c,130);Line(b,p,1.6);Line(p,c,1.6);Line(c,b);
                Line(p-U(a,k),p-U(a,Math.Min(r,.43)),.54);Dot(p,2,.028);
            }break;
        case 4:
            V apex=new V(0,-.98),tip=new V(0,.11);
            for(int i=0;i<4;i++){
                Func<int,V> rim=j=>new V(.59*C(j*P/2+t*.42),-.43+.105*S(j*P/2+t*.42),.6*S(j*P/2+t*.42));
                Quad(apex,rim(i),tip,rim(i+1),1100,1.4);
            }
            Dot(tip,6,.1);Halo(.93,-.22);
            for(int j=0;j<64;j++){double a=T*j/64+t;V d=new V(.78*C(a),.73+.16*S(a));Line(tip,d,j%8==0?.93:.22);}
            for(int i=1;i<=4;i++)Ring(new V(0,.73),i*.19,i*.04,.75);
            double f4=(t*.63+.45)%1;Ring(new V(0,.11+.62*f4),.78*f4,.16*f4,1.9);break;
        case 5:
            var grid=new V[27];
            for(int i=0;i<27;i++){
                var v=new V(i%3-1,i/3%3-1,i/9-1)*.59;grid[i]=v.Spin(.73+t*.32).Tilt(.57);
                if(i%3>0)Line(grid[i-1],grid[i]);if(i/3%3>0)Line(grid[i-3],grid[i]);if(i>=9)Line(grid[i-9],grid[i]);
                Gem(grid[i],.046+.019*(1+C(t*3+i)));
            }break;
        case 6:
            for(int i=0;i<3;i++){double r=.38+i*.26;Ring(O,r,r,.41);
                for(int j=0;j<6+i*3;j++){
                    V p=U(j*T/(6+i*3)+i*.9+t*(i==1?-.22:.23),r);
                    Line(O,p,.6);Gem(p,.045+i*.013);Dot(p*((t*.64+j*.23)%1),3,.022);
                }}
            Gem(O,.16);Dot(O,2.1,.16);break;
        case 7:
            for(int i=0;i<12;i++){
                double a=i*T/12;V p=U(a,.84);Line(p,p+U(a+P/2,.045),.6);
            }
            for(int row=-3;row<=3;row++){
                int m=Math.Abs(row);int count=14-2*m;double lat=row*.442;
                for(int i=0;i<count;i++){
                    double a=T*(i+.5*m)/count+t*.44;
                    if(C(a)<-.14)continue;
                    Func<int,V> corner=j=>{
                        double b=j*P/3+P/6,phi=lat+.225*S(b),theta=a+.239*C(b)/Math.Max(.41,C(lat));
                        return new V(.87*C(phi)*S(theta),.87*S(phi),.87*C(phi)*C(theta)).Turn(.18);};
                    V center=new V(.87*C(lat)*S(a),.87*S(lat),.87*C(lat)*C(a)).Turn(.18);
                    for(int j=0;j<6;j++){V p=corner(j),q=corner(j+1);Line(p,q,1.2);Face(center,p,q,70,.36+.17*C(i+row+4*t));}
                }
            }Halo(1.05,-.38);Halo(1.03,.54);break;
        case 8:
            Func<double,double,V> sat=(x,y)=>new V(x,y).Turn(.28+.1*S(t));
            for(int s=-1;s<=1;s+=2){
                Line(sat(0,0),sat(s*.4,0));
                for(int i=0;i<3;i++)for(int j=0;j<4;j++){
                    double x=s*(.28+i*.241),y=j*.108-.21;
                    Quad(sat(x,y),sat(x+s*.23,y),sat(x+s*.23,y+.1),sat(x,y+.1),46,.59);
                }}
            Quad(sat(-.18,-.34),sat(.18,-.34),sat(.18,.37),sat(-.18,.37),1300);
            for(int i=0;i<5;i++)Ring(sat(0,-.32+i*.17),.18,.06,.7,.28);
            V dish=sat(0,-.63);Line(sat(0,-.3),dish,1.6);Ring(dish,.31,.11,1.6,.46*S(t));
            for(int i=0;i<22;i++)Line(dish+new V(.31*C(T*i/22),.11*S(T*i/22)).Turn(.46*S(t)),sat(0,-.42),.63);
            Dot(dish,5,.06);Halo(1,-.46);break;
        case 9:
            for(int j=0;j<12;j++){
                double a=j*T/12+t*1.55;
                Func<double,V> blade=f=>U(a+.62*f*f,.17+.72*f);
                Curve(blade,36,1.55);
                for(int i=0;i<1200;i++){double q=R();Dot(blade(q).Turn(.43*R()*Math.Sin(Math.PI*q)),.47);}
                Curve(f=>blade(f).Turn(.43*S(f*P)),36,.66);
            }
            Ring(O,.89,.89,.85);Gem(O,.17);break;
        case 10:
            for(int i=0;i<3;i++)Ring(new V(0,.74-i*.065),.89-i*.14,.16-i*.024,1.3);
            Quad(new V(-.26,.62),new V(.26,.62),new V(.115,-.47),new V(-.115,-.47),2200);
            V light=new V(0,-.62);Gem(light,.13);Dot(light,2.6,.105);
            for(int j=0;j<8;j++){
                double a=t*.6+j*T/8;V p=new V(.94*C(a),.29*S(a));
                V b=light+p+new V(0,.105),c=light+p-new V(0,.105);
                Face(light,b,c,550,.5+.28*C(a));Line(light,light+p,.85);
            }break;
        case 11:
            for(int s=-1;s<=1;s+=2){
                for(int i=0;i<4;i++){double r=.30-.045*i;Quad(new V(-r,-r),new V(r,-r),new V(r,r),new V(-r,r),90,.42);}
                for(int i=-3;i<=3;i++){
                    V a=new V(.31*s,i*.078),b=new V(s*(.55-.05*Math.Abs(i)),a.y),c=new V(s*.71,i*.18),d=new V(s*(1-.096*Math.Abs(i)),c.y);
                    for(int j=0;j<2;j++){Line(a,b);Line(b,c);Line(c,d);Gem(d,.025);Dot(a+(b-a)*((t+i*.13+2)%1),3,.025);
                        a=a.Turn(P/2);b=b.Turn(P/2);c=c.Turn(P/2);d=d.Turn(P/2);}
                }
            }Gem(O,.09);break;
        case 12:
            Func<double,double,V> saddle=(a,b)=>new V(.86*a,.49*(a*a-b*b),.78*b).Spin(.44+.25*S(t)).Tilt(.44);
            for(int i=-9;i<=9;i++){double k=i/9.0;Curve(a=>saddle(k,2*a-1),32,.81);Curve(a=>saddle(2*a-1,k),32,.81);}
            for(int i=0;i<8400;i++)Dot(saddle(R()*2-1,R()*2-1),.43);Halo(1,.32);break;
        case 13:
            for(int j=0;j<30000;j++){
                double a=R()*T,r=.66+Math.Pow(R(),4)*(.19+.12*S(18*a+t)+.1*C(31*a-t));
                Dot(U(a,r),.82);
            }
            Ring(O,.66,.66,1.7);Halo(1.03,-.48);break;
        case 14:
            Func<double,double,V> film=(q,y)=>new V(.91*q,.27*S(q*4+t*.6)+y,.45*C(4*q+t*.6)).Turn(-.32);
            foreach(double y in new[]{-.31,-.205,.205,.31})Curve(a=>film(2*a-1,y),120,.72);
            for(int j=0;j<13500;j++){double q=R()*2-1,y=R()*.4-.2;Dot(film(q,y),.16);}
            for(int j=0;j<20;j++){
                double q=((j/20.0+t*.14)%1)*2-1;
                if(j%5==0)Line(film(q,-.22),film(q,.22),1.25);
                foreach(int s in new[]{1,-1})for(int n=0;n<7;n++)Line(film(q+.006*n,s*.21),film(q+.006*n,s*.305),.72);
            }break;
        case 15:
            Ring(O,.865,.865,1.5);Halo(1.055,0);
            for(int j=0;j<12500;j++){V p=U(R()*T,.86);Dot(p*Math.Sqrt(R()),.33);}
            for(int i=-32;i<=32;i++){
                double x=i*.025,y=(.05+.68*Math.Exp(-6*x*x))*(.21+.79*Math.Abs(C(i*2.7+t*4)*C(i*.56-t*2)));
                Line(new V(x,-y),new V(x,y),1.6);Dot(new V(x,0),1.3,.03);
            }break;
        }
    }
}
