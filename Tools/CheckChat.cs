// Exercise the actual service coroutine with deliberately late provider callbacks.
using System;
using System.Collections;
using System.Collections.Generic;
namespace UnityEngine {
    public class MonoBehaviour { protected void StartCoroutine(IEnumerator e)=>throw new Exception(); }
    public static class Debug { public static void Log(string s){} public static void LogWarning(string s){} }
}
namespace WhaleFocus.Ai {
    public class SpeechPace { public void Reset(){} }
    static class PersonaTable { public static string Find(string id)=>id; }
    static class Initiative { public static string PersonaPrompt(string s,string name)=>s+UserAddress.Instruction(name); }
    public class ChatPanel {
        public event Action<string> OnSend;
        public event Action OnRetry;
        public Func<string,bool> Intercept;
        public string InputText,log="";
        public void AppendDelta(string s)=>log+=s;
        public void BeginAssistant(){}
        public void EndAssistant(){}
        public void ShowError(string s)=>log+="error";
        public void Clear()=>log="";
    }
    class UnityChatTransport:IChatTransport {
        public int cancelled;
        public void Cancel()=>cancelled++;
        public IEnumerator Post(string url,string body,Dictionary<string,string> h,
            Action<string> chunk,Action<string> err,Action done)=>throw new Exception();
    }
    class OpenAiCompatProvider:IChatProvider {
        public string Id=>"stub";
        public string LastSystem;
        public IEnumerator StreamChat(ChatConfig c,IList<ChatMessage> msgs,IChatTransport t,
            Action<string> delta,Action<string> error,Action done){
            LastSystem=msgs[0].text;
            yield return null;
            delta("late");done();
        }
    }
    class AnthropicProvider:OpenAiCompatProvider {}
    class GeminiProvider:OpenAiCompatProvider {}
    class CheckChat {
        static void Check(bool b){if(!b)throw new Exception("stream isolation");}
        static void Main(){
            var panel=new ChatPanel();
            var transport=new UnityChatTransport();
            var ai=new AiService{transport=transport,panel=panel};
            ai.Bind();
            var pc=new ProviderConfig{id="first",personaId="one"};
            ai.ApplyProvider(pc,"dummy");
            IEnumerator live=null;
            ai.runner=e=>{live=e;Check(e.MoveNext());};
            int turns=0;ai.CompletedUserTurn+=_=>turns++;
            ai.LocalControl=s=>s=="/quiet";
            ai.Send("/quiet");Check(live==null);
            Check(ai.session.SystemPrompt.Contains("「用户」"));
            ai.Send("first");var old=live;
            ai.SetPreferredName("青柚");
            Check(ai.Busy&&transport.cancelled==0&&ai.session.History.Count==1);
            panel.InputText="draft";
            Check(panel.Intercept("draft") && panel.InputText=="draft");
            pc.id="second";ai.ApplyProvider(pc,"dummy");ai.Send("second");
            void Finish(IEnumerator job){
                var nested=(IEnumerator)job.Current;
                while(nested.MoveNext()){}
                Check(!job.MoveNext());
            }
            Finish(old);
            Check(ai.Busy && turns==0 && panel.log=="" && ai.session.History.Count==1);
            Finish(live);
            Check(!ai.Busy && turns==1 && panel.log=="late");
            ai.Send("third");Check(panel.Intercept("/stop"));Finish(live);
            Check(turns==1 && transport.cancelled==2 && !ai.Busy && panel.log=="lateerror");
            ai.SetPreferredName("阿川");
            ai.Retry();Finish(live);
            var prompt=((OpenAiCompatProvider)ai.provider).LastSystem;
            Check(prompt.Contains("「阿川」")&&!prompt.Contains("青柚"));
            Check(turns==2 && ai.session.History.Count==4);
            Console.WriteLine("Chat PASS local, draft, switch, cancel, late callbacks, retry");
        }
    }
}
