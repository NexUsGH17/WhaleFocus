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
                mid.Follow(Limit(root.angle+.16f*turn+.32f*air),9.4f*speed,.77f,dt);
                tip.Follow(Limit(mid.angle+.21f*trail),6.8f*speed,.69f,dt);
                depth.Follow(Limit(nod+.35f*trail+.18f*Abs(mid.angle)),9*speed,.82f,dt);
            }
        }

        internal Lock left,right;
        internal Joint bangs,frontLeft,frontRight,frontLift;
        internal Joint tipLeft,tipRight;
        // Separate the short, free wisps from the heavy body of the hair.
        // Keep the phase on the motion clock so pausing also freezes the air.
        internal Joint flicker,follow,trailing,breath;
        readonly float speed,phase;
        readonly string id;
        float lastYaw,lastPitch,lastRoll,lastBody,clock;
        bool started;

        internal HairMotion(string id)
        {
            this.id=id;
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

        // Displacements in chest space (mm). Reserve extra clearance when a
        // strand crosses inward. A heavy plait slides less than a loose curl.
        internal (float x,float y,float z) Offset(bool left,bool tip,float yaw,float nod,float roll)
        {
            float sign=left?-1:1;
            float turn=Limit(yaw/.60f);
            float side=Limit(roll/.24f);
            float swing=tip?(left?tipLeft.angle:tipRight.angle):(left?frontLeft.angle:frontRight.angle);
            float scale=id switch {
                "qwen" when left=>.71f,"openai"=>.83f,"deepseek"=>.88f,
                "glm"=>.91f,"claude"=>1.08f,_=>1f
            };
            float x=scale*((tip?16:15)*turn+(tip?11:8)*side+(tip?19:11)*swing);
            float inwards=Max(0,-sign*x);
            float rise=x*x/(tip?408:266)+sign*side*4;
            float depth=(tip?10:8)+.37f*inwards-2*sign*turn+frontLift.angle*(tip?6:4)-5*Limit(nod/.35f);
            return (x,rise,Max(4,depth)*scale);
        }

        internal void Reset()
        {
            left=right=default;
            tipLeft=tipRight=default;
            flicker=follow=trailing=breath=default;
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
            float turn=Limit((.54f*bodySpeed+.79f*headSpeed)/96f-.28f*tilt);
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
                float air=(.33f*(float)Sin(2.49f*t+.36f)+.21f*(float)Sin(3.8f*t+phase)
                    +.16f*(float)Sin(1.04f*t))*(1-.32f*work);
                flicker.Follow(Limit(flick+.49f*air+.33f*brush),17*speed,.58f,h);
                follow.Follow(Limit(.67f*flicker.angle+.34f*air+.19f*tilt),10.4f*speed,.62f,h);
                trailing.Follow(Limit(follow.angle-.29f*turn+.27f*b),6.5f*speed,.56f,h);
                breath.Follow(Limit(air-.62f*nod+.21f*a),8.8f*speed,.65f,h);
                bangs.Follow(Limit(flick+.76f*wind+.25f*air+.30f*brush),17,.69f,h);
                frontLeft.Follow(Limit(.73f*bangs.angle+.64f*wind+.24f*a+.44f*brush),10.5f*speed,.72f,h);
                frontRight.Follow(Limit(.73f*bangs.angle+.68f*wind+.22f*b),9.4f*speed,.74f,h);
                tipLeft.Follow(Limit(frontLeft.angle+.17f*b),7.35f*speed,.62f,h);
                tipRight.Follow(Limit(frontRight.angle+.18f*a),7.1f*speed,.65f,h);
                frontLift.Follow(Limit(-.67f*nod+.16f*b+.09f*tilt),10.3f,.75f,h);
            }
        }
    }
}
