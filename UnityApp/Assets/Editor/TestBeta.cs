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
        var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/StreamerAlt/Resources/alt_monitor_dual.prefab");
        var parent=new GameObject("Temporary test room");
        try{
            var rack=UnityEngine.Object.Instantiate(prefab,parent.transform);
            rack.transform.localScale=Vector3.one*1.325f;
            DeskDisplay.FitStand(rack.transform,.75f,.875f);
            DeskDisplay.Apply(rack.transform);
            int n=0;
            foreach(var r in rack.GetComponentsInChildren<MeshRenderer>()){
                if(r.sharedMaterial.name=="screen_desktop"){
                    Require(Mathf.Abs(r.bounds.min.y-.92f)<.0002f,"screen clearance");
                    bool right=r.name.EndsWith(".001");
                    Require(r.sharedMaterial.mainTexture.name==(right?"Desk image Codex.png":"DesktopDusk"),"display side");
                    n++;
                }
                if(r.name=="ніжка"||r.name=="ніжка.001"){
                    Require(Mathf.Abs(r.bounds.min.y-(r.name=="ніжка"?.875f:.75f))<.0002f,"foot");
                    n++;
                }
            }
            Require(n==4,"missing display meshes");
            Debug.Log("BETA DISPLAY PASS screens=2 feet=2");
        }finally{UnityEngine.Object.DestroyImmediate(parent);}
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
