using System;

namespace WhaleFocus
{
    // Deterministic sampling shared by the room renderer and the offline tests.
    internal static class EveningSurfaces
    {
        static float Frac(float x) => x - MathF.Floor(x);
        static float Bell(float x) => MathF.Exp(-x*x);

        // Map each water texel to one above the bank. Use the very same
        // lamp spacing and origin for the light paths and the promenade.
        internal static void River(Action<int,int,int,int,float,float> put,
            int width,int height,int bankHeight,int lampStep,int firstLamp)
        {
            var random=new Random(948);
            float Unit()=>(float)random.NextDouble();
            for(int d=0;d<height;d++)
            {
                float v=(float)d/height;
                int dx=0,dy=0;
                float sparkle=0;
                for(int x=0;x<width;x++)
                {
                    if(x==0||random.Next(5+(int)(v*7))==0)
                    {
                        dx=(int)((Unit()-.5f)*(5+v*66));
                        dy=(int)((Unit()-.5f)*(6+v*108));
                        sparkle=Unit();
                    }
                    int u=Math.Clamp(x+dx,0,width-1);
                    int y=Math.Clamp((int)(d*1.32f)+dy,0,bankHeight-1);
                    int lamp=(u-firstLamp+lampStep/2)/lampStep;
                    int dist=Math.Abs(u-firstLamp-lamp*lampStep);
                    float reach=.74f+.19f*MathF.Cos(lamp*2.42f);
                    float glint=Math.Max(0,1-dist/(5+20*v))*sparkle*Math.Max(0,reach-v);
                    put(x,d,u,y,sparkle,glint);
                }
            }
        }

        internal static (float r,float g,float b) Floor(float x,float z)
        {
            float row=MathF.Floor(z*5);
            float along=Frac(.55f*x+.382f*row);
            float edge=MathF.Min(Frac(z*5),1-Frac(z*5));
            float seam=edge<.026f || along<.003f || along>.997f ? .55f : 1;
            float wood=.91f+.084f*MathF.Sin(27*row+MathF.Floor(.55f*x+.382f*row))
                +.031f*MathF.Sin(178*z+.71f*MathF.Sin(x*3+row));
            float shade=1-.67f*Bell((z-2.61f)/.31f)*MathF.Min(1,MathF.Max(0,(1.02f-MathF.Abs(x-1.93f))*6));
            float w=wood*seam*shade;
            float window=x+.46f*(3.10f-z);
            float cool=Bell((window-1.63f)/1.73f)*Bell((z-2.08f)/1.57f)*(1-.72f*Bell((window-1.43f)/.087f));
            float warm=Bell((x-2.21f)/.26f)*Bell((z-2.25f)/.48f);
            return (w*(.205f+.034f*cool+.23f*warm),w*(.137f+.085f*cool+.088f*warm),
                    w*(.144f+.216f*cool+.034f*warm));
        }
    }
}
