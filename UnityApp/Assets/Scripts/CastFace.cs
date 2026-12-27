using System;
using System.Collections.Generic;
using static System.Math;

namespace WhaleFocus
{
    // Face coordinates are measured in a common orthographic projection of the bind pose.
    internal sealed class CastFace
    {
        readonly bool openMouth, whale, celestial, dragon;
        readonly float lx,ly,rx,ry,mx,my,half,tall,depth;
        public CastFace(string id)
        {
            whale=id=="deepseek";
            celestial=id=="kimi";
            dragon=id=="openai";
            openMouth=whale||id=="xai";
            float[] p;
            switch(id){
                case "deepseek": p=new float[]{102,225,198,225,150,294,32,18,113};break;
                case "openai": p=new float[]{106,232,190,231,149,284,29,15,85};break;
                case "claude": p=new float[]{102,179,191,178,148,236.5f,27,15,91};break;
                case "glm": p=new float[]{95,207,190,206,142,269.5f,28,16,78};break;
                case "kimi": p=new float[]{111,210,201,210,157,266,28,18,76};break;
                case "qwen": p=new float[]{104,202,194,200,149,260,26,16,97};break;
                case "gemini": p=new float[]{106,228,211,226,156,289.5f,32,20,101};break;
                case "xai": p=new float[]{99,276.5f,194,276.5f,150,338,30,17,77};break;
                default:throw new ArgumentException("Unknown cast member");
            }
            // Signed bend of the line between the corners in the same
            // projection. Zero width means the scan has a real open vowel.
            (width,bend)=id switch{
                "openai"=>(6.9f,-.52f),"claude"=>(11.5f,-.15f),
                "glm"=>(15.8f,3.05f),"kimi"=>(11.8f,.32f),
                "qwen"=>(14.6f,3.16f),"gemini"=>(16.1f,3.5f),_=>(0f,0f)
            };
            lx=p[0];ly=p[1];rx=p[2];ry=p[3];mx=p[4];my=p[5];half=p[6];tall=p[7];depth=p[8];
        }
        readonly float width,bend;
        internal (float x,float y,float radius,float curve) LipLine=>(mx,my,width,bend);
        internal (float x,float y,float z) LipPoint=>((150-mx)/1120f,(1620-my)/1120f,(depth+9)/1000f);
        internal struct Sample
        {
            public float x,y,z;
            public Sample(float u,float v,float w){x=150-1120*u;y=1620-1120*v;z=w*1000;}
        }
        static float Fade(float x,float a,float b){
            float t=Max(0,Min(1,(x-a)/(b-a)));return 1-t*t*(3-2*t);
        }
        internal float FaceWeight(Sample v) =>
            Fade(Abs(v.x-(lx+rx)*.5f),66,103)*Fade(Abs(v.z-depth),13,43)
            *Fade(Min(ly,ry)-v.y,20,65)*Fade(v.y-my,23,52);

        // Upper brow and lower lid move in opposite phases. Use each eye's
        // own height and depth. Neither channel can reach the lips or eyelash tips.
        internal void Reaction(Sample v,out float brow,out float cheek)
        {
            bool left=v.x<(lx+rx)*.5f;
            float dx=(v.x-(left?lx:rx))/half;
            float dy=v.y-(left?ly:ry);
            float zone=Fade(Abs(v.z-depth),10,22)*Fade(Abs(dx),.62f,1.15f);
            float arch=dy+1.87f*tall-.23f*tall*dx*dx;
            brow=zone*Fade(Abs(arch),5,18)*(1-Fade(-dy,tall,tall+8))*(left?.00225f:.00182f);
            cheek=zone*Fade(Abs(dy-tall),4,16)*(1-Fade(dy,1,10))*.00190f;
        }

        internal float JawRegion(Sample v)
        {
            float across=Fade(Abs(v.x-mx),51,87);
            float front=Fade(Abs(v.z-depth+6),22,53);
            return across*front*(1-Fade(v.y-my,-21,4))*Fade(v.y-my,42,58);
        }

        // An upper lid sitting slightly over the iris, with a smaller change
        // at the outer canthus. Apply the same warp to both targets of a blink.
        internal float RestLid(Sample v,float offset,float strength)
        {
            bool left=v.x<(lx+rx)*.5f;
            float dx=v.x-(left?lx:rx);
            float dy=v.y-(left?ly:ry)-1120*offset;
            float mask=Fade(Abs(dx),half*.52f,half*1.24f)*Fade(Abs(v.z-depth),12,25);
            float lid=(1-Fade(-dy,1,tall*.78f))*Fade(-dy,tall+2,tall+22);
            float under=(1-Fade(dy,1,tall))*Fade(dy,tall,tall+20);
            float drop=strength*mask*(under*.27f-lid)*.001f;
            // The dragon's lash angle now lives in her lid profile.
            // Applying the old mesh counter-rotation too creates a second bend.
            return drop;
        }

        // The original cheek has triangles spanning nearly the entire eye.
        // Apply the correction to the refined mesh, before generating lids,
        // gaze or highlights. Avoid moving the bridge of the nose and bangs.
        internal float EyeLevel(Sample v)
        {
            bool left=v.x<(lx+rx)*.5f;
            float region=Fade(Abs(v.x-(left?lx:rx)),24,43)*Fade(Abs(v.y-ly),22,50)
                *Fade(Abs(v.z-depth),17,28);
            return (left?.00230f:-.00230f)*region;
        }

        // The painted irises are measured in atlas projection. Move both lids
        // and the iris as a unit after building the rest-space UV projection.
        // Do not move the bridge of the nose, bangs or the outer temple.
        internal float BalanceEyes(Sample v)
        {
            if(ly==ry)return 0;
            bool left=v.x<(lx+rx)*.5f;
            float dx=Abs(v.x-(left?lx:rx)),dy=Abs(v.y-(left?ly:ry));
            float mask=Fade(dx,half*.78f,half+11)*Fade(dy,tall+3,tall+25)*Fade(Abs(v.z-depth),12,23);
            return (left?ly-ry:ry-ly)*mask/2240f;
        }

        public void Evaluate(Sample v,out float blink,out float smile,out float glance)
        {
            bool left=v.x<(lx+rx)*.5f;
            float x=(v.x-(left?lx:rx))/half;
            float y=v.y-(left?ly:ry);
            float skin=Fade(Abs(v.z-depth),16,30);
            float horizontal=Fade(Abs(x),.76f,1.24f);
            // Retain a strip of the painted upper lash. Let both lids meet
            // below the centre of the pupil, with less travel at the corners.
            float arch=x*x;
            float brow=tall*(-.99f+.48f*arch);
            float seam=brow+tall*.32f;
            float closed=tall*(.29f-.34f*arch);
            float lid=closed+(y-seam)*(y<seam?.49f:.013f);
            blink=(y-lid)*skin*horizontal*Fade(brow-y,2,12)*Fade(y,tall+1,tall+18)/1120;
            if(celestial){
                // The new Kimi has an asymmetric lash arc. Keep the dark upper
                // rim visible through the blink and leave the fringe in place.
                float u=x*half*(left?1:-1);
                float curve=(u+6)*(u+6);
                float top=Min(-5,(left?-16.7f:-17.4f)+.019f*curve);
                float rim=top+6;
                float line=5.3f-.0085f*curve;
                float target=line+(y-rim)*(y<rim?.46f:.019f);
                float mask=Fade(u,13,25)*Fade(-u,22,38)
                          *Fade(top-y,1,11)*Fade(y,17,33);
                blink=(y-target)*mask*skin/1120;
            }
            glance=skin*Fade(Abs(x),.44f,.94f)*Fade(Abs(y),7,tall+1)*.00225f;
            float lip=Abs(v.x-mx);
            // The dragon reacts with her gaze and brows, without lifting
            // the corners when the companion greets or finishes speaking.
            smile=dragon?0:Fade(Abs(v.z-depth-9),15,32)*Fade(lip,15,32)*Fade(Abs(v.y-my),5,19)
                *(.0003f+.0025f*(1-Fade(lip,3,15)));
        }
        // Move the lower lip and jaw together. The portrait material draws
        // the opening on six closed scans, without dragging the ink down.
        public float SpeechLift(Sample v)
        {
            float x=Abs(v.x-mx),y=v.y-my;
            if(x>36||y< -18||y>43)return 0;
            float mask=Fade(Abs(v.z-depth-8),16,31);
            float chin=1.9f*Fade(x,12,36)*(1-Fade(y,0,16))*Fade(y,29,43);
            float lip=openMouth?0:1.32f*Fade(x,width*.55f,width+6)*Fade(Abs(y),5,18)
                *(1-Fade(y,-5,6));
            return -mask*(chin+lip)/1120;
        }
        // These two scans have a painted open mouth. Compress the painted region
        // on the original chin surface, preserving depth even in profile.
        public void RestLips(int[] original,int count,Func<int,Sample> point,Action<int,float,float,float> move)
        {
            if(!openMouth)return;
            var surface=new List<Sample>();
            for(int j=0;j<original.Length;j+=3){
                var a=point(original[j]);var b=point(original[j+1]);var c=point(original[j+2]);
                if(Min(a.z,Min(b.z,c.z))<depth-18 ||
                    Min(a.x,Min(b.x,c.x))>mx+38||Max(a.x,Max(b.x,c.x))<mx-38||
                    Min(a.y,Min(b.y,c.y))>my+26||Max(a.y,Max(b.y,c.y))<my-26)continue;
                surface.Add(a);surface.Add(b);surface.Add(c);
            }
            for(int i=0;i<count;i++){
                var v=point(i);
                float x=v.x-mx,y=v.y-my;
                if(Abs(x)>=36||Abs(y)>=25||v.z<depth-6)continue;
                float mask=Fade(Abs(x),19,36)*Fade(Abs(y),12,25);
                float u=v.x-.205f*x*mask;
                float w=v.y-mask*(.886f*Max(-12,Min(12,y))+.0055f*x*x+.6f);
                float z=float.MinValue;
                for(int j=0;j<surface.Count;j+=3){
                    var a=surface[j];var b=surface[j+1];var c=surface[j+2];
                    float dx=b.x-a.x,dy=b.y-a.y,ex=c.x-a.x,ey=c.y-a.y;
                    float det=dx*ey-dy*ex;
                    if(Abs(det)<.0001f)continue;
                    float r=((u-a.x)*ey-(w-a.y)*ex)/det;
                    float t=((w-a.y)*dx-(u-a.x)*dy)/det;
                    if(r>=-.0001f&&t>=-.0001f&&r+t<=1.0001f)
                        z=Max(z,a.z+r*(b.z-a.z)+t*(c.z-a.z));
                }
                if(Abs(z-v.z)<15)move(i,(150-u)/1120,(1620-w)/1120,z/1000);
            }
        }
        // Split only long edges around eyelids, lips and jaw. Adjacent triangles share the same midpoint.
        public int[] Refine(int[] triangles,Func<int,Sample> point,Func<int,int,int> add,
            Func<float,float,float,bool> jawZone=null)
        {
            for(int pass=0;pass<4;pass++){
                int Mid(int i,int j){
                    var a=point(i);var b=point(j);
                    float x=(a.x+b.x)*.5f,y=(a.y+b.y)*.5f;
                    bool left=x<(lx+rx)*.5f;
                    bool lip=openMouth?Abs(x-mx)<39&&Abs(y-my)<27:
                        Abs(x-mx)<23&&Abs(y-my)<21;
                    bool throat=whale&&Abs(x-150)<48&&y>295&&y<341&&
                        (a.z+b.z)*.5f>2&&(a.z+b.z)*.5f<=68;
                    bool jaw=throat||whale&&Abs(x-150)<55&&y>298&&y<342&&
                        (a.z+b.z)*.5f>68&&(a.z+b.z)*.5f<121;
                    if(!whale && jawZone!=null && y>my-43 && y<my+65)
                        jaw=jawZone((150-x)/1.12f,(1620-y)/1.12f,(a.z+b.z)*.5f);
                    if(!jaw&&Abs((a.z+b.z)*.5f-depth)>32)return -1;
                    if(!lip&&!jaw&&(pass>=3||Abs(x-(left?lx:rx))>half+14||Abs(y-(left?ly:ry))>tall+27))return -1;
                    float dx=a.x-b.x,dy=a.y-b.y;
                    float dz=jaw?a.z-b.z:0;
                    if(dx*dx+dy*dy+dz*dz<(lip?(openMouth?10:4):jaw?27:9))return -1;
                    return add(i,j);
                }
                var refined=SplitEdges(triangles,Mid);
                if(refined==triangles)break;
                triangles=refined;
            }
            return triangles;
        }
        // Share each edge vertex and split its incident triangles together.
        internal static int[] SplitEdges(int[] triangles,Func<int,int,int> split)
        {
            var cache=new Dictionary<(int,int),int>();
            var result=new List<int>(triangles.Length+6000);
            int Mid(int i,int j){
                var key=i<j?(i,j):(j,i);
                if(cache.TryGetValue(key,out int k))return k;
                k=split(i,j);
                if(k>=0)cache.Add(key,k);
                return k;
            }
            void Tri(int a,int b,int c){result.Add(a);result.Add(b);result.Add(c);}
            void Two(int a,int b,int c,int ab,int bc){
                Tri(ab,b,bc);Tri(a,ab,bc);Tri(a,bc,c);
            }
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                int u=Mid(a,b),v=Mid(b,c),w=Mid(c,a);
                if(u>=0&&v>=0&&w>=0){Tri(a,u,w);Tri(u,b,v);Tri(v,c,w);Tri(u,v,w);}
                else if(u>=0&&v>=0)Two(a,b,c,u,v);
                else if(v>=0&&w>=0)Two(b,c,a,v,w);
                else if(w>=0&&u>=0)Two(c,a,b,w,u);
                else if(u>=0){Tri(a,u,c);Tri(u,b,c);}
                else if(v>=0){Tri(b,v,a);Tri(v,c,a);}
                else if(w>=0){Tri(c,w,b);Tri(w,a,b);}
                else Tri(a,b,c);
            }
            return cache.Count==0?triangles:result.ToArray();
        }
    }
}
