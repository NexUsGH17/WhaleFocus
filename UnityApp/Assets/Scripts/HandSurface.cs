using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // One continuous control cage. The thumb branches from the thenar pad and
    // the four finger roots share the webbing. Coordinates here are millimetres.
    internal sealed class HandSurface
    {
        internal static readonly float[] Base={75,78,74,66};
        internal static readonly float[] X={26,8.5f,-9,-25};
        internal static readonly float[] Y={0,1,0,-2};
        internal static readonly float[] A={31,34,32,25};
        internal static readonly float[] B={21,23,22,16};
        internal static readonly float[] C={17,18,17,15};
        internal static readonly Vector3[] Thumb={new(23,-6,29),new(46,-11,55),new(57,-13,73)};
        internal const float Unit=.001f;
        struct Node
        {
            public Vector3 p;
            public float warmth,nail;
            public int branch;
            public static Node operator +(Node a,Node b)=>new Node{
                p=a.p+b.p, warmth=a.warmth+b.warmth,nail=a.nail+b.nail,branch=Math.Max(a.branch,b.branch)};
            public static Node operator *(Node a,float n)=>new Node{
                p=a.p*n,warmth=a.warmth*n,nail=a.nail*n,branch=a.branch};
        }
        readonly List<Node> points=new List<Node>();
        readonly List<(int a,int b,int c,int d)> faces=new List<(int,int,int,int)>();
        int Add(Vector3 p,float tint,int branch=0,float nail=0)
        {
            points.Add(new Node{p=p,warmth=tint,branch=branch,nail=nail});
            return points.Count-1;
        }
        void Bridge(int[] start,int[] end,bool opening=false)
        {
            if(start==null)return;
            for(int i=0;i<start.Length;i++){
                if(opening && (i==8||i==9))continue;
                int j=(i+1)%start.Length;
                faces.Add((start[i],end[i],end[j],start[j]));
            }
        }
        void Cap(int[] ring,bool reverse=false)
        {
            int mid=points.Count;
            Node avg=default;
            foreach(int i in ring)avg+=points[i];
            points.Add(avg*(1f/ring.Length));
            for(int i=0;i<ring.Length;i+=2){
                int c=ring[(i+2)%ring.Length];
                faces.Add(reverse?(ring[i],ring[i+1],c,mid):(c,ring[i+1],ring[i],mid));
            }
        }
        int[] Palm(int[] before,float z,float width,float thick,float pad,float arch=0,bool opening=false)
        {
            var loop=new int[20];
            for(int i=0;i<=8;i++){
                float u=(i-4)/4f;
                float x=u*width;
                float depth=z+arch*(u*.29f-u*u)*10;
                float h=thick*(1-.27f*u*u);
                float ridge=(i%2)*arch*1.8f;
                float y=arch*(1-2*u*u+u);
                loop[i]=Add(new Vector3(x,h+ridge+y,depth),.11f+ridge*.09f);
                loop[18-i]=Add(new Vector3(x,-h+y-pad*(.3f+.7f*u*u),depth),.25f);
            }
            loop[9]=Add(new Vector3(width*1.07f,-pad*.45f,z-arch*7.1f),.21f);
            loop[19]=Add(new Vector3(-width*1.07f,-pad*.32f-arch*2,z-arch*12.9f),.23f);
            Bridge(before,loop,opening);
            return loop;
        }
        void Cage(){
            var root=Palm(null,-48,27,20,0);Cap(root,true);
            var cuff=Palm(root,-12,24,17,0);
            var heel=Palm(cuff,9,25,16,1);
            var pad=Palm(heel,30,31,14,5,0,true);
            var web=Palm(pad,51,33,12,4,.26f,true);
            var knuckles=Palm(web,67,34,10.3f,2,.91f);
            var rim=Palm(knuckles,77,34,8.5f,1,1);
            var split=new int[5];split[0]=rim[19];split[4]=rim[9];
            for(int i=1;i<4;i++)split[i]=Add((points[rim[2*i]].p+points[rim[18-2*i]].p)*.5f+Vector3.forward*4,.54f);
            for(int i=0;i<4;i++){
                int j=6-i*2;
                var ring=new[]{rim[j],rim[j+1],rim[j+2],split[4-i],rim[16-j],rim[17-j],rim[18-j],split[3-i]};
                Digit(ring,i,new Vector3(X[i],Y[i],Base[i]),Vector3.forward,Vector3.right,
                    i==3?7.2f:i==2?8.1f:8.55f,A[i],B[i],C[i]);
            }
            var thumb=new[]{web[8],pad[8],heel[8],heel[9],heel[10],pad[10],web[10],web[9]};
            var along=new Vector3(.55f,-.106f,.83f).normalized;
            var lateral=Quaternion.AngleAxis(-38,along)*Vector3.Cross(Vector3.up,along).normalized;
            Digit(thumb,4,Thumb[1]-along*20,along,lateral,10.5f,20,21,22);
        }

        void Digit(int[] ring,int digit,Vector3 start,Vector3 axis,Vector3 lateral,float r,float a,float b,float c)
        {
            var up=Vector3.Cross(axis,lateral);
            void Section(float t,float radius,float tint,float nail=0,float bulge=0){
                var next=new int[8];
                for(int i=0;i<8;i++){
                    float angle=(i-1)*Mathf.PI/4;
                    float u=Mathf.Sin(angle),v=Mathf.Cos(angle);
                    var center=start+axis*t-up*bulge;
                    var p=center+r*radius*(lateral*u*1.06f+up*v*(v>0?.94f:1.1f));
                    next[i]=Add(p,tint+(v<0?.14f:0),digit+1,i==1?nail:i==0||i==2?.48f*nail:0);
                }
                Bridge(ring,next);ring=next;
            }
            Section(8,1,.14f);
            Section(a-7,.91f,.18f);
            Section(a,.99f,.47f);
            Section(a+5,.88f,.27f);
            Section(a+b-5,.81f,.21f);
            Section(a+b,.84f,.43f);
            Section(a+b+3,.78f,.3f,.2f);
            Section(a+b+c-9,.79f,.28f,1.5f,.5f);
            Section(a+b+c-4,.73f,.42f,1.55f,.65f);
            Section(a+b+c-1,.48f,.59f,.3f,.65f);
            Section(a+b+c,.23f,.64f,0,.55f);
            Cap(ring);
        }

        // Catmull-Clark on the closed cage. Use the same edge index on both
        // adjoining faces so skinning cannot open seams between the fingers.
        void Smooth(){
            int n=points.Count;
            var old=faces.ToArray();faces.Clear();
            var count=new int[n];
            var sum=new Node[n];
            var edges=new Dictionary<(int,int),int>();
            int Edge(int a,int b,Node center){
                var key=a<b?(a,b):(b,a);
                if(!edges.TryGetValue(key,out var id)){
                    id=points.Count;edges.Add(key,id);
                    points.Add((points[a]+points[b])*.25f);
                }
                points[id]+=center*.25f;
                count[a]++;
                sum[a]+=points[a]+points[b]+center;
                return id;
            }
            foreach(var (a,b,c,d) in old){
                var center=(points[a]+points[b]+points[c]+points[d])*.25f;
                int f=points.Count;points.Add(center);
                int ab=Edge(a,b,center),bc=Edge(b,c,center),cd=Edge(c,d,center),da=Edge(d,a,center);
                faces.Add((a,ab,f,da));faces.Add((b,bc,f,ab));
                faces.Add((c,cd,f,bc));faces.Add((d,da,f,cd));
            }
            for(int i=0;i<n;i++){
                int k=count[i];
                // pad[9] lies in the thumb opening and has no incident
                // faces. Keep its finite rest point through both subdivisions.
                if(k==0)continue;
                points[i]=points[i]*(1-3f/k)+sum[i]*(1f/(k*k));
            }
        }

        static BoneWeight Skin(Node v){
            // Joint indices 0,1 are the wrist and forearm, then three per digit.
            var p=v.p;
            int digit=v.branch-1;
            int lo=0,hi=1;
            float blend=1-FocusMotion.Ease(p.z,-32,4);
            if(digit>=0 && p.z>18){
                int start=2+3*digit;
                float t=digit==4?Vector3.Dot(p-Thumb[1],new Vector3(.55f,-.106f,.83f))+25:p.z-Base[digit];
                float a=digit==4?25:A[digit],b=digit==4?21:B[digit];
                if(t<a*.5f){hi=start;blend=FocusMotion.Ease(t,-10,11);}
                else if(t<a+b*.5f){lo=start;hi=start+1;blend=FocusMotion.Ease(t,a-7,a+7);}
                else{lo=start+1;hi=start+2;blend=FocusMotion.Ease(t,a+b-6,a+b+6);}
            }
            return blend<.5f?new BoneWeight{boneIndex0=lo,boneIndex1=hi,weight0=1-blend,weight1=blend}:
                new BoneWeight{boneIndex0=hi,boneIndex1=lo,weight0=blend,weight1=1-blend};
        }

        internal Mesh Build(float sign,Transform frame,Transform[] bones){
            Cage();Smooth();Smooth();
            var positions=new Vector3[points.Count];
            var uv=new Vector2[points.Count];
            var weights=new BoneWeight[points.Count];
            for(int i=0;i<points.Count;i++){
                var v=points[i];
                positions[i]=new Vector3(sign*v.p.x,v.p.y,v.p.z)*Unit;
                uv[i]=new Vector2(v.warmth,v.nail);weights[i]=Skin(v);
            }
            var bind=new Matrix4x4[bones.Length];
            for(int i=0;i<bones.Length;i++)bind[i]=bones[i].worldToLocalMatrix*frame.localToWorldMatrix;
            var indices=new int[faces.Count*6];int k=0;
            foreach(var (a,b,c,d) in faces){
                indices[k++]=a;indices[k++]=sign>0?b:d;indices[k++]=c;
                indices[k++]=a;indices[k++]=c;indices[k++]=sign>0?d:b;
            }
            var mesh=new Mesh{name="Articulated hand",vertices=positions,uv=uv,bindposes=bind,boneWeights=weights,triangles=indices};
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }
    }
}
