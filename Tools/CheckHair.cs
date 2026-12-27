using System;
using static System.Math;
using WhaleFocus;

class CheckHair
{
    static void Require(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }

    static float[] Turn(string id,int fps)
    {
        var m=new HairMotion(id);
        float peak=0,delay=0,asymmetry=0,trail=0;
        var samples=new float[24];
        float release=0;
        for(int i=0;i<=6*fps;i++){
            float t=i/(float)fps;
            float u=Min(1,Max(0,t-2));
            float yaw=350+90*u*u*(3-2*u);
            m.Step(1f/fps,yaw%360,0,0,yaw%360,0,u);
            var l=m.left;var r=m.right;
            foreach(float value in new[]{l.root.angle,l.mid.angle,l.tip.angle,l.depth.angle,
                    r.root.angle,r.mid.angle,r.tip.angle,r.depth.angle,m.bangs.angle,
                    m.flicker.angle,m.follow.angle,m.trailing.angle,m.breath.angle,
                    m.frontLeft.angle,m.frontRight.angle,m.frontLift.angle,m.tipLeft.angle,m.tipRight.angle})
                Require(Abs(value)<=1,id+" unstable motion");
            if(i>0&&i%fps==0){
                samples[i/fps-1]=l.tip.angle;
                samples[i/fps+5]=m.tipRight.angle;
                samples[i/fps+11]=m.follow.angle;
                samples[i/fps+17]=m.trailing.angle;
            }
            var tip=m.Offset(true,true,0,0,0);
            Require(tip.z>0 && Abs(tip.x)<25,id+" curl clearance");
            if(t>2 && t<3.2f)release=Max(release,Abs(m.flicker.angle-m.trailing.angle));
            if(t>2 && t<3.2f)trail=Max(trail,Abs(m.tipLeft.angle-m.frontLeft.angle));
            if(t<2){
                asymmetry=Max(asymmetry,Abs(l.tip.angle-r.tip.angle));
                Require(Abs(l.tip.angle)<.52f,id+" idle drift");
            }
            if(t>2&&t<3.2f){
                peak=Max(peak,l.tip.angle);
                delay=Max(delay,l.root.angle-l.tip.angle);
            }
            if(t>5)Require(Abs(l.tip.angle)<.46f,id+" did not settle");
        }
        Require(peak>.5f&&delay>.17f&&asymmetry>.02f,id+" missing follow-through");
        Require(release>.14f,id+" loose ends move in sync with roots");
        Require(trail>.10f,id+" no tip delay");
        m.Step(.7f,270,10,30,210,0,0);
        Require(Abs(m.left.root.angle)<.2f,id+" jump on resume");
        m.Reset();
        foreach(var joint in new[]{m.flicker,m.follow,m.trailing,m.breath})
            Require(joint.angle==0 && joint.rate==0,id+" secondary motion not reset");
        Require(m.left.tip.angle==0&&m.right.depth.rate==0&&m.bangs.rate==0,id+" reset");
        Require(m.tipLeft.angle==0 && m.tipRight.rate==0,id+" carryover after reset");
        foreach(bool left in new[]{true,false}){
            var a=m.Offset(left,true,-.574f,0,0);
            var b=m.Offset(left,true,.574f,0,0);
            Require(b.x-a.x>19 && b.x-a.x<35,id+" side lock travel");
            Require(a.z>0 && b.z>0 && (left?b.z>a.z:b.z<a.z),id+" inward swing clearance");
            if(id=="qwen"){
                var braid=m.Offset(true,true,.574f,0,0);
                var curl=m.Offset(false,true,.574f,0,0);
                Require(braid.x<.8f*curl.x,id+" braid too light");
            }
        }
        return samples;
    }

    static void Main()
    {
        foreach(string id in new[]{"xai","deepseek","openai","claude","glm","kimi","qwen","gemini"}){
            var model=new CastFace(id);
            var lip=model.LipLine;
            if(id!="xai" && id!="deepseek"){
                if(id=="openai")Require(lip.radius>=6 && lip.radius<=8 && lip.curve<=0 && lip.curve>=-1,id+" short neutral lips");
                else Require(lip.radius>=10 && lip.radius<=17,id+" lip width");
                float Open(float y)=>model.SpeechLift(new CastFace.Sample(model.LipPoint.x,y,model.LipPoint.z));
                Require(Open(model.LipPoint.y)<0 && Open(model.LipPoint.y-.009f)<Open(model.LipPoint.y),id+" jaw travel");
                Require(Open(model.LipPoint.y+.023f)==0,id+" speech pulled nose");
            }
            if(id=="openai")Require(Abs(lip.y-284)<1,id+" lip centre");
            var reference=Turn(id,60);
            foreach(int fps in new[]{24,144}){
                var run=Turn(id,fps);
                for(int i=0;i<run.Length;i++)Require(Abs(run[i]-reference[i])<.075f,id+" frame dependence");
            }
        }
        var face=new CastFace("xai");
        var left=face.EyeLevel(new CastFace.Sample(.045f,1.20f,.077f));
        var right=face.EyeLevel(new CastFace.Sample(-.039f,1.20f,.077f));
        Require(Abs(left-right-.0046f)<.0001f,"Grok incorrect lid alignment");
        Require(face.EyeLevel(new CastFace.Sample(0,1.20f,.077f))==0,"nose moved");
        Console.WriteLine("Hair PASS 8 casts at 24/60/144 fps, yaw wrap, pause, loose strands, side locks, Grok lid alignment");
    }
}
