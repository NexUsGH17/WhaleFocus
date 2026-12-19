using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace WhaleFocus
{
    // Local-space lofts. Static parts of an object share one mesh and one palette,
    // moving parts keep their own pivots. There are no physics colliders.
    internal sealed class RoomPaletteMesh : IDisposable
    {
        readonly Dictionary<int,Vector2> inks = new();
        readonly List<UnityEngine.Object> assets = new();
        readonly Texture2D atlas;
        internal readonly Material fabric;
        Material luminous;
        bool dirty;
        internal RoomPaletteMesh()
        {
            atlas=Own(new Texture2D(64,64,TextureFormat.RGB24,false){name="Room swatches",filterMode=FilterMode.Point});
            fabric=Own(new Material(Shader.Find("Standard")){name="Woven matte", mainTexture=atlas});
            fabric.SetFloat("_Glossiness",.16f);
            fabric.EnableKeyword("_EMISSION");
            fabric.SetTexture("_EmissionMap",atlas);
            fabric.SetColor("_EmissionColor",Color.white*.22f);
        }
        internal T Own<T>(T asset) where T : UnityEngine.Object {assets.Add(asset);return asset;}
        internal Material Bright()
        {
            if(!luminous){
                luminous=Own(new Material(fabric){name="Room lanterns"});
                luminous.SetColor("_EmissionColor",Color.white*.86f);
            }
            return luminous;
        }
        internal static Color ColorOf(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        internal Vector2 Ink(int c)
        {
            if(inks.TryGetValue(c,out var at))return at;
            int n=inks.Count;
            if(n>=4096)throw new InvalidOperationException("Room palette full");
            atlas.SetPixel(n%64,n/64,ColorOf(c));
            dirty=true;
            return inks[c]=new Vector2((n%64+.5f)/64,(n/64+.5f)/64);
        }
        internal void Flush(){if(dirty){atlas.Apply(false,false);dirty=false;}}
        public void Dispose(){foreach(var obj in assets)if(obj)WindowSky.Release(obj);assets.Clear();}
    }

    public sealed partial class RoomLife
    {
        RoomPaletteMesh paint;
        const float Tau=2*PI;
        const int gold=0xeabd78,ivory=0xffeed3,oak=0x975c42,walnut=0x5a3331,night=0x212335,slate=0x34425a,
            rose=0xe88776,mint=0x64baaa,skyBlue=0x75bce1,leaf=0x488468,sage=0x91b675;
        static V P(float x,float y,float z)=>new V(x,y,z);
        static V Up(float y)=>V.up*y;
        static float Sq(float v)=>v*v;
        static float Soft(float n,float p)=>Sign(n)*Pow(Abs(n),p);
        static Transform Node(Transform parent,string id,V pos=default,float yaw=0)
        {
            var t=new GameObject(id).transform;t.SetParent(parent,false);
            t.localPosition=pos;t.localRotation=Quaternion.Euler(0,yaw,0);
            return t;
        }
        static void Visible(Transform t,bool show){if(t && t.gameObject.activeSelf!=show)t.gameObject.SetActive(show);}
        Shape New()=>new Shape(paint);

        sealed class Shape
        {
            readonly RoomPaletteMesh paint;
            readonly List<V> v = new();
            readonly List<Vector2> uv = new();
            readonly List<int> index = new();
            internal Shape(RoomPaletteMesh p){paint=p;}
            void Point(V pos,int c){v.Add(pos);uv.Add(paint.Ink(c));}
            void Tri(int a,int b,int c,bool both=false)
            {
                index.Add(a);index.Add(b);index.Add(c);
                if(both){index.Add(a);index.Add(c);index.Add(b);}
            }
            // Row order is from bottom to top. Increasing theta goes from +X to +Z.
            internal void Surface(int m,int n,Func<float,float,V> pos,int color,bool wrap=true,bool both=false)
            {
                int start=v.Count,step=wrap?m:m+1;
                for(int j=0;j<=n;j++)for(int i=0;i<step;i++){
                    Point(pos(i/(float)m,j/(float)n),color);
                    if(j==0||(!wrap&&i==m))continue;
                    int a=start+j*step+i,b=start+j*step+(i+1)%step;
                    Tri(a-step,a,b,both);Tri(a-step,b,b-step,both);
                }
            }
            internal void Puff(V p,V size,int c,float power=1,V tilt=default,int seg=20)
            {
                var q=Quaternion.Euler(tilt);
                Surface(seg,Max(8,seg/2),(u,t)=>{
                    float a=Tau*u,b=PI*(t-.5f),r=(t==0 || t==1)?0:Pow(Max(0,Cos(b)),power);
                    return p+q*V.Scale(size,P(r*Soft(Cos(a),power),Soft(Sin(b),power),r*Soft(Sin(a),power)))*.5f;
                },c);
            }
            internal void Box(V p,V size,int c,V tilt=default)
            {
                var q=Quaternion.Euler(tilt);
                for(int k=0;k<3;k++)for(int i=-1;i<=1;i+=2){
                    V a=V.zero,b=V.zero,h=V.zero;
                    h[k]=size[k]*.5f*i;
                    a[(k+1)%3]=size[(k+1)%3]*.5f*i;
                    b[(k+2)%3]=size[(k+2)%3]*.5f;
                    int s=v.Count;
                    Point(p+q*(h-a-b),c);Point(p+q*(h+a-b),c);Point(p+q*(h+a+b),c);Point(p+q*(h-a+b),c);
                    Tri(s,s+1,s+2);Tri(s,s+2,s+3);
                }
            }
            internal void Rod(V a,V b,float r,int c,int seg=10,float tip=-1)
            {
                if(tip<0)tip=r;
                V axis=(b-a).normalized;
                var q=Quaternion.FromToRotation(V.up,axis);
                int s=v.Count;
                for(int j=0;j<2;j++)for(int i=0;i<seg;i++){
                    float t=Tau*i/seg;
                    Point((j==0?a:b)+q*P(Cos(t),0,Sin(t))*(j==0?r:tip),c);
                }
                for(int i=0;i<seg;i++){
                    int x=s+i,y=s+(i+1)%seg;
                    Tri(x,x+seg,y+seg);Tri(x,y+seg,y);
                }
                for(int j=0;j<2;j++){
                    int p=v.Count;
                    for(int i=0;i<seg;i++)Point(v[s+i+j*seg],c);
                    for(int i=1;i<seg-1;i++)Tri(p,p+i+j,p+i+1-j);
                }
            }
            internal void Disk(V p,float radius,float h,int c,int seg=28)=>Rod(p-Up(h*.5f),p+Up(h*.5f),radius,c,seg);
            internal void Pipe(Func<float,V> path,float r,int c,int steps=24,int sides=6)
            {
                V prev=path(0),normal=V.zero;
                for(int i=0;i<=steps;i++){
                    float f=i/(float)steps;
                    var p=path(f);V dir=(path(Min(1,f+1f/steps))-prev).normalized;
                    if(i==0)normal=Abs(dir.y)<.9f?V.up:V.forward;
                    var across=V.Cross(dir,normal).normalized;
                    normal=V.Cross(across,dir).normalized;
                    int s=v.Count;
                    for(int k=0;k<sides;k++){
                        float angle=Tau*k/sides;
                        Point(p+r*(normal*Cos(angle)-across*Sin(angle)),c);
                        if(i==0)continue;
                        int a=s+k,b=s+(k+1)%sides;
                        Tri(a-sides,a,b);Tri(a-sides,b,b-sides);
                    }
                    prev=p;
                }
            }
            internal void Hoop(V p,float r,float wire,int c,V angle=default,int seg=32)
            {
                var q=Quaternion.Euler(angle);
                Pipe(t=>p+q*P(Cos(Tau*t)*r,0,Sin(Tau*t)*r),wire,c,seg);
            }
            internal Transform Draw(Transform parent,string name,V at=default,float yaw=0,Material mat=null)
            {
                var t=Node(parent,name,at,yaw);
                var mesh=paint.Own(new Mesh{name="Room / "+name});
                if(v.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(index,0);mesh.RecalculateNormals();
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var ren=t.gameObject.AddComponent<MeshRenderer>();ren.sharedMaterial=mat?mat:paint.fabric;
                ren.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                return t;
            }
        }
    }
}
