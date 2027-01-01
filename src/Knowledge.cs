using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal sealed partial class Dispatch {
    sealed class Book {
        public int Next {get;set;}
        public List<Fact> Items {get;set;}
        public Book(){Next=1;Items=new List<Fact>();}
    }
    sealed class Fact {
        public int Id {get;set;}
        public string Body {get;set;}
        public override string ToString(){return "#"+Id+" · "+Body;}
    }
    static string Clean(string s){
        return Regex.Replace(s,@"[\s\p{Cc}]+"," ").Trim();
    }
    static string Words(string s,int max){
        return String.Join(" ",Regex.Matches(s.ToLowerInvariant().Replace('ё','е'),@"[\p{L}\p{N}]+")
            .Cast<Match>().Select(m=>m.Value).Where(x=>x.Length>=2 && !" как что это для или при где мне про мой все заново лично какой какая какие нужно можно будет ".Contains(" "+x+" "))
            .Distinct().Take(max));
    }
    string Know(string op,string data){
        string result=router.Call("knowledge "+op,data);
        if(result==null)throw new InvalidDataException("Нет ответа от базы Blood.");
        return result.Trim();
    }
    static Book ReadBook(string path){
        if(!File.Exists(path))return new Book();
        try {
            if(new FileInfo(path).Length>1500000)throw new ArgumentException();
            var b=new JavaScriptSerializer().Deserialize<Book>(File.ReadAllText(path,new UTF8Encoding(false,true)));
            if(b==null||b.Items==null||b.Next<1||b.Items.Count>128||b.Items.Any(x=>x==null||x.Id<1||x.Id>=b.Next||String.IsNullOrWhiteSpace(x.Body)||x.Body.Length>1000||Clean(x.Body)!=x.Body)||b.Items.Select(x=>x.Id).Distinct().Count()!=b.Items.Count)throw new ArgumentException();
            return b;
        }catch(Exception e){
            throw new InvalidDataException("Проверь knowledge.json. База не перезаписана.",e);
        }
    }
    static void WriteBook(string path,Book b){
        string temp=path+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(b),new UTF8Encoding(false,true));
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    string FindFacts(Book b,string query){
        string words=Words(query,32);
        if(b.Items.Count==0||words=="")return "";
        var rows=b.Items.AsEnumerable().Reverse().Select(f=>f.Id+" "+Words(f.Body,500)+" ");
        string ids=Know("find",Pack(new[]{words}.Concat(rows)));
        if(ids=="none")return "";
        return String.Join("\n",ids.Split(' ').Select(id=>b.Items.Single(f=>f.Id.ToString()==id).ToString()));
    }
    const string Help="Общая база · /запомни текст · /найти слова · /знания 1 · /забыть номер · /вбазу номер идеи";
    bool Knowledge(Job job){
        if(!router.Active)return false;
        string path=history.BookPath;
        string[] fields=job.Question.Split(new[]{' ','\t','\n','\r'},2);
        string cmd=fields[0].ToLowerInvariant(),arg=fields.Length==2?Clean(fields[1]):"";
        bool command=new[]{"/запомни","/найти","/знания","/забыть","/вбазу"}.Contains(cmd);
        Book b;
        try{b=ReadBook(path);}
        catch(InvalidDataException e){
            Save(job,"MEMORY",e.Message,"note");return command;
        }
        if(!command){job.Facts=FindFacts(b,job.Question);return false;}
        string response=Help;
        if(cmd=="/знания"){
            int page=1,pages=Math.Max(1,(b.Items.Count+7)/8);
            if(arg==""||Int32.TryParse(arg,out page)&&page>=1&&page<=pages)
                response=Help+"\nЗаписей "+b.Items.Count+" из 128 · страница "+page+"/"+pages+"\n"+
                    String.Join("\n",b.Items.AsEnumerable().Reverse().Skip((page-1)*8).Take(8));
        }else if(cmd=="/найти"&&arg!=""){
            response=FindFacts(b,arg);
            if(response=="")response="Совпадений нет.";
        }else if(cmd=="/забыть"&&arg!=""){
            string pos=Know("remove",Pack(new[]{arg}.Concat(b.Items.Select(x=>x.Id.ToString()))));
            if(pos=="none")response="Нет такого номера.";
            else{
                b.Items.RemoveAt(Int32.Parse(pos)-1);
                WriteBook(path,b);response="Из общей базы удалена запись #"+arg+". История чатов сохранена.";
            }
        }else if((cmd=="/запомни"||cmd=="/вбазу")&&arg!=""){
            if(cmd=="/вбазу"){
                var recent=history.Read(job.Room).LastOrDefault(x=>x.Stage=="summary"&&x.Ideas!=null);
                arg=recent==null?"missing":Clean(Debate("select",Pack(new[]{arg}.Concat(recent.Ideas))));
                if(arg=="missing"){Save(job,"MEMORY","Укажи номер идеи последнего обсуждения этого чата.","note");return true;}
            }
            if(arg.Length>1000)response="Сократи запись до 1000 символов.";
            else{
                string pos=Know("add",Pack(new[]{arg}.Concat(b.Items.Select(x=>x.Body))).ToLowerInvariant());
                if(pos=="none")response="База заполнена. Удали устаревшие записи.";
                else if(pos!="append")response="Уже есть #"+b.Items[Int32.Parse(pos)-1].Id;
                else{
                    var f=new Fact{Id=b.Next++,Body=arg};
                    b.Items.Add(f);WriteBook(path,b);response="Доступно всем агентам · "+f;
                }
            }
        }
        Save(job,"MEMORY",response,"note");return true;
    }
}
