namespace WhaleFocus
{
    // Angles in degrees. Eyes anticipate the head, then settle as it catches up.
    public struct CastRhythm
    {
        public float Yaw, Pitch, Roll, Eyes, Reach;
        static float Ease(float x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            return x*x*(3-2*x);
        }
        static float Hold(float t,float start,float rise,float end,float fall)
            => Ease((t-start)/rise)*(1-Ease((t-end)/fall));
        public static float Blink(float age)
            => Ease(age/.078f)*(1-Ease((age-.103f)/.145f));

        public static CastRhythm Sample(float seconds,int actor,float listening)
        {
            float t=seconds%(22.7f+actor*.43f);
            float turn=Hold(t,1.42f,.91f,3.50f,.84f);
            float down=Hold(t,10.6f,.82f,12.21f,1.14f);
            float tilt=Hold(t,16.82f,1.2f,18.7f,1.24f);
            float attend=Hold(listening,0,.32f,2.14f,.88f);
            float nod=Hold(listening,.35f,.27f,.65f,.43f);
            float idle=1-attend;
            return new CastRhythm {
                Yaw=idle*(-13*turn+6*down+3*tilt),
                Pitch=idle*(2*turn-8*down+1.5f*tilt)-4.5f*nod,
                Roll=idle*(3*turn-2*down-4*tilt)+3*attend,
                Eyes=idle*(-5*Hold(t,1.26f,.14f,3.31f,.17f)+3*Hold(t,10.43f,.17f,12,.18f)),
                Reach=idle*Hold(t,10.92f,.84f,12.46f,1.26f)
            };
        }
    }
}
