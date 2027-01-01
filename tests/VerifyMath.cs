using System;
class Verify{
static void Main(){
var rng=new Random(25);
for(int i=0;i<1000;i++){
int a=rng.Next(-500,501),b=rng.Next(-500,501),c=rng.Next(-500,501);
string q=a+"+"+b+"*"+c;
if(Sigma.Answer(q)!=(a+b*c).ToString())throw new Exception(q);
if(a==0)a=1;
q=a+"x+"+b+"="+(a*c+b);
if(Sigma.Answer(q)!="x = "+c)throw new Exception(q);
}
Console.WriteLine("1000 arithmetic and 1000 linear checks OK");
}}
