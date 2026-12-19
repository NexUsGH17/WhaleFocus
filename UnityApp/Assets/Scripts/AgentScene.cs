using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using WhaleFocus.Ai;

namespace WhaleFocus
{
    // Lives with the workspace. No second chat request, timer or write path.
    internal sealed class AgentScene : MonoBehaviour
    {
        ProjectAgent agent;
        WhaleFocusApp app;
        ChatPanel chat;
        DeskProgress display;
        CompanionMotion speaker;
        string lastBrief;
        float until;
        bool returning,wasBusy;

        internal void Bind(ProjectAgent project, WhaleFocusApp owner, Font font)
        {
            agent=project;app=owner;chat=project.ai.panel;
            agent.ApproachDesk=Approach;
            display=new DeskProgress(font);
        }

        // Local tools have no network wait. Let her reach the keyboard first.
        IEnumerator Approach()
        {
            float limit=Time.unscaledTime+app.turnDuration+1;
            while(agent.Running && app.characterRoot && app.ArmBlend<.93f && Time.unscaledTime<limit)
                yield return null;
            if(agent.Running && agent.Local)yield return new WaitForSecondsRealtime(.68f);
        }

        internal void Refresh()
        {
            if(!agent || !ProjectAgent.Open)return;
            if(agent.Running){
                if(!wasBusy){
                    EndReport();
                    lastBrief=null;
                    display.Clear();
                }
                wasBusy=true;
                display.Work(agent.Activity,agent.Target,agent.Step);
                return;
            }
            wasBusy=false;
            if(string.IsNullOrEmpty(agent.Brief)){
                EndReport();lastBrief=null;display.Clear();
            }else if(lastBrief!=agent.Brief){
                EndReport();
                lastBrief=agent.Brief;
                display.Finish(agent.NeedsReview,agent.Interrupted);
                until=Time.unscaledTime+8;
                ProjectAgent.Presenting=returning=true;
            }
            if(!ProjectAgent.AtDesk && !returning && chat){
                chat.ProjectLine(null);
                if(speaker)speaker.ProjectLine(null);
            }
        }

        void LateUpdate()
        {
            if(!agent || !ProjectAgent.Open)return;
            display.Render();
            if(returning && (app.TurnBlend<.08f || !app.characterRoot)){
                returning=false;
                until=Time.unscaledTime+Mathf.Clamp(lastBrief.Length*.19f,4.8f,7.6f);
                if(ProjectAgent.AtDesk){
                    var actor=app.characterRoot;
                    if(actor){
                        var look=actor.GetComponentInChildren<LookAtCamera>();
                        if(look)look.Acknowledge(!agent.NeedsReview && !agent.Interrupted);
                        speaker=actor.GetComponent<CompanionMotion>();
                        if(speaker)speaker.ProjectLine(lastBrief);
                    }
                    chat.ProjectLine(lastBrief);
                }
            }
            if(!agent.Running && !agent.NeedsReview && ProjectAgent.Presenting && Time.unscaledTime>=until){
                EndReport();display.Clear();
            }
        }

        void EndReport()
        {
            if(speaker)speaker.ProjectLine(null);
            speaker=null;
            if((ProjectAgent.Presenting || lastBrief!=null) && chat)chat.ProjectLine(null);
            ProjectAgent.Presenting=returning=false;
        }
        void OnDisable()
        {
            EndReport();lastBrief=null;wasBusy=false;
            display?.Dispose();
        }
    }

    // Change only the Codex window on the continuous desktop. The offscreen camera
    // renders only on state changes and during the short upward scroll.
    internal sealed class DeskProgress
    {
        readonly Font font;
        readonly string[] history=new string[3];
        readonly Text[] rows=new Text[3];
        Camera camera;
        Renderer screen;
        RenderTexture target;
        MaterialPropertyBlock previous;
        bool attached;
        Text label,counter;
        Image bar;
        string state;
        bool dirty;
        float scroll;
        static readonly Color mint=new Color(.39f,.95f,.84f);
        static readonly Color amber=new Color(1,.79f,.44f);
        static readonly Color quiet=new Color(.57f,.70f,.84f);

        internal DeskProgress(Font font){this.font=font;}

        void Create()
        {
            target=new RenderTexture(640,360,16,RenderTextureFormat.ARGB32){
                name="G9 · project",useMipMap=true,autoGenerateMips=true,
                filterMode=FilterMode.Trilinear,anisoLevel=4
            };
            var rig=new GameObject("Project display");
            rig.transform.position=new Vector3(0,-8000,0);
            camera=rig.AddComponent<Camera>();
            camera.enabled=false;camera.orthographic=true;camera.orthographicSize=1.8f;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.028f,.067f,.137f);
            camera.nearClipPlane=.1f;camera.farClipPlane=3;
            camera.useOcclusionCulling=false;camera.cullingMask=1<<5;
            camera.allowHDR=false;camera.targetTexture=target;camera.aspect=16f/9f;
            var canvas=new GameObject("Monitor ink",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.gameObject.layer=5;
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera=camera;
            var root=(RectTransform)canvas.transform;
            root.SetParent(rig.transform,false);root.sizeDelta=new Vector2(640,360);
            root.localPosition=Vector3.forward;
            root.localScale=Vector3.one*.01f;
            RectTransform At(string name,float x,float y,float w,float h){
                var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
                r.gameObject.layer=5;r.SetParent(root,false);
                r.pivot=r.anchorMin=r.anchorMax=Vector2.up;
                r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
                return r;
            }
            Text Ink(string name,float x,float y,int w,int size){
                var t=At(name,x,y,w,64).gameObject.AddComponent<Text>();
                t.font=font;t.fontSize=size;t.color=Color.white;
                t.supportRichText=false;t.raycastTarget=false;
                t.alignment=TextAnchor.MiddleLeft;
                t.resizeTextForBestFit=true;t.resizeTextMinSize=22;t.resizeTextMaxSize=size;
                return t;
            }
            label=Ink("State",38,18,431,40);
            counter=Ink("Step",472,18,132,36);
            counter.alignment=TextAnchor.MiddleRight;counter.color=quiet;
            At("Track",38,97,564,5).gameObject.AddComponent<Image>().color=new Color(.17f,.24f,.35f);
            bar=At("Phase",38,97,100,5).gameObject.AddComponent<Image>();
            for(int i=0;i<3;i++)rows[i]=Ink("Step "+i,38,120+i*74,564,i==2?40:33);
        }

        void Push(string title,string line,string step,Color accent,float fraction)
        {
            if(state==title+step+line)return;
            if(!DeskDisplay.Screen || !font)return;
            if(!camera)Create();
            if(!screen){
                screen=DeskDisplay.Screen;
                previous=new MaterialPropertyBlock();screen.GetPropertyBlock(previous);attached=false;
            }
            state=title+step+line;
            history[0]=history[1];history[1]=history[2];history[2]=line;
            label.text=title;counter.text=step;label.color=bar.color=accent;
            bar.rectTransform.sizeDelta=new Vector2(564*fraction,5);
            for(int i=0;i<3;i++){
                rows[i].text=history[i]??"";
                rows[i].color=i==2?Color.white:Color.Lerp(quiet,Color.black,i==0?.34f:.05f);
            }
            scroll=history[1]==null?0:1;dirty=true;
        }

        internal void Work(string activity,string file,int step)
        {
            string title=activity switch{
                "阅读文件"=>"正在读取", "浏览目录"=>"正在查看目录",
                "查找线索"=>"正在搜索", "核对路径"=>"正在核对路径", _=>"正在分析任务"
            };
            string action=activity switch{
                "阅读文件"=>"读取", "浏览目录"=>"目录", "查找线索"=>"搜索", "核对路径"=>"检查", _=>"分析"
            };
            Push(title,action+"   "+file,step==0?"本地":step+" / 6",mint,step==0?.5f:step/6f);
        }

        internal void Finish(bool review,bool stopped)
        {
            Push(review?"等你确认":stopped?"已停止":"已完成",
                review?"改动已准备好":stopped?"已停止任务":"可以查看结果",
                review?"待审":"",review||stopped?amber:mint,1);
        }

        internal void Render()
        {
            if(!dirty||!screen||!camera)return;
            scroll=Mathf.Max(0,scroll-Time.unscaledDeltaTime*3.8f);
            for(int i=0;i<3;i++)rows[i].rectTransform.anchoredPosition=new Vector2(38,-120-i*74-50*scroll*scroll);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            if(!attached){
                var block=new MaterialPropertyBlock();
                screen.GetPropertyBlock(block);
                block.SetTexture("_MainTex",target);
                screen.SetPropertyBlock(block);attached=true;
            }
            dirty=scroll>0;
        }
        internal void Clear()
        {
            if(screen)screen.SetPropertyBlock(previous);
            screen=null;previous=null;state=null;dirty=false;
            System.Array.Clear(history,0,history.Length);
        }
        internal void Dispose()
        {
            Clear();
            if(camera){camera.targetTexture=null;Object.Destroy(camera.gameObject);}
            if(target){target.Release();Object.Destroy(target);}
            camera=null;target=null;
        }
    }
}
