using UnityEngine;

namespace WhaleFocus
{
    // Geometry stays behind the frame. Only the drops on the glass use WindowRain.
    internal sealed class WindowWeather
    {
        const int Count=570;
        const float W=SceneFactory.WinW-.02f,H=SceneFactory.WinH-.025f;
        readonly Mesh flecks,veil;
        readonly Material bright,haze;
        readonly Texture2D soft,clouds;
        readonly MeshRenderer fall,sky;
        readonly Vector3[] points=new Vector3[Count*4];
        readonly Vector4[] seed=new Vector4[Count];
        float rain,snow,rainGoal,snowGoal,wind,flow,age,frame,drift;
        readonly Vector2[] veilUv=new Vector2[4];
        Color tint;
        bool storm;
        float stormTime;
        internal WindowWeather(Transform parent)
        {
            MeshRenderer Layer(string name,Mesh mesh,Material mat,float depth){
                var go=new GameObject(name);
                go.transform.SetParent(parent,false);
                go.transform.localPosition=Vector3.forward*(depth-SceneFactory.SkyDepth);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows=false;r.enabled=false;
                return r;
            }
            var shader=Shader.Find("Sprites/Default")??Shader.Find("UI/Default");
            if(shader){
                clouds=new Texture2D(256,96,TextureFormat.RGBA32,true){name="Window mist",wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp};
                for(int j=0;j<96;j++)for(int i=0;i<256;i++){
                    float x=i/256f,y=j/96f;
                    float Noise(float k)=>Mathf.Lerp(Mathf.PerlinNoise(k*x,k*y*.69f+4.7f),
                        Mathf.PerlinNoise(k*(x-1),k*y*.69f+4.7f),Mathf.SmoothStep(0,1,x));
                    float n=Noise(5)*.58f+Noise(13)*.29f+Noise(38)*.13f;
                    float a=Mathf.Clamp01(.48f+n*.55f+.15f*Mathf.Sin(y*Mathf.PI));
                    float value=.59f+.48f*n+.11f*y;
                    clouds.SetPixel(i,j,new Color(value,value,value,a));
                }
                clouds.Apply(true,true);
                haze=new Material(shader){name="Local cloud veil",mainTexture=clouds,renderQueue=3017,color=Color.clear};
                veil=WindowSky.QuadMesh(new Vector2(W+.29f,H+.15f),Color.white);
                sky=Layer("Mist outside",veil,haze,.11f);
            }
            var air=Shader.Find("WhaleFocus/Air");
            if(!air||!air.isSupported)return;
            soft=new Texture2D(32,32,TextureFormat.RGBA32,true){name="Soft flake",wrapMode=TextureWrapMode.Clamp};
            for(int j=0;j<32;j++)for(int i=0;i<32;i++){
                float x=(i-15.5f)/16,y=(j-15.5f)/16;
                soft.SetPixel(i,j,new Color(1,1,1,1-Mathf.SmoothStep(0,1,Mathf.Clamp01((x*x+y*y-.15f)*1.22f))));
            }
            soft.Apply(true,true);
            bright=new Material(air){name="Outdoor precipitation",mainTexture=soft,renderQueue=3022};
            flecks=new Mesh{name="Wind and precipitation"};flecks.MarkDynamic();
            var uv=new Vector2[points.Length];var colors=new Color32[points.Length];
            var indices=new int[6*Count];
            var random=new System.Random(1707);
            float Next()=>(float)random.NextDouble();
            for(int i=0;i<Count;i++){
                int p=i*4,k=i*6;
                seed[i]=new Vector4(Next(),Next(),Next(),Next());
                uv[p]=Vector2.zero;uv[p+1]=Vector2.right;uv[p+2]=Vector2.up;uv[p+3]=Vector2.one;
                Color c=new Color(.83f,.91f,1,.55f+.42f*Next());
                for(int j=0;j<4;j++)colors[p+j]=c;
                indices[k]=p;indices[k+1]=p+2;indices[k+2]=p+1;
                indices[k+3]=p+1;indices[k+4]=p+2;indices[k+5]=p+3;
            }
            flecks.vertices=points;flecks.uv=uv;flecks.colors32=colors;flecks.triangles=indices;
            flecks.bounds=new Bounds(Vector3.zero,new Vector3(W+.42f,H+.29f,.6f));
            fall=Layer("Rain and snow",flecks,bright,.035f);
        }
        internal void Set(float wet,float ice,float cloud,bool fog,bool night,float crosswind,bool thunder,bool instant)
        {
            rainGoal=wet;snowGoal=ice;flow=crosswind;storm=thunder;
            tint=night?new Color(.18f,.245f,.39f):new Color(.77f,.84f,.92f);
            tint.a=fog?.85f:Mathf.Clamp01(cloud*cloud*(night?.39f:.32f)+wet*.095f);
            if(instant){rain=wet;snow=ice;wind=flow;if(haze)haze.color=tint;}
            frame=1f/30;
            Tick(0);
        }
        internal void Tick(float dt)
        {
            dt=Mathf.Min(.1f,dt);
            wind=Mathf.MoveTowards(wind,flow,dt);
            if(sky){
                // A slow, low-contrast wash behind the cloud bank, no strobe.
                stormTime=storm?Mathf.Repeat(stormTime+dt,18f):0;
                float glow=storm?Mathf.Exp(-Mathf.Pow((stormTime-5f)*2.5f,2)):0;
                var target=Color.Lerp(tint,new Color(.72f,.80f,1,tint.a),.38f*glow);
                haze.color=Color.Lerp(haze.color,target,1-Mathf.Exp(-dt*2));
                sky.enabled=haze.color.a>.003f;
                drift=Mathf.Repeat(drift+dt*(.003f+wind*.014f),1);
                if(sky.enabled){
                    // Sprites/Default reads mesh UVs directly.
                    var offset=new Vector2(-drift,0);
                    veilUv[0]=offset;veilUv[1]=offset+Vector2.right;
                    veilUv[2]=offset+Vector2.up;veilUv[3]=offset+Vector2.one;
                    veil.uv=veilUv;
                }
            }
            if(!fall)return;
            rain=Mathf.MoveTowards(rain,rainGoal,dt*.8f);
            snow=Mathf.MoveTowards(snow,snowGoal,dt*.8f);
            fall.enabled=rain+snow>.005f;
            if(!fall.enabled)return;
            frame+=dt;
            if(frame<1f/30)return;
            age+=frame;
            bool flake=snow>rain;
            float intensity=flake?snow:rain;
            bright.SetFloat("_Intensity",flake?Mathf.Min(1.26f,intensity*2.3f):.35f*intensity);
            int count=Mathf.CeilToInt(Count*intensity);
            for(int i=0;i<Count;i++){
                int j=i*4;
                if(i>=count){points[j]=points[j+1]=points[j+2]=points[j+3]=Vector3.zero;continue;}
                var s=seed[i];
                float z=(1-s.z)*.20f;
                float speed=flake?.12f+.27f*s.z:2.1f+3*s.z;
                float lateral=wind*(flake?.28f:1.27f)+.035f;
                s.x=Mathf.Repeat(s.x+lateral*frame/W,1);
                s.y=Mathf.Repeat(s.y+speed*frame/H,1);seed[i]=s;
                float sway=flake?.045f*Mathf.Sin(age*(.7f+.7f*s.w)+i):0;
                float x=((s.x-.5f)*W+sway)*(1+z*.4f);
                float y=(.5f-s.y)*H*(1+z*.42f);
                float fade=Mathf.Clamp01(Mathf.Min(s.y,1-s.y)*20);
                var c=new Vector3(x,y,z);
                float r=(flake?.0036f+s.z*s.z*.009f:.0018f+.0013f*s.w)*fade;
                var u=Vector3.right*r;
                var v=flake?Vector3.up*r:new Vector3(-lateral/speed,1,0)*((.026f+.062f*s.z)*fade);
                points[j]=c-u-v;points[j+1]=c+u-v;points[j+2]=c-u+v;points[j+3]=c+u+v;
            }
            flecks.vertices=points;frame=0;
        }
        internal void Dispose()
        {
            foreach(var item in new Object[]{soft,clouds,bright,haze,flecks,veil})if(item)Object.Destroy(item);
        }
    }
}
