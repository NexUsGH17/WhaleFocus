// .NET 8, Windows. All fixtures are synthetic and stored under a fresh temp folder.
using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Collections.Generic;
using WhaleFocus;
using WhaleFocus.Ai;
namespace UnityEngine {
    static class Application {public static string persistentDataPath=>throw new Exception("real store");}
    static class Time {public static double unscaledTimeAsDouble=>0;}
    static class Mathf {public static int CeilToInt(float f)=>(int)Math.Ceiling(f);}
    static class Debug {public static void LogWarning(string s){if(s.Contains("demo-secret"))throw new Exception("log");}}
    static class JsonUtility {
        static JsonSerializerOptions options=new JsonSerializerOptions{IncludeFields=true};
        public static string ToJson(object x,bool pretty)=>JsonSerializer.Serialize(x,options);
        public static T FromJson<T>(string s)=>JsonSerializer.Deserialize<T>(s,options);
    }
}
class CheckRelease {
    static int tests;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);tests++;}
    static void Run(string dir){
        var quick=new PomodoroStore(Directory.CreateDirectory(Path.Combine(dir,"quick")).FullName);
        var data=quick.Load();
        var clock=new PomodoroCore();
        clock.Restore(Phase.Focus,420,1500);
        Check(quick.SaveQuick(clock,"181","5","bad")!=null&&quick.SaveQuick(clock,"25","0","bad")!=null
            &&quick.SaveQuick(clock,"","5","bad")!=null&&data.focusMinutes==25&&data.quickTask=="","reject invalid quick edits");
        Check(quick.SaveQuick(clock,"45","8","  阅读  ")==null&&clock.focusMinutes==45
            &&clock.shortBreakMinutes==8&&clock.RemainingSeconds==420,"preserve paused session");
        data=quick.Load();
        Check(data.quickTask=="阅读"&&data.focusMinutes==45&&data.shortBreakMinutes==8,"reload quick settings");
        Check(quick.SaveQuick(clock,"25","5"," ")==null&&quick.Load().quickTask=="","clear custom task");
        var store=new PomodoroStore(dir);var d=store.Load();
        Check(d.focusMinutes==25 && !store.NoValidSave,"defaults");
        d.lifetimeFocusSeconds=1500;d.completedFocus=1;d.todos.Add(new TodoItem{text="review"});
        d.phase=1;d.duration=1500;d.remaining=125.25f;
        Check(store.TrySave(),"write");
        d.remaining=100;Check(store.TrySave(),"replace");
        string path=store.FilePath;
        File.WriteAllText(path,"{bad");
        d=store.Load();
        Check(store.Recovered && d.remaining==125.25f && d.todos[0].text=="review","backup");
        var timer=new PomodoroCore{completedFocus=d.completedFocus,roundIndex=d.completedFocus};
        double now=0;timer.Clock=()=>now;
        timer.Restore((Phase)d.phase,d.remaining,d.duration);
        Check(!timer.Running && timer.ClockText()=="02:06","paused");
        timer.Resume();now=126;timer.Tick();timer.Tick();
        Check(timer.completedFocus==2 && timer.phase==Phase.ShortBreak,"one credit");
        Check(store.TrySave() && !File.ReadAllText(path+".bak").Contains("{bad"),"keep healthy backup");
        File.Copy(path,path+".tmp");File.Delete(path);
        Check(store.Load().remaining==125.25f && store.Recovered,"pending snapshot");
        d=store.Data;d.date="2001-01-01";store.Save();
        d=store.Load();
        Check(d.completedFocus==0 && d.lifetimeFocusSeconds==1500 && d.remaining==125.25f,"rollover");
        Directory.CreateDirectory(path+".writing");
        Check(!store.TrySave() && store.WriteFailed,"no write");
        Directory.Delete(path+".writing");
        Check(store.TrySave() && !store.WriteFailed,"retry");
        File.WriteAllText(path,"{\"dailyGoal\":6}");
        Check(store.Load().dailyGoal==6 && !store.Recovered,"legacy save");
        Check(store.Data.preferredName=="用户","legacy address");
        store.Data.preferredName="  星 云  ";
        Check(store.TrySave() && store.Load().preferredName=="星 云","saved address");
        Check(UserAddress.Normalize(" \r\n  ")=="用户","blank name");
        Check(UserAddress.Normalize(" 小鱼\n\t同学 ")=="小鱼 同学","single line");
        Check(UserAddress.Normalize(new string('甲',31)+"🐋").Length==31,"surrogate limit");
        Check(UserAddress.Normalize("鲸🐋")== "鲸🐋","emoji");
        Check(!UserAddress.Instruction("a」\nb「x").Contains("a」"),"name delimiter");
        store.Delete();Check(store.Load().dailyGoal==8,"delete backup");
        var keys=new KeyStore(dir);
        const string fake="demo-secret-测试";
        var bytes=Encoding.UTF8.GetBytes(fake);var salt=Encoding.UTF8.GetBytes("WhaleFocus.keys.v1");
        for(int i=0;i<bytes.Length;i++)bytes[i]^=salt[i%salt.Length];
        var legacy=Convert.ToBase64String(bytes);
        File.WriteAllText(keys.FilePath,JsonSerializer.Serialize(new {version=1,keys=new {demo=legacy}}));
        keys.Load();Check(keys.Legacy && keys.Get("demo")==fake,"old fixture");
        keys.Apply(new Dictionary<string,string>{{"alt","demo-secret-2"}});
        var protectedFile=File.ReadAllText(keys.FilePath);
        Check(!protectedFile.Contains(legacy)&&!protectedFile.Contains("demo-secret"),"protected");
        keys=new KeyStore(dir);keys.Load();
        Check(!keys.ReadFailed&&!keys.Legacy&&keys.Get("demo")==fake && keys.Get("alt")=="demo-secret-2","round trip");
        keys.Apply(new Dictionary<string,string>{{"alt",""}});keys.Load();
        Check(keys.Get("demo")==fake&&!keys.Has("alt"),"remove");
        File.WriteAllText(keys.FilePath,"{\"version\":2,\"keys\":{\"demo\":\"AAAA\"}}");
        keys.Load();Check(keys.ReadFailed && !keys.Has("demo"),"invalid blob");
        try{keys.Save();throw new Exception("overwrote");}catch(InvalidDataException){}
        Check(File.ReadAllText(keys.FilePath).Contains("AAAA"),"preserve");
    }
    static void Main(){
        var temp=Directory.CreateTempSubdirectory("WhaleCheck-");
        try{Run(temp.FullName);Console.WriteLine($"Release PASS {tests}");}
        finally{temp.Delete(true);}
    }
}
