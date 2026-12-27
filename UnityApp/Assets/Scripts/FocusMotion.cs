namespace WhaleFocus
{
    // The hands and gaze sample one clock. Extra reading time is inserted only
    // between releases, never while a key is down or a wrist is in flight.
    internal sealed class DeskPhrase
    {
        internal const float Period=10.2f;
        internal float Time { get; private set; }
        internal float Activity { get; private set; }
        internal float Rest { get; private set; }
        int gap,cycle;
        float wait;
        static float Ramp(float t,float a,float b)=>FocusMotion.Ease(t,a,b);
        internal float Keys => Ramp(Time,.60f,1.38f)-Ramp(Time,7.48f,8.32f);
        internal float LookDown => (Ramp(Time,.76f,.93f)-Ramp(Time,1.54f,1.85f)
                               +Ramp(Time,5.52f,5.68f)-Ramp(Time,6.08f,6.34f))*(1-Rest);
        internal float Scan => Ramp(Time,2.18f,2.65f)-Ramp(Time,3.42f,3.58f)
                            -Ramp(Time,7.82f,8.43f)+Ramp(Time,9.56f,10.08f);
        internal void Step(float dt,int actor,bool seated,bool typing)
        {
            if(dt<=0)return;
            if(!seated){
                Time=Activity=Rest=wait=0;
                gap=0;
                return;
            }
            bool run=typing && wait<=0;
            Activity=System.Math.Max(0,System.Math.Min(1,Activity+(run?6f:-9f)*dt));
            Rest=System.Math.Max(0,System.Math.Min(1,Rest+(run?-2f:1.4f)*dt));
            if(!typing)return;
            if(wait>0){
                wait-=dt;
                if(wait>=0)return;
                dt=-wait;
                wait=0;
            }
            int variation=actor*11+cycle*13+gap*7;
            float speed=.91f+.023f*(variation%9);
            float until=gap==0?3.40f:gap==1?6.51f:gap==2?8.74f:Period;
            Time+=dt*speed;
            if(Time<until)return;
            if(gap==3){
                Time-=Period;
                cycle=(cycle+1)%119;
                gap=0;
                return;
            }
            float dwell=gap==0?.36f+.47f*(variation%7):gap==1?.22f+.32f*(variation%5):1.18f+.53f*(variation%9);
            wait=dwell-(Time-until)/speed;
            Time=until;
            gap++;
        }
    }

    // Shared reversible timeline. Its phase survives a pause or a new task mid-turn.
    internal sealed class FocusMotion
    {
        internal const float SeatedScale=.90f, SeatHeight=.43f;
        internal const float SeatLift=SeatHeight*(1f-SeatedScale);
        internal const float FocusX=-1.30f, FocusZ=1.56f;
        float phase, speed, grace;
        // A short pause rests the fingers in place. Never retain this state across
        // a restore, a phase change, a stop, or an interrupted approach.
        internal bool HoldDesk(float dt,bool running,bool paused){
            if(running)grace=phase>=.9999f?16f:0;
            else grace=paused?System.Math.Max(0,grace-dt):0;
            return !running && grace>0;
        }
        public float Phase => phase;
        public static float Ease(float x,float a,float b)
        {
            float u=(x-a)/(b-a);
            return u<=0?0:u>=1?1:u*u*(3-2*u);
        }
        public float Gaze => Ease(phase,0f,.43f);
        public float Turn => Ease(phase,.055f,.84f);
        public float Roll => Ease(phase,.19f,.91f);
        public float Arms => Ease(phase,.255f,1f);
        public float Gather => Ease(phase,.035f,.37f)*(1-Ease(phase,.46f,.95f));
        public void Snap(bool focus){phase=focus?1:0;speed=grace=0;}
        public void Advance(float dt,float duration,bool focus)
        {
            if(dt<=0)return;
            float goal=focus?1f:-1f;
            float ramp=dt/.115f;
            float next=speed+System.Math.Max(-ramp,System.Math.Min(ramp,goal-speed));
            float change=System.Math.Abs(next-speed)*.115f;
            phase+=(next*dt+(speed-next)*.5f*change)/System.Math.Max(.1f,duration);
            speed=next;
            if(phase>=1){phase=1;speed=0;}
            if(phase<=0){phase=0;speed=0;}
        }
        // Start protracting before the elbow hits its limit. Long arms stay relaxed.
        public static float Shoulder(float excess,float progress) =>
            .18f*Ease(excess,-.032f,.012f)*Ease(progress,.30f,.86f);

        internal static float CounterLean(float work,float lean) =>
            .5f*lean*Ease(work,.17f,.96f);

        // Small, asymmetric changes in weight without lifting off the thighs.
        internal static (float slide,float turn,float roll,float curl) Settle(bool left,float shift,float breath,float work,float gesture)
        {
            float rest=(1-Ease(work,0,.38f))*(1-gesture);
            float move=(left?shift:-shift)*.7f+breath*.3f;
            return (rest*move*.004f,rest*move*.045f,
                rest*(left?1:-1)*(7f+move*2f),rest*(1f+.14f*move));
        }

        // Shoulder contour of the seated whale in bind space. Drop the
        // outside of the ruffle gradually from the collar. The front bow,
        // jaw, loose hair and back of the bodice remain at their own height.
        internal static float WhaleShoulderDrop(float x,float y,float z)
        {
            x=System.Math.Abs(x);
            if(x>.18f || y<.956f || y>1.175f || z<-.067f || z>.122f)return 0;
            float outer=Ease(x,.034f,.132f);
            float seam=Ease(z,-.067f,-.031f)*(1-Ease(z,.070f,.114f));
            float height=Ease(y,.956f,1.093f)*(1-Ease(y,1.141f,1.173f));
            float collar=Ease(y,1.104f,1.136f)*(1-Ease(y,1.142f,1.159f))
                *(1-Ease(z,.062f,.079f));
            return seam*(1-Ease(x,.142f,.180f))*(.006f*collar*(1-outer)+.012f*outer*height);
        }

        // Distance from the shoulder socket to the first ring of fabric, in metres.
        internal const float WhaleBand=.037f;
        internal static float WhaleSleeveScale(float reach,float length) =>
            (reach-WhaleBand)/(length-WhaleBand);

        internal static float WhaleClavicle(float work) =>
            -.156f+.148f*Ease(work,.10f,.65f);

        // Metres from the seated pelvis. Keep each hand on its own thigh.
        internal static (float side,float height,float depth,float inward,float pitch) Lap(string id,bool left)
        {
            // The apron rises above the thighs. Lay the left hand loosely over the
            // right with enough clearance to lift it first for a gesture.
            if(id=="deepseek")return left ? (.079f,.233f,.262f,3f,18f) : (.123f,.209f,.231f,2.39f,20f);
            // Keep the wide wrist cuffs outside the two hip knots on the
            // seated dragon. The keyboard solver still owns the typing pose.
            if(id=="openai")return left ? (.174f,.157f,.196f,.82f,5f) : (.17f,.159f,.199f,.77f,5f);
            // The left hand lifts first on approach to the keyboard.
            if(id=="claude")return left ? (.057f,.192f,.191f,2f,14f) : (.065f,.154f,.192f,2f,16f);
            if(id=="kimi")return left ? (.137f,.176f,.202f,.925f,6f) : (.139f,.168f,.196f,.89f,9f);
            float height=id switch {
                "gemini"=>left?.138f:.091f,
                "xai"=>left?.149f:.152f,"qwen"=>left?.169f:.171f,
                "glm"=>left?.166f:.165f,_=>.161f
            };
            float angle=id switch{"qwen"=>5f,"xai"=>6f,_=>9f};
            return (left?.143f:.14f,height,left?.176f:.18f,left?.73f:.68f,angle);
        }

        // The scans contain no Neck weights. Split only the contribution from
        // Head into chest, flexible throat and skull. Coordinates are in the
        // upright pose, before draping the skirt and hair against the chair.
        internal static (float hold,float neck) Collar(string id,float x,float y,float z)
        {
            x=System.Math.Abs(x);
            // Top of the garment, underside of the chin and depth where the
            // chin projects over the collar. The two overlap on several scans.
            (float rim,float chin,float depth)=id switch{
                "deepseek"=>(1.139f,1.147f,.080f),
                "openai"=>(1.147f,1.163f,.053f),
                "claude"=>(1.179f,1.204f,.071f),
                "glm"=>(1.152f,1.167f,.056f),
                "kimi"=>(1.160f,1.175f,.056f),
                "qwen"=>(1.173f,1.184f,.065f),
                "gemini"=>(1.111f,1.154f,.050f),
                "xai"=>(1.087f,1.105f,.041f),
                _=>throw new System.ArgumentException("Unknown cast member")
            };
            if(y>chin+.115f)return (0,0);

            float front=Ease(z,depth-.010f,depth+.012f);
            float jaw=front*Ease(y,chin-.006f,chin+.002f);
            float throat=Ease(y,rim,chin+.012f);
            float skull=Ease(y,chin+.002f,chin+.035f);
            float side=Ease(x,.044f,.101f);
            float outside=Ease(y,System.Math.Max(rim-.028f,1.106f),chin+.049f);
            // The standing red collar wraps up behind Grok's pointed ears.
            if(id=="xai")outside=Ease(y,chin+.011f,chin+.091f);
            float head=System.Math.Max(jaw*(1-side),skull*(1-side)+outside*side);
            float neckShare=.65f*throat*(1-side);
            if(id=="claude"){
                // The standing frill and the throat overlap vertically. The
                // inner surface bends gradually up to the jaw, the outer lip
                // stays with the brooch. Units here are bind-space metres.
                float radius2=x*x+(z-.009f)*(z-.009f)*.78f;
                float inside=1-Ease(radius2,.031f*.031f,.044f*.044f);
                float band=(1-side)*(1-Ease(y,1.220f,1.239f));
                float top=Ease(y,1.205f,1.236f);
                float underJaw=Ease(z,.026f,.076f)*Ease(y,1.205f,1.212f);
                float followHead=System.Math.Max(jaw,System.Math.Max(underJaw,top*inside));
                head+=band*(followHead-head);
                float bend=Ease(y,1.192f,1.229f)*inside;
                neckShare=(.024f*throat+.87f*bend)*(1-side);
            }

            // Let the pendant and sidelocks travel with the temple, then
            // ease out along the length instead of kinking at the collar.
            float locks=Ease(x,.065f,.085f)*Ease(z,.024f,.057f)*(1-Ease(x,.100f,.113f));
            float follow=Ease(y,chin-.119f,chin+.043f);
            if(id=="xai")locks*=Ease(z,.029f,.059f);
            head=System.Math.Max(head,locks*follow);
            if(id=="claude" || id=="glm"){
                float pendant=Ease(x,.094f,.127f)*Ease(y,id=="glm"?1.137f:1.135f,rim+.026f);
                head=System.Math.Max(head,pendant);
            }

            // The two long locks beside the jaw end in very thin hooks.
            // A horizontal cutoff through either hook stretches its point
            // towards the throat. Carry the same falloff through the tip.
            if(id=="deepseek" || id=="glm"){
                float hook=Ease(x,.034f,.047f)*Ease(z,.041f,.070f)
                    *(1-Ease(x,.103f,.117f))*Ease(y,1.086f,1.123f);
                float sweep=id=="deepseek"?Ease(y,1.087f,1.205f):Ease(y,1.116f,1.232f);
                head+=hook*(sweep-head);
                neckShare*=1-hook;
            }

            // Keep long hair on the back mobile. Its spring motion is layered
            // on top. Fade the head turn out before the lower locks and skirt.
            float back=Ease(-z,.061f,.112f);
            float trail=Ease(y,.76f,chin+.028f);
            head+=back*(trail-head);
            neckShare*=1-back;
            if(id=="xai"){
                // The red cape rises behind both ears, higher than the jaw.
                // Leave room for the cheek and the two curls in front of it.
                float cape=(1-Ease(x,.138f,.165f))*(1-Ease(y,1.166f,1.202f))
                    *(1-Ease(z,-.026f,.017f));
                float wing=Ease(x,.053f,.085f)*(1-Ease(x,.137f,.165f))
                    *(1-Ease(z,.017f,.042f))*(1-Ease(y,1.140f,1.170f));
                float free=1-System.Math.Max(cape,wing);
                head*=free;
                neckShare*=free;
            }
            return (1-head,neckShare);
        }

        // A standing skirt rotates onto the legs with the thighs. Soften only
        // the excess front volume above the seated knees, preserving folds.
        internal static float Drape(float x,float y,float z,float thigh)
        {
            float excess=z-.072f;
            if(excess<=0||thigh<=0||y>.67f)return z;
            float mask=Ease(thigh,.15f,.94f)*(1-Ease(System.Math.Abs(x),.18f,.32f));
            return z-mask*excess*excess/(excess+.040f);
        }

        public static void Wrist(float t,bool mouse,out float travel,out float height,out float clearance)
        {
            float lead=mouse?0f:.052f;
            travel=Ease(t,.26f-lead,.93f-lead);
            height=Ease(t,mouse?.045f:.008f,.48f-lead);
            clearance=(mouse?.038f:.045f)*Ease(t,.15f,.51f)*(1-Ease(t,.65f,1f));
        }
    }
}
