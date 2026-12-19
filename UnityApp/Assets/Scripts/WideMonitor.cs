using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WhaleFocus
{
    // Measurements in metres. The active width is measured along the
    // glass, not across the chord. Local +Z faces the chair, +X is viewer left.
    internal sealed class WideMonitor
    {
        internal const string Name = "Odyssey G9";
        const int Segments = 96;
        readonly float Width, Height, Radius, W, H, Yaw;
        readonly Vector3 Center;
        Mesh glass, casework, frame, accents, stand;
        static Material graphite, edge, blue;
        static readonly WideMonitor[] models = {
            new WideMonitor(1.191936f,.335232f,1f, -1.902f,1.105f,1.762f,134),
            new WideMonitor(1.3946112f,.3922344f,1f, -1.885f,1.131f,1.820f,133),
            new WideMonitor(.700f,.300f,1.8f, -1.922f,1.090f,1.743f,133),
            new WideMonitor(.596736f,.335664f,1f, -1.922f,1.100f,1.743f,132)
        };

        WideMonitor(float w,float h,float radius,float x,float y,float z,float yaw)
        {
            Width=w; Height=h; W=w*.5f; H=h*.5f; Radius=radius;
            Center=new Vector3(x,y,z);
            Yaw=yaw;
        }

        // Swap geometry on the same renderer so an active Agent render
        // texture and its saved desktop survive previews and cancellation.
        internal static void Select(Transform root,int index)
        {
            var m=models[index];
            m.Prepare();
            var panel=root.Find("Curved panel");
            panel.localPosition=m.Center;
            panel.localRotation=Quaternion.Euler(0,m.Yaw,0);
            root.Find("Swivel stand").GetComponent<MeshFilter>().sharedMesh=m.stand;
            panel.Find("Housing").GetComponent<MeshFilter>().sharedMesh=m.casework;
            panel.Find("Rim").GetComponent<MeshFilter>().sharedMesh=m.frame;
            panel.Find("Core light").GetComponent<MeshFilter>().sharedMesh=m.accents;
            var face=panel.Find("Display");
            face.GetComponent<MeshFilter>().sharedMesh=m.glass;
            face.GetComponent<Renderer>().sharedMaterial.SetFloat("_PanelRatio",m.Width/m.Height);
            var glow=root.parent.parent?.Find("ScreenGlow");
            if(glow)glow.position=face.GetComponent<Renderer>().bounds.center+face.forward*.15f;
        }

        void Prepare()
        {
            if (!glass) MakePanel();
            if (!stand) MakeStand();
        }

        internal static Transform Build(Transform desk) => models[0].Create(desk);

        Transform Create(Transform desk)
        {
            var root = new GameObject(Name).transform;
            root.SetParent(desk, false);
            var panel = new GameObject("Curved panel").transform;
            panel.SetParent(root, false);
            panel.localPosition = Center;
            panel.localRotation = Quaternion.Euler(0, Yaw, 0);
            Prepare();
            if (!graphite)
            {
                graphite = Finish("Graphite", new Color(.082f,.097f,.128f), .36f, .42f);
                edge = Finish("Titanium trim", new Color(.22f,.25f,.31f), .53f, .51f);
                blue = Finish("Ice blue", new Color(.04f,.20f,.32f), .14f, .5f);
                blue.EnableKeyword("_EMISSION");
                blue.SetColor("_EmissionColor", new Color(.11f,.7f,1.05f));
            }
            Part(root, "Swivel stand", stand, graphite);
            foreach (int sign in new[]{-1,1})
                SceneFactory.Contact(root,new Vector3(-2.126f,SceneFactory.RiserTop,1.8f+sign*.102f),.34f,.064f,-sign*45f);
            Part(panel, "Housing", casework, graphite);
            Part(panel, "Rim", frame, edge);
            Part(panel, "Core light", accents, blue);
            var screen = Part(panel, "Display", glass, DeskDisplay.Surface());
            screen.sharedMaterial.SetFloat("_PanelRatio",Width/Height);
            screen.shadowCastingMode = ShadowCastingMode.Off;
            screen.receiveShadows = false;
            DeskDisplay.Bind(screen);
            return root;
        }

        static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material finish)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = finish;
            return r;
        }

        static Material Finish(string name, Color color, float metallic, float gloss)
        {
            var mat = new Material(Shader.Find("Standard")) { name = name, color = color };
            mat.SetFloat("_Metallic",metallic);
            mat.SetFloat("_Glossiness",gloss);
            return mat;
        }

        Vector3 Curve(float arc, float y, float depth = 0)
        {
            float angle = arc / Radius;
            return new Vector3((Radius-depth)*Mathf.Sin(angle),y,Radius-(Radius-depth)*Mathf.Cos(angle));
        }

        void MakePanel()
        {
            var vertices = new Vector3[(Segments+1)*2];
            var uv = new Vector2[vertices.Length];
            var indices = new int[Segments*6];
            for (int i=0; i<=Segments; i++)
            {
                float t = (float)i / Segments;
                float arc = Width*(t-.5f);
                int k = 2*i;
                vertices[k] = Curve(arc,-H);
                vertices[k+1] = Curve(arc,H);
                uv[k] = new Vector2(1-t,0);
                uv[k+1] = new Vector2(1-t,1);
                if (i==Segments) break;
                int j = i*6;
                indices[j]=k; indices[j+1]=k+2; indices[j+2]=k+1;
                indices[j+3]=k+1; indices[j+4]=k+2; indices[j+5]=k+3;
            }
            glass = new Mesh { name="Continuous curved display", vertices=vertices, uv=uv, triangles=indices };
            glass.RecalculateNormals();
            var shell = new Solid(this);
            var rim = new Solid(this);
            var light = new Solid(this);
            // The top and bottom of the rear shell roll into the VESA housing.
            float top=H+.008f, bottom=-H-.021f, outer=W+.009f;
            shell.Sweep(outer, new[]{
                new Vector2(bottom+.003f,-.001f),new Vector2(top-.002f,-.001f),
                new Vector2(top,-.003f),new Vector2(top,-.016f),
                new Vector2(top-.005f,-.024f),new Vector2(.116f,-.041f),
                new Vector2(.054f,-.052f),new Vector2(-.085f,-.052f),
                new Vector2(bottom+.015f,-.032f),new Vector2(bottom,-.022f),
                new Vector2(bottom,-.007f)
            }, taper:true);
            rim.Sweep(outer,new[]{new Vector2(top-.003f,.0004f),new Vector2(top,.0004f),
                new Vector2(top+.0006f,-.006f),new Vector2(top-.003f,-.006f)});
            rim.Sweep(outer,new[]{new Vector2(bottom,-.002f),new Vector2(bottom+.003f,.001f),
                new Vector2(bottom+.006f,.001f),new Vector2(bottom+.003f,-.009f)});
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*(outer-.002f);
                rim.Beam(Curve(x,bottom+.005f),Curve(x,top),.003f,.003f,.004f,.004f);
                // Narrow inset lamps and angled corner cuts below the image.
                light.Beam(Curve(s*(W-.081f),bottom+.008f,.0015f),
                           Curve(s*(W-.012f),bottom+.012f,.0015f),.002f,.004f,.003f,.004f);
                for(int i=0;i<3;i++)
                {
                    float a=s*(W-.092f-i*.008f);
                    rim.Beam(Curve(a,bottom+.006f,.0004f),Curve(a+s*.005f,bottom+.015f,.0004f),
                             .002f,.002f,.002f,.002f);
                }
            }
            rim.Beam(new Vector3(-.029f,bottom+.011f,.0006f),new Vector3(.029f,bottom+.011f,.0006f),.004f,.004f,.002f,.002f);
            // Louvres on the rear intake follow the radius of the back cover.
            for(int i=0;i<19 && .115f+i*.010f<W-.02f;i++)
            {
                float x=.115f+i*.010f;
                float t=Mathf.InverseLerp(.12f,outer,x);
                float z=Mathf.Lerp(-.052f,-.052f*.4f,Mathf.SmoothStep(0,1,t));
                for(int s=-1;s<=1;s+=2)
                    rim.Beam(Curve(s*x,-.07f,z),Curve(s*x,-.043f,z),.003f,.003f,.002f,.002f);
            }
            shell.Ring(0,.091f,-.048f,-.077f);
            light.Ring(.071f,.079f,-.076f,-.081f);
            rim.Ring(.048f,.069f,-.076f,-.086f);
            casework=shell.Finish("Graphite enclosure");
            frame=rim.Finish("Bevels");
            accents=light.Finish("Corner lamps and rear halo");
        }

        void MakeStand()
        {
            // The shelf is only 33 cm deep. Orient the V along the shelf,
            // then swivel the display towards the keyboard on its own pivot.
            float y = SceneFactory.RiserTop;
            var mast = new Solid(this);
            var heel = new Vector3(-2.227f,y+.015f,1.80f);
            for(int s=-1;s<=1;s+=2)
                mast.Beam(heel,new Vector3(-2.029f,y+.006f,1.8f+s*.204f),.053f,.022f,.030f,.012f);
            mast.Beam(heel,new Vector3(-2.298f,y+.008f,1.8f),.072f,.064f,.030f,.016f);
            var hub = Center - Quaternion.Euler(0,Yaw,0)*Vector3.forward*.095f;
            var elbow = new Vector3(heel.x+.041f,hub.y-.011f,heel.z);
            mast.Beam(heel,elbow,.074f,.062f,.073f,.066f);
            mast.Beam(elbow,hub,.062f,.056f,.052f,.052f);
            mast.Pivot(elbow,.046f,.074f);
            mast.Pivot(heel+Vector3.up*.013f,.057f,.051f);
            mast.Beam(hub,Vector3.Lerp(hub,Center,.38f),.070f,.075f,.080f,.076f);
            mast.Pivot(hub,.044f,.077f);
            stand=mast.Finish("V base and tilt hinge");
        }

        // Batch the small facets by finish. Flat normals keep the machined
        // edges crisp without a GameObject or draw call for every facet.
        sealed class Solid
        {
            readonly WideMonitor model;
            public Solid(WideMonitor model) { this.model=model; }
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<int> tris = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i=v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                tris.Add(i);tris.Add(i+1);tris.Add(i+2);
                if (d!=a) { tris.Add(i);tris.Add(i+2);tris.Add(i+3); }
            }

            public void Sweep(float width, Vector2[] section, bool taper=false)
            {
                Vector3 At(float x,int i)
                {
                    float depth = section[i].y;
                    if (taper && depth<-.002f)
                    {
                        float t=Mathf.InverseLerp(.12f,width,Mathf.Abs(x));
                        depth=Mathf.Lerp(depth,depth*.4f,Mathf.SmoothStep(0,1,t));
                    }
                    return model.Curve(x,section[i].x,depth);
                }
                for(int j=0;j<section.Length;j++)
                {
                    int k=(j+1)%section.Length;
                    for(int i=0;i<Segments;i++)
                    {
                        float a=width*(2f*i/Segments-1), b=width*(2f*(i+1)/Segments-1);
                        Face(At(a,j),At(b,j),At(b,k),At(a,k));
                    }
                    if(j==0 || k==0)continue;
                    Face(At(width,0),At(width,k),At(width,j),At(width,0));
                    Face(At(-width,0),At(-width,j),At(-width,k),At(-width,0));
                }
            }

            public void Beam(Vector3 a, Vector3 b, float wa, float wb, float ha, float hb)
            {
                var axis=(b-a).normalized;
                var side=Vector3.Cross(Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up,axis).normalized;
                var up=Vector3.Cross(axis,side);
                Vector3 P(Vector3 p,float w,float h,int n)
                {
                    float x=n==0||n==3?-.5f:.5f, y=n<2?-.5f:.5f;
                    return p+side*(w*x)+up*(h*y);
                }
                Vector3 A(int n)=>P(a,wa,ha,n);
                Vector3 B(int n)=>P(b,wb,hb,n);
                Face(A(3),A(2),A(1),A(0));
                Face(B(0),B(1),B(2),B(3));
                for(int i=0;i<4;i++){int j=(i+1)%4;Face(A(i),A(j),B(j),B(i));}
            }

            public void Pivot(Vector3 center, float radius, float height)
            {
                const int n=32;
                Vector3 p=center+Vector3.up*(height*.5f), q=center-Vector3.up*(height*.5f);
                Vector3 Offset(int i){
                    float a=2*Mathf.PI*i/n;
                    return new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                }
                for(int i=0;i<n;i++){
                    var a=Offset(i);var b=Offset(i+1);
                    Face(q+a,p+a,p+b,q+b);
                    Face(p,p+b,p+a,p);
                    Face(q,q+a,q+b,q);
                }
            }

            public void Ring(float inner, float outer, float start, float end)
            {
                const int n=64;
                Vector3 P(int i,float r,float z){
                    float a=2*Mathf.PI*i/n;
                    return new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,z);
                }
                for(int i=0;i<n;i++){
                    int j=i+1;
                    Face(P(i,outer,start),P(i,outer,end),P(j,outer,end),P(j,outer,start));
                    if(inner>0)Face(P(i,outer,end),P(i,inner,end),P(j,inner,end),P(j,outer,end));
                    else Face(P(i,outer,end),P(i,0,end),P(j,outer,end),P(i,outer,end));
                    if(inner>0)Face(P(i,inner,end),P(i,inner,start),P(j,inner,start),P(j,inner,end));
                }
            }
            public Mesh Finish(string name)
            {
                var m=new Mesh{name=name};
                m.SetVertices(v);m.SetTriangles(tris,0);m.RecalculateNormals();
                return m;
            }
        }
    }
}
