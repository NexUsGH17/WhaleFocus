using System;
using System.IO;
using UnityEngine;
using WhaleFocus;
using WhaleFocus.Ai;

public static class TestBeta
{
    public static void Run()
    {
        TestWeather.Run();
        TestAppFlow.Run();
        TestSettings.Run();
        CheckDisplay();
        CheckDay();
    }

    static void Require(bool value,string reason)
    {
        if(!value)throw new InvalidOperationException("Beta check failed: "+reason);
    }

    static void CheckDisplay()
    {
        var parent=new GameObject("Temporary test room");
        try{
            var monitor=WideMonitor.Build(parent.transform);
            var r=DeskDisplay.Screen;
            Require(r && r.transform.IsChildOf(monitor),"monitor not bound");
            var task=new MaterialPropertyBlock();
            task.SetTexture("_MainTex",Texture2D.whiteTexture);
            r.SetPropertyBlock(task);
            for(int model=0;model<4;model++){
                WideMonitor.Select(monitor,model);
                Require(DeskDisplay.Screen==r,"switched live renderer");
                r.GetPropertyBlock(task);
                Require(task.GetTexture("_MainTex")==Texture2D.whiteTexture,"lost live task");
                float radius=model==2?1.8f:1;
                float ratio=(model<2?32:model==2?21:16)/9f;
                Require(Mathf.Abs(r.sharedMaterial.GetFloat("_PanelRatio")-ratio)<.003f,"display layout");
                CheckPanel(monitor,r,radius,ratio);
            }
            r.SetPropertyBlock(null);
            WideMonitor.Select(monitor,0);
            var style=new RoomOutfit{display=1,keyboard=4,mouse=2,headphones=3,desk=2,whiteKeys=true,lighting=3};
            var copy=RoomOutfit.Decode(JsonUtility.ToJson(style));
            Require(copy.whiteKeys && copy.display==1 && copy.keyboard==4 && copy.mouse==2 &&
                copy.headphones==3 && copy.desk==2 && copy.lighting==3,"outfit persistence");
            Require(RoomOutfit.Decode("{\"keyboard\":-1}").keyboard==0,"invalid preset");
            var upgraded=RoomOutfit.Decode("{\"display\":2,\"keyboard\":3}");
            Require(upgraded.display==2 && upgraded.keyboard==3 && upgraded.theme==0 &&
                !upgraded.desktopSync && !upgraded.noRain && upgraded.deskSet==0 &&
                upgraded.noClock && upgraded.noCalendar && upgraded.noNote && upgraded.noSnapshot &&
                upgraded.surround==0 && upgraded.phone==2,"upgrade equipment");
            var room=new RoomOutfit{cat=2,seat=1,theme=8,noSpeakers=true,hideSecond=true,photo="thumbnail"};
            room.surround=1;room.wallArt=1;room.wallClock=2;room.noMoons=true;room.sideTable=true;
            room.ChooseDesk(2);
            var again=RoomOutfit.Decode(JsonUtility.ToJson(room));
            Require(again.surround==1 && again.wallArt==1 && again.wallClock==2 && again.noMoons && again.sideTable &&
                again.deskSet==2 && !again.noClock && !again.noSnapshot && again.phone==0,"wall and desk persistence");
            again.ChooseDesk(0);
            Require(again.surround==1 && again.noNote && again.phone==2 && again.photo=="thumbnail" && again.wallArt==1,
                "tidying preserves the photograph and wall art");
            Require(again.cat==2 && again.seat==1 && again.theme==8 && again.noSpeakers && again.hideSecond &&
                again.photo=="thumbnail","decor persistence");
            var bad=RoomOutfit.Decode("{\"display\":1,\"cat\":-1,\"theme\":10,\"chime\":9,\"surround\":3}");
            Require(bad.display==1 && bad.cat==0 && bad.theme==0 && bad.chime==0 && bad.surround==0,"invalid decor");
            Require(RoomLife.Themes.Length==CastModel.Ids.Length,"missing room theme");
            Debug.Log("BETA DISPLAY PASS 4 curved displays, room style and task handoff");
        }finally{UnityEngine.Object.DestroyImmediate(parent);}
    }

    static void CheckPanel(Transform monitor,Renderer r,float radius,float ratio)
    {
        var mesh=r.GetComponent<MeshFilter>().sharedMesh;
        var v=mesh.vertices;
        var uv=mesh.uv;
        float length=0;
        for(int i=0;i<v.Length;i+=2){
            var radial=new Vector2(v[i].x,v[i].z-radius);
            Require(Mathf.Abs(radial.magnitude-radius)<.00001f,"display curvature");
            Require(uv[i].y==0 && uv[i+1].y==1,"upright UVs");
            if(i==0)continue;
            Require(uv[i].x<uv[i-2].x,"uninterrupted left-to-right desktop");
            length+=Vector3.Distance(v[i],v[i-2]);
        }
        Require(Mathf.Abs(length/mesh.bounds.size.y-ratio)<.003f,"native aspect");
        Require(r.bounds.min.y>SceneFactory.RiserTop+.03f,"shelf clearance");
        var mat=r.sharedMaterial;
        Require(mat.mainTexture.name=="Desk image Codex.png" && mat.HasProperty("_Desktop"),"desktop windows");
        // The upper arm reaches beyond the shelf to pivot the display.
        // Test the actual footprint in the desk plane, including both feet.
        var stand=monitor.Find("Swivel stand").GetComponent<MeshFilter>();
        var contact=new Bounds();
        int touches=0;
        foreach(var vertex in stand.sharedMesh.vertices){
            var p=monitor.InverseTransformPoint(stand.transform.TransformPoint(vertex));
            Require(p.y>=SceneFactory.RiserTop-.0003f,"stand through shelf");
            if(p.y>SceneFactory.RiserTop+.035f)continue;
            Require(p.x>=-2.33f && p.x<=-2f && p.z>=.85f && p.z<=2.05f,"stand footprint "+p);
            if(p.y>SceneFactory.RiserTop+.0003f)continue;
            if(touches++==0)contact=new Bounds(p,Vector3.zero);
            else contact.Encapsulate(p);
        }
        Require(touches>0 && contact.size.x>.25f && contact.size.z>.4f,"feet and heel meet shelf");
    }

    static void CheckDay()
    {
        var dir=Path.Combine(Path.GetTempPath(),"WhaleBeta-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            var store=new PomodoroStore(dir);
            store.Load();
            double time=0;
            var timer=new PomodoroCore{Clock=()=>time};
            timer.StartFocus();
            int saves=0;
            for(int tick=1;tick<=28800;tick++){
                time=tick;
                timer.Tick();
                if(tick%30!=0)continue;
                store.Data.phase=(int)timer.phase;
                store.Data.duration=(float)timer.Duration;
                store.Data.remaining=(float)timer.RemainingSeconds;
                store.Data.completedFocus=timer.completedFocus;
                Require(store.TrySave(),"save");
                var copy=new PomodoroStore(dir).Load();
                Require(copy.phase==(int)timer.phase&&copy.completedFocus==timer.completedFocus&&
                        Math.Abs(copy.remaining-timer.RemainingSeconds)<.01,"JsonUtility roundtrip");
                saves++;
            }
            int before=timer.completedFocus;
            Require(before==15,"8h completion count "+before);
            time+=7200;
            timer.Tick();
            Require(timer.completedFocus<=before+1,"resume without a burst");
            File.WriteAllText(store.FilePath,"{");
            var recovered=new PomodoroStore(dir);
            recovered.Load();
            Require(recovered.Recovered&&recovered.Data.completedFocus==before,"backup");
            var pace=new ConversationPace();
            pace.SetRhythm(3);
            Require(pace.Limit==72,"rhythm");
            pace.SetRhythm(123);
            Require(pace.Rhythm==0,"invalid preference");
            for(int i=0;i<3;i++){
                Require(DesktopQuality.FrameLimit(i,false,true)==10,"hidden");
                Require(DesktopQuality.FrameLimit(i,true,false)<DesktopQuality.FrameLimit(i,true,true),"visible");
            }
            Debug.Log($"BETA DAY PASS seconds=28800 cycles={before} roundtrips={saves} recovery=ok");
        }finally{Directory.Delete(dir,true);}
    }
}
