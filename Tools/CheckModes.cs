using System;
using WhaleFocus;
using WhaleFocus.Ai;
namespace UnityEngine {
    static class Time { public static double unscaledTimeAsDouble=>0; }
    static class Mathf { public static int CeilToInt(float t)=>(int)Math.Ceiling(t); }
}
class CheckModes {
    static void Check(bool b,string message){if(!b)throw new Exception(message);}
    static void Main(){
        double now=0,credit=0;
        var c=new PomodoroCore{Clock=()=>now};
        c.FocusCompleted+=i=>credit+=c.Duration;
        c.Skip();now=100;c.Pause();now+=300;c.SetPreset(15,3,10);
        Check(c.ClockText()=="23:20" && c.Duration==1500,"locked duration");
        var restored=new PomodoroCore{Clock=()=>now};
        restored.Restore(c.phase,c.RemainingSeconds,c.Duration);
        Check(!restored.Running && restored.ClockText()=="23:20","resume snapshot");
        c.Resume();now+=1400;c.Pause();
        Check(credit==1500 && c.phase==Phase.ShortBreak && c.Running,"expiry on pause");
        c.SetWait(true);now+=180;c.Tick();now+=3600;c.Tick();
        Check(c.Waiting && !c.Running && c.ClockText()=="15:00","manual start");
        c.BeginOrResume();c.Skip();
        Check(c.completedFocus==1 && c.phase==Phase.ShortBreak,"skip credit");
        for(int i=0;i<3;i++){c.Skip();now+=900;c.Tick();}
        Check(c.phase==Phase.LongBreak && credit==4200 && c.CurrentRound==4,"long break");
        c.SetWait(false);now+=600;c.Tick();
        Check(c.Running && c.CurrentRound==1,"new cycle");
        c.StopSession();Check(!c.Running && c.phase==Phase.Idle && c.completedFocus==4,"end");
        var p=new ConversationPace();p.Cycle();
        for(int i=0;i<179;i++)Check(!p.Tick(1,true,false),"low frequency");
        Check(p.Tick(1,true,false),"first");p.Interrupted();p.Cycle();
        for(int i=0;i<2400;i++)Check(!p.Tick(1,true,false),"rest only");
        for(int i=0;i<11;i++)Check(!p.Tick(1,true,true),"rest delay");
        Check(p.Tick(1,true,true) && p.Used==0,"rest");
        Console.WriteLine("Modes PASS");
    }
}
