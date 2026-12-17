namespace WhaleFocus
{
    // Shared reversible timeline. Its phase survives a pause or a new task mid-turn.
    internal sealed class FocusMotion
    {
        internal const float SeatedScale=.90f, SeatHeight=.43f;
        internal const float SeatLift=SeatHeight*(1f-SeatedScale);
        internal const float FocusX=-1.30f, FocusZ=1.56f;
        float phase, speed;
        public float Phase => phase;
        public static float Ease(float x,float a,float b)
        {
            float u=(x-a)/(b-a);
            return u<=0?0:u>=1?1:u*u*(3-2*u);
        }
        public float Gaze => Ease(phase,0f,.43f);
        public float Turn => Ease(phase,.055f,.84f);
        public float Roll => Ease(phase,.19f,.91f);
        public float Arms => Ease(phase,.20f,1f);
        public void Snap(bool focus){phase=focus?1:0;speed=0;}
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

        // Metres from the seated pelvis. Keep each hand on its own thigh.
        internal static (float side,float height,float depth,float inward,float pitch) Lap(string id,bool left)
        {
            // The apron rises above the thighs. Lay the left hand loosely over the
            // right with enough clearance to lift it first for a gesture.
            if(id=="deepseek")return left ? (.079f,.233f,.262f,3f,18f) : (.123f,.209f,.231f,2.39f,20f);
            float height=id switch {
                "gemini"=>left?.138f:.091f,"kimi"=>left?.167f:.151f,"openai"=>left?.157f:.159f,
                "xai"=>left?.149f:.152f,"qwen"=>left?.169f:.171f,
                "glm"=>left?.166f:.165f,_=>.161f
            };
            float angle=id switch{"openai"=>5f,"qwen"=>5f,"kimi"=>left?9f:5f,"xai"=>6f,_=>9f};
            return (left?.143f:.14f,height,left?.176f:.18f,left?.73f:.68f,angle);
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
            float lead=mouse?0f:.025f;
            travel=Ease(t,.26f-lead,.93f-lead);
            height=Ease(t,.035f-lead,.48f-lead);
            clearance=(mouse?.038f:.045f)*Ease(t,.15f,.51f)*(1-Ease(t,.65f,1f));
        }
    }
}
