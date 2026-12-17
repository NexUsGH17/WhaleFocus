using UnityEngine;

namespace WhaleFocus
{
    // Equirectangular clear-sky layers share WindowSky's UVs with the cloud panoramas.
    internal static class ClearSky
    {
        const int W=2048,H=1024;
        internal static Texture2D Create(bool night)
        {
            var pixels=new Color32[W*H];
            Color horizon=night?new Color(.32f,.39f,.64f):new Color(.86f,.95f,1);
            Color zenith=night?new Color(.038f,.072f,.19f):new Color(.13f,.43f,.86f);
            for(int j=0;j<H;j++)
            {
                float t=Mathf.InverseLerp(.59f,.94f,(float)j/H);
                var c=Color.Lerp(horizon,zenith,1-Mathf.Pow(1-t,2.1f));
                for(int i=0;i<W;i++){
                    // A broad glow low in the east, smoothly periodic at the wrap.
                    float dx=Mathf.Abs(i-1170);
                    dx=Mathf.Min(dx,W-dx);
                    float a=Mathf.Max(0,1-dx/480);
                    pixels[j*W+i]=Color.Lerp(c,night?new Color(.55f,.47f,.69f):new Color(1,.94f,.80f),a*a*(1-t)*.28f);
                }
            }
            if(night)Stars(pixels);
            var tex=new Texture2D(W,H,TextureFormat.RGBA32,true){
                name=night?"Clear moonlit night":"Clear blue sky",wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);tex.Apply(true,true);
            return tex;
        }

        static void Stars(Color32[] pixels)
        {
            var random=new System.Random(1413);
            for(int n=0;n<1630;n++)
            {
                int x=random.Next(3,W-3),y=random.Next(635,H-3);
                float light=(float)random.NextDouble();
                Color star=n%5==0?new Color(1,.84f,.67f):new Color(.74f,.86f,1);
                int i=y*W+x;
                pixels[i]=Color.Lerp(pixels[i],star,.26f+.71f*light);
                if(light<.81f)continue;
                for(int d=1;d<3;d++)for(int s=-1;s<=1;s+=2){
                    pixels[i+s*d]=Color.Lerp(pixels[i+s*d],star,.40f/d);
                    pixels[i+s*d*W]=Color.Lerp(pixels[i+s*d*W],star,.42f/d);
                }
            }
            for(int v=-116;v<=116;v++)for(int u=-139;u<=139;u++)
            {
                float x=u/1.39f,r=Mathf.Sqrt(x*x+v*v);
                int i=(754+v)*W+1360+u;
                var c=Color.Lerp(pixels[i],new Color(.64f,.78f,1),Mathf.Exp(-r*r/2980)*.68f);
                float maria=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.71f,Mathf.PerlinNoise(x*.18f+9,v*.18f+8)));
                var moon=Color.Lerp(new Color(1,.986f,.88f),new Color(.70f,.80f,.93f),.72f*maria);
                pixels[i]=Color.Lerp(c,moon,Mathf.Clamp01(11.7f-r));
            }
        }
    }
}
