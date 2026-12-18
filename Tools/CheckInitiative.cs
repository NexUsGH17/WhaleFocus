using System;
using System.IO;
using WhaleFocus.Ai;

class CheckInitiative
{
    static int count;
    static void Check(bool value)
    {
        if(!value)throw new Exception("Initiative check "+count);
        count++;
    }
    static void Main()
    {
        string root=Path.Combine(Path.GetTempPath(),"wf-note-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var today=new DateTime(2026,12,31,22,0,0);
            var tomorrow=today.AddDays(1);
            var n=new ThreadNote(root,"A",today);
            Check(n.Text==null);
            foreach(string s in new[]{"明天用密码","明天 api_key=1234","明天\n测试","明天别记这个","明天要出门吗？","明天 https://example.org","你好"})
            {n.Capture(s,today);Check(n.Text==null);}
            n.Capture("明天去 Meshy 重做模型",today);
            Check(n.Ready(today)==null);
            string file=Directory.GetFiles(root)[0];
            string encrypted=File.ReadAllText(file);
            Check(encrypted.StartsWith("WF2:") && !encrypted.Contains("Meshy"));
            var second=new ThreadNote(root,"other",today);
            second.Capture("明天去散步",today);
            string swapped=Array.Find(Directory.GetFiles(root),x=>x!=file);
            File.WriteAllText(swapped,encrypted);
            bool isolated=false;
            try{new ThreadNote(root,"other",today);}catch(InvalidDataException){isolated=true;}
            Check(isolated && File.ReadAllText(swapped)==encrypted);
            second.Clear();
            File.WriteAllLines(file,new[]{"20261231","20270101","0","明天去 Meshy 重做模型"});
            Check(new ThreadNote(root,"A",today).Text==n.Text);
            Check(!File.ReadAllText(file).Contains("Meshy"));
            Check(Initiative.Control(" 别打扰我！")=="quiet");
            Check(Initiative.Control("为什么他说别打扰我？")=="");
            Check(Initiative.Control("/resume")=="resume" && Initiative.Control("忘掉计划")=="forget");
            Check(Initiative.PlanCommand("/plan 读两页书",out var plan) && plan=="计划：读两页书");
            Check(Initiative.PlanCommand("/plan 明天散步",out plan) && plan=="明天散步");
            Check(Initiative.PlanCommand("/plan 密码 abc",out plan) && plan==null);
            Check(!Initiative.PlanCommand("/planet",out _));
            var lines=new System.Collections.Generic.HashSet<string>();
            foreach(var persona in PersonaTable.All)
                foreach(bool back in new[]{true,false}){
                    var msg=Initiative.Opening(persona.id,back);
                    Check(lines.Add(msg) && ThreadNote.Safe(msg) && msg.Length<=48);
                }
            Check(new ThreadNote(root,"B",tomorrow).Text==null);
            var restored=new ThreadNote(root,"A",tomorrow);
            Check(restored.Ready(tomorrow).Contains("昨天") && restored.Ready(tomorrow).Contains("Meshy"));
            restored.Used(tomorrow);
            Check(new ThreadNote(root,"A",tomorrow).Ready(tomorrow)==null);
            restored.Capture("后天准备去公园",tomorrow);
            Check(restored.Ready(tomorrow.AddDays(1))==null);
            Check(restored.Ready(tomorrow.AddDays(2))!=null);
            Check(new ThreadNote(root,"A",tomorrow.AddDays(7)).Text==null);
            Check(Directory.GetFiles(root).Length==0);
            n.Capture("打算去跑步",today);n.Capture("别再提了",today);
            Check(Directory.GetFiles(root).Length==0);
            foreach(var s in new[]{"SAY|","SAY|一\n二","SAY|<b>","任意模型输出","WAIT","SAY|"+new string('x',49),"SAY|token=xx"})
                Check(Initiative.Decode(s,out var text)=="WAIT" && text==null);
            foreach(var s in new[]{"LOOK","NOD"})Check(Initiative.Decode(s,out _)==s);
            Check(Initiative.Decode(" SAY|休息一下。 ",out var line)=="SAY" && line=="休息一下。");
            Check(Initiative.Decode("FOLLOW|模型做好了吗？",out _)=="FOLLOW");
            foreach(var p in PersonaTable.All){
                string prompt=Initiative.PersonaPrompt(p);
                Check(prompt.Contains(p.tone)&&prompt.Contains("称呼用户为「用户」"));
                string custom=Initiative.PersonaPrompt(p,"阿川");
                Check(custom.Contains("称呼用户为「阿川」")&&!custom.Contains("称呼用户为「你」")&&!custom.Contains("称呼用户为「用户」"));
                Check(Initiative.PersonaPrompt(p)==prompt);
            }
            var pace=new ConversationPace{Returned=true};
            for(int i=0;i<8;i++)Check(!pace.Tick(1,true,false));
            Check(pace.Tick(1,true,false));pace.Interrupted();pace.Returned=false;
            Check(!pace.Waiting && pace.Used==0 && pace.Delay(false)>=270);
            pace.Cycle();pace.Returned=true;Check(pace.Delay(false)==90);
            pace.Cycle();Check(float.IsInfinity(pace.Delay(false)));
            Console.WriteLine("Initiative PASS "+count);
        }
        finally
        {
            foreach(var f in Directory.GetFiles(root,"whale-thread-*.txt"))File.Delete(f);
            Directory.Delete(root);
        }
    }
}
