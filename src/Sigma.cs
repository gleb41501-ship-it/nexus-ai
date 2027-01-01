using System;
using System.Numerics;
using System.Globalization;
using System.Text.RegularExpressions;

// Whitelisted grammar. No expression compilation or shell evaluation.
internal sealed class Sigma {
    const string Ask="Уточни выражение. Например, 2*(3+4) или 2x+3=7.";
    static Exception Bad(){return new FormatException(Ask);}
    struct Q {
        public BigInteger n,d;
        public Q(BigInteger x,BigInteger y){
            if(y.IsZero)throw new FormatException("На ноль делить нельзя.");
            var g=BigInteger.GreatestCommonDivisor(x,y);
            n=x/g*y.Sign;d=BigInteger.Abs(y/g);
            if(n.ToByteArray().Length>256||d.ToByteArray().Length>256)throw new FormatException("Слишком большое число.");
        }
        public static implicit operator Q(int a){return new Q(a,1);}
        public static Q operator +(Q a,Q b){return new Q(a.n*b.d+a.d*b.n,a.d*b.d);}
        public static Q operator -(Q a,Q b){return new Q(a.n*b.d-a.d*b.n,a.d*b.d);}
        public static Q operator *(Q a,Q b){return new Q(a.n*b.n,a.d*b.d);}
        public static Q operator /(Q a,Q b){return new Q(a.n*b.d,a.d*b.n);}
        public bool Zero{get{return n.IsZero;}}
        public override string ToString(){
            if(d.IsOne)return n.ToString();
            BigInteger k=d;int digits=0;
            while(k>1 && digits<20){k/=BigInteger.GreatestCommonDivisor(k,10);digits++;}
            if(k!=1)return n+"/"+d;
            string s=(BigInteger.Abs(n)*BigInteger.Pow(10,digits)/d).ToString().PadLeft(digits+1,'0');
            return (n.Sign<0?"-":"")+s.Insert(s.Length-digits,",");
        }
    }
    struct Linear {
        public Q a,b;
        public Linear(Q x,Q y){a=x;b=y;}
        public static Linear Num(Q x){return new Linear(0,x);}
        public Linear Scale(Q k){return new Linear(a*k,b*k);}
        public Linear Plus(Linear m){return new Linear(a+m.a,b+m.b);}
        public Q Value(){if(!a.Zero)throw new FormatException("Поддерживаю линейные уравнения с x.");return b;}
    }
    string s;int pos,depth;bool variable,approx;
    char Next{get{while(pos<s.Length&&Char.IsWhiteSpace(s[pos]))pos++;return pos<s.Length?s[pos]:'\0';}}
    bool Eat(char c){if(Next!=c)return false;pos++;return true;}
    Linear Sum(){
        var v=Product();
        while(true){if(Eat('+'))v=v.Plus(Product());else if(Eat('-'))v=v.Plus(Product().Scale(-1));else return v;}
    }
    Linear Product(){
        var v=Unary();
        while(true){
            if(Eat('/'))v=v.Scale((Q)1/Unary().Value());
            else if(Eat('*')||Next=='x'||Next=='('){
                var r=Unary();v=v.a.Zero?r.Scale(v.b):v.Scale(r.Value());
            }else return v;
        }
    }
    Linear Unary(){
        if(++depth>64)throw new FormatException("Слишком много вложенных операций.");
        int sign=1;
        while(Next=='+'||Next=='-'){if(Next=='-')sign=-sign;pos++;}
        Linear v;
        if(Eat('(')){v=Sum();if(!Eat(')'))throw Bad();}
        else if(Eat('x')){variable=true;v=new Linear(1,0);}
        else if(Eat('√')){
            var q=Unary().Value();
            if(q.n.Sign<0)throw new FormatException("Нет действительного квадратного корня.");
            BigInteger factor=BigInteger.Pow(10,18),target=q.n*q.d*factor*factor;
            BigInteger lo=0,hi=1;
            while(hi*hi<=target)hi*=2;
            while(hi-lo>1){var mid=(hi+lo)/2;if(mid*mid<=target)lo=mid;else hi=mid;}
            if(lo*lo!=target){approx=true;v=Linear.Num(new Q(lo/q.d,factor));}
            else v=Linear.Num(new Q(lo,q.d*factor));
        }else{
            int start=pos;
            while(pos<s.Length&&s[pos]>='0'&&s[pos]<='9')pos++;
            string a=s.Substring(start,pos-start);int digits=0;
            if(pos<s.Length&&s[pos]=='.'){
                int p=++pos;while(pos<s.Length&&s[pos]>='0'&&s[pos]<='9')pos++;
                digits=pos-p;if(digits==0)throw Bad();a+=s.Substring(p,digits);
            }
            if(a.Length==0||a.Length>240)throw Bad();
            v=Linear.Num(new Q(BigInteger.Parse(a,CultureInfo.InvariantCulture),BigInteger.Pow(10,digits)));
        }
        if(Eat('%'))v=v.Scale(new Q(1,100));
        if(Eat('^')){
            var k=Unary().Value();
            if(!k.d.IsOne||BigInteger.Abs(k.n)>256)throw new FormatException("Степень должна быть целой от −256 до 256.");
            Q q=v.Value(),res=1;
            if(q.Zero&&k.Zero)throw Bad();
            for(int j=0;j<BigInteger.Abs(k.n);j++)res=res*q;
            v=Linear.Num(k.n.Sign<0?(Q)1/res:res);
        }
        depth--;return v.Scale(sign);
    }
    string Compute(){
        var left=Sum();
        if(Eat('=')){
            var right=Sum();if(Next!=0||approx||!variable)throw Bad();
            var a=left.a-right.a;var b=right.b-left.b;
            if(a.Zero)return b.Zero?"Бесконечно много решений.":"Решений нет.";
            var root=b/a;
            if(!(left.a*root+left.b-right.a*root-right.b).Zero)throw Bad();
            return "x = "+root;
        }
        if(Next!=0||variable)throw Bad();
        return (approx?"≈ ":"")+left.Value().ToString();
    }
    internal static string Answer(string raw){
        string v=raw.Trim().ToLowerInvariant().TrimEnd('?').Trim();
        v=Regex.Replace(v,@"^(сколько будет|вычисли|посчитай|реши уравнение|реши|найди)\s*[: ]\s*","");
        v=Regex.Replace(v,@"\s+сколько будет$","").Trim();
        v=v.Replace("−","-").Replace("×","*").Replace("·","*").Replace("÷","/").Replace(',','.').Replace('х','x').Replace("sqrt","√").Replace("корень из","√");
        v=Regex.Replace(v,@"%\s*от\s+","%*");
        if(v.Length==0)return Ask;
        if(Regex.IsMatch(v,@"[^0-9x.+*/()√^%=\s-]")){
            if(Regex.IsMatch(v,@"^[а-яёa-z\s]+\s+[+*/-]\s*\d+(\.\d+)?$")||Regex.IsMatch(v,@"^[^0-9\s]{1,14}$")&&!raw.Contains("?")&&v!="привет")return Ask;
            return null;
        }
        if(v.Length>1024)return "Сократи выражение до 1024 символов.";
        try{
            if(v.EndsWith("+")&&v.Length>1){
                string part=v.Substring(0,v.Length-1).TrimEnd();
                return "После последнего «+» не хватает числа. Без него результат "+new Sigma{s=part}.Compute()+".";
            }
            return new Sigma{s=v}.Compute();
        }catch(FormatException e){return e.Message;}
    }
}
