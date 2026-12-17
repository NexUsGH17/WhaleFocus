using UnityEngine;
using static WhaleFocus.Waterfront;

namespace WhaleFocus
{
    // Keep the waterline, promenade and foundations in one coordinate system.
    // On supported hardware a single fixed quad carries the bank and water.
    // Keep the mesh animation for players without the custom shader.
    internal sealed class HarborView
    {
        const float Span=10f, Scale=Span/Width, Edge=.80f, Depth=1.32f;
        const int Rows=42, Cols=96;
        Vector2[] texcoords;
        readonly RiverCurrent current;
        readonly Mesh surface,ledges;
        readonly MeshRenderer sun,moon,frost;
        readonly Material daylight,evening,snow;
        float night,dusk,cloud,ice,breeze;
        float nightGoal,duskGoal,cloudGoal,iceGoal,speed;
        float phase,timer,wet,wetGoal,fallTime;
        const int Rings=300;
        Material splash;
        Mesh ripples;
        MeshRenderer spray;
        Vector3[] circles;
        Color32[] foam;

        internal HarborView(Transform parent)
        {
            var shader=Shader.Find("Sprites/Default")??Shader.Find("UI/Default");
            if(!shader)return;
            var painting=new Waterfront();
            var waterShader=Resources.Load<Shader>("RiverCurrent");
            bool animated=waterShader && waterShader.isSupported;
            surface=animated ? WindowSky.QuadMesh(new Vector2(Span,Scale*Height),Color.white) : RiverMesh();
            float middle=animated ? Scale*(Height*.5f-Water) : 0;
            ledges=WindowSky.QuadMesh(new Vector2(Span,Scale*(Height-Water)),Color.white);
            MeshRenderer Layer(string name,Mesh mesh,int order,Texture2D texture,float height)
            {
                var obj=new GameObject(name);
                obj.transform.SetParent(parent,false);
                obj.transform.localPosition=new Vector3(2.6f-SceneFactory.WinX,Edge-SceneFactory.WinY+height,Depth-SceneFactory.SkyDepth);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=obj.AddComponent<MeshRenderer>();
                r.sharedMaterial=new Material(shader){name=name,mainTexture=texture,renderQueue=order};
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows=false;
                return r;
            }
            sun=Layer("Riverfront",surface,3005,painting.Bake(false),middle);
            moon=Layer("Riverfront lights",surface,3006,painting.Bake(true),middle);
            frost=Layer("Snow on rooftops",ledges,3007,painting.Bake(false,true),Scale*(Height-Water)*.5f);
            daylight=sun.sharedMaterial;evening=moon.sharedMaterial;snow=frost.sharedMaterial;
            if(animated)current=new RiverCurrent(waterShader,daylight,evening);
        }

        Mesh RiverMesh()
        {
            var mesh=new Mesh{name="Continuous bank and river"};
            mesh.MarkDynamic();
            texcoords=new Vector2[(Rows+2)*(Cols+1)];
            var p=new Vector3[texcoords.Length];
            var colors=new Color32[p.Length];
            var index=new int[6*(Rows+1)*Cols];
            int k=0;
            for(int j=0;j<=Rows+1;j++)
            for(int i=0;i<=Cols;i++)
            {
                int n=j*(Cols+1)+i;
                float u=(float)i/Cols;
                float y=j>Rows?Height:Water*(float)j/Rows;
                p[n]=new Vector3((u-.5f)*Span,(y-Water)*Scale,0);
                colors[n]=Color.white;
                texcoords[n]=new Vector2(u,y/Height);
                if(j>Rows||i==Cols)continue;
                index[k++]=n;index[k++]=n+Cols+1;index[k++]=n+1;
                index[k++]=n+1;index[k++]=n+Cols+1;index[k++]=n+Cols+2;
            }
            mesh.vertices=p;mesh.uv=texcoords;mesh.colors32=colors;mesh.triangles=index;
            return mesh;
        }

        internal void Set(float hour,float cover,float flakes,float wind,float rain,bool instant)
        {
            nightGoal=Mathf.InverseLerp(7.6f,5.3f,hour)+Mathf.InverseLerp(16.2f,18.5f,hour);
            duskGoal=Mathf.Clamp01(1.45f-Mathf.Min(Mathf.Abs(hour-6.5f),Mathf.Abs(hour-17f))*.86f)*(1-cover);
            if(rain>0&&!spray&&sun)RainOnWater();
            wetGoal=rain;
            if(instant)wet=rain;
            cloudGoal=cover;iceGoal=flakes;speed=.42f+wind*.39f+rain*.87f;
            if(instant){night=nightGoal;dusk=duskGoal;cloud=cover;ice=flakes;breeze=speed;}
            Paint();
        }

        void Paint()
        {
            if(!sun)return;
            sun.enabled=night<1;moon.enabled=night>0;frost.enabled=ice>0;
            daylight.color=Color.Lerp(Color.white,new Color(.69f,.77f,.86f),cloud)
                *Color.Lerp(Color.white,new Color(1,.61f,.64f),dusk);
            evening.color=new Color(1-.12f*cloud,1-.10f*cloud,1-.08f*cloud,night);
            snow.color=Color.Lerp(new Color(.98f,.99f,1,ice),new Color(.49f,.62f,.84f,ice*.86f),night);
        }

        internal void Tick(float dt)
        {
            if(!sun)return;
            if(night!=nightGoal||dusk!=duskGoal||cloud!=cloudGoal||ice!=iceGoal)
            {
                float step=dt/WindowSky.FadeSeconds;
                night=Mathf.MoveTowards(night,nightGoal,step);
                dusk=Mathf.MoveTowards(dusk,duskGoal,step);
                cloud=Mathf.MoveTowards(cloud,cloudGoal,step);
                ice=Mathf.MoveTowards(ice,iceGoal,dt*.55f);
                Paint();
            }
            breeze=Mathf.MoveTowards(breeze,speed,dt);
            current?.Advance(dt,breeze,cloud);
            if(current!=null&&!spray)return;
            timer+=dt;
            if(timer<1f/24)return;
            if(spray)Scatter(timer);
            if(current!=null){timer=0;return;}
            phase=Mathf.Repeat(phase+breeze*timer,Mathf.PI*200);
            timer=0;
            if(!sun.isVisible&&!moon.isVisible)return;
            for(int j=1;j<Rows;j++){
                float v=(float)j/Rows,t=phase+j*1.78f;
                float strength=Mathf.Min(1,(1-v)*7)*(.47f+.45f*(1-v));
                for(int i=1;i<Cols;i++){
                    float angle=i*.85f+t;
                    float shift=Mathf.Sin(angle)*3.5f+Mathf.Sin(i*.51f+j*.83f-phase*1.47f)*2;
                    texcoords[j*(Cols+1)+i]=new Vector2((float)i/Cols+strength*shift/Width,
                        (Water*v+strength*1.2f*Mathf.Cos(angle))/Height);
                }
            }
            surface.uv=texcoords;
        }

        // Sparse, short lived rings on the river. The bank is y=0 in
        // surface space, so none can land on masonry, sky or window frame.
        void RainOnWater()
        {
            var shader=Shader.Find("WhaleFocus/Air");
            if(!shader||!shader.isSupported)return;
            var mask=new Texture2D(48,24,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<24;y++)for(int x=0;x<48;x++){
                float dx=(x-23.5f)/20,dy=(y-11.5f)/9;
                float a=Mathf.Clamp01(1-Mathf.Abs(dx*dx+dy*dy-1)*3);
                mask.SetPixel(x,y,new Color(.83f,.92f,1,a));
            }
            mask.Apply(true,true);
            splash=new Material(shader){mainTexture=mask,renderQueue=3009};
            var go=new GameObject("Rain on water");
            go.transform.SetParent(sun.transform,false);
            // The splash coordinates use the waterline as their local origin.
            if(current!=null)go.transform.localPosition=Vector3.up*(Scale*(Water-Height*.5f));
            spray=go.AddComponent<MeshRenderer>();spray.sharedMaterial=splash;
            spray.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            spray.receiveShadows=false;
            ripples=new Mesh{name="Raindrop rings"};ripples.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=ripples;
            circles=new Vector3[Rings*4];foam=new Color32[Rings*4];
            var uv=new Vector2[circles.Length];var index=new int[Rings*6];
            for(int i=0;i<Rings;i++){
                int s=i*4,k=i*6;
                uv[s]=Vector2.zero;uv[s+1]=Vector2.right;uv[s+2]=Vector2.up;uv[s+3]=Vector2.one;
                index[k]=s;index[k+1]=s+2;index[k+2]=s+1;
                index[k+3]=s+1;index[k+4]=s+2;index[k+5]=s+3;
            }
            ripples.vertices=circles;ripples.uv=uv;ripples.triangles=index;
            ripples.bounds=new Bounds(new Vector3(0,-Water*Scale*.5f,0),new Vector3(Span+.25f,Water*Scale+.1f,.02f));
        }

        void Scatter(float dt)
        {
            wet=Mathf.MoveTowards(wet,wetGoal,dt);
            spray.enabled=wet>0;
            if(!spray.enabled)return;
            fallTime=Mathf.Repeat(fallTime+dt*1.72f,100);
            splash.SetFloat("_Intensity",wet*Mathf.Lerp(.55f,.34f,night));
            for(int i=0;i<Rings;i++)
            {
                float t=fallTime+i*.618f,cycle=Mathf.Floor(t),age=t-cycle;
                float x=(Mathf.Repeat(i*.3531f+cycle*.731f,1)-.5f)*Span;
                float v=Mathf.Repeat(i*.2178f+cycle*.463f,1);
                float width=(.007f+.038f*age)*(.47f+v);
                var row=new Vector3(x,-.018f-v*Water*Scale*.91f,0);
                var u=Vector3.right*width;var h=Vector3.up*(width*.21f);
                int k=i*4;
                circles[k]=row-u-h;circles[k+1]=row+u-h;
                circles[k+2]=row-u+h;circles[k+3]=row+u+h;
                var tint=new Color32(255,255,255,(byte)(220*(1-age)));
                foam[k]=foam[k+1]=foam[k+2]=foam[k+3]=tint;
            }
            ripples.vertices=circles;ripples.colors32=foam;
        }

        internal void Dispose()
        {
            current?.Dispose();
            if(splash){WindowSky.Release(splash.mainTexture);WindowSky.Release(splash);WindowSky.Release(ripples);}
            foreach(var mat in new[]{daylight,evening,snow})
                if(mat){WindowSky.Release(mat.mainTexture);WindowSky.Release(mat);}
            WindowSky.Release(surface);WindowSky.Release(ledges);
        }
    }
}
