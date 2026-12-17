using System;
using WhaleFocus.Ai;
class CheckCompanion
{
    static int count;
    static void Check(bool result)
    {
        if(!result)throw new Exception("Unexpected companion behaviour "+count);
        count++;
    }
    static void Main()
    {
        var p=new ConversationPace();
        bool Advance(int seconds,bool rest=false){
            for(int i=0;i<seconds;i++)if(p.Tick(1,true,rest))return true;
            return false;
        }
        Check(!Advance(5)&&!p.Tick(10000,true,false));
        Check(!p.Tick(.2f,false,false));
        Check(!Advance(5)&&Advance(1));
        Check(!Advance(600)&&p.Request(0));
        p.Complete("听见了吗？");
        Check(p.Unanswered&&Advance(370)&&p.Request(370));
        p.Complete("想到了。");
        Check(p.Unanswered&&!Advance(11,true)&&Advance(1,true));
        p.Reply();Check(!p.Unanswered&&!Advance(149)&&Advance(1));
        p.Interrupted();
        Check(p.Used==2);
        for(int i=2;i<12;i++){
            Check(Advance(370)&&p.Request(370+i));p.Interrupted();
        }
        Check(Advance(370)&&!p.Request(3599));
        Check(p.Cooldown(3599)==1&&p.Cooldown(3600)==0&&p.Request(3600));
        p.ResetActor();Check(p.Used==12&&p.Cooldown(3601)>0);
        p.Cycle();Check(p.Limit==4&&p.Cooldown(3601)>0);
        p.Cycle();Check(!Advance(5000)&&Advance(12,true));p.Interrupted();
        p.Cycle();Check(p.Limit==72&&Advance(62));p.Interrupted();
        Check(p.Cooldown(8000)==0&&p.Used==0);
        p.ResetActor();Check(!Advance(5)&&Advance(1));p.Interrupted();
        for(int n=0;n<80;n++){Check(!Advance(39)&&Advance(23));p.Interrupted();}
        p.Reply();Check(!Advance(23)&&Advance(1));p.Interrupted();
        p.ResetActor();p.Pat();Check(!Advance(1)&&Advance(1));
        p.ResetActor();p.Cycle();p.Cycle();p.Pat();Check(!Advance(3));
        var spoken=new System.Collections.Generic.HashSet<string>();
        foreach(var persona in PersonaTable.All){
            Check(Initiative.Style(persona.id).Length>20);
            for(int i=0;i<3;i++){
                var pair=Initiative.Aside(persona.id,i);
                foreach(var phrase in new[]{pair.first,pair.follow}){
                    Check(!string.IsNullOrWhiteSpace(phrase)&&phrase.Length<64&&spoken.Add(Initiative.Fingerprint(phrase)));
                }
            }
        }
        Check(Initiative.Parse("ASIDE|我刚想明白了。|算了，又想不明白了。",false,out var line,out var next)=="SAY"
            &&line=="我刚想明白了。"&&next=="算了，又想不明白了。");
        foreach(var bad in new[]{"ASIDE|a|a","ASIDE|a|b|c","ASIDE|a？|b","ASIDE|a|密码","ASIDE|a|","SAY|又问？","FOLLOW|进展？"})
            Check(Initiative.Parse(bad,true,out line,out next)=="WAIT"&&line==null&&next==null);
        Console.WriteLine("Companion pacing PASS "+count);
    }
}
