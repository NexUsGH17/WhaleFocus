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
        float peak=0,delay=0,asymmetry=0;
        var samples=new float[6];
        for(int i=0;i<=6*fps;i++){
            float t=i/(float)fps;
            float u=Min(1,Max(0,t-2));
            float yaw=350+90*u*u*(3-2*u);
            m.Step(1f/fps,yaw%360,0,0,yaw%360,0,u);
            var l=m.left;var r=m.right;
            foreach(float value in new[]{l.root.angle,l.mid.angle,l.tip.angle,l.depth.angle,
                    r.root.angle,r.mid.angle,r.tip.angle,r.depth.angle,m.bangs.angle,
                    m.frontLeft.angle,m.frontRight.angle,m.frontLift.angle})
                Require(Abs(value)<=1,id+" unstable motion");
            if(i>0&&i%fps==0)samples[i/fps-1]=l.tip.angle;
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
        m.Step(.7f,270,10,30,210,0,0);
        Require(Abs(m.left.root.angle)<.2f,id+" jump on resume");
        m.Reset();
        Require(m.left.tip.angle==0&&m.right.depth.rate==0&&m.bangs.rate==0,id+" reset");
        return samples;
    }

    static void Main()
    {
        foreach(string id in new[]{"xai","deepseek","openai","claude","glm","kimi","qwen","gemini"}){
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
        Console.WriteLine("Hair PASS 8 casts at 24/60/144 fps, yaw wrap, pause, Grok lid alignment");
    }
}
