using UnityEngine;

namespace WhaleFocus
{
    // A single transparent batch on the outside of the glass. The fixed beads
    // catch the skyline, while larger drops gather, slide and leave short trails.
    internal sealed class WindowRain
    {
        const int Beads=520, Runners=64;
        readonly Mesh mesh;
        readonly Material material;
        readonly MeshRenderer renderer;
        readonly Texture2D atlas;
        readonly Vector3[] positions = new Vector3[(Beads+Runners*2)*4];
        readonly Vector4[] paths = new Vector4[Runners];
        float level, target, tick;
        readonly float width=SceneFactory.WinW-.05f, height=SceneFactory.WinH-.06f;

        internal WindowRain(Transform sky, Shader shader)
        {
            var pane=new GameObject("Rain on glass");
            pane.transform.SetParent(sky,false);
            pane.transform.localPosition=Vector3.back*(SceneFactory.SkyDepth+.021f);
            mesh=new Mesh{name="Window droplets"};
            mesh.MarkDynamic();
            pane.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=pane.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.enabled=false;
            atlas=MakeAtlas();
            material=new Material(shader){name="City glints",mainTexture=atlas,renderQueue=3025};
            renderer.sharedMaterial=material;
            var random=new System.Random(523);
            float Next() => (float)random.NextDouble();
            var colors=new Color32[positions.Length];
            var uv=new Vector2[positions.Length];
            var tris=new int[positions.Length/4*6];
            for(int i=0;i<positions.Length/4;i++)
            {
                bool trail=i>=Beads+Runners;
                int v=i*4,t=i*6;
                float u=trail?.5f:0;
                uv[v]=new Vector2(u,0); uv[v+1]=new Vector2(u+.5f,0);
                uv[v+2]=new Vector2(u,1); uv[v+3]=new Vector2(u+.5f,1);
                tris[t]=v;tris[t+1]=v+2;tris[t+2]=v+1;
                tris[t+3]=v+1;tris[t+4]=v+2;tris[t+5]=v+3;
                Color c=Color.Lerp(new Color(.56f,.73f,1),new Color(1,.84f,.68f),Next()*.52f);
                c.a=trail?.13f:(.31f+.51f*Next());
                for(int j=0;j<4;j++) colors[v+j]=c;
                if(i<Beads)
                {
                    float size=.005f+.014f*Next()*Next();
                    Rect(i,(Next()-.5f)*width,(Next()-.5f)*height,size,size*1.18f);
                }
                else if(!trail)
                    paths[i-Beads]=new Vector4((Next()-.5f)*width,Next(),.025f+.091f*Next(),Next());
            }
            Layout(0);
            mesh.vertices=positions;
            mesh.uv=uv;
            mesh.colors32=colors;
            mesh.triangles=tris;
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(SceneFactory.WinW,SceneFactory.WinH,.02f));
        }

        static Texture2D MakeAtlas()
        {
            var tex=new Texture2D(64,32,TextureFormat.RGBA32,true){name="Water highlights",wrapMode=TextureWrapMode.Clamp};
            for(int j=0;j<32;j++) for(int i=0;i<64;i++)
            {
                float x=((i%32)+.5f)/16f-1,y=(j+.5f)/16f-1;
                float a=StudyLight.Drop(x,y,i>=32);
                tex.SetPixel(i,j,new Color(1,1,1,a));
            }
            tex.Apply(true,true);
            return tex;
        }

        void Rect(int index,float x,float y,float w,float h)
        {
            int i=index*4;
            positions[i]=new Vector3(x-w*.5f,y-h*.5f,0);
            positions[i+1]=new Vector3(x+w*.5f,y-h*.5f,0);
            positions[i+2]=new Vector3(x-w*.5f,y+h*.5f,0);
            positions[i+3]=new Vector3(x+w*.5f,y+h*.5f,0);
        }

        void Layout(float dt)
        {
            for(int i=0;i<Runners;i++)
            {
                Vector4 p=paths[i];
                p.y=Mathf.Repeat(p.y+dt*p.z*(.6f+.4f*level),1);
                paths[i]=p;
                var d=StudyLight.Slide(p.y,p.w);
                float x=p.x+d.offset;
                float y=height*(.5f-d.progress);
                float size=(.012f+.012f*p.w)*d.fade;
                Rect(Beads+i,x,y,size,size*1.46f);
                float length=Mathf.Min(.17f*d.fade,height*d.progress);
                Rect(Beads+Runners+i,x,y+length*.5f,.0045f*d.fade,length);
            }
        }

        internal void Set(float amount,bool instant)
        {
            target=amount;
            if(instant) level=target;
            Update(0);
        }

        internal void Update(float dt,bool visible=true)
        {
            level=Mathf.MoveTowards(level,target,dt*.35f);
            renderer.enabled=visible && level>0;
            if(!renderer.enabled) return;
            material.SetFloat("_Intensity",level);
            tick+=dt;
            if(tick<1f/30f) return;
            Layout(tick);
            mesh.vertices=positions;
            tick=0;
        }

        internal void Dispose()
        {
            if(Application.isPlaying){Object.Destroy(mesh);Object.Destroy(material);Object.Destroy(atlas);}
            else {Object.DestroyImmediate(mesh);Object.DestroyImmediate(material);Object.DestroyImmediate(atlas);}
        }
    }
}
