using UnityEngine;
namespace WhaleFocus
{
    public sealed partial class RoomLife : MonoBehaviour
    {
        internal DeskWardrobe Equipment {get;private set;}
        internal string[] Names=>CastModel.Labels;
        internal int Cast {get;private set;}
        WhaleFocusApp app;
        Transform actor,desk,room;
        WindowSky sky;
        RoomOutfit style;
        internal void Initialize(SceneFactory.Built b)
        {
            room=b.root.transform;
            Equipment=room.GetComponentInChildren<DeskWardrobe>();
            if(!Equipment){enabled=false;return;}
            desk=Equipment.transform;
            paint=new RoomPaletteMesh();
            Equipment.Life=this;
            app=b.app;
            hud=b.hud;
            sound=room.GetComponentInChildren<AmbientSound>(true);
            app.Core.FocusCompleted+=PomodoroEnded;
            sky=room.GetComponentInChildren<WindowSky>(true);
            Apply(Equipment.Saved);
        }
        internal void Apply(RoomOutfit outfit)
        {
            style=outfit;
            NookStyle(style);
            WindowStyle(style);
            WallStyle(style);
            DeskStyle(style);
            SurroundStyle(style);
            MusicStyle(style);
            FollowActor();
        }
        void FollowActor()
        {
            actor=app.characterRoot;
            var model=actor?actor.GetComponent<CastModel>():null;
            Cast=model?Mathf.Max(0,System.Array.IndexOf(CastModel.Ids,model.Id)):0;
            CharacterStyle(style.theme==0?Cast:style.theme-1);
            paint.Flush();
        }
        void Update()
        {
            if(!app||style==null)return;
            if(actor!=app.characterRoot)FollowActor();
            if(!Application.isBatchMode && Application.platform==RuntimePlatform.WindowsPlayer && !WindowChrome.OnDesktop)return;
            float dt=Mathf.Min(.12f,Time.unscaledDeltaTime);
            AnimateCat(dt);
            WindowMotion(dt);
            DeskMotion(dt);
            MusicMotion(dt);
            CharacterMotion(dt);
        }
        void OnDestroy()
        {
            if(app && app.Core!=null)app.Core.FocusCompleted-=PomodoroEnded;
            ReleaseDetails();
            paint?.Dispose();
        }
    }
}
