using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace WhaleFocus.Ai
{
    public sealed class CompanionMode : MonoBehaviour
    {
        readonly ConversationPace pace=new ConversationPace();
        LocalVoice voice;
        AiService ai;
        HudView hud;
        PomodoroCore core;
        Text activeLabel,readLabel,listenLabel,summary;
        UnityChatTransport checkIn;
        AudioSource audioOut;
        string pendingWave, originalDraft;
        UnityWebRequest wave;
        bool enabledByUser,afterFocus,requested;
        int reading;
        DateTime restUntil,returnUntil;
        Text rhythmLabel,quietLabel,sourceLabel,stateLabel;
        double quietUntil,nextRefresh;
        bool chatter,networkPaused,localGreeted,background;
        int localIndex,asideIndex;
        double lastWindowCue;
        Text backgroundLabel;
        bool CanChatHere=>Application.isFocused || (WindowChrome.OnDesktop && (!chatter || background));
        public void ToggleBackground()
        {
            if(!chatter){hud.ShowNotice("先开启 LLM 碎碎念，本地搭话已支持切窗");return;}
            background=!background;
            if(!background&&!Application.isFocused)Suspend();
            Refresh();
        }
        string tail,closing,storyStart,previousLine,recentAnswer,gesture;
        double tailAt,gestureUntil,started,probeAt,lastSpoken,nextPat;
        bool blushing,wasRaining;
        string lastGestureCue;
        CompanionMotion actor;
        WindowSky sky;
        readonly Queue<string> utterances=new Queue<string>();
        ThreadNote note;
        bool retain,returned;
        string recent,lastLine,decision;
        DateTime leftAt,lastChat;
        // A transient event, never a path, prompt or tool result.
        double projectUntil;
        public void ProjectFinished()
        {
            if(enabledByUser && !Snoozing){
                AbortCheckIn();pace.Pause();
                projectUntil=Time.realtimeSinceStartupAsDouble+180;
            }
        }
        bool ProjectRecent=>projectUntil>Time.realtimeSinceStartupAsDouble;
        int streak,monologues;
        bool Repeated(string text)
        {
            string key=Initiative.Fingerprint(text);
            return key.Length==0 || utterances.Contains(key);
        }
        DateTime lastRound;
        string Mood(DateTime now)
        {
            if(now.Hour<6)return "有些困，话少，语气轻";
            if(streak>=3 && now-lastRound<TimeSpan.FromMinutes(40))return "陪了好几轮，想一起松口气，不说教";
            if(returned)return "见到对方回来有点高兴，不盘问去向";
            if(lastChat!=default && now-lastChat<TimeSpan.FromMinutes(30))return "延续闲聊的亲近感，不重复寒暄";
            return "放松自在，愿意安静地陪着";
        }
        Text retention,preview;
        public void BindMemory(Text toggle,Text detail)
        {
            retention=toggle;preview=detail;LoadNote();
        }
        string ProfileDirectory() => hud && hud.storage!=null ?
            System.IO.Path.GetDirectoryName(hud.storage.FilePath) : Application.persistentDataPath;
        void LoadNote()
        {
            note=null;retain=false;
            if(string.IsNullOrEmpty(ai.CharacterScope)){Refresh();return;}
            try {note=new ThreadNote(ProfileDirectory(),ai.CharacterScope,DateTime.Now);retain=note.Text!=null;}
            catch(Exception){hud.ShowNotice("无法读取计划，已停用记忆");}
            Refresh();
        }
        void MemoryError(){note=null;retain=false;hud.ShowNotice("计划文件读写失败，请检查本地存档");Refresh();}
        public void ToggleRetention()
        {
            if(note==null)LoadNote();
            if(note==null)return;
            if(retain){ForgetPlan();return;}
            retain=true;hud.ShowNotice("将本地保存下一条短计划，可用于主动接话");Refresh();
        }
        public void ForgetPlan()
        {
            AbortCheckIn();pace.Pause();lastLine=previousLine=recent=recentAnswer=null;retain=false;
            utterances.Clear();
            ai.RememberOpening(null);
            try{note?.Clear();}catch(Exception){MemoryError();}
            Refresh();
        }
        bool HandleControl(string message)
        {
            if(Initiative.PlanCommand(message,out var plan)){
                if(!retain || note==null){hud.ShowNotice("请先开启「记计划」，本句未发送");return true;}
                if(plan==null){hud.ShowNotice("用法 /plan 明天去跑步，限 96 字，请勿输入敏感信息");return true;}
                AbortCheckIn();pace.Pause();
                try{
                    note.Capture(plan,DateTime.Now);
                    hud.ShowNotice(note.Text==plan?"已在本机保存计划，自动搭话可引用":"未保存，请换个说法");
                }catch(Exception){MemoryError();}
                Refresh();return true;
            }
            switch(Initiative.Control(message)){
                case "quiet":
                    recent=null;returned=false;projectUntil=0;afterFocus=false;
                    quietUntil=Time.realtimeSinceStartupAsDouble+1800;
                    Suspend();hud.ShowNotice("已开启 30 分钟免打扰");return true;
                case "resume":
                    quietUntil=0;pace.Pause();Refresh();hud.ShowNotice("免打扰已解除");return true;
                case "forget":
                    if(note==null)LoadNote();
                    if(note==null){hud.ShowNotice("无法读取计划，请检查本地存档");return true;}
                    ForgetPlan();
                    if(note!=null)hud.ShowNotice("已清除当前角色的计划并关闭记忆");
                    return true;
                default:return false;
            }
        }
        void Learn(string message)
        {
            lastChat=DateTime.Now;
            recent=chatter && enabledByUser && !Snoozing && ThreadNote.Safe(message) && !ThreadNote.IsPlan(message)?message:null;
            recentAnswer=null;
            if(!retain||note==null)return;
            try{note.Capture(message,lastChat);}catch(Exception){MemoryError();}
            Refresh();
        }
        string Due()
        {
            try{return retain?note?.Ready(DateTime.Now):null;}catch(Exception){MemoryError();return null;}
        }
        void React(string action)
        {
            var look=FindAnyObjectByType<LookAtCamera>();
            if(look)look.Acknowledge(action=="NOD");
        }
        string pendingLine;
        double presentAt;
        bool pendingPlan;
        CompanionMotion preparing;
        void Decide(string action,string text,bool usedPlan)
        {
            if(action=="SAY" && !string.IsNullOrWhiteSpace(text) && !Repeated(text)){
                preparing=FindAnyObjectByType<CompanionMotion>();
                if(preparing){
                    pendingLine=text;
                    pendingPlan=usedPlan;
                    // Let the hands settle and the eyes lead the head before the bubble.
                    double delay=preparing.Rest.HandsBusy?.96:.62;
                    presentAt=Time.realtimeSinceStartupAsDouble+delay;
                    if(tail!=null)tailAt+=delay;
                    preparing.PrepareSpeech();
                    return;
                }
            }
            Deliver(action,text,usedPlan);
        }
        void Deliver(string action,string text,bool usedPlan)
        {
            projectUntil=0;
            pace.Returned=returned=false;
            if(action=="SAY" && !string.IsNullOrWhiteSpace(text) && !Repeated(text))
            {
                if(usedPlan && note!=null)try{note.Used(DateTime.Now);}catch(Exception){MemoryError();}
                utterances.Enqueue(Initiative.Fingerprint(text));
                if(utterances.Count>8)utterances.Dequeue();
                previousLine=lastLine;
                lastLine=usedPlan&&!chatter?null:text;
                lastSpoken=Time.realtimeSinceStartupAsDouble;
                pace.Complete(text);
                decision="刚才主动聊了一句";React("LOOK");Present(text);
            }
            else
            {
                tail=closing=storyStart=null;pace.Interrupted();
                decision=action=="LOOK"?"看了你一眼":action=="NOD"?"轻轻点头":"选择安静陪伴";
                if(action=="LOOK"||action=="NOD")React(action);
            }
            Refresh();
        }
        bool Snoozing => Time.realtimeSinceStartupAsDouble<quietUntil;
        bool FocusQuiet => core.phase==Phase.Focus && core.Running;
        bool BlockSound => ProjectAgent.Open || Snoozing || FocusQuiet || !Application.isFocused ||
            SettingsPanel.IsOpen || StatsPanel.IsOpen || TodoPanel.IsOpen;
        public void BindControls(Text rhythm,Text quiet,Text source,Text state,Text backgroundText=null)
        {
            backgroundLabel=backgroundText;rhythmLabel=rhythm;quietLabel=quiet;sourceLabel=source;stateLabel=state;
            Refresh();
        }
        const string RhythmKey="wf.companion.rhythm", LocalKey="wf.companion.local";
        void SaveLocalOptions()
        {
            if(Application.isBatchMode)return;
            try{
                PlayerPrefs.SetInt(RhythmKey,pace.Rhythm);
                PlayerPrefs.SetInt(LocalKey,enabledByUser?1:0);
                PlayerPrefs.Save();
            }catch(PlayerPrefsException){hud.ShowNotice("本次设置已生效，但未能保存");}
        }
        public void CycleRhythm(){
            AbortCheckIn();pace.Cycle();SaveLocalOptions();
            if(pace.Rhythm==3)hud.ShowNotice("健谈 · 每 40–62 秒判断，模型每小时最多 72 次");
            Refresh();
        }
        public void Snooze()
        {
            projectUntil=0;
            quietUntil=Snoozing?0:Time.realtimeSinceStartupAsDouble+1800;
            afterFocus=false;Suspend();
        }
        public void ToggleChatter()
        {
            if((!chatter||networkPaused)&&!Configured){hud.ShowNotice("请先在设置中配置模型和 API Key");return;}
            AbortCheckIn();StopVoice();
            chatter=networkPaused||!chatter;networkPaused=false;
            if(chatter){enabledByUser=true;SaveLocalOptions();}
            ResetConversation();
            hud.ShowNotice(chatter?"LLM 碎碎念已开，会额外消耗 token":"LLM 碎碎念已关，仅保留本地互动");
            Refresh();
        }
        void ResetConversation()
        {
            pace.ResetActor();
            started=Time.realtimeSinceStartupAsDouble;
            background=false;localIndex=roomIndex=0;asideIndex=DateTime.Today.DayOfYear%3;lastWindowCue=-600;localGreeted=false;
            monologues=0;lastGestureCue=null;wasRaining=blushing=false;nextPat=gestureUntil=0;
            lastChat=default;recent=recentAnswer=gesture=previousLine=lastLine=decision=null;
            afterFocus=returned=false;projectUntil=0;utterances.Clear();
            ai.RememberOpening(null);
            ai.CompanionStyle=enabledByUser&&chatter?Initiative.Style(ai.CharacterId):null;
        }
        public void Silence(){reading=0;StopVoice();Refresh();}
        string Activity()
        {
            if(Snoozing)return "免打扰 · 剩 "+Math.Ceiling((quietUntil-Time.realtimeSinceStartupAsDouble)/60)+" 分钟";
            if(FocusQuiet)return "专注期间暂停搭话和语音";
            if(voice.Listening)return "正在听写 · 再点一次停止";
            if(Playing)return "正在朗读 · 可随时停止";
            if(!enabledByUser)return "主动搭话已关 · 输入 /quiet 可暂停语音";
            if(networkPaused)return "模型未响应 · 重新开启碎碎念可重试";
            if(requested)return "正在想要说什么";
            if(tail!=null)return "还有话想说……";
            if(chatter){
                double wait=pace.Cooldown(Time.realtimeSinceStartupAsDouble);
                if(wait>0)return "已达上限 · "+Math.Ceiling(wait/60)+" 分钟后恢复";
            }
            if(!CanChatHere)return WindowChrome.OnDesktop?"已切窗 · 可在下方开启后台搭话":"窗口已隐藏，暂停搭话";
            if(ai.panel.Composing||(!ai.panel.Editing&&HudView.IsTyping()))return "等你写完或清空草稿";
            if(ai.Busy)return "正在回复，稍后搭话";
            if(Quiet)return "设置或其他面板打开，暂停搭话";
            float sec=pace.Remaining(afterFocus);
            if(float.IsInfinity(sec))return "只在完成专注后搭话";
            return (decision==null?"":decision+" · ")+(sec>90?Math.Ceiling(sec/60)+" 分钟":Math.Ceiling(sec)+" 秒")+"后判断";
        }
        public void Bind(AiService service,HudView view,PomodoroCore timer,Text active,Text read,Text listen,Text info)
        {
            ai=service; hud=view; core=timer;
            activeLabel=active;readLabel=read;listenLabel=listen;summary=info;
            // Restore only the free local mode. Never resume model requests,
            // microphone input, speech or paid background activity at startup.
            if(!Application.isBatchMode){
                pace.SetRhythm(PlayerPrefs.GetInt(RhythmKey,0));
                enabledByUser=PlayerPrefs.GetInt(LocalKey,1)==1;
            }
            voice=new LocalVoice();
            ai.LocalControl=HandleControl;
            ai.CompletedUserTurn+=Learn;
            ai.UserSpoke+=OnUser;
            ai.Answered+=Read;
            ai.ReplyChunk+=AnimateChunk;
            ai.ProviderChanged+=ResetProvider;
            core.FocusCompleted+=Finished;
            core.PhaseChanged+=PhaseChanged;
            Refresh();
        }

        bool Configured => ai.provider!=null && ai.config!=null && !string.IsNullOrWhiteSpace(ai.config.apiKey);
        bool Playing => voice.Busy || wave!=null || (audioOut && audioOut.isPlaying);
        bool Quiet => ProjectAgent.Open || !CanChatHere || !hud.isActiveAndEnabled || FocusQuiet || Snoozing ||
            SettingsPanel.IsOpen || StatsPanel.IsOpen || TodoPanel.IsOpen || ai.Busy ||
            ai.panel.Composing || (!ai.panel.Editing && HudView.IsTyping()) || Playing;

        void Refresh()
        {
            activeLabel.text=enabledByUser?(chatter?"拟人模式 · 模型":"拟人模式 · 本地"):"拟人模式  关";
            if(backgroundLabel)backgroundLabel.text=!chatter?"切窗后仅文字 · 模型需另开启":background?"切窗后模型搭话  开 · 仅文字，消耗 token":"切窗后模型搭话  关 · 开启会消耗 token";
            if(retention){
                retention.text=retain?"记计划  开 · 7 天":"记计划  关";
                preview.supportRichText=false;
                preview.text=note?.Text==null?"本地加密保存一条计划，可发给模型\n/plan 记下 · /forget 清除":
                    (note.LastUsed!=DateTime.MinValue?"已跟进 · ":note.Due>DateTime.Today?"待跟进 · ":"可接话 · ")+note.Text;
            }
            if(stateLabel){
                rhythmLabel.text=pace.Rhythm==0?"节奏  标准":pace.Rhythm==1?"节奏  少打扰":pace.Rhythm==2?"仅专注结束":"节奏  健谈";
                quietLabel.text=Snoozing?"解除免打扰":"免打扰 30 分";
                sourceLabel.text=networkPaused?"LLM 碎碎念  重试":chatter?"LLM 碎碎念  开":"LLM 碎碎念  关";
                stateLabel.text=Activity();
            }
            readLabel.text=reading==0?"朗读  关":reading==1?"朗读  系统":"朗读  Piper";
            listenLabel.text=voice.Listening?"停止听写":"听写一次";
            pace.Cooldown(Time.realtimeSinceStartupAsDouble);
            summary.text=chatter?"额外消耗 token · 近一小时 "+pace.Used+"/"+pace.Limit+" 次":"本地免费 · 开启 LLM 碎碎念消耗 token";
        }

        public void ToggleActive()
        {
            enabledByUser=!enabledByUser;SaveLocalOptions();
            AbortCheckIn();StopVoice();
            if(!enabledByUser)chatter=networkPaused=false;
            ResetConversation();
            Refresh();
        }

        public void ToggleRead()
        {
            StopVoice();
            reading=reading==0?1:reading==1 && voice.PiperReady?2:0;
            Refresh();
        }

        public void Suspend(){AbortCheckIn();StopVoice();pace.Pause();Refresh();}

        public void CloseOptions()
        {
            if(voice.Listening){StopVoice();Refresh();}
        }

        public void Listen()
        {
            if(voice.Listening){StopVoice();Refresh();return;}
            AbortCheckIn();StopVoice();
            if(BlockSound){hud.ShowNotice("当前处于静默时段，听写未启动");Refresh();return;}
            originalDraft=ai.panel.InputText;
            var error=voice.Begin(null,false);
            hud.ShowNotice(error??"请说话，最长 10 秒 · 只填入草稿");
            Refresh();
        }

        void Draft(string text)
        {
            if(ai.panel.InputText!=originalDraft){hud.ShowNotice("草稿已变化，保留原输入");return;}
            string result=originalDraft+text;
            if(result.Length>200){hud.ShowNotice("听写后超过 200 字，已保留原草稿");return;}
            ai.panel.InputText=result;
            hud.ShowNotice("听写完成，确认后再发送");
        }

        readonly float[] speechSamples=new float[1024];
        bool systemSpeech;
        void AnimateChunk(string chunk)
        {
            if(!isActiveAndEnabled||!Application.isFocused||voice.Listening)return;
            if(reading!=0 && !BlockSound)return;
            ai.Mouth.Feed(chunk);
        }

        void TickMouth()
        {
            if(!Application.isFocused){ai.Mouth.Reset();return;}
            if(audioOut && audioOut.isPlaying){
                audioOut.GetOutputData(speechSamples,0);
                ai.Mouth.FromAudio(speechSamples,Time.unscaledDeltaTime);
            }else if((systemSpeech && !voice.Busy) || (audioOut && audioOut.clip)){
                systemSpeech=false;
                ai.Mouth.Reset();
                if(audioOut && audioOut.clip){Destroy(audioOut.clip);audioOut.clip=null;}
            }else ai.Mouth.Step(Time.unscaledDeltaTime);
        }

        void Read(string text)
        {
            if(recent!=null && ThreadNote.Safe(text) && !ThreadNote.IsPlan(text))recentAnswer=text;
            Read(text,true);
        }

        void Read(string text,bool streamed)
        {
            if(!isActiveAndEnabled||!Application.isFocused||voice.Listening)return;
            if(BlockSound || reading==0){
                if(!streamed){ai.Mouth.Reset();ai.Mouth.Feed(text);}
                return;
            }
            StopVoice();
            string error=voice.Begin(text,reading==2);
            if(error!=null){hud.ShowNotice(error);ai.Mouth.Feed(text);}
            else if(reading==1){
                systemSpeech=true;
                ai.Mouth.Feed(text.Length>350?text.Substring(0,350):text,350);
            }
        }

        void Play(string path)
        {
            pendingWave=path;
            wave=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.WAV);
            wave.SendWebRequest();
        }

        void ClearWave()
        {
            wave?.Dispose();wave=null;
            LocalVoice.RemoveWave(pendingWave);pendingWave=null;
        }

        void StopVoice()
        {
            systemSpeech=false;
            if(ai)ai.Mouth.Reset();
            voice?.Dispose();
            ClearWave();
            if(audioOut){audioOut.Stop();if(audioOut.clip)Destroy(audioOut.clip);audioOut.clip=null;}
        }

        void Update()
        {
            if(!ai || !ai.panel || core==null)return;
            if(BlockSound && Playing)StopVoice();
            if(stateLabel && stateLabel.gameObject.activeInHierarchy && Time.realtimeSinceStartupAsDouble>=nextRefresh){
                nextRefresh=Time.realtimeSinceStartupAsDouble+.5;Refresh();
            }
            bool listening=voice.Listening;
            voice.Poll(Draft,hud.ShowNotice,Play);
            TickMouth();
            if(listening!=voice.Listening)Refresh();
            if(wave!=null && wave.isDone)
            {
                if(wave.result==UnityWebRequest.Result.Success)
                {
                    if(!audioOut)audioOut=gameObject.AddComponent<AudioSource>();
                    if(audioOut.clip)Destroy(audioOut.clip);
                    audioOut.volume=.45f;
                    audioOut.clip=DownloadHandlerAudioClip.GetContent(wave);
                    audioOut.Play();
                }
                else hud.ShowNotice("无法播放 Piper 生成的声音");
                ClearWave();
            }
            if(note?.Text!=null && DateTime.Today>=note.Created.AddDays(7))ForgetPlan();
            if(!enabledByUser||networkPaused)return;
            if(afterFocus && DateTime.UtcNow>=restUntil){afterFocus=false;pace.Pause();}
            if(!requested && returned && DateTime.UtcNow>=returnUntil){returned=false;pace.Pause();}
            double now=Time.realtimeSinceStartupAsDouble;
            if(tail!=null && Playing && !BlockSound && !ai.panel.Composing && now<tailAt+12)return;
            if(Quiet){AbortCheckIn();pace.Pause();return;}
            if(requested)return;
            if(now>=probeAt){probeAt=now+.25;Observe(now);}
            if(pendingLine!=null){
                if(!preparing || !preparing.isActiveAndEnabled){AbortCheckIn();pace.Pause();return;}
                if(now<presentAt)return;
                string line=pendingLine;
                pendingLine=null;preparing=null;
                Deliver("SAY",line,pendingPlan);
                if(tail==null)storyStart=null;
                return;
            }
            if(tail!=null){
                if(now<tailAt)return;
                if(now>=tailAt+5){tail=closing=storyStart=null;return;}
                string next=tail;
                tail=closing;closing=null;
                if(tail!=null)tailAt=now+BeatDelay(next);
                Decide("SAY",next,false);
                if(tail==null && pendingLine==null)storyStart=null;
                return;
            }
            pace.Returned=returned;pace.Project=ProjectRecent;
            if(chatter){
                if(!Configured){PauseNetwork();return;}
                if(pace.Cooldown(now)>0)return;
            }
            if(!pace.Tick(Time.unscaledDeltaTime,true,afterFocus))return;
            bool rest=afterFocus;afterFocus=false;
            pace.Returned=pace.Project=false;
            if(!chatter)
            {
                string plan=Due();
                if(plan!=null&&!pace.Unanswered)Decide("SAY","你"+plan+"，后来怎么样了？",true);
                else if(rest)Decide("SAY",LocalRest(),false);
                else if(ProjectRecent)Decide("NOD",null,false);
                else if(!localGreeted||returned)Decide("SAY",Initiative.Opening(ai.CharacterId,returned),false);
                else Decide("SAY",RoomThought(now),false);
                localGreeted=true;
                return;
            }
            if(!pace.Request(now)){pace.Interrupted();return;}
            requested=true;
            checkIn=new UnityChatTransport(18);
            Refresh();
            StartCoroutine(Ask(checkIn,rest));
        }

        void PauseNetwork()
        {
            networkPaused=true;pace.Interrupted();tail=closing=storyStart=null;
            hud.ShowNotice("LLM 碎碎念已暂停，请检查连接或模型设置");Refresh();
        }

        int roomIndex;
        string RoomThought(double now)
        {
            string thought=null;
            if(pace.Rhythm==3 && roomIndex%4==1){
                var pair=Initiative.Aside(ai.CharacterId,asideIndex++);
                roomIndex++;
                if(!Repeated(pair.first) && !Repeated(pair.follow)){
                    storyStart=pair.first;
                    tail=pair.follow;
                    tailAt=now+BeatDelay(pair.first);
                    return pair.first;
                }
            }
            if(gesture!=null && gesture!=lastGestureCue && now<gestureUntil){
                lastGestureCue=gesture;
                thought=gesture switch {
                    "端起杯子喝了一口"=>"刚才那一口还有点烫。先把杯子放这儿晾一会儿。",
                    "把头发拢到耳边"=>"头发老是滑下来，我的发夹又跑哪儿去了？",
                    "伸了个懒腰"=>"唔……伸完懒腰，肩膀总算松一点了。",
                    "在膝上轻轻敲着手指"=>"刚刚手指自己敲了一小段节奏，好像是首老歌。",
                    "托着腮发呆"=>"托着腮想了半天，还是忘了刚刚要说什么。",
                    _=>null
                };
            }
            if(thought==null && roomIndex++%3==0 && now-lastWindowCue>480){
                lastWindowCue=now;
                int hour=sky?(int)sky.HourNow():DateTime.Now.Hour;
                thought=sky&&sky.Snow>0?"你看，雪花落到窗边时，好像慢了半拍。":
                    sky&&sky.Foggy?"雾把远处的楼都藏起来了。":sky&&sky.Wetness>.05f?"雨点打在玻璃上，一阵快，一阵慢的。":
                    hour<6?"对面还有几扇窗亮着。原来还有人和我一样没睡。":
                    hour<12?"早上的光落到书页上，正好可以读两行。":
                    hour<18?"坐到这个点，突然有点想吃块小饼干。":"我喜欢这个时间，台灯一开，桌面就暖起来了。";
            }
            if(thought!=null && !Repeated(thought))return thought;
            for(int n=0;n<12;n++){
                var line=Initiative.IdleThought(ai.CharacterId,localIndex++);
                if(!Repeated(line))return line;
            }
            return null;
        }

        void Observe(double now)
        {
            if(!sky)sky=FindAnyObjectByType<WindowSky>();
            if(!actor||!actor.isActiveAndEnabled)actor=FindAnyObjectByType<CompanionMotion>();
            if(!actor)return;
            var rest=actor.Rest;
            string activity=rest.lift>.94f?"端起杯子喝了一口":rest.brush>.85f?"把头发拢到耳边":
                rest.stretch>.85f?"伸了个懒腰":rest.fidget>.8f?"在膝上轻轻敲着手指":null;
            if(activity!=null){gesture=activity;gestureUntil=now+18;}
            if(actor.WindowLook>.78f){gesture="望了一会儿窗外";gestureUntil=now+16;}
            if(actor.Actor!=ai.CharacterId)return;
            var pose=actor.Gesture;
            string seen=actor.Actor switch {
                "deepseek" when pose.hand>.8f=>"托着腮发呆",
                "claude" when pose.blush>.45f=>"被摸了摸头，脸红了",
                "qwen" when pose.hand>.8f=>"递出一杯奶茶",
                "glm" when pose.lids>.85f=>"打了个盹",
                "kimi" when pose.smirk>.7f=>"忍不住得意地笑了",
                "gemini" when pose.attention>.7f=>"走神时想到点什么",
                "xai" when pose.hand>.8f=>"举起道具相机取景",
                _=>null
            };
            bool touched=actor.Actor=="claude"&&pose.blush>.45f;
            if(touched&&!blushing&&now>=nextPat&&now-lastSpoken>18){
                pace.Pat();nextPat=now+120;
            }
            blushing=touched;
            if(seen!=null){gesture=seen;gestureUntil=now+12;}
        }

        string LocalRest()
        {
            if(core.phase==Phase.LongBreak)return "一整组都完成啦。要不要离开桌子，走一小圈？";
            if(core.completedFocus==1)return "今天第一颗番茄收好啦。先喝口水？";
            return core.completedFocus%2==0 ? "第 "+core.completedFocus+" 轮结束。肩膀放松一下，我陪你歇会儿。" :
                "刚才那一段，有没有一件小事比预想中顺利？";
        }
        double BeatDelay(string line)=>pace.Rhythm==3?3.2+Math.Min(4.8,line.Length*.17):8+Math.Min(6,line.Length*.15);
        IEnumerator Ask(UnityChatTransport request,bool rest)
        {
            var cfg=new ChatConfig {baseUrl=ai.config.baseUrl,apiKey=ai.config.apiKey,model=ai.config.model,
                maxTokens=pace.Rhythm==3?192:128,temperature=ai.config.temperature,timeoutSeconds=18};
            var now=DateTime.Now;
            string plan=Due();
            string moment=now.ToString("MM月dd日 HH:mm")+(now.Hour<6?" 深夜":"");
            double time=Time.realtimeSinceStartupAsDouble;
            string trigger=rest?"刚结束一段专注，正在"+core.PhaseLabel()+"，连续完成 "+streak+" 段":
                returned?"窗口隔了一阵回到前台，不知道对方去了哪里":
                ProjectRecent?"刚帮助过一个项目，不知道结果，别猜具体内容":
                lastLine==null&&lastChat==default&&time-started<120?"同桌坐下不久，从自己的小念头开场":"同桌安静了一会儿，随口说点什么";
            var scene=new StringBuilder(moment+" · "+trigger);
            scene.Append("\n同桌已约 "+(int)((time-started)/60)+" 分钟。此刻："+Mood(now));
            bool callback=monologues==0 && recent!=null && now-lastChat<TimeSpan.FromMinutes(30);
            bool raining=sky&&sky.Wetness>.05f;
            // A steady backdrop is not a new event. Prefer the last exchange over ambient cues.
            if(!callback && sky && !raining && monologues%4==1)
                scene.Append("。场景里"+(sky.Snow>0?"窗外在下雪":sky.Foggy?"窗外有雾":(sky.HourNow()<5||sky.HourNow()>=18.5f)?"城市的灯还亮着":sky.CurrentName=="sunset_orange"?"窗边有橘色的光":"窗外透进天光")+"，不必每次描述环境");
            if(!callback && raining && !wasRaining)scene.Append("。场景窗外在下雨");
            wasRaining=raining;
            if(gesture!=null && time<gestureUntil && (blushing || (!callback && gesture!=lastGestureCue))){
                scene.Append("。你刚才"+gesture);
                if(blushing)scene.Append("，这次可以回应这个动作");
                lastGestureCue=gesture;
            }
            if(pace.Rhythm!=3&&monologues==0&&!callback&&!rest&&!returned&&!ProjectRecent&&plan==null)
                scene.Append("\n这是开启碎碎念后的首次开场。请用 SAY 或 ASIDE 主动说一句具体的小事，不等对方先说话。");
            if(pace.Unanswered)scene.Append("\n上个问题没有得到回答。换个话题，自言自语，不再提问。");
            if(previousLine!=null && monologues<2)scene.Append("\n你更早的碎碎念："+previousLine);
            if(lastLine!=null && monologues<2)scene.Append("\n约 "+(int)(time-lastSpoken)+" 秒前你说："+lastLine);
            // Offer one callback per exchange. A pause or a second ASIDE line is not a new topic.
            if(callback){
                scene.Append("\n优先接住下面那件小事，用自己的偏好或明确的假想接梗。你看不见对方身边的实物，不编造它的现状或变化，不重复原话。严肃或私密的话题就留白。");
                scene.Append("\n此前对方说："+recent);
                if(recentAnswer!=null)scene.Append("\n当时你回答："+recentAnswer);
            }
            if(monologues>0 && !rest && !returned && !ProjectRecent && plan==null){
                scene.Append((monologues%3) switch {
                    1=>"\n刚才的念头已经说完。换个全新的小爱好，讲讲你自己的偏心。",
                    2=>"\n试着想一件只有你才会在意的小事，想到一半改主意也行。别重讲刚才的梗。",
                    _=>"\n已经自言自语了几回。可以只用眼神回应或安静一会儿，别评论对方的沉默。"
                });
            }
            if(plan!=null&&!pace.Unanswered)scene.Append("\n可跟进计划："+plan);
            var context=new List<ChatMessage>{
                new ChatMessage(Role.System,ai.session.SystemPrompt+Initiative.Style(ai.CharacterId)+Initiative.Rules+(pace.Rhythm==3?Initiative.ChattyRules:"")),
                new ChatMessage(Role.User,scene.ToString())};
            var reply=new StringBuilder();
            bool failed=false;
            try
            {
                yield return ai.provider.StreamChat(cfg,context,request,s=>reply.Append(s),e=>failed=true,()=>{});
                if(checkIn!=request || !enabledByUser)yield break;
                if(Quiet || (rest && DateTime.UtcNow>=restUntil) ||
                   (returned && DateTime.UtcNow>=returnUntil)){pace.Interrupted();yield break;}
                string text=reply.ToString().Trim();
                if(failed||text.Length==0){PauseNetwork();yield break;}
                // Stop charging for incompatible providers instead of silently polling forever.
                if(pace.Rhythm==3 && text.StartsWith("STORY|",StringComparison.Ordinal)){
                    if(!Initiative.Story(text,out var first,out var middle,out var end)||
                       Repeated(first)||Repeated(middle)||Repeated(end)){
                        Decide("WAIT",null,false);
                        yield break;
                    }
                    monologues++;
                    storyStart=first;tail=middle;closing=end;
                    tailAt=Time.realtimeSinceStartupAsDouble+BeatDelay(first);
                    Decide("SAY",first,false);
                    yield break;
                }
                if(!Initiative.ValidFormat(text)){
                    PauseNetwork();
                    hud.ShowNotice("碎碎念格式不兼容，已暂停自动请求");
                    yield break;
                }
                string action=Initiative.Parse(text,pace.Unanswered,out var spoken,out var next);
                bool follow=action=="FOLLOW" && plan!=null && !pace.Unanswered;
                if(next!=null&&!Repeated(next)&&Initiative.Fingerprint(next)!=Initiative.Fingerprint(spoken)){
                    tail=next;tailAt=Time.realtimeSinceStartupAsDouble+BeatDelay(spoken);
                }
                if((follow||action=="SAY")&&!Repeated(spoken))monologues++;
                Decide(follow?"SAY":action,spoken,follow);
            }
            finally
            {
                if(checkIn==request){checkIn=null;requested=false;pace.Interrupted();Refresh();}
            }
        }

        void Present(string text)
        {
            ai.panel.BeginAssistant();
            ai.panel.AppendDelta(text);
            ai.panel.EndAssistant();
            string opening=(chatter||storyStart!=null)&&previousLine!=null?previousLine+"\n"+text:text;
            if(storyStart!=null)opening=text==storyStart?text:
                previousLine==storyStart?opening:storyStart+"\n"+opening;
            ai.RememberOpening(chatter || note?.Text==null || !text.Contains(note.Text)?opening:"（本地角色刚刚询问了用户先前计划的进展。）");
            Read(text,false);
        }

        void AbortCheckIn()
        {
            if(pendingLine!=null){pendingLine=null;preparing=null;pace.Interrupted();}
            tail=closing=storyStart=null;
            if(checkIn==null)return;
            var pending=checkIn;
            checkIn=null;requested=false;
            pace.Interrupted();pending.Cancel();
        }

        void OnUser(){recent=recentAnswer=null;monologues=0;projectUntil=0;previousLine=lastLine=null;decision=null;returned=false;AbortCheckIn();StopVoice();pace.Reply();afterFocus=false;Refresh();}
        void ResetProvider(){
            lastChat=lastRound=default;streak=0;
            enabledByUser=!Application.isBatchMode&&PlayerPrefs.GetInt(LocalKey,1)==1;
            chatter=networkPaused=false;
            AbortCheckIn();StopVoice();ResetConversation();LoadNote();
        }
        void Finished(int count)
        {
            var now=DateTime.Now;
            streak=lastRound.Date==now.Date && (now-lastRound).TotalMinutes<=core.Duration/60+core.longBreakMinutes+5?streak+1:1;
            lastRound=now;
            if(enabledByUser && !Snoozing){
                afterFocus=true;restUntil=DateTime.UtcNow.AddMinutes(2);
            }
        }
        void PhaseChanged(Phase phase)
        {
            AbortCheckIn();
            if(phase==Phase.Focus || phase==Phase.Idle){StopVoice();afterFocus=returned=false;Refresh();}
            pace.Pause();
        }
        void OnApplicationFocus(bool focused)
        {
            if(!focused)leftAt=DateTime.Now;
            else if(enabledByUser && !Snoozing && !FocusQuiet && !pace.Waiting &&
                leftAt!=default && DateTime.Now-leftAt>=TimeSpan.FromMinutes(10)){
                returned=true;returnUntil=DateTime.UtcNow.AddMinutes(3);
            }
            if(!focused && voice!=null){
                StopVoice();
                if(!CanChatHere){AbortCheckIn();pace.Pause();}
                Refresh();
            }
        }
        void OnDisable(){AbortCheckIn();StopVoice();pace.Pause();}
        void OnDestroy()
        {
            if(ai){ai.CompanionStyle=null;ai.LocalControl=null;ai.CompletedUserTurn-=Learn;ai.UserSpoke-=OnUser;ai.Answered-=Read;ai.ReplyChunk-=AnimateChunk;ai.ProviderChanged-=ResetProvider;}
            if(core!=null){core.FocusCompleted-=Finished;core.PhaseChanged-=PhaseChanged;}
        }
    }
}
