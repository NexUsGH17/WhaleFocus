using UnityEngine;
using UnityEngine.UI;
using WhaleFocus.Ai;

namespace WhaleFocus
{
    public partial class HudView
    {
        internal void BuildAgent(AiService service, WhaleFocusApp app)
        {
            var root=(RectTransform)transform;
            var font=UiFont();
            var strip=(RectTransform)root.Find("RoomControls");
            strip.sizeDelta=new Vector2(414,54);
            var open=MakeButton(strip,"Project",font,329,8,78,38,UiTheme.Track,null,out var title,14);
            title.text="Agent";
            var overlay=MakeRect("ProjectOverlay",root);
            overlay.gameObject.SetActive(false);
            Fill(overlay);
            var blocker=overlay.gameObject.AddComponent<Image>();
            blocker.color=new Color(.018f,.028f,.067f,.77f);
            blocker.raycastTarget=true;
            var agent=overlay.gameObject.AddComponent<ProjectAgent>();
            agent.ai=service;
            var stage=overlay.gameObject.AddComponent<AgentScene>();
            stage.Bind(agent,app,font);
            var card=MakeRect("Workspace",overlay);
            Place(card,Vector2.one*.5f,Vector2.one*.5f,Vector2.zero,new Vector2(920,760));
            var surface=UiTheme.CardBg;surface.a=1;
            Skin(card,surface,22);
            Text Label(string n,string value,float y,int size)
            {
                var label=At(MakeLabel(n,card,font,size,UiTheme.Body,TextAnchor.MiddleLeft),26,y,860,30);
                label.supportRichText=false;label.text=value;return label;
            }
            Button ButtonAt(string n,string text,float x,float y,float w,UnityEngine.Events.UnityAction action)
            {
                var btn=MakeButton(card,n,font,x,y,w,40,UiTheme.Track,UiTheme.CardEdge,out var caption,15);
                caption.text=text;btn.onClick.AddListener(action);
                return btn;
            }
            InputField Entry(string n,string hint,float y,float h)
            {
                var rect=At(MakeRect(n,card),26,y,868,h);
                var bg=Skin(rect,UiTheme.Track,10);
                bg.raycastTarget=true;
                var field=rect.gameObject.AddComponent<InputField>();
                field.targetGraphic=bg;
                var input=At(MakeLabel("Text",rect,font,16,UiTheme.Body,TextAnchor.MiddleLeft),12,3,844,h-6);
                input.supportRichText=false;
                input.horizontalOverflow=HorizontalWrapMode.Wrap;
                input.verticalOverflow=VerticalWrapMode.Truncate;
                field.textComponent=input;
                var placeholder=At(MakeLabel("Hint",rect,font,15,UiTheme.Secondary,TextAnchor.MiddleLeft),12,3,844,h-6);
                placeholder.text=hint;
                field.placeholder=placeholder;
                field.characterLimit=1200;
                return field;
            }
            Label("Title","WhaleFocus    /    项目助手",19,22).fontStyle=FontStyle.Bold;
            agent.follow=ButtonAt("Follow","追问",348,15,90,agent.FollowUp);
            agent.undo=ButtonAt("Undo","撤销预览",448,15,114,agent.ReviewUndo);
            agent.clear=ButtonAt("Clear","新会话",572,15,104,agent.ResetThread);
            ButtonAt("Copy","复制结果",686,15,114,()=>GUIUtility.systemCopyBuffer=agent.output.text);
            ButtonAt("Close","关闭",812,15,82,agent.Close);
            var agentFields = new ModelFields(card, font, "Agent", 68, 144, 285, 552, 116);
            var modelTitle = At(MakeLabel("AgentTitle",card,font,15,UiTheme.Body,TextAnchor.MiddleLeft),26,68,114,36);
            modelTitle.text = "Agent 模型";
            var effortTitle = At(MakeLabel("EffortTitle",card,font,15,UiTheme.Body,TextAnchor.MiddleLeft),462,68,88,36);
            effortTitle.text = "思考强度";
            var savedHint = At(MakeLabel("SaveHint",card,font,14,UiTheme.Secondary,TextAnchor.MiddleRight),672,68,222,36);
            void BindAgent()
            {
                var cfg = service.config;
                agentFields.Bind(cfg.providerId, cfg.agentModel, cfg.agentEffort);
                var pc = ProviderRegistry.Find(cfg.providerId);
                savedHint.text = (cfg.IsPlan ? "Token Plan" : pc?.displayName) + "  ·  独立保存";
            }
            agentFields.Changed = () =>
            {
                var cfg = service.config;
                var pc = ProviderRegistry.Find(cfg.providerId);
                var data = app.store?.Data;
                if (pc == null || data == null || agent.Running || agent.NeedsReview) { BindAgent(); return; }
                var previous = data.models;
                var choice = ModelChoice.Read(previous, pc);
                choice.agentModel = agentFields.Model;
                choice.agentEffort = agentFields.Effort;
                data.models = previous == null ? new System.Collections.Generic.List<ModelChoice>() :
                    new System.Collections.Generic.List<ModelChoice>(previous);
                choice.Put(data.models);
                if (!app.store.TrySave())
                {
                    data.models = previous;
                    BindAgent();
                    savedHint.text = "保存失败，已还原";
                    return;
                }
                cfg.agentModel = choice.agentModel;
                cfg.agentEffort = choice.agentEffort;
                savedHint.text = (cfg.IsPlan ? "Token Plan" : pc.displayName) + "  ·  已保存";
            };
            Label("Scope","项目文件夹    ·    只选择可共享目录    ·    桌边模式可收起本窗口 · 追问附上轮摘要    ·    新会话清除撤销记录",114,14);
            agent.folder=Entry("Folder",@"粘贴绝对路径，例如 D:\Projects\MyApp",149,44);
            agent.folder.onValueChanged.AddListener(agent.DirectoryChanged);
            agent.task=Entry("Task","输入任务，或用 /list、/read 文件、/find 关键字 本地浏览",204,68);
            agent.task.lineType=InputField.LineType.MultiLineNewline;
            Label("Notice","自然语言任务会把任务、文件名、搜索结果和读取的代码发送给当前模型，每次最多 6 次请求，额外消耗 token。",277,14);
            agent.mode=ButtonAt("Mode","只读规划",26,318,130,agent.ToggleMode);
            agent.modeLabel=agent.mode.transform.Find("Label").GetComponent<Text>();
            agent.run=ButtonAt("Run","运行任务",166,318,130,agent.Begin);
            agent.reject=ButtonAt("Cancel","停止 / 放弃",306,318,130,agent.Cancel);
            agent.apply=ButtonAt("Approve","确认写入",764,318,130,agent.Accept);
            agent.status=At(MakeLabel("Status",card,font,14,UiTheme.Secondary,TextAnchor.MiddleCenter),445,318,308,40);

            var viewport=At(MakeRect("Viewport",card),26,374,868,361);
            var background=Paint(viewport,UiTheme.Track);
            background.raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=agent.scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport;
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=35;
            var output=agent.output=MakeLabel("Log",viewport,font,15,UiTheme.Body,TextAnchor.UpperLeft);
            output.supportRichText=false;
            output.horizontalOverflow=HorizontalWrapMode.Wrap;
            var text=output.rectTransform;
            text.pivot=Vector2.up;
            text.anchorMin=Vector2.up;text.anchorMax=Vector2.one;
            text.sizeDelta=new Vector2(0,360);
            text.anchoredPosition=Vector2.zero;
            scroll.content=text;
            // The desk and chat share a location, never an input field or send callback.
            var sheet=overlay.gameObject.AddComponent<CanvasGroup>();
            var chat=service.panel.Root;
            var chatBar=chat.Find("InputBar").gameObject;
            var bubbles=chat.Find("Messages").gameObject;
            var desk=At(MakeRect("DeskAgent",chat),0,26,360,228);
            desk.gameObject.SetActive(false);
            Skin(desk,surface,16).raycastTarget=true;
            Text Caption(string name,float x,float y,float w,float h,int size,Color color)
            {
                var label=At(MakeLabel(name,desk,font,size,color,TextAnchor.MiddleLeft),x,y,w,h);
                label.supportRichText=false;
                label.horizontalOverflow=HorizontalWrapMode.Wrap;
                label.verticalOverflow=VerticalWrapMode.Truncate;
                label.raycastTarget=false;
                return label;
            }
            Button Tool(string name,string text,float x,float y,float width,out Text label)
            {
                var button=MakeButton(desk,name,font,x,y,width,32,UiTheme.Track,UiTheme.CardEdge,out label,14);
                label.text=text;return button;
            }
            var heading=Caption("Project",14,6,237,30,14,UiTheme.Cyan);
            heading.horizontalOverflow=HorizontalWrapMode.Wrap;
            var leave=Tool("Leave","回聊天",258,7,90,out var leaveText);
            var detail=Caption("Result",14,43,332,74,14,UiTheme.Body);
            var expand=Tool("Expand","工作区",12,123,96,out var expandText);
            var followDesk=Tool("Continue","追问",116,123,92,out var followText);
            var stop=Tool("Stop","停止",216,123,132,out var stopText);
            var inputRect=At(MakeRect("ProjectInput",desk),12,170,258,44);
            var inputBack=Skin(inputRect,UiTheme.Track,10);
            inputBack.raycastTarget=true;
            var prompt=inputRect.gameObject.AddComponent<InputField>();
            prompt.targetGraphic=inputBack;
            prompt.characterLimit=1200;
            var entryText=At(MakeLabel("Goal",inputRect,font,14,UiTheme.Body,TextAnchor.MiddleLeft),9,0,240,44);
            entryText.supportRichText=false;
            entryText.raycastTarget=false;
            prompt.textComponent=entryText;
            var hint=At(MakeLabel("Hint",inputRect,font,13,UiTheme.Secondary,TextAnchor.MiddleLeft),9,0,240,44);
            hint.text="输入任务，或 /find 关键词";
            hint.raycastTarget=false;prompt.placeholder=hint;
            var go=Tool("Submit","执行",277,176,71,out var goText);
            ButtonAt("Dock","回到桌边",610,318,144,()=>{
                if(service.Busy){ShowNotice("等聊天回复结束后再回桌边");return;}
                if(agent.NeedsReview || agent.Running || string.IsNullOrWhiteSpace(agent.folder.text))agent.ShowDesk();
                else if(!agent.Dock())return;
                if(!agent.Running && !agent.NeedsReview && string.IsNullOrEmpty(prompt.text) && string.IsNullOrEmpty(agent.Summary))
                    prompt.text=agent.task.text;
            });
            At(agent.status.rectTransform,440,318,165,40);
            agent.status.resizeTextForBestFit=true;agent.status.resizeTextMinSize=11;agent.status.resizeTextMaxSize=14;
            var approveText=agent.apply.transform.Find("Label").GetComponent<Text>();
            var rejectText=agent.reject.transform.Find("Label").GetComponent<Text>();
            bool NeedFolder()=>string.IsNullOrWhiteSpace(agent.ProjectName);
            void Repaint()
            {
                if(!ProjectAgent.Open)return;
                bool review=agent.NeedsReview,busy=agent.Running;
                agentFields.Enable(!busy && !review);
                bool small=ProjectAgent.AtDesk;
                sheet.alpha=small?0:1;sheet.interactable=sheet.blocksRaycasts=!small;
                desk.gameObject.SetActive(small);
                chatBar.SetActive(false);bubbles.SetActive(false);
                approveText.text=agent.Reverting?"确认撤销":"确认写入";
                rejectText.text=review?"放弃改动":"停止任务";
                title.text=review?"待确认":busy?"进行中":"Agent";
                stage.Refresh();
                if(!small)return;
                bool connect=NeedFolder();
                string project=agent.ProjectName??"";
                if(project.Length>13)project=project.Substring(0,12)+"…";
                heading.text=connect?"项目助手":(review?"待确认":agent.Editing?"改写":"只读")+"  /  "+project;
                heading.color=review?new Color(1,.8f,.45f):UiTheme.Cyan;
                bool compact=busy||review;
                At(desk,0,compact?104:26,360,compact?150:228);
                At(detail.rectTransform,14,compact?35:43,332,compact?52:74);
                detail.text=busy?"我在"+agent.Activity+" · "+agent.Target+"\n"+(agent.Local?"本地浏览":("第 "+agent.Step+" 次请求，最多 6 次")):
                    review?agent.Brief+"\n还没有写入，请先查看改动。":
                    !string.IsNullOrEmpty(agent.Brief)?agent.Brief:
                    !string.IsNullOrEmpty(agent.Summary)?agent.Summary:
                    connect?"先把项目文件夹的完整路径发给我。\n只选可以共享的目录。":"输入 /list 在本地查看目录。自然语言任务会将相关代码发给所选模型并消耗额度。";
                expandText.text=review?"查看改动":busy?"查看进度":!string.IsNullOrEmpty(agent.Brief)?"查看结果":"工作区";
                hint.text=connect?@"粘贴路径，如 D:\Projects\MyApp":"输入任务，或 /find 关键词";
                goText.text=connect?"连接":"执行";
                inputRect.gameObject.SetActive(!compact);
                go.gameObject.SetActive(!compact);
                prompt.interactable=go.interactable=!busy && !review;
                followDesk.gameObject.SetActive(!compact);
                followDesk.interactable=!busy && !connect && agent.CanFollow;
                stop.interactable=busy || review || agent.CanFollow || !string.IsNullOrEmpty(agent.Summary);
                stopText.text=review?"放弃改动":busy?"停止任务":"清空会话";
                leave.gameObject.SetActive(!compact);
                At(expand.GetComponent<RectTransform>(),12,compact?94:123,compact?192:96,compact?40:32);
                At(stop.GetComponent<RectTransform>(),216,compact?94:123,132,compact?40:32);
            }
            void Submit(bool followUp)
            {
                if(!ProjectAgent.AtDesk||agent.Running||agent.NeedsReview)return;
                if(string.IsNullOrWhiteSpace(prompt.text)){prompt.ActivateInputField();return;}
                if(NeedFolder()){
                    string path=prompt.text.Trim().Trim('"');
                    agent.folder.text=path;
                    if(agent.Dock())prompt.text="";
                    else {prompt.text=path;Repaint();}
                    return;
                }
                if(agent.Submit(prompt.text,followUp))prompt.text="";
            }
            go.onClick.AddListener(()=>Submit(false));
            followDesk.onClick.AddListener(()=>Submit(true));
            prompt.onEndEdit.AddListener(_=>{
                if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))Submit(false);
            });
            expand.onClick.AddListener(()=>{
                if(!agent.Running && !agent.NeedsReview && !NeedFolder() && !string.IsNullOrWhiteSpace(prompt.text)){
                    agent.task.text=prompt.text;prompt.text="";
                }
                agent.Expand();
            });
            stop.onClick.AddListener(()=>{if(agent.Running || agent.NeedsReview)agent.Cancel();else agent.ResetThread();});
            leave.onClick.AddListener(agent.Close);
            var companion=GetComponent<CompanionMode>();
            if(companion)agent.Completed=companion.ProjectFinished;
            agent.Updated=Repaint;
            agent.Closed=()=>{
                agentFields.Hide();
                desk.gameObject.SetActive(false);prompt.text="";
                sheet.alpha=1;sheet.interactable=sheet.blocksRaycasts=true;
                chatBar.SetActive(true);bubbles.SetActive(true);
                title.text="Agent";
            };
            agent.folder.onValueChanged.AddListener(_=>prompt.text="");
            service.ProviderChanged+=()=>{
                if(agent && ProjectAgent.Open)agent.Close();
            };
            open.onClick.AddListener(()=>{
                if(ProjectAgent.Open){agent.Expand();return;}
                if(service.Busy){ShowNotice("等聊天回复结束后再打开项目");return;}
                ClosePopups();
                var mode=GetComponent<CompanionMode>();
                if(mode)mode.Suspend();
                BindAgent();
                overlay.SetAsLastSibling();
                overlay.gameObject.SetActive(true);
                service.panel.ProjectLine(null);
                agent.ShowDesk();
            });
        }
    }
}
