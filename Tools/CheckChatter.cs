// No network, player, real chat or user files. Run the production companion coroutine.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace UnityEngine {
    public class Obj {
        public static implicit operator bool(Obj o)=>o!=null;
        public bool isActiveAndEnabled=true,activeInHierarchy=true;
        public Obj gameObject=>this;
        public T AddComponent<T>() where T:new()=>new T();
    }
    public class MonoBehaviour:Obj {
        public static IEnumerator Job;
        protected void StartCoroutine(IEnumerator e){Job=e;if(!e.MoveNext())throw new Exception();}
        protected T FindAnyObjectByType<T>() where T:new()=>new T();
        protected void Destroy(object o){}
    }
    class PlayerPrefsException:Exception {}
    static class PlayerPrefs {
        static readonly System.Collections.Generic.Dictionary<string,int> prefs=new System.Collections.Generic.Dictionary<string,int>();
        public static int GetInt(string k,int d)=>prefs.TryGetValue(k,out int v)?v:d;
        public static void SetInt(string k,int v)=>prefs[k]=v;
        public static void Save(){}
    }
    static class Application {public static bool isBatchMode=true;public static bool isFocused=true;public static string persistentDataPath=>throw new Exception();}
    static class Time {public static double realtimeSinceStartupAsDouble;public static float unscaledDeltaTime=1;}
    static class Debug {public static void LogWarning(string s){}}
    class AudioSource:Obj {
        public bool isPlaying;public float volume;public Obj clip;
        public void GetOutputData(float[] s,int c){}public void Play(){}public void Stop(){}
    }
    enum AudioType{WAV}
    namespace UI {public class Text:Obj {public string text;public bool supportRichText;}}
    namespace Networking {
        class UnityWebRequest {
            public enum Result{Success}
            public bool isDone;public Result result;
            public void SendWebRequest(){}public void Dispose(){}
        }
        static class UnityWebRequestMultimedia {public static UnityWebRequest GetAudioClip(string p,AudioType a)=>throw new Exception();}
        static class DownloadHandlerAudioClip {public static Obj GetContent(UnityWebRequest r)=>throw new Exception();}
    }
}
namespace WhaleFocus.Ai {
    class LookAtCamera:Obj {public void Acknowledge(bool nod){}}
    class CompanionMotion:Obj {public float WindowLook;public CastGesture.BreakPose Rest=>default; public static int looks;public void PrepareSpeech(){looks++;}public string Actor="deepseek";public CastGesture.Pose Gesture=new CastGesture.Pose{hand=1};}
    class WindowSky:Obj {public string CurrentName=>"night_full_moon";public float Wetness=.8f,Snow=0;public bool Foggy=>false;public float HourNow()=>22;}
    public class HudView:Obj {public class Storage {public string FilePath;} public Storage storage;public void ShowNotice(string s){}public static bool IsTyping()=>false;}
    public class SettingsPanel {public static bool IsOpen;}
    class WindowChrome {public static bool OnDesktop;}
    class StatsPanel:SettingsPanel {} class TodoPanel:SettingsPanel {}
    class ProjectAgent {public static bool Open;}
    public enum Phase{Idle,Focus,ShortBreak,LongBreak}
    public class PomodoroCore {
        public Phase phase;public bool Waiting;public bool Running=true;public int completedFocus,longBreakMinutes;public double Duration;
        public Action<int> FocusCompleted;public Action<Phase> PhaseChanged;
        public string PhaseLabel()=>phase.ToString();
    }
    class LocalVoice {
        public bool Busy,Listening,PiperReady;
        public string Begin(string s,bool p)=>throw new Exception();
        public static void RemoveWave(string s){}public void Dispose(){}
        public void Poll(Action<string>a,Action<string>b,Action<string>c){}
    }
    class UnityChatTransport {public UnityChatTransport(int t){}public void Cancel(){}}
    class FakeProvider {
        public string Reply,Prompt;public int Calls;
        public IEnumerator StreamChat(ChatConfig cfg,List<ChatMessage> c,UnityChatTransport t,Action<string> delta,Action<string> err,Action done){
            Calls++;Prompt=c[0].text+c[1].text;
            if(Reply==null)err("offline");else delta(Reply);
            done();yield break;
        }
    }
    class Panel:Obj {
        public bool Composing,Editing;public string InputText;
        public List<string> Lines=new List<string>();
        public void BeginAssistant(){}public void AppendDelta(string s)=>Lines.Add(s);public void EndAssistant(){}
    }
    class Lip {public void Reset(){}public void FromAudio(float[] a,float t){}public void Step(float t){}public void Feed(string s,int n=0){}}
    public class AiService:Obj {
        internal Panel panel=new Panel();internal Lip Mouth=new Lip();
        internal FakeProvider provider=new FakeProvider();
        public string CharacterId="deepseek",CharacterScope,CompanionStyle,Opening;
        public ChatConfig config=new ChatConfig();public ChatSession session=new ChatSession("persona");
        public bool Busy;public Func<string,bool> LocalControl;
        public Action UserSpoke,ProviderChanged;public Action<string> CompletedUserTurn,Answered,ReplyChunk;
        public void RememberOpening(string text)=>Opening=text;
    }
    class CheckChatter {
        static void Check(bool b,string test){if(!b)throw new Exception(test);}
        static void Main(){
            var mode=new CompanionMode();var ai=new AiService();var timer=new PomodoroCore();
            ai.session.SystemPrompt=Initiative.PersonaPrompt(PersonaTable.Find("deepseek"),"阿川");
            mode.Bind(ai,new HudView(),timer,new Text(),new Text(),new Text(),new Text());
            var button=new Text();mode.BindControls(new Text(),new Text(),button,new Text());
            var update=typeof(CompanionMode).GetMethod("Update",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            void Tick(int n){for(int i=0;i<n;i++){Time.realtimeSinceStartupAsDouble++;update.Invoke(mode,null);}}
            void Finish(string response,bool advance=true){
                var job=MonoBehaviour.Job;MonoBehaviour.Job=null;
                Check(job!=null,"missing job");
                ai.provider.Reply=response;
                var inner=(IEnumerator)job.Current;
                while(inner.MoveNext()){}
                Check(!job.MoveNext(),"job did not finish");
                if(advance)Tick(1);
            }
            mode.ToggleChatter();Tick(50);Check(MonoBehaviour.Job==null&&ai.panel.Lines.Count==0,"no key");
            ai.config.apiKey="dummy";mode.ToggleChatter();
            ai.panel.Composing=true;Tick(200);Check(MonoBehaviour.Job==null,"draft");
            ai.panel.Composing=false;Tick(6);Finish("ASIDE|第一句|第二句",false);
            Check(CompanionMotion.looks==1&&ai.panel.Lines.Count==0,"look before speech");Tick(1);
            Check(ai.provider.Prompt.Contains("称呼用户为「阿川」"),"chatter address");
            Check(ai.provider.Prompt.Contains("托着腮")&&ai.provider.Prompt.Contains("下雨"),"scene context");
            Check(ai.panel.Lines.Count==1,"defer");Tick(12);
            Check(ai.panel.Lines.Count==2&&ai.Opening.Contains("第一句")&&ai.provider.Calls==1,"two beats, one request");
            Tick(370);Finish("ASIDE|第三句|取消这句");
            ai.UserSpoke();ai.CompletedUserTurn("刚在看球");ai.Answered("加时啦");
            Tick(150);Finish("SAY|好看吗？");
            Check(!ai.provider.Prompt.Contains("场景窗外在下雨")&&!ai.provider.Prompt.Contains("你刚才托着腮")&&ai.provider.Prompt.Contains("加时啦")&&ai.provider.Prompt.Contains("刚在看球")&&!ai.panel.Lines.Contains("取消这句"),"reply wins");
            Tick(370);Finish("SAY|再问一次？");Check(ai.panel.Lines.Count==4,"unanswered");
            Check(!ai.provider.Prompt.Contains("刚在看球")&&ai.provider.Prompt.Contains("换个全新"),"rotate away from old chat");
            Tick(370);Finish("SAY|换话题");Check(ai.panel.Lines.Count==5,"no deadlock");
            Tick(370);Finish("SAY|换话题……");
            Tick(370);Finish("SAY|你也喜欢吗");
            Tick(370);Finish("ASIDE|还在吗？|算了");
            Check(!button.text.Contains("重试")&&ai.panel.Lines.Count==5,"skip repeats and questions without pausing");
            Tick(370);timer.phase=Phase.Focus;timer.PhaseChanged(timer.phase);Finish("SAY|迟到");
            Tick(500);Check(MonoBehaviour.Job==null&&ai.panel.Lines.Count==5,"late callback and focus");
            timer.FocusCompleted(1);timer.phase=Phase.ShortBreak;timer.PhaseChanged(timer.phase);
            Tick(12);Finish(null);Tick(900);
            Check(button.text.Contains("重试")&&MonoBehaviour.Job==null&&ai.panel.Lines.Count==5,"failure never falls back");
            mode.ToggleChatter();Tick(6);Finish("ASIDE|再试|尾句");
            ai.ProviderChanged();Tick(500);Check(ai.panel.Lines.Count==6&&ai.Opening==null&&ai.CompanionStyle==null,"switch");
            mode.ToggleChatter();Tick(6);Finish("unexpected provider output");Tick(500);
            Check(button.text.Contains("重试")&&MonoBehaviour.Job==null&&ai.panel.Lines.Count==6,"bad format");
            ai.ProviderChanged();timer.phase=Phase.Idle;
            mode.ToggleActive();WindowChrome.OnDesktop=true;Application.isFocused=false;
            int before=ai.panel.Lines.Count;
            Tick(7);Tick(370);
            Check(ai.panel.Lines.Count==before+2&&MonoBehaviour.Job==null,"repeated local while visible");
            mode.ToggleChatter();Tick(370);Check(MonoBehaviour.Job==null,"background requires opt-in");
            mode.ToggleBackground();Tick(7);Finish("SAY|悄悄接话");
            Check(ai.panel.Lines.Contains("悄悄接话"),"background text");
            WindowChrome.OnDesktop=false;Tick(400);Check(MonoBehaviour.Job==null,"tray");
            Application.isFocused=true;timer.phase=Phase.Focus;timer.Running=false;
            Tick(370);Finish("SAY|暂停歇会");Check(ai.panel.Lines.Contains("暂停歇会"),"pause");
            mode.CycleRhythm();mode.CycleRhythm();mode.CycleRhythm();
            int calls=ai.provider.Calls;
            Tick(63);Finish("STORY|有只鱼。|它想上岸。|原来是去晒太阳。");
            Tick(5);Check(ai.panel.Lines.Contains("它想上岸。"),"middle");
            Tick(6);Check(ai.Opening=="有只鱼。\n它想上岸。\n原来是去晒太阳。"&&ai.provider.Calls==calls+1,"one request story");
            Tick(63);Finish("STORY|起风了。|树叶在动。|风停了。");
            Tick(5);ai.panel.Composing=true;Tick(10);ai.panel.Composing=false;
            Check(!ai.panel.Lines.Contains("风停了。"),"interrupt story");
            Tick(65);Finish("SAY|不要发出这一句",false);
            ai.panel.Composing=true;Tick(3);
            Check(!ai.panel.Lines.Contains("不要发出这一句"),"cancel during preparation");
            foreach(int fps in new[]{24,60,144}){
                var motion=new CastGesture();int seen=0;
                for(int i=0;i<fps*165;i++){
                    motion.RestStep(1f/fps,true,false);
                    var beat=motion.Tick("deepseek",1f/fps,true,false,false);
                    var pose=motion.Rest;
                    Check(!pose.HandsBusy || beat.hand==0,"exclusive hands");
                    Check(pose.lift==0||pose.grasp==1,"secure grip");
                    if(pose.lift>.95f)seen|=1;
                    if(pose.brush>.95f)seen|=2;
                    if(pose.stretch>.95f)seen|=4;
                    if(pose.fidget>.95f)seen|=8;
                }
                Check(seen==15,"all activities");
                var interrupt=new CastGesture();
                for(int i=0;i<fps*19;i++)interrupt.RestStep(1f/fps,true,false);
                Check(interrupt.Rest.lift>.9f,"lift");
                for(int i=0;i<fps;i++)interrupt.RestStep(1f/fps,false,false);
                Check(!interrupt.Rest.HandsBusy,"release");
                foreach(float time in new[]{46.9f,47.7f,48.3f,49.8f,51.2f}){
                    var brush=new CastGesture();
                    for(int i=0;i<fps*time;i++)brush.RestStep(1f/fps,true,false);
                    Check(brush.Rest.brush>0,"brush started");
                    for(int i=0;i<fps;i++){
                        var previousBrush=brush.Rest;
                        brush.RestStep(1f/fps,i>0,false);
                        var after=brush.Rest;
                        Check(after.brush<=previousBrush.brush+.0001f,"no reaching after cancel");
                        Check(previousBrush.brush-after.brush<2.2f/fps,"brush release speed");
                        Check(after.brush==0||previousBrush.sweep==after.sweep,"no sideways jump");
                    }
                    Check(!brush.Rest.HandsBusy,"return from hair");
                }
            }
            Console.WriteLine("Chatter PASS mock model, timing, context, interruption, failure, switch");
        }
    }
}
