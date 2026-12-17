namespace WhaleFocus
{
    // Camera coordinates in metres. Preserve imported dimensions and desk IK.
    internal static class PortraitFrame
    {
        internal const float X=-2.125f, Y=1.365f, Z=-.020f;
        internal const float Pitch=11.15f, Yaw=31.7f, Fov=45f;
        internal static float Narrow(float aspect) =>
            System.Math.Max(0f,System.Math.Min(1f,(16f/9f-aspect)/(4f/9f)));
        internal static float ViewYaw(float aspect)=>Yaw+5.8f*Narrow(aspect);
        internal static float Height(float aspect,int mode)
        {
            float fov=mode==1?49f:mode==2?42.5f:Fov;
            return System.MathF.Tan(fov*System.MathF.PI/360f)*(1+.31f*Narrow(aspect));
        }
    }
}
