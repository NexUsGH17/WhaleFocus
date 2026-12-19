using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    [Serializable]
    internal sealed class RoomOutfit
    {
        internal const string Preference = "wf.room.gear.v1";
        public int display, keyboard, mouse, headphones, desk, lighting=1;
        public bool whiteDisplay, whiteKeys, whiteMouse, whitePhones;
        public int deskSet,wallArt,wallClock,surround;
        public bool noMoons,sideTable,noShelfLight;
        public int seat, rug, blanket, cat, curtain, chime, phone=2, coaster, theme, glow, frame;
        public bool noNovels, noSucculents, noVines, noRain, noNote=true, noClock=true, noCalendar=true;
        public bool noDeck, noSpeakers, noAlbums, noSnapshot=true, noFigure;
        public bool hideFirst, hideSecond, hideThird, desktopSync;
        public string photo;
        internal void ChooseDesk(int preset)
        {
            deskSet=preset;
            noClock=noCalendar=noSnapshot=preset!=2;
            noNote=preset==0;
            phone=preset==2?0:2;
            noFigure=false;
        }

        internal void ValidateDecor()
        {
            static int Valid(int n,int max)=>(uint)n<=(uint)max?n:0;
            surround=Valid(surround,2);
            deskSet=Valid(deskSet,2);wallArt=Valid(wallArt,2);wallClock=Valid(wallClock,2);
            seat=Valid(seat,3);cat=Valid(cat,3);rug=Valid(rug,2);blanket=Valid(blanket,2);
            phone=Valid(phone,2);coaster=Valid(coaster,2);curtain=Valid(curtain,2);
            chime=Valid(chime,2);theme=Valid(theme,9);glow=Valid(glow,2);frame=Valid(frame,2);
            if(photo!=null && photo.Length>300000)photo=null;
        }

        internal RoomOutfit Copy() => (RoomOutfit)MemberwiseClone();

        internal static RoomOutfit Decode(string source)
        {
            if (string.IsNullOrEmpty(source)) return new RoomOutfit();
            try
            {
                var s=new RoomOutfit();
                JsonUtility.FromJsonOverwrite(source,s);
                // The first preview saved every accessory as enabled, even when only changing the monitor.
                if(!source.Contains("\"deskSet\"")){
                    s.noClock=s.noCalendar=s.noSnapshot=s.noNote=true;
                    s.phone=2;
                }
                if((uint)s.display<4 && (uint)s.keyboard<5 && (uint)s.mouse<3 &&
                    (uint)s.headphones<4 && (uint)s.desk<3 && (uint)s.lighting<4){s.ValidateDecor();return s;}
            }
            catch(ArgumentException) { }
            return new RoomOutfit();
        }
    }

    // One set of shared paints per device, independent of the character palette.
    internal sealed class GearPaint
    {
        internal readonly Material body, trim, soft, dark, cap, alt, led;
        internal GearPaint(Material light,bool keys)
        {
            led=light;
            body=Make("Shell",.23f,.39f);
            trim=Make("Satin metal",.5f,.45f);
            soft=Make("Cushion",.01f,.12f);
            dark=Make("Recess",.08f,.24f);
            dark.color=new Color(.045f,.056f,.078f);
            if(keys){cap=Make("Legends",.04f,.21f);alt=Make("Modifiers",.14f,.25f);}
        }

        static Material Make(string name,float metal,float gloss)
        {
            var m=new Material(Shader.Find("Standard")){name=name};
            m.SetFloat("_Metallic",metal);m.SetFloat("_Glossiness",gloss);
            return m;
        }

        internal void Paint(bool white)
        {
            body.color=white?new Color(.87f,.89f,.93f):new Color(.085f,.097f,.126f);
            trim.color=white?new Color(.58f,.63f,.71f):new Color(.215f,.242f,.29f);
            soft.color=white?new Color(.62f,.66f,.73f):new Color(.077f,.081f,.104f);
            if(!cap)return;
            cap.color=white?new Color(.97f,.97f,.985f):new Color(.16f,.175f,.213f);
            alt.color=white?new Color(.685f,.73f,.82f):new Color(.105f,.115f,.142f);
            foreach(var key in new[]{cap,alt}){
                key.mainTexture=SceneFactory.KeyLetters(white);
                key.EnableKeyword("_EMISSION");
                key.SetTexture("_EmissionMap",key.mainTexture);
                key.SetColor("_EmissionColor",key.color*.16f);
            }
        }

        internal void Dispose(){
            foreach(var m in new[]{body,trim,soft,dark,cap,alt})if(m)WindowSky.Release(m);
        }
    }

    public sealed class DeskWardrobe : MonoBehaviour
    {
        internal RoomOutfit Saved {get;private set;}
        internal RoomLife Life {get;set;}
        internal Material DeviceLight=>led;
        RoomOutfit active;
        readonly Transform[] keyboards=new Transform[5], mice=new Transform[3], phones=new Transform[4];
        Transform mouseRoot,monitor;
        GearPaint screenPaint,keyboardPaint,mousePaint,phonePaint;
        Material led,join;
        Color joinWood;
        DeskFinish[] surfaces;
        readonly List<Mesh> generated = new List<Mesh>();
        internal Transform Headset => phones[active.headphones];
        internal float KeyOffset => active?.keyboard==1 ? -.014f : 0f;
        internal float MouseOffset => active?.mouse==1 ? -.001f : 0f;

        internal void Initialize()
        {
            monitor=transform.Find(WideMonitor.Name);
            keyboards[0]=transform.Find("keyboard_rgb");
            mouseRoot=transform.Find("mouse_gaming");
            mice[0]=mouseRoot.Find("mouse_gaming_mesh");
            phones[0]=transform.Find("headset_on_stand");
            surfaces=GetComponentsInChildren<DeskFinish>();
            join=transform.Find("CornerJoin").GetComponent<Renderer>().sharedMaterial;
            joinWood=join.color;
            led=new Material(Shader.Find("Standard")){name="Device lights"};
            led.EnableKeyword("_EMISSION");
            screenPaint=new GearPaint(led,false);keyboardPaint=new GearPaint(led,true);
            mousePaint=new GearPaint(led,false);phonePaint=new GearPaint(led,false);
            var panel=monitor.Find("Curved panel");
            monitor.Find("Swivel stand").GetComponent<Renderer>().sharedMaterial=screenPaint.body;
            panel.Find("Housing").GetComponent<Renderer>().sharedMaterial=screenPaint.body;
            panel.Find("Rim").GetComponent<Renderer>().sharedMaterial=screenPaint.trim;
            panel.Find("Core light").GetComponent<Renderer>().sharedMaterial=led;
            Saved=Application.isPlaying?RoomOutfit.Decode(PlayerPrefs.GetString(RoomOutfit.Preference,"")):new RoomOutfit();
            Preview(Saved);
        }

        void Swap(Transform[] items,int choice,Func<Transform> build)
        {
            if(!items[choice])
            {
                var model=items[choice]=build();
                foreach(var mf in model.GetComponentsInChildren<MeshFilter>())
                    if(mf.sharedMesh && mf.sharedMesh.name.StartsWith("Gear/"))generated.Add(mf.sharedMesh);
            }
            for(int i=0;i<items.Length;i++)
                if(items[i] && items[i].gameObject.activeSelf!=(i==choice))
                    items[i].gameObject.SetActive(i==choice);
        }

        internal void Preview(RoomOutfit next)
        {
            if(active==null || active.display!=next.display)WideMonitor.Select(monitor,next.display);
            if(active==null || active.whiteDisplay!=next.whiteDisplay)screenPaint.Paint(next.whiteDisplay);
            if(active==null || active.whiteKeys!=next.whiteKeys)keyboardPaint.Paint(next.whiteKeys);
            if(active==null || active.whiteMouse!=next.whiteMouse)mousePaint.Paint(next.whiteMouse);
            if(active==null || active.whitePhones!=next.whitePhones)phonePaint.Paint(next.whitePhones);
            if(active==null || active.keyboard!=next.keyboard)
                Swap(keyboards,next.keyboard,()=>SceneFactory.GearKeyboard(transform,next.keyboard,keyboardPaint));
            if(active==null || active.mouse!=next.mouse)
                Swap(mice,next.mouse,()=>SceneFactory.GearMouse(mouseRoot,next.mouse,mousePaint));
            if(active==null || active.headphones!=next.headphones)
                Swap(phones,next.headphones,()=>SceneFactory.GearPhones(transform,next.headphones,phonePaint));
            if(active==null || active.desk!=next.desk)
            {
                foreach(var surface in surfaces)surface.SetStyle(next.desk);
                join.color=next.desk==0?joinWood:DeskFinish.Coating(next.desk);
            }
            active=next.Copy();
            if(Life)Life.Apply(active);
            LightDevices();
        }

        internal bool Commit()
        {
            try{
                PlayerPrefs.SetString(RoomOutfit.Preference,JsonUtility.ToJson(active));
                PlayerPrefs.Save();
                Saved=active.Copy();
                return true;
            }catch(PlayerPrefsException){return false;}
        }

        void Update(){if(active?.lighting==3)LightDevices();}
        void LightDevices()
        {
            var color=active.lighting switch{
                1=>new Color(.10f,.72f,1f),
                2=>new Color(1f,.48f,.13f),
                3=>Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime*.09f,1),.82f,1f),
                _=>Color.black
            };
            led.color=Color.Lerp(new Color(.055f,.069f,.093f),color,.34f);
            led.SetColor("_EmissionColor",color*1.12f);
        }
        void OnDestroy()
        {
            foreach(var mesh in generated)if(mesh)WindowSky.Release(mesh);
            screenPaint?.Dispose();keyboardPaint?.Dispose();mousePaint?.Dispose();phonePaint?.Dispose();
            if(led)WindowSky.Release(led);
        }
    }
}
