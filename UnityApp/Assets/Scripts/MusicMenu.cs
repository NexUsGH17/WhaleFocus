using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace WhaleFocus
{
    public partial class HudView
    {
        RectTransform musicMenu, record, musicFill;
        Button musicSource, musicPrev, musicPlay, musicNext;
        Text musicTitle, musicArtist, musicApp, musicGlyph, musicTime, musicEnd;
        Image musicTimeline, musicHead;
        DesktopMusic music;
        DesktopTrack track;
        bool waitingMusic;
        string pendingMusic;
        float nextPoll, trackStamp, nextMeter, retryAt;
        bool monitoring;
        internal float OutputPeak {get;private set;}
        internal bool DesktopPlaying=>music!=null && track!=null && track.playing;
        bool RoomSync=>wardrobe && wardrobe.Saved!=null && wardrobe.Saved.desktopSync;
        static Sprite vinyl;

        static Sprite RecordSprite()
        {
            if (vinyl) return vinyl;
            const int n = 192;
            var tex = NewTex(n);
            var pixels = new Color32[n*n];
            for (int y=0; y<n; y++) for (int x=0; x<n; x++) {
                float u=(x+.5f)*2/n-1, v=(y+.5f)*2/n-1;
                float r=Mathf.Sqrt(u*u+v*v);
                float gloss=Mathf.Pow(Mathf.Abs(Mathf.Cos(Mathf.Atan2(v,u)+.75f)), 12);
                float groove=.018f*Mathf.Sin(130*r);
                float k=.078f+groove+.19f*gloss;
                if (r>.96f || Mathf.Abs(r-.4f)<.01f) k=.25f;
                pixels[y*n+x]=new Color(k,k+.032f,k+.08f,Mathf.Clamp01((1-r)*n*.5f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            return vinyl=Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f);
        }

        void BuildMusicMenu(RectTransform strip, Font font)
        {
            strip.sizeDelta=new Vector2(682,54);
            var open=MakeButton(strip,"Music",font,597,8,78,38,UiTheme.Track,null,out var badge,14);
            badge.text="音乐";
            badge.rectTransform.offsetMin=new Vector2(18,0);
            At(MakeLabel("Note",open.transform,IconFont(),14,UiTheme.Body,TextAnchor.MiddleCenter),10,0,18,38).text="\uE8D6";
            var panel=musicMenu=MakeRect("MusicPlayer",transform);
            panel.SetSiblingIndex(strip.GetSiblingIndex()+1);
            At(panel,Edge,Edge+62,386,176);
            Skin(panel,UiTheme.Navy,18).raycastTarget=true;
            Text Label(string name,int x,int y,int width,int height,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
            {
                var label=At(MakeLabel(name,panel,font,size,color,align),x,y,width,height);
                label.supportRichText=false;
                return label;
            }
            var disc=MakeImage("Vinyl",panel,RecordSprite(),Color.white);
            Place(disc.rectTransform,Vector2.up,Vector2.one*.5f,new Vector2(56,-53),Vector2.one*78);
            record=MakeRect("RecordLabel",disc.transform);
            Fill(record);
            At(MakeImage("Label",record,s_circle,UiTheme.Ice),25,25,28,28);
            At(MakeImage("Spindle",record,s_circle,UiTheme.Navy),36,36,6,6);
            At(MakeImage("Mark",record,s_circle,UiTheme.OnColor(UiTheme.Ice)),37,28,4,4);

            musicTitle=Label("Song",110,23,224,30,18,UiTheme.Body);
            musicTitle.fontStyle=FontStyle.Bold;
            musicArtist=Label("Artist",110,53,262,24,14,UiTheme.Secondary);
            FitPanelText(musicTitle,14);
            FitPanelText(musicArtist,12);
            var close=MakeButton(panel,"Close",IconFont(),340,10,36,36,Color.clear,null,out var cross,14);
            cross.text="\uE711";
            close.onClick.AddListener(CloseMusic);

            musicTime=Label("Elapsed",18,93,57,24,12,UiTheme.Secondary);
            musicEnd=Label("Duration",311,93,57,24,12,UiTheme.Secondary,TextAnchor.MiddleRight);
            musicTimeline=At(MakeImage("Seek",panel,null,Color.clear),76,93,234,24);
            var line=At(MakeImage("Rail",musicTimeline.transform,s_panel,UiTheme.Track),0,10,234,4);
            var fill=At(MakeImage("Progress",musicTimeline.transform,s_panel,UiTheme.Ice),0,10,0,4);
            line.type=fill.type=Image.Type.Sliced;
            line.pixelsPerUnitMultiplier=fill.pixelsPerUnitMultiplier=10;
            musicFill=fill.rectTransform;
            musicHead=At(MakeImage("Handle",musicTimeline.transform,s_circle,UiTheme.Ice),0,7,10,10);
            var trigger=musicTimeline.gameObject.AddComponent<EventTrigger>();
            var click=new EventTrigger.Entry { eventID=EventTriggerType.PointerClick };
            click.callback.AddListener(SeekMusic);
            trigger.triggers.Add(click);

            musicSource=MakeButton(panel,"Source",font,17,125,179,36,UiTheme.Track,null,out musicApp,14);
            FitPanelText(musicApp,12);
            musicSource.onClick.AddListener(()=>{
                if (track==null || track.count==0) ConnectMusic();
                else if (track.count>1) MusicCommand("source");
            });
            musicPrev=MakeButton(panel,"Previous",IconFont(),213,123,44,40,Color.clear,null,out var prev,18);
            prev.text="\uE892";
            musicPlay=MakeButton(panel,"PlayPause",IconFont(),269,121,44,44,UiTheme.Ice,null,out musicGlyph,19);
            musicGlyph.color=UiTheme.OnColor(UiTheme.Ice);
            musicNext=MakeButton(panel,"Next",IconFont(),325,123,44,40,Color.clear,null,out var next,18);
            next.text=GlyphNext;
            musicPrev.onClick.AddListener(()=>MusicCommand("prev"));
            musicPlay.onClick.AddListener(()=>MusicCommand(track.playing?"pause":"play"));
            musicNext.onClick.AddListener(()=>MusicCommand("next"));
            open.onClick.AddListener(()=>ToggleMusic(false));
            panel.gameObject.SetActive(false);
        }

        void ConnectMusic(bool background=false)
        {
            DisconnectMusic();
            var path=Path.Combine(Path.GetDirectoryName(Application.dataPath),"WhaleMusic.exe");
            if (!File.Exists(path)) {
                SetMusic(new DesktopTrack {error="missing"});
                return;
            }
            SetMusic(null);
            music=new DesktopMusic(path);
            monitoring=background;
            waitingMusic=music.Send(background?"status":"poll");
        }

        void DisconnectMusic()
        {
            music?.Dispose();
            music=null;
            OutputPeak=0;
            track=null;
            waitingMusic=false;
            pendingMusic=null;
        }

        void CloseMusic()
        {
            if(!RoomSync)DisconnectMusic();
            else{monitoring=true;nextPoll=0;pendingMusic=null;}
            if (!musicMenu || !musicMenu.gameObject.activeSelf) return;
            musicMenu.gameObject.SetActive(false);
            if (atHeadphones) {
                atHeadphones=false;
                stillFor=0;
                SetRoomVisibility(cleanRoom?0:1);
            }
            musicTitle.text=musicArtist.text=musicApp.text="";
        }

        void MusicCommand(string command,long? position=null)
        {
            if (music==null || track==null || track.token==0 || pendingMusic!=null) return;
            pendingMusic=command+" "+track.token;
            if (position.HasValue) pendingMusic+=" "+position.Value;
        }

        void SeekMusic(BaseEventData data)
        {
            if (track==null || !track.seek || track.duration<=0) return;
            var e=(PointerEventData)data;
            var rt=musicTimeline.rectTransform;
            if (e.button==PointerEventData.InputButton.Left &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rt,e.position,e.pressEventCamera,out var local)) {
                float fraction=Mathf.InverseLerp(rt.rect.xMin,rt.rect.xMax,local.x);
                MusicCommand("seek",(long)(track.duration*fraction));
            }
        }

        static void MusicText(Text label,string value,int width)
        {
            if (label.font.dynamic) label.font.RequestCharactersInTexture(value+"…",label.fontSize,label.fontStyle);
            label.text=value;
            if (label.preferredWidth<=width-2) return;
            var stops=StringInfo.ParseCombiningCharacters(value);
            int lo=0, hi=stops.Length;
            while (lo+1<hi) {
                int mid=(hi+lo)/2;
                label.text=value.Substring(0,stops[mid])+"…";
                if (label.preferredWidth<=width-2) lo=mid;
                else hi=mid;
            }
            label.text=value.Substring(0,stops[lo])+"…";
        }

        static string MusicClock(long ms)
        {
            long seconds=ms/1000;
            return seconds>=3600 ? $"{seconds/3600}:{seconds/60%60:00}:{seconds%60:00}"
                                 : $"{seconds/60}:{seconds%60:00}";
        }

        void SetMusic(DesktopTrack t)
        {
            track=t;
            trackStamp=Time.realtimeSinceStartup;
            bool ready=t!=null && t.count>0;
            bool timed=ready && t.duration>0;
            if (ready) {
                MusicText(musicTitle,string.IsNullOrEmpty(t.title)?t.source:t.title,224);
                MusicText(musicArtist,string.IsNullOrEmpty(t.artist)?(t.playing?"正在播放":"已暂停"):t.artist,262);
                MusicText(musicApp,t.source, t.count>1 ? 88 : 155);
                if (t.count>1) musicApp.text+=$"    {t.index}/{t.count}  ›";
                if (t.error=="changed") ShowNotice("音源已更换，请确认后再操作");
                if (t.error=="refused") ShowNotice("当前播放器未接受这次操作");
            } else {
                musicTitle.text=t==null?"正在连接桌面音乐":t.error=="missing"?"找不到音乐组件":
                    t.error=="unavailable"?"连接中断":"还没有音乐在播放";
                musicArtist.text=t==null?"等待 Windows 媒体会话":t.error=="missing"?"请完整解压，保留 WhaleMusic.exe":
                    t.error=="unavailable"?"请检查系统媒体控件是否可用":"先在网易云音乐或 QQ 音乐里放首歌";
                musicApp.text=t==null?"正在连接…":"重新连接";
            }
            musicSource.interactable=t!=null && t.count!=1;
            musicGlyph.text=ready && t.playing?GlyphPause:GlyphPlay;
            void Enable(Button b,bool enabled) {
                b.interactable=enabled;
                b.GetComponentInChildren<Text>(true).canvasRenderer.SetAlpha(enabled?1f:.35f);
            }
            Enable(musicPrev,ready && t.previous);
            Enable(musicPlay,ready && (t.playing?t.canPause:t.canPlay));
            Enable(musicNext,ready && t.next);
            musicTimeline.raycastTarget=timed && t.seek;
            musicHead.gameObject.SetActive(timed && t.seek);
            musicEnd.text=timed?MusicClock(t.duration):"--:--";
            MusicProgress();
        }

        long lastMusicSecond=long.MinValue;
        void MusicProgress()
        {
            bool timed=track!=null && track.duration>0;
            long ms=timed?track.elapsed:0;
            if (timed && track.playing)
                ms=Math.Min(track.duration,ms+(long)(1000*(Time.realtimeSinceStartup-trackStamp)));
            float x=timed?musicTimeline.rectTransform.rect.width*ms/track.duration:0;
            musicFill.sizeDelta=new Vector2(x,4);
            musicHead.rectTransform.anchoredPosition=new Vector2(x-5,-7);
            long second=timed?ms/1000:-1;
            if (second!=lastMusicSecond) {
                musicTime.text=timed?MusicClock(ms):"--:--";
                lastMusicSecond=second;
            }
        }

        void UpdateMusic()
        {
            if(!musicMenu)return;
            bool opened=musicMenu.gameObject.activeInHierarchy;
            if(!opened){
                if(!RoomSync){if(music!=null)DisconnectMusic();return;}
                if(music==null && Time.realtimeSinceStartup>=retryAt && !Application.isBatchMode){
                    retryAt=Time.realtimeSinceStartup+15;
                    ConnectMusic(true);
                }
            }
            if(music==null)return;
            try {
                if (!music.Receive(out string data)) throw new IOException();
                float now=Time.realtimeSinceStartup;
                if (data!=null) {
                    waitingMusic=false;
                    if(data.Length>1 && data[0]=='~'){
                        if(int.TryParse(data.Substring(1),out int peak))OutputPeak=Mathf.Clamp01(peak*.001f);
                    }else{
                        var t=JsonUtility.FromJson<DesktopTrack>(data);
                        if(opened)SetMusic(t);
                        else track=new DesktopTrack{playing=t.playing,count=t.count};
                        if(!t.playing)OutputPeak=0;
                        nextPoll=now+(t.count==0?2f:1f);
                    }
                }
                bool meter=DesktopPlaying && now>=nextMeter;
                if (!waitingMusic && (pendingMusic!=null || now>=nextPoll || meter)) {
                    string command=pendingMusic??(now>=nextPoll?(monitoring?"status":"poll"):"meter");
                    if(command=="meter")nextMeter=now+.055f;
                    if (!music.Send(command)) throw new IOException();
                    waitingMusic=true;
                    pendingMusic=null;
                }
                if (opened && DesktopPlaying) {
                    record.Rotate(0,0,-32*Time.unscaledDeltaTime);
                    MusicProgress();
                }
            } catch {
                DisconnectMusic();
                SetMusic(new DesktopTrack {error="unavailable"});
            }
        }
    }
}
