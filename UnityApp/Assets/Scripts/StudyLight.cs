using System;

namespace WhaleFocus
{
    // All spatial profiles are evaluated once when the model or texture is built.
    // Keeping these independent of the renderer makes the limits testable offline.
    internal static class StudyLight
    {
        static float Square(float x) => x*x;
        static float Falloff(float x, float y) => MathF.Exp(-Square(x)-Square(y));
        static float Smooth(float t)
        {
            t = MathF.Max(0,MathF.Min(1,t));
            return t*t*(3-2*t);
        }

        // Coordinates in eye spacings relative to the midpoint of the eyes.
        // Only occlusion follows the head. Directional light still comes from the room.
        internal static (float r,float g,float b) Face(float x,float y,float depth)
        {
            float side = MathF.Abs(x);
            float front = Smooth((depth+.62f)/.45f);
            float brow = Smooth((y+.16f+.10f*side)/.52f);
            float socket = Falloff((side-.49f)/.34f,(y-.018f)/.15f);
            float temple = Smooth((side-.62f)/.52f);
            float jaw = Smooth((-y-.64f)/.43f);
            float underNose = Falloff(x/.145f,(y+.43f)/.072f);
            float occlusion = front * MathF.Min(.285f,
                .164f*brow+.062f*socket+.099f*temple+.138f*jaw+.075f*underNose);
            return (1-.81f*occlusion,1-occlusion,1-.52f*occlusion);
        }

        // View-space lobe for combed hair, with broken highlights along the locks.
        internal static (float r,float g,float b) Hair(float x,float y)
        {
            float r2=x*x+y*y;
            float line = y-.31f+.21f*x+.14f*x*x+.026f*MathF.Sin(12*x);
            float fibre = .76f+.14f*MathF.Sin(44*x+5*y)+.10f*MathF.Cos(76*x-8*y);
            float gloss = fibre * Smooth((1-r2)*1.65f) *
                (.72f*MathF.Exp(-Square(line/.084f))+.28f*MathF.Exp(-Square(line/.23f)));
            float lamp = Falloff((x+.84f)/.23f,(y-.36f)/.38f);
            float sky = Falloff((x-.89f)/.26f,(y-.21f)/.56f);
            return (.185f*gloss+.302f*lamp+.102f*sky,
                    .202f*gloss+.192f*lamp+.172f*sky,
                    .292f*gloss+.107f*lamp+.343f*sky);
        }

        // Relative strength of the two soft reflections in the polished walnut.
        internal static (float amber,float blue) Bounce(float x,float z)
        {
            float near = Falloff((x+1.51f)/.31f,(z-1.04f)/.39f);
            float far = Falloff((x+1.62f)/.35f,(z-2.13f)/.38f);
            float window = Falloff((x+1.08f)/.23f,(z-1.32f)/.82f);
            return (near+.80f*far,window);
        }

        internal static float Drop(float x,float y,bool trail)
        {
            if(trail) return MathF.Exp(-6*x*x)*Smooth((1-y)*.5f);
            float edge = MathF.Sqrt(x*x+y*y);
            float rim = MathF.Exp(-Square((edge-.70f)/.14f))*(.22f-.17f*y);
            float sparkle = Falloff((x+.28f)/.24f,(y-.33f)/.23f);
            return MathF.Min(1,rim+sparkle+.105f*Smooth((.75f-edge)*2));
        }

        internal static (float progress,float offset,float fade) Slide(float t,float seed)
        {
            float wave=2*MathF.PI*(t*4+seed);
            // Derivative stays positive, even at the slowest point of the slide.
            float travel=t+.033f*(MathF.Sin(wave)-MathF.Sin(2*MathF.PI*seed));
            return (travel,.006f*MathF.Sin(wave*.5f),Smooth(MathF.Min(t,1-t)*18));
        }

        // Reflected fill for the single, textured Cast material. The real desk
        // and window lights still supply all directional shading.
        internal static (float r,float g,float b) Portrait(float sun,float wet,float work,bool pale)
        {
            float night=1-Smooth(sun/.9f);
            // Cool daylight comes from behind the desk. Keep the face legible against the river.
            float fill=(.134f+.006f*night)*(pale?.84f-.12f*night:1f);
            float sky=wet*(.5f+.5f*night);
            return (fill*(1-.15f*sky),fill*(.88f+.055f*work),
                fill*(1.08f+.15f*sky+.12f*work));
        }

        internal static float Rain(int? code) => code switch
        {
            51 or 53 or 55 or 56 or 57 => .28f,
            61 or 66 or 80 => .50f,
            63 or 67 or 81 or 95 => .76f,
            65 or 82 or 96 or 99 => 1f,
            _ => 0f
        };
    }
}
