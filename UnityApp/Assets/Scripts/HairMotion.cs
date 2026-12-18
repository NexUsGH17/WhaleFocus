using System;
using static System.Math;

namespace WhaleFocus
{
    // Dimensionless bend along a lock. Each stage follows the one above it,
    // retaining its own velocity. The shader integrates the three directions
    // over the length of the hair; sideways movement therefore lifts the tips.
    internal sealed class HairMotion
    {
        internal struct Joint
        {
            internal float angle,rate;
            internal void Follow(float target,float omega,float damping,float dt)
            {
                rate+=(omega*omega*(target-angle)-2*damping*omega*rate)*dt;
                angle+=rate*dt;
                if(Abs(angle)>1){angle=Limit(angle);rate=0;}
            }
        }
        internal struct Lock
        {
            internal Joint root,mid,tip,depth;
            internal void Step(float turn,float nod,float air,float trail,float speed,float dt)
            {
                root.Follow(Limit(.72f*turn+.50f*air),15*speed,.90f,dt);
                mid.Follow(Limit(root.angle+.18f*turn+.32f*air),10*speed,.74f,dt);
                tip.Follow(Limit(mid.angle+.21f*trail),7.6f*speed,.63f,dt);
                depth.Follow(Limit(nod+.35f*trail+.18f*Abs(mid.angle)),9*speed,.82f,dt);
            }
        }

        internal Lock left,right;
        internal Joint bangs,frontLeft,frontRight,frontLift;
        readonly float speed,phase;
        float lastYaw,lastPitch,lastRoll,lastBody,clock;
        bool started;

        internal HairMotion(string id)
        {
            // Short layered cuts recover more quickly than long trailing hair.
            (speed,phase)=id switch {
                "xai"=>(.91f,.57f),"deepseek"=>(1.14f,1.33f),
                "claude"=>(.86f,2.17f),"glm"=>(.90f,4.77f),
                "qwen"=>(1.08f,3.15f),"kimi"=>(1.01f,1.83f),
                "gemini"=>(.94f,5.54f),_=>(1.12f,2.63f)
            };
        }
        static float Limit(float v)=>Max(-1f,Min(1f,v));
        static float Delta(float v)=>v-360f*(float)Round(v/360f);

        internal void Reset()
        {
            left=right=default;
            bangs=frontLeft=frontRight=frontLift=default;
            started=false;clock=0;
        }

        internal void Step(float dt,float yaw,float pitch,float roll,float body,float brush,float work)
        {
            if(dt<=0)return;
            if(dt>.21f)Reset();
            float headSpeed=started?Delta(yaw-lastYaw)/dt:0;
            float bodySpeed=started?Delta(body-lastBody)/dt:0;
            float nod=started?Limit(Delta(pitch-lastPitch)/(dt*60)):0;
            float tilt=started?Limit(Delta(roll-lastRoll)/(dt*46)):0;
            lastYaw=yaw;lastPitch=pitch;lastRoll=roll;lastBody=body;
            started=true;
            float turn=Limit((.64f*bodySpeed+.66f*headSpeed)/105f-.28f*tilt);
            float flick=Limit(-headSpeed/85f+.37f*tilt);
            int steps=Max(1,(int)Ceiling(Min(dt,.10f)*120));
            float h=Min(dt,.10f)/steps;
            for(int i=0;i<steps;i++){
                clock+=h;
                float t=clock+phase;
                float wind=(.24f*(float)Sin(1.48f*t)+.11f*(float)Sin(2.34f*t+.56f)
                             +.055f*(float)Sin(.82f*t))*(1-.30f*work);
                float a=(float)Sin(2.09f*t+phase),b=(float)Sin(1.86f*t-1.24f);
                // A common breeze, separate masses and a small phase difference
                // prevent both sides from bouncing or fanning out in unison.
                left.Step(turn+.30f*brush,nod*.63f+.34f*turn,wind+.098f*a,.40f*b,speed,h);
                right.Step(turn,nod*.63f-.34f*turn,wind+.112f*b,.45f*a,speed*.94f,h);
                bangs.Follow(Limit(flick+.39f*wind+.30f*brush),19,.77f,h);
                frontLeft.Follow(Limit(.69f*bangs.angle+.56f*wind+.19f*a+.44f*brush),10.5f*speed,.72f,h);
                frontRight.Follow(Limit(.71f*bangs.angle+.58f*wind+.18f*b),9.4f*speed,.74f,h);
                frontLift.Follow(Limit(-.67f*nod+.16f*b+.09f*tilt),10.3f,.75f,h);
            }
        }
    }
}
