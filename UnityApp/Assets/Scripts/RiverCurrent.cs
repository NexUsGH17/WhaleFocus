using UnityEngine;
using static WhaleFocus.Waterfront;

namespace WhaleFocus
{
    // Both sky layers sample the same current. Its clock is independent of
    // time of day, weather refreshes, the focus timer and the frame limit.
    internal sealed class RiverCurrent
    {
        internal const float Period=128;
        static readonly int Motion=Shader.PropertyToID("_Current");
        readonly Texture2D waves;
        readonly Material day,night;
        float elapsed;

        internal RiverCurrent(Shader shader,Material daylight,Material evening)
        {
            waves=MakeWaves();
            day=daylight;night=evening;
            void Configure(Material material,int order,float afterDark)
            {
                material.shader=shader;
                material.renderQueue=order;
                material.SetTexture("_Waves",waves);
                material.SetVector("_River",new Vector4(Water,FirstLamp,LampStep,afterDark));
            }
            Configure(day,3005,0);
            Configure(night,3006,1);
        }

        internal void Advance(float dt,float breeze,float cloud)
        {
            float squall=Mathf.InverseLerp(.81f,2.85f,breeze);
            elapsed=Mathf.Repeat(elapsed+dt*(1+.64f*squall),Period);
            var motion=new Vector4(elapsed/Period,1+.6f*squall,1-.46f*cloud,0);
            day.SetVector(Motion,motion);
            night.SetVector(Motion,motion);
        }

        // Sum curved crests and their shadowed faces into a small seamless
        // height/slope texture once. Wrapping each splat avoids a seam at x=0.
        static Texture2D MakeWaves()
        {
            const int w=256,h=128;
            var field=new Vector2[w*h];
            var random=new System.Random(5726);
            float Unit()=>(float)random.NextDouble();
            for(int k=0;k<280;k++)
            {
                int cx=random.Next(w),cy=random.Next(h);
                float rx=6+18*Unit(),ry=1.65f+2.8f*Unit();
                float bend=(Unit()-.5f)*1.2f, tilt=Unit()-.5f;
                float amp=.36f+.55f*Unit();
                int width=Mathf.CeilToInt(rx),height=Mathf.CeilToInt(ry*2.1f);
                for(int x=-width;x<=width;x++){
                    float nx=x/rx,curve=nx*(tilt+bend*nx);
                    for(int y=-height;y<=height;y++){
                        float ny=y/ry+curve;
                        float falloff=1-nx*nx-ny*ny;
                        if(falloff<=0)continue;
                        int i=((cy+y)&(h-1))*w+((cx+x)&(w-1));
                        field[i]+=new Vector2(ny*3.4f,nx*3f)* (amp*falloff*falloff);
                    }
                }
            }
            var pixels=new Color32[field.Length];
            for(int i=0;i<pixels.Length;i++){
                Vector2 a=field[i];
                pixels[i]=new Color(.5f+.5f*a.x,.5f+.5f*a.y,0,1);
            }
            var map=new Texture2D(w,h,TextureFormat.RGBA32,true,true){
                name="River wave slopes",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear
            };
            map.SetPixels32(pixels);
            map.Apply(true,true);
            return map;
        }

        internal void Dispose()=>WindowSky.Release(waves);
    }
}
