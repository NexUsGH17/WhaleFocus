using System;

namespace WhaleFocus
{
    // Independent clocks prevent a half-finished reach on return from focus.
    internal sealed class CastGesture
    {
        internal struct Pose
        {
            public float yaw,pitch,roll,eyes,lids,smile,smirk,blush,hand,lean,look,shutter,attention;
        }
        // Time measured only while the desk is free. A carried cup comes down before release.
        internal struct BreakPose
        {
            public float grasp,lift,brush,sweep,stretch,fidget,glance,recline;
            public float sip=>Ease((lift-.86f)/.14f);
            public bool HandsBusy=>grasp+brush+stretch+fidget>0;
        }
        // 2 leads the stretch, 1 follows, 0 stays supported on the lap.
        internal static int StretchArm(string id,bool left)
        {
            bool leadLeft=id=="deepseek"||id=="kimi"||id=="qwen"||id=="claude";
            if(left==leadLeft)return 2;
            return id=="deepseek"||id=="gemini"?1:0;
        }
        float still,actionTime,attentionTime,returnAge;
        int sequence;
        bool doing,retractBrush;
        public BreakPose Rest {get;private set;}
        public void RestStep(float dt,bool idle,bool speaking)
        {
            float Pulse(float t,float a,float b,float c,float d)=>Hold(t,a,b,c,d);
            attentionTime=idle&&!speaking?attentionTime+dt:0;
            if(!doing){
                if(idle&&!speaking)still+=dt;
                else still=0;
                if(still>=15+sequence*7%13 && (!active || clock<wait)){
                    doing=true;actionTime=returnAge=still=0;
                }
            }
            var p=new BreakPose();
            if(doing){
                if(sequence%4==1&&(!idle||speaking))retractBrush=true;
                if(retractBrush){
                    // Keep the point reached along the fringe. Mirroring the clock
                    // alone would jump to the opposite end of the sweep.
                    actionTime=Math.Max(5.45f,Math.Max(actionTime,8-actionTime))+dt*2.15f;
                }else if(!idle || speaking || returnAge>0){
                    // Reverse on the same path, skipping only the stationary hold.
                    // Ease into the return and finish it even after a short reply.
                    float holdEnd=(sequence%4) switch {0=>4.46f,2=>5.2f,_=>6.4f};
                    actionTime=Math.Max(holdEnd,Math.Max(actionTime,8-actionTime));
                    returnAge+=dt;
                    // Clear the desk within one second even from full lift.
                    float speed=(sequence%4)==0?3.84f:2.26f;
                    actionTime+=dt*(.75f+(speed-.75f)*Ease(returnAge/.14f));
                }else actionTime+=dt;
                float t=actionTime;
                switch(sequence%4){
                    case 0:
                        p.grasp=Pulse(t,0,1.55f,6.45f,8);
                        p.lift=Pulse(t,1.72f,3.54f,4.46f,6.28f);
                        break;
                    case 1:
                        p.brush=Pulse(t,1,2.55f,5.45f,7);
                        p.sweep=retractBrush?(p.brush>0?Rest.sweep:0):Pulse(t,2.6f,4.25f,6,7);
                        break;
                    case 2:
                        p.stretch=Pulse(t,.5f,2.8f,5.2f,7.5f);
                        break;
                    default:p.fidget=Pulse(t,.5f,1.6f,6.4f,7.5f);break;
                }
                if(t>=8){doing=false;retractBrush=false;sequence++;}
            }
            float beat=attentionTime%23;
            p.glance=Pulse(beat,8,8.65f,10,10.84f);
            p.recline=Pulse(beat,10.9f,12.9f,15.6f,18);
            if(doing)p.glance=p.recline=0;
            // Ease out of the backrest when a gesture, conversation or turn starts.
            p.recline=Rest.recline+Math.Max(-dt*1.8f,Math.Min(dt*1.8f,p.recline-Rest.recline));
            Rest=p;
        }

        float clock,pat=10,wait,weight;
        int cycle;
        bool active;
        public void Stroke(){pat=0;}
        static float Ease(float t)=>t<=0?0:t>=1?1:t*t*(3-2*t);
        static float Hold(float t,float a,float b,float c,float d)
            =>Ease((t-a)/(b-a))*(1-Ease((t-c)/(d-c)));
        public Pose Tick(string id,float dt,bool idle,bool focused,bool speaking)
        {
            pat+=dt;
            bool eligible=id=="openai"?focused:idle;
            if(id=="glm" && speaking)eligible=false;
            if(!eligible){
                weight=Math.Max(0,weight-dt*(id=="deepseek"?1.32f:3.6f));
                if(weight<=0){clock=0;active=false;wait=0;}
            }else{
                if(!active){
                    active=true;clock=0;
                    wait=cycle==0?(id=="openai"?6f:3.6f):13f+(cycle*13%17);
                }
                weight=Math.Min(1,weight+dt*2);
                if(!doing)clock+=dt;
                if(clock>wait+9){cycle++;active=false;}
            }
            return At(id,clock-wait,pat,Ease(weight));
        }

        public static Pose At(string id,float t,float pet,float w)
        {
            Pose p=default;
            float H(float a,float b,float c,float d)=>w*Hold(t,a,b,c,d);
            switch(id){
                case "deepseek":
                    p.hand=H(0,1.82f,6.55f,8.55f);
                    p.attention=p.hand;
                    p.lean=H(.62f,2.12f,6.15f,7.96f);
                    p.roll=9*p.lean;p.pitch=-3*p.lean;p.smile=.84f*p.lean;
                    break;
                case "openai":
                    p.look=.76f*H(.22f,.85f,1.74f,2.28f);
                    p.eyes=H(0,.19f,1.55f,1.87f);
                    p.roll=-3*p.look;p.smile=H(.65f,1.18f,1.7f,2.61f);
                    p.pitch=-3*H(1.96f,2.26f,2.39f,2.95f);
                    break;
                case "claude":
                    float check=H(0,.68f,1.54f,2.26f);
                    p.blush=Hold(pet,0,.42f,1.8f,4.3f);
                    p.attention=Math.Max(check,p.blush);
                    p.lids=Hold(pet,0,.13f,.46f,.88f);
                    p.pitch=-6*check-6*p.blush;
                    p.eyes=-3*check+3*p.blush;
                    p.roll=-5*p.blush;p.smile=.86f*p.blush;
                    break;
                case "glm":
                    float dip=H(0,2.7f,3.45f,3.81f);
                    float wake=H(3.54f,3.88f,3.94f,4.56f);
                    p.attention=Math.Max(dip,wake);
                    p.lids=Math.Max(H(.18f,1.86f,3.42f,3.76f),H(4.22f,4.31f,4.38f,4.55f));
                    p.pitch=-16*dip+4*wake;p.roll=7*dip;p.lean=.55f*dip;
                    break;
                case "kimi":
                    p.smirk=H(.38f,.8f,1.98f,2.98f);
                    p.attention=H(0,.6f,2.08f,3.1f);
                    p.pitch=4*p.smirk;p.roll=-6*p.attention;p.lids=.29f*p.smirk;
                    break;
                case "qwen":
                    p.hand=H(0,1.65f,4.66f,6.18f);p.attention=p.hand;
                    p.lean=.78f*p.hand;p.smile=p.hand;p.roll=-4*p.hand;
                    p.pitch=-4*H(.4f,.83f,1.08f,1.72f);
                    break;
                case "gemini":
                    float muse=H(0,1,2.6f,3.1f);
                    float idea=H(2.65f,3.08f,3.25f,4.39f);
                    p.attention=Math.Max(muse,idea);
                    p.eyes=-5*muse+3*idea;p.yaw=-12*muse;
                    p.pitch=8*muse+5*idea;p.roll=8*muse-5*idea;
                    p.lids=.32f*muse;p.smile=H(2.86f,3.24f,4.53f,5.09f);
                    break;
                case "xai":
                    p.hand=H(.6f,1.62f,2.93f,3.77f);p.attention=H(0,.58f,3.16f,4.26f);
                    p.shutter=H(2.37f,2.44f,2.50f,2.70f);
                    p.roll=5*p.hand;p.yaw=8*H(3.05f,3.52f,4,4.75f);
                    p.smile=H(2.52f,2.93f,4,4.71f);
                    break;
            }
            return p;
        }
    }
}
