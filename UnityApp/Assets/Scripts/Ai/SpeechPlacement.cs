using System;

namespace WhaleFocus.Ai
{
    internal static class SpeechPlacement
    {
        // Use canvas units. Leave room for the right sidebar and the top controls.
        internal static (float x,float y,float tail) Place(float width,float height,
            float vx,float vy,float w,float h)
        {
            float head=vx*width;
            float right=width-Math.Min(420,width*.265f);
            float half=w*.5f;
            float gap=Math.Min(112,height*.12f);
            // Reserve the full line width even for a one-character delta.
            float x=width*.5f+gap+248<=right ? head+gap+half : head-gap-half;
            x=Math.Max(half+10,Math.Min(right-half,x));
            float y=Math.Max(12,Math.Min(height-68-h,vy*height+12));
            return (x,y,Math.Max(12-half,Math.Min(half-12,head-x)));
        }

        internal static string Recent(string text,int lines)
        {
            for(int i=text.Length-1;i>=0;i--)
                if(text[i]=='\n' && --lines==0)return text.Substring(i+1);
            return text;
        }
    }
}
