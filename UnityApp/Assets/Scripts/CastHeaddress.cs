using System;
using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        // The original scan fuses the fittings and their support. Compress
        // only the buried cores, feathering out before the hair and ears.
        static void SeatFittings(string id,System.Collections.Generic.List<Vector3> scan){
            void Sink(Vector3 c,Vector3 radii,float amount){
                for(int i=0;i<scan.Count;i++){
                    var d=scan[i]*1000-c;
                    if(Mathf.Abs(d.y)>radii.y)continue;
                    var q=new Vector3(d.x/radii.x,d.y/radii.y,d.z/radii.z);
                    float r=q.sqrMagnitude;
                    if(r<1)scan[i]-=d*(amount*.001f*(1-Ramp(r,.47f,1)));
                }
            }
            // Fold the old ribbon ends behind the new loops without a
            // triangle cut at the welded attachment to the hairstyle.
            void Fold(Vector3 c,Vector3 radii,Vector3 target,float scale){
                for(int i=0;i<scan.Count;i++){
                    var p=scan[i]*1000;
                    var d=p-c;
                    if(Mathf.Abs(d.y)>radii.y)continue;
                    var q=new Vector3(d.x/radii.x,d.y/radii.y,d.z/radii.z);
                    float r=q.sqrMagnitude;
                    if(r<1)scan[i]=Vector3.Lerp(p,target+d*scale,1-Ramp(r,.37f,1))*.001f;
                }
            }
            if(id=="qwen"){
                Fold(new Vector3(122,1333,73),new Vector3(33,53,37),new Vector3(128,1343,53),.55f);
                Fold(new Vector3(151,1316,3),new Vector3(55,62,58),new Vector3(137,1332,28),.38f);
                Sink(new Vector3(103,1396,75),new Vector3(58,70,51),.59f);
                Sink(new Vector3(143,1340,36),new Vector3(46,58,60),.33f);
                Sink(new Vector3(154,1232,26),new Vector3(32,68,40),.63f);
            }
            if(id=="claude"){
                Fold(new Vector3(-112,1316,56),new Vector3(52,66,47),new Vector3(-113,1327,40),.42f);
                Fold(new Vector3(-132,1216,28),new Vector3(42,80,56),new Vector3(-123,1257,25),.45f);
                Sink(new Vector3(-100,1365,59),new Vector3(56,61,57),.55f);
                Sink(new Vector3(-124,1244,38),new Vector3(31,71,38),.54f);
            }
            if(id=="xai"){
                // Bury the scanned tiara and its fused curl below the rail.
                // Keep the fringe and the tied section on either side intact.
                for(int i=0;i<scan.Count;i++){
                    var p=scan[i]*1000;
                    float x=Mathf.Abs(p.x);
                    if(x>81 || p.y<1338 || p.z<1)continue;
                    float cover=Ramp(p.z,1,7)*(1-Ramp(x,66,81));
                    float bed=1368-.0047f*x*x;
                    p.y-=Mathf.Max(0,p.y-bed)*cover;
                    scan[i]=p*.001f;
                }
                for(int s=-1;s<=1;s+=2){
                    Fold(V3(77,1348,14),new Vector3(24,30,34),V3(74,1324,10),.46f);
                    Fold(V3(91,1370,-19),new Vector3(31,54,49),V3(97,1340,-25),.19f);
                    Fold(V3(151,1278,-9),new Vector3(42,38,36),V3(122,1285,-24),.13f);
                    Fold(V3(129,1270,-16),new Vector3(37,60,42),V3(112,1276,-29),.21f);
                    Fold(V3(109,1371,-54),new Vector3(48,61,88),V3(103,1334,-56),.37f);
                    Fold(V3(96,1313,-106),new Vector3(43,96,58),V3(104,1313,-89),.34f);
                    Fold(V3(126,1213,-19),new Vector3(21,58,38),V3(113,1230,-34),.31f);
                    Fold(V3(119,1320,-4),new Vector3(52,87,49),V3(108,1319,-19),.35f);
                    Vector3 V3(float x,float y,float z)=>new Vector3(s*x,y,z);
                }
            }
            if(id=="openai"){
                Sink(new Vector3(-102,1281,58),new Vector3(44,43,42),.53f);
            }
            if(id=="kimi"){
                Fold(new Vector3(-133,1389,4),new Vector3(28,33,34),new Vector3(-123,1372,21),.32f);
                Fold(new Vector3(-142,1222,46),new Vector3(33,43,32),new Vector3(-153,1259,21),.43f);
                Fold(new Vector3(-182,1287,-2),new Vector3(57,59,50),new Vector3(-153,1298,5),.54f);
                Sink(new Vector3(-117,1386,22),new Vector3(73,69,64),.72f);
                Sink(new Vector3(-134,1366,24),new Vector3(58,45,47),.45f);
                Sink(new Vector3(-144,1318,18),new Vector3(64,47,45),.38f);
                Sink(new Vector3(-155,1249,16),new Vector3(55,65,62),.31f);
            }
            if(id=="glm"){
                Fold(new Vector3(-118,1268,69),new Vector3(20,103,24),new Vector3(-116,1287,58),.43f);
                Sink(new Vector3(-98,1230,90),new Vector3(34,32,32),.52f);
                Sink(new Vector3(-130,1248,62),new Vector3(36,36,34),.56f);
            }
        }

        // All measurements are in the upright scan's millimetres. Each mount
        // carries its own local right/up/out frame, independent of the camera.
        sealed partial class Headwear
        {
            readonly CastTrim mesh;
            readonly BoneWeight root;
            readonly int detail;
            const float Tau=2*Mathf.PI;
            const int Pearl=0xfdf7f4, Pewter=0x9997ac, Moon=0xe9e8fa, Midnight=0x191b36,
                      Gold=0xe7ad68, Honey=0xffda99, Bronze=0x844d32, Velvet=0x241d30;
            Vector3 center,right,up,facing;
            public Headwear(CastTrim mesh,int head){
                this.mesh=mesh;
                root=new BoneWeight{boneIndex0=head,weight0=1};
                detail=DesktopQuality.Level==0?5:8;
            }
            void Frame(Vector3 p,float yaw,float rise=0,float roll=0){
                float a=yaw*Mathf.Deg2Rad,h=rise*Mathf.Deg2Rad,r=roll*Mathf.Deg2Rad;
                center=p;
                facing=new Vector3(-Mathf.Sin(a)*Mathf.Cos(h),Mathf.Sin(h),Mathf.Cos(a)*Mathf.Cos(h));
                var horizontal=new Vector3(-Mathf.Cos(a),0,-Mathf.Sin(a));
                var vertical=Vector3.Cross(horizontal,facing);
                right=horizontal*Mathf.Cos(r)+vertical*Mathf.Sin(r);
                up=vertical*Mathf.Cos(r)-horizontal*Mathf.Sin(r);
            }
            int Count=>mesh.points.Count;
            int Put(Vector3 v,int rgb,int type,float level=1){
                mesh.points.Add((center+right*v.x+up*v.y+facing*v.z)*.001f);
                mesh.skin.Add(root);
                mesh.finish.Add(Surface(rgb,level,type));
                return Count-1;
            }
            void Tri(int a,int b,int c){
                mesh.indices.Add(a);mesh.indices.Add(b);mesh.indices.Add(c);
            }
            void Join(int a,int sides,bool reverse=false){
                mesh.Band(a,sides,reverse);
            }
            static Vector3 V(float x,float y,float z=0)=>new Vector3(x,y,z);
            static Vector3 Circle(float a,float r,float z=0)=>V(Mathf.Cos(a)*r,Mathf.Sin(a)*r,z);
            static Vector3 Curve(Vector3 a,Vector3 b,Vector3 c,float t){
                float s=1-t;return s*s*a+2*s*t*b+t*t*c;
            }

            // Tubes use parallel sections. In this left/right mirrored frame
            // their winding is the reverse of the vertical lathe below.
            void Wire(int dye,float width,Func<float,Vector3> path,int steps=12,int type=Metal,
                      Func<float,float> taper=null){
                var prior=path(0);var start=Count;
                int sides=detail;
                Vector3 across=Vector3.zero;
                for(int i=0;i<=steps;i++){
                    float t=i/(float)steps;
                    var p=path(t);
                    var tangent=(path(Mathf.Min(1,t+1f/steps))-prior).normalized;
                    if(i==0){
                        var axis=Mathf.Abs(tangent.z)<.9f?Vector3.forward:Vector3.up;
                        across=Vector3.Cross(axis,tangent).normalized;
                    }else across=Vector3.ProjectOnPlane(across,tangent).normalized;
                    var height=Vector3.Cross(tangent,across);
                    float r=width*(taper==null?1:Mathf.Max(.018f,taper(t)));
                    for(int j=0;j<sides;j++){
                        float theta=Tau*j/sides;
                        Put(p+r*(Mathf.Cos(theta)*across+Mathf.Sin(theta)*height),dye,type);
                    }
                    if(i>0)Join(Count-2*sides,sides);
                    prior=p;
                }
                for(int j=1;j<sides-1;j++){
                    Tri(start,start+j,start+j+1);
                    Tri(start+steps*sides,start+steps*sides+j+1,start+steps*sides+j);
                }
            }
            void Rod(Vector3 a,Vector3 b,float r,int dye,int type=Metal)=>Wire(dye,r,t=>Vector3.Lerp(a,b,t),1,type);
            void Loop(Vector3 p,float x,float y,float r,int dye,int type=Metal,int steps=24){
                Wire(dye,r,t=>p+V(x*Mathf.Cos(Tau*t),y*Mathf.Sin(Tau*t)),steps,type);
            }
            void Bead(Vector3 p,float x,float y,float z,int dye,int type=Metal,int facets=0){
                int sides=facets>0?facets:detail*2;
                int rows=facets>0?2:detail;
                for(int i=0;i<=rows;i++){
                    float lat=Mathf.PI*(i/(float)rows-.5f);
                    float radius=Mathf.Max(.0005f,Mathf.Cos(lat));
                    for(int j=0;j<sides;j++){
                        float a=j*Tau/sides;
                        Put(p+V(x*radius*Mathf.Cos(a),y*Mathf.Sin(lat),z*radius*Mathf.Sin(a)),dye,type,
                            .86f+.14f*radius+.18f*Mathf.Sin(lat));
                    }
                    if(i>0)Join(Count-2*sides,sides,true);
                }
            }

            // A shaped sheet with a rolled edge. Back faces have separate
            // vertices so the normals of the two fabric faces never cancel.
            void Cloth(Func<float,float,Vector3> point,int cols,int rows,int dye,
                       Func<float,float,float> shade=null,int type=Satin,bool back=true){
                for(int k=0;k<(back?2:1);k++){
                    for(int i=0;i<=rows;i++){
                        float t=i/(float)rows;
                        for(int j=0;j<=cols;j++){
                            float u=j/(float)cols;
                            int d=Put(point(u,t),dye,type,(k==0?1:.86f)*(shade==null?1:shade(u,t)));
                            if(i==0 || j==0)continue;
                            int a=d-cols-2,b=a+1,c=d-1;
                            if(k==0){Tri(a,c,b);Tri(b,c,d);}else{Tri(a,b,c);Tri(c,b,d);}
                        }
                    }
                }
            }
            // Input is a clockwise, star-convex rim. The centre and shoulder
            // sit at different depths so the trim reads at a grazing angle.
            void Badge(Vector3 p,Vector3[] rim,float depth,int dye,int type=Satin,float bevel=.1f){
                int n=rim.Length,hub=Put(p,dye,type);
                for(int k=0;k<3;k++)
                    for(int i=0;i<n;i++){
                        var q=rim[i]*(k==0?1-bevel:1);
                        Put(p+q-Vector3.forward*(k==0?.1f:k==1?depth*.27f:depth),dye,type,k==0?1:k==1?.93f:.63f);
                    }
                int back=Put(p-Vector3.forward*depth,dye,type,.65f);
                for(int i=0;i<n;i++){
                    int a=hub+1+i,b=hub+1+(i+1)%n;
                    Tri(hub,a,b);Tri(back,b+2*n,a+2*n);
                    for(int k=0;k<2;k++){Tri(a,a+n,b);Tri(a+n,b+n,b);a+=n;b+=n;}
                }
            }
            void Disc(Vector3 p,float r,float depth,int dye,int type=Satin,int n=36,float angle=0){
                var edge=new Vector3[n];
                for(int j=0;j<n;j++)edge[j]=Circle(angle-j*Tau/n,r);
                Badge(p,edge,depth,dye,type);
            }
            void Bar(Vector3 a,Vector3 b,float width,int dye,float depth=1.8f,int type=Satin){
                var d=.5f*(b-a);
                var normal=V(-d.y,d.x).normalized*(width*.5f);
                Badge((a+b)*.5f,new[]{-d+normal,d+normal,d-normal,-d-normal},depth,dye,type);
            }
            // Woven loops, pleated ribbon tails and tassels share only the
            // head joint. These parts stay under the brooch on a full turn.
            void Ribbon(Vector3 a,Vector3 b,Vector3 c,float w0,float w1,int dye,int seam=0,float fold=2){
                Vector3 P(float u,float t){
                    float v=2*u-1;
                    var dir=Vector3.Lerp(b-a,c-b,t);
                    var side=V(-dir.y,dir.x).normalized;
                    float wave=Mathf.Cos(2.15f*Mathf.PI*v+.6f*t);
                    return Curve(a,b,c,t)+side*v*Mathf.Lerp(w0,w1,t)+V(0,0,fold*(wave-.63f*v*v));
                }
                Cloth(P,14,9,dye,(u,t)=>.96f+.108f*Mathf.Cos(12.7f*u)-.15f*(1-t));
                if(seam!=0){
                    foreach(float u in new[]{.04f,.96f})Wire(seam,.49f,t=>P(u,t)+V(0,0,.26f),12);
                    Wire(seam,.55f,u=>P(u,1)+V(0,0,.24f),15);
                }
            }
            void Bow(Vector3 p,float wide,float tall,int dye,int piping=0,float tilt=0){
                for(int s=-1;s<=1;s+=2){
                    Vector3 P(float u,float t){
                        float v=u*2-1;
                        float reach=.85f+.15f*Mathf.Cos(v*1.56f);
                        float x=wide*t*reach;
                        float y=tall*(.24f+.76f*Mathf.Sin(t*1.45f))*v+t*(tilt*s+2);
                        float tuck=Mathf.Cos(v*5.1f)*Mathf.Sin(t*Mathf.PI);
                        float z=5*Mathf.Sin(t*2.9f)+3.4f*tuck-3.8f*t*v*v;
                        return p+V(x*s,y,z);
                    }
                    Cloth(P,16,12,dye,(u,t)=>.96f+.18f*Mathf.Cos((u-.5f)*10.2f)*Mathf.Sin(t*Mathf.PI)-.19f*(1-t));
                    if(piping!=0){
                        Wire(piping,.65f,u=>P(u,1),16);
                        foreach(float u in new[]{0f,1f})Wire(piping,.53f,t=>P(u,t),14);
                    }
                }
                Bead(p+V(0,0,3),9,12,7,dye,Satin);
            }
            void Tassel(Vector3 p,float len,float width,int dye,int mount){
                Bead(p,width*.63f,width*.68f,width*.63f,mount);
                int n=detail*3;
                for(int i=0;i<=5;i++){
                    float t=i*.2f;
                    for(int j=0;j<n;j++){
                        float a=Tau*j/n;
                        float r=width*(.35f+.73f*t)*(.94f+.12f*(j%2));
                        Put(p+V(r*Mathf.Cos(a),-len*t-1.4f*t*t*(j%2),r*Mathf.Sin(a)),dye,Satin,
                            (.86f+.21f*(j%2))*(.78f+.3f*t));
                    }
                    if(i>0)Join(Count-2*n,n);
                }
                for(int i=1;i<n-1;i++)Tri(Count-n,Count-n+i,Count-n+i+1);
                Bead(p-V(0,3.3f),width*.58f,2,width*.58f,mount);
            }

            // Match the neutral sleeve prints in CastPortrait.FoxPin. Do not use
            // the blue satin reflection on any part of the Z, including its rim.
            const int FoxMark=9, FoxBlack=0x171717, FoxEdge=0x101010,
                      FoxSilver=0xc8c8c8, FoxWhite=0xffffff;

            // Scallops and lashes follow the same double curvature as the mask.
            void Fox(){
                Frame(V(6,1404,89),0);
                const int onyx=0x17131a;
                Vector3 Face(float x,float y,float dz=0)=>V(x,y,
                    -(y>0?1.04f:.80f)*y-.00645f*x*x+dz);
                Vector3 Rim(float u,float t){
                    float s=2*u-1,x=82*s;
                    float mid=7-33*s*s-7*Mathf.Sin(s*2.65f)*Mathf.Sin(s*2.65f);
                    float v=(t*2-1)*Mathf.Sqrt(Mathf.Max(0,1-s*s))*(26+11*s*s);
                    return Face(x,mid+v,1.5f-2.8f*s*s+2*Mathf.Sin(t*Mathf.PI));
                }
                Cloth(Rim,64,14,onyx,(u,t)=>.84f+.23f*Mathf.Sin(t*Mathf.PI));
                Vector3 Edge(float t){
                    float a=t*Tau;
                    return Rim(.5f+.5f*Mathf.Cos(a),t<.5f?1:0);
                }
                Vector3 Lace(float u,float t){
                    var e=Edge(u);
                    var tangent=Edge(Mathf.Repeat(u+.002f,1))-Edge(Mathf.Repeat(u-.002f,1));
                    var outwards=V(tangent.y,-tangent.x).normalized;
                    float wave=Mathf.Cos(36*Tau*u);
                    var p=e+outwards*(.1f+(9.6f+2*wave)*t);
                    return Face(p.x,p.y,.7f+2.7f*wave*t-1.4f*t);
                }
                Cloth(Lace,216,3,Pearl,(u,t)=>.95f+.16f*Mathf.Cos(36*Tau*u));
                Wire(Pewter,.58f,u=>Lace(u,1),216);
                Wire(onyx,2.15f,Edge,112,Satin);
                Vector3 Band(float u,float t){
                    float s=u*2-1,x=s*96;
                    float arc=Mathf.Sqrt(1.0001f-.986f*s*s);
                    float h=91*arc-46;
                    float pleat=Mathf.Cos(22*Tau*u);
                    float f=16*t+2.5f*t*pleat;
                    return V(x+s*f,h+arc*f,-31-9*s*s-t*(5+2*pleat));
                }
                Cloth(Band,176,4,Moon,(u,t)=>.93f+.17f*Mathf.Cos(22*Tau*u));
                Wire(Pearl,.9f,t=>Band(t,1),176);
                Wire(onyx,6.2f,t=>Band(t,.08f),52,Satin);
                Wire(0x2b315c,1.35f,t=>Band(t,.12f)+V(0,0,5.7f),52);
                foreach(int s in new[]{-1,1}){
                    Vector3 Lid(float t){
                        float x=25+38*t,y=-2-16*t-5*Mathf.Sin(t*Mathf.PI)+8*t*t;
                        return Face(x*s,y,6);
                    }
                    Wire(Pearl,1.62f,Lid,19,Satin,t=>.12f+.9f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.4f));
                    for(int i=0;i<5;i++){
                        float t=.13f+.18f*i;
                        var v=Lid(t);
                        Wire(Pearl,1.13f,k=>v+V((t-.35f)*6*s,-4.8f,4)*k,3,Satin,k=>1-k*.86f);
                    }
                }

                Frame(V(-99,1356,86),31,0,14);
                Ribbon(V(0,-3,-7),V(11,-36,1),V(17,-83,-3),10,17,onyx,0x525985);
                Ribbon(V(0,-3,-10),V(37,-46,-6),V(51,-94,-7),11,18,Moon,Pewter);
                Bow(V(0,-5,-9),34,18,onyx,0x565881);
                Vector3[] Plate(float w,float h)=>new[]{V(-w,h-2),V(-w+2,h),V(w-2,h),V(w,h-2),
                    V(w,2-h),V(w-2,-h),V(2-w,-h),V(-w,2-h)};
                Badge(V(0,0,4),Plate(21,23),11,FoxEdge,FoxMark);
                Badge(V(0,0,5),Plate(18.6f,20.6f),1.7f,FoxSilver,FoxMark);
                Badge(V(0,0,6),Plate(17.6f,19.6f),1.5f,FoxBlack,FoxMark);
                Badge(V(-4,9,7),new[]{V(-7,3),V(7,3),V(2,-3),V(-7,-3)},1.4f,FoxWhite,FoxMark);
                Badge(V(4,-9,7),new[]{V(-2,3),V(7,3),V(7,-3),V(-7,-3)},1.4f,FoxWhite,FoxMark);
                Badge(V(0,0,7),new[]{V(5,12),V(13,12),V(-5,-12),V(-13,-12)},1.4f,FoxWhite,FoxMark);

                foreach(int s in new[]{-1,1}){
                    bool near=s<0;
                    Frame(near?V(-98,1230,91):V(-130,1248,63),near?12:25,0,s*4);
                    var top=near?V(-12,110,-7):V(-18,96,7);
                    Wire(0x161228,2.05f,t=>Curve(V(0,21,0),top*.54f+V(0,11,11),top,t),18,Satin);
                    Wire(Moon,.75f,t=>Curve(V(0,21,3),top*.54f+V(0,11,15),top+V(0,0,3),t),18);
                    Loop(V(0,21),3,3,1,Silver);
                    Bead(V(0,0),18.4f,18.4f,18.4f,0xb3aec9,Satin);
                    for(int i=-1;i<=1;i++)
                        Wire(i==0?Midnight:Moon,i==0?1.4f:1.2f,t=>V(18.7f*Mathf.Sin(Tau*t),1.8f*i,18.7f*Mathf.Cos(Tau*t)),32);
                    Bead(V(0,-4,17.9f),4,3.7f,1,onyx,Satin);
                    Wire(onyx,1.52f,t=>V(1.7f*Mathf.Sin(t*Mathf.PI),-17.95f*Mathf.Sin(1.96f*t+.28f),
                        18.15f*Mathf.Cos(1.96f*t+.28f)),16,Satin);
                    Wire(Moon,.92f,t=>V(10*Mathf.Cos(t*1.9f+.86f),9+4*Mathf.Sin(t*1.9f+.86f),13.5f),10,Metal,t=>Mathf.Sin(t*Mathf.PI));
                    if(near)Tassel(V(17,-4,-19),41,5.2f,Moon,Silver);
                }
            }

            void Moonlight(){
                const int silk=0x242056;
                Frame(V(-129,1365,38),38,4,5);
                Vector3 Arc(float u,float t){
                    float a=(.47f+1.05f*t)*Mathf.PI;
                    float w=Mathf.Sin(t*Mathf.PI);
                    return V(3,13,-4)+Circle(a,40-14*w*u,2*Mathf.Sin(u*Mathf.PI));
                }
                Cloth(Arc,6,36,Moon,null,Metal);
                Wire(Pewter,.96f,t=>Arc(0,t),30);
                Wire(Pewter,.7f,t=>Arc(1,t),30);
                for(int i=0;i<7;i++){
                    var p=Arc(.45f,.21f+.068f*i)+V(0,0,2);
                    Bead(p,2,2,1,Pewter,Metal,4);
                    Bead(p+V(0,0,.55f),1.35f,1.35f,1,Moon,Metal,4);
                }
                Vector3[] Prism(float w)=>new[]{V(0,w),V(.91f*w,-.53f*w),V(-.91f*w,-.53f*w)};
                Badge(V(0,0,3),Prism(40),11,Midnight);
                Badge(V(0,0,4),Prism(38),2,Pearl,Metal);
                Badge(V(0,0,5),Prism(34),2,0x0d1023,Enamel);
                // Polished return on the far tip of the crescent.
                Badge(V(8,22,1),new[]{V(-9,-3),V(9,11),V(6,-7),V(-3,-10)},4,Pewter,Metal);
                Badge(V(8,22,2),new[]{V(-7,-3),V(7,9),V(5,-6),V(-2,-8)},2,Moon,Metal);
                Bar(V(-47,-9,6),V(-14,2,6),1.85f,Pearl);
                Cloth((u,t)=>V(-14+29*u,2+u*(t*14-7),6),2,2,0x899bb6);
                int[] band={0x945bff,0x528dff,0x42dfca,0xffff4f,0xff963e,0xff4655};
                for(int i=0;i<band.Length;i++){
                    float a=(i-3)/6f;
                    Cloth((u,t)=>V(14+38*u,2+4*u+(a+t/6)*(14+9*u),6-u*6),4,1,band[i]);
                }
                Frame(V(-142,1318,38),34,0,9);
                Bar(V(0,0,-6),V(-7,37,-6),6,Pewter,5,Metal);
                Ribbon(V(2,0,-5),V(13,-39,-6),V(16,-82,2),10,25,silk,0x454471);
                Ribbon(V(3,1,-9),V(28,-25,-13),V(41,-49,-11),8,18,0xe1ddf9,Pewter);
                Bow(V(0,0,0),49,25,silk,0x13142f);
                for(int i=0;i<2;i++){
                    float z=11+2*i,w=6.4f-i*1.8f;
                    int col=i==0?Midnight:Pearl;
                    Bar(V(-9,-15,z),V(-9,15,z),w,col,2.8f,Metal);
                    Bar(V(-9,-1,z),V(10,15,z),w,col,2.9f,Metal);
                    Bar(V(-6,2,z),V(13,-15,z),w,col,2.9f,Metal);
                }
                Rod(V(-4,-12,11),V(-2,-17,12),.96f,Pearl);
                for(int i=0;i<7;i++){
                    var p=V(-2,-17-6*i,12-.36f*i);
                    Loop(p,i%2==0?2.9f:1.25f,3.9f,.83f,Pearl,Metal,12);
                }
                var a0=V(-10,-65,10);var b0=V(7,-57,10);
                Bar(a0,b0,5,Pearl,3,Metal);
                Bar(a0-V(0,6),b0-V(0,6),2.6f,Moon,2,Metal);
                foreach(var v in new[]{a0,b0}){
                    Bar(v+V(0,1),v-V(0,22),3,Pearl,3,Metal);
                    Bead(v-V(4,22),6.4f,5.3f,3,Moon);
                }
            }

            void Sun(){
                Frame(V(-96,1367,66),41,6);
                const int coffee=0x542322, silk=0x241a21;
                Ribbon(V(6,-5,-9),V(23,-69,-12),V(42,-149,1),12,32,0xffebd6,0xbe8758,3.2f);
                Ribbon(V(4,0,-6),V(29,-47,1),V(32,-92,2),10,28,silk,Gold,3.5f);
                Ribbon(V(4,-3,-6),V(24,-30,8),V(35,-45,8),10,20,silk,Bronze,3);
                Wire(Honey,.85f,t=>Curve(V(9,-21,3),V(28,-62,11),V(35,-90,9),t));
                Wire(Bronze,1.35f,t=>Curve(V(35,-88,9),V(38,-114,7),V(40,-133,10),t));
                for(int i=0;i<2;i++){
                    var p=V(37+i*2,-106-i*12,8+i);
                    Bead(p,5-i,6-i,5-i,Gold);
                    Bead(p+V(-1,1,3),2,2,1.5f,Honey);
                }
                Tassel(V(40,-130,10),36,9,0xffe3bc,Gold);
                // Two alternating tiers, with a copper seat and a raised fold.
                for(int i=0;i<16;i++){
                    float a=i*Tau/16+.086f;
                    bool lower=i%2!=0;
                    float reach=lower?42:38;
                    Vector3 Petal(float u,float t){
                        float x=(2*u-1)*6.3f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.78f);
                        float z=(lower?2:4)+Mathf.Sin(t*Mathf.PI)*(4-3*Mathf.Abs(2*u-1));
                        return Circle(a,7+t*(reach-7),z)+Circle(a+Mathf.PI*.5f,x);
                    }
                    Cloth(Petal,6,10,lower?0xc6542b:0xf78843,(u,t)=>.75f+.51f*t-.21f*u);
                    foreach(float u in new[]{0f,1f})Wire(coffee,.87f,t=>Petal(u,t),10,Satin);
                    Wire(Honey,1.1f,t=>Petal(.38f,.36f+.57f*t)+V(0,0,.53f),9,Metal,t=>Mathf.Sin(t*Mathf.PI));
                }
                Bead(V(0,0,7),12,13,6,coffee,Satin);
                Bead(V(0,0,10),9.5f,10.5f,6,0xf09546);
                Loop(V(0,0,12),9.4f,10.4f,.92f,Honey);
                Bead(V(-2.5f,3.2f,15.3f),3,3.7f,1,Pearl);
            }

            void Compass(){
                const int foil=0xefca94,ink=0x272344,blue=0x423d94;
                Frame(V(0,0),0);
                Vector3 Seam(float t)=>Curve(V(-88,1402,92),V(-59,1442,101),V(-21,1463,75),t);
                Wire(0x2f3269,2.3f,Seam,23,Satin);
                for(int i=0;i<9;i++){
                    Wire(foil,.78f,t=>Seam((i+.64f*t)/9)+V(0,1.4f,1.4f),4);
                }
                Frame(V(129,1352,64),-33,0,-12);
                Bow(V(0,3,-7),39,21,Moon,0x797baa,-4);
                Ribbon(V(-3,2,-8),V(-26,-19,-15),V(-37,-47,-18),10,17,0xe1d9ef,0x9690ac);
                Ribbon(V(-1,2,-4),V(-8,-42,-4),V(-16,-73,-4),9,16,Pearl,0x978bb4);
                Ribbon(V(3,0,0),V(13,-18,8),V(14,-45,13),8,15,Moon,0x8276a8);
                Frame(V(155,1261,31),-25);
                Rod(V(0,23,0),V(0,-24,0),1.6f,foil);
                for(int i=-1;i<=1;i++){
                    var p=V(0,i*14);
                    Bead(p,8-Mathf.Abs(i)*4,11-Mathf.Abs(i)*5,6,foil,Metal,4);
                    Bead(p+V(0,0,2),6-Mathf.Abs(i)*4,8-Mathf.Abs(i)*5,5,0x8b92ff,Glass,4);
                }
                Tassel(V(0,-22),41,10.7f,0x5268d3,foil);

                Frame(V(104,1395,80),-38,17,14);
                Disc(V(0,0,-6),32,11,ink);
                Disc(V(0,0,4),34,14,ink);
                Disc(V(0,0,5),32.8f,3,foil,Metal);
                Disc(V(0,0,6),29,2,blue);
                Loop(V(0,0,6),29,29,.95f,Bronze);
                Loop(V(0,0,6),32,32,1,foil);
                for(int i=0;i<4;i++){
                    float a=(i+1)*Tau/4;
                    float reach=i==0?54:41;
                    var p=Circle(a,33,7);
                    var s=Circle(a+Tau/4,7);
                    Badge(p,new[]{Circle(a,reach-33),-s,Circle(a,-7),s},4,Bronze,Metal);
                    Bead(p+V(0,0,.5f),4,4,2,foil,Metal,4);
                    Wire(foil,4,t=>p+V(0,0,1)+Circle(a,(reach-33)*t),3,Metal,t=>1-t);
                }
                // Three rounded arrowheads, each rotated a third of a turn.
                for(int i=0;i<3;i++){
                    float a=i*Tau/3;
                    var u=Circle(a,1);var v=Circle(a+Tau/4,1);
                    Vector3 Mark(float x,float y)=>x*u+y*v+V(0,0,8);
                    var tip=Mark(-9,12);var fin=Mark(-4,18);var end=Mark(10,12);
                    Bar(tip,end,8.2f,Pearl);Bar(tip,fin,7.7f,Pearl);
                    foreach(var p in new[]{tip,fin,end})Disc(p+V(0,0,.24f),3.97f,2,Pearl,Satin,14);
                }
            }

            // A lined stand collar hides the sawtooth edge where the old
            // bow and the throat share the same triangles.
            void StandCollar(){
                const int satin=0x302326,hem=0xe4ac68;
                Frame(V(0,0,0),0);
                Vector3 Band(float u,float v){
                    float a=(u-.5f)*3.98f;
                    float flare=1-Mathf.Sin(v*Mathf.PI);
                    float x=(33+5*flare)*Mathf.Sin(a);
                    float crest=19*Ramp(Mathf.Abs(x),4,29);
                    float y=Mathf.Lerp(1064,1107,v)+crest*v*v*v;
                    return V(x,y,-6+(35+7*(1-v)+3*flare)*Mathf.Cos(a));
                }
                Cloth(Band,36,12,satin,(u,v)=>.92f+.074f*Mathf.Cos(27*u),BlackSilk);
                foreach(float t in new[]{.62f,.72f})
                    Wire(hem,t>.65f?.86f:.39f,u=>Band(u,t)+V(0,0,.53f),40);
                Wire(0x1a1215,1.03f,u=>Band(u,1),40,BlackSilk);
                Cloth((u,t)=>{
                    var lip=Band(u,1);
                    return Vector3.Lerp(lip,V(.68f*lip.x,lip.y-5,.63f*lip.z-3),t);
                },36,3,0x1f1519,type:BlackSilk);
                for(int sign=-1;sign<=1;sign+=2){
                    int s=sign;
                    Vector3 Lapel(float u,float v){
                        float x=Mathf.Lerp(22,80+32*v,u);
                        float y=Mathf.Lerp(1054+14*u,1110+19*u,v);
                        float z=6+u*16-(y-1060)*.39f+3*Mathf.Sin(4*u+v);
                        return V(x*s,y,z);
                    }
                    Cloth(Lapel,20,12,0xac153e,(u,v)=>.74f+.24f*u-.11f*Mathf.Cos(7*u+v));
                    Wire(0x460f28,1.8f,u=>Lapel(u,1),22,Satin);
                }
            }

            // Mounted to the upper torso. All pieces of the pin and the
            // loops use one frame, independent of jaw and hair deformation.
            public void Cravat(){
                const int silk=0x332426,fold=0x201618,edge=0xf1c990;
                const int rose=0xe9b380;
                StandCollar();
                Frame(V(0,1064,52),0);
                for(int sign=-1;sign<=1;sign+=2){
                    int s=sign;
                    Vector3 End(float u,float t){
                        float v=2*u-1;
                        float x=9+23*t-3.3f*Mathf.Sin(t*Mathf.PI)+v*(7.3f+3.6f*t);
                        float d=8+67*t+Mathf.Pow(t,5)*(3*v-5*(1-Mathf.Abs(v)));
                        float grain=Mathf.Cos(v*4.4f+t*.9f)*1.3f;
                        return V(s*x,-d,2+.018f*d+.00855f*d*d+grain+.046f*x);
                    }
                    Cloth(End,16,32,silk,(u,t)=>.9f+.18f*Mathf.Cos((2*u-1)*4.4f+t*.9f),BlackSilk);
                    foreach(float u in new[]{.076f,.924f})
                        Wire(rose,.53f,t=>End(u,t)+V(0,0,.54f),28);
                    Wire(rose,.61f,u=>End(u,1)+V(0,0,.53f),16);
                    Vector3 Wing(float u,float t){
                        float v=u*2-1;
                        float reach=8+44*t-(2.7f*v*v-1.1f*v)*t*t;
                        float y=(9+15.7f*t+3*Mathf.Sin(Mathf.PI*t))*v+.65f*t;
                        float crease=Mathf.Cos(v*5.7f+.4f)*Mathf.Sin(2.52f*t+.35f);
                        float z=2.9f+4.5f*Mathf.Sin(t*2.7f)+3.2f*crease-.235f*y-2.1f*t*v*v;
                        return V(s*reach,y,z);
                    }
                    // Turn the satin back upon itself. The visible upper
                    // return keeps the bow dimensional from either side.
                    Vector3 Return(float u,float t){
                        var p=Wing(u,t);
                        return V(p.x*.96f,p.y*(.8f+.28f*u),p.z-(27-5*t));
                    }
                    Cloth(Return,12,14,fold,type:BlackSilk);
                    Cloth(Wing,26,20,silk,(u,t)=>.92f+.28f*Mathf.Cos((u*2-1)*5.7f+.4f)-.17f*(1-t),BlackSilk);
                    foreach(float u in new[]{0f,1f}){
                        Cloth((v,t)=>{
                            var p=Vector3.Lerp(Wing(u,t),Return(u,t),v);
                            return p+V(0,(2*u-1)*2.1f*Mathf.Sin(Mathf.PI*v),0);
                        },7,18,silk,(v,t)=>.94f-.4f*v,BlackSilk);
                        Wire(fold,1.13f,t=>Wing(u,t),18,BlackSilk);
                        Wire(edge,.72f,t=>Wing(u,t)+V(0,0,.98f),18);
                    }
                    Wire(fold,1.2f,u=>Wing(u,1),24,BlackSilk);
                    Wire(edge,.72f,u=>Wing(u,1)+V(0,0,1.05f),24);
                    Bead(Wing(.5f,.69f)+V(0,0,.85f),2.3f,3.1f,1.3f,edge,Metal,4);
                }
                // Diamond drop and gold orbit match the tiara.
                Frame(V(0,1025,66),0,35);
                Rod(V(0,9,-1),V(0,29,-3),1.1f,rose);
                Bead(V(0,0,0),9,17,3.4f,edge,Metal,4);
                Bead(V(0,0,2.6f),6.7f,12.6f,2.8f,0xbd224c,Glass,4);
                Frame(V(0,1064,65),0,13);
                Disc(V(0,0,0),17.8f,9,fold,BlackSilk,48);
                Loop(V(0,0,.35f),16.6f,16.6f,1.48f,edge,Metal,48);
                Loop(V(0,0,.86f),14.7f,14.7f,.44f,Bronze,Metal,44);
                Disc(V(0,0,1.27f),7.7f,1.1f,rose,Metal,38);
                for(int j=0;j<2;j++){
                    Wire(j==0?fold:edge,j==0?2.5f:1.26f,
                        t=>V(-11+22*t,-11.7f+23.4f*t,j==0?2.3f:3.98f),
                        24,Metal,t=>Mathf.Min(1,Mathf.Min(t,1-t)*5));
                }
            }

            // Neutral silk keeps the warm dye even under the blue night light.
            const int RibbonSilk=BlackSilk, WarmGold=Metal;
            const int CrownInk=0x211519, CrownFace=0x342329, RibbonDye=0x423439,
                ShadowFold=0x24191f, Champagne=0xd8ad83, Antique=0x996748;

            void Crown(){
                Frame(V(0,1387,47),0,10);
                Vector3 Rail(float x,float y,float z=0)=>V(x,y-.0034f*x*x,z-.006f*x*x);
                float[] cuts={0,14,23,32,45,58,67,71};
                float[] tips={33,21,15,23,6,20,2,-6};
                int div=detail;
                // Use one continuous rail so adjacent tips share bevel normals.
                Vector3 Rim(float t,float z){
                    float f=(t*2-1)*(cuts.Length-1);
                    int k=Mathf.Min(cuts.Length-2,(int)Mathf.Abs(f));
                    float u=Mathf.Abs(f)-k;
                    return Rail(Mathf.Sign(f)*Mathf.Lerp(cuts[k],cuts[k+1],u),
                        Mathf.Lerp(tips[k],tips[k+1],u)-Mathf.Sin(u*Mathf.PI)*1.84f,z);
                }
                Wire(Champagne,1.69f,t=>Rim(t,.23f),2*div*(cuts.Length-1),WarmGold);
                Wire(0xc0936d,1.41f,t=>Rim(t,-4.32f),2*div*(cuts.Length-1),WarmGold);
                foreach(int s in new[]{-1,1}){
                    for(int i=0;i<cuts.Length-1;i++){
                        Vector3 Panel(float u,float t,float z){
                            float x=Mathf.Lerp(cuts[i],cuts[i+1],u);
                            float h=Mathf.Lerp(tips[i],tips[i+1],u)-Mathf.Sin(u*Mathf.PI)*1.84f;
                            return Rail(s*x,Mathf.Lerp(-13,h,t),z);
                        }
                        // Close the bevel, including the side seen from the desk.
                        Cloth((u,t)=>Panel(u,t,0),div,6,CrownFace,
                            (u,t)=>.78f+.25f*t+.09f*Mathf.Sin(3.14f*u),RibbonSilk);
                        Cloth((u,t)=>Panel(u,t,-4.3f),div,5,0x302026,
                            (u,t)=>.92f+.15f*t,RibbonSilk);
                        Cloth((u,t)=>Panel(u,1,-4.3f*t),div,2,Antique,type:WarmGold);

                        if(i==cuts.Length-2)Cloth((u,t)=>Panel(1,u,-4.3f*t),3,2,Antique,type:WarmGold);
                    }
                    // A soft facing nests the rail into the hair over its entire arc.
                    Cloth((u,t)=>Rail(s*71*u,-12-17*t,-.46f-12*t),28,4,CrownInk,type:RibbonSilk);
                    Cloth((u,t)=>Rail(s*71*u,-11-13*t*t,-4-39*t),28,8,0x302026,
                        (u,t)=>1-.25f*t,RibbonSilk);
                    Wire(Antique,.64f,u=>Rail(s*71*u,-11.12f,-9.5f),28,WarmGold);
                    Cloth((u,t)=>Vector3.Lerp(Rail(s*71,-12-17*t,-.46f-12*t),
                        Rail(s*71,-11-13*t*t,-4-39*t),u),2,8,CrownInk,type:RibbonSilk);
                    Wire(Champagne,1.48f,t=>Rail(s*71*t,-11,.18f),24,WarmGold);
                    Wire(Antique,.63f,t=>Rail(s*70*t,-7.5f,.30f),24,WarmGold);
                    Wire(0xc49171,1.12f,t=>Rail(s*71*t,-11,-4.4f),24,WarmGold);
                    for(int i=0;i<2;i++){
                        var p=Rail(s*(i==0?32:58),i==0?13:10,.71f);
                        Bead(p,4.45f,7.2f,2.2f,Champagne,WarmGold,4);
                        Bead(p+V(0,0,1.2f),2.86f,4.8f,1.95f,0x582332,RibbonSilk,4);
                        Bead(p+V(0,0,-5.65f),2.61f,4.9f,1.62f,0xb68862,WarmGold,4);
                    }
                }
                // The diagonal cuts across the ring on the front only.
                Disc(V(0,1,5),21,11,CrownInk,RibbonSilk,56);
                Wire(Champagne,2.15f,t=>V(18*Mathf.Cos(Tau*t+.78f),
                    1+18*Mathf.Sin(Tau*t+.78f),5.4f),56,WarmGold);
                Disc(V(0,1,6.5f),9.8f,3,0xe6bc8e,WarmGold,48);
                foreach(int s in new[]{1,-1}){
                    Wire(s==1?CrownInk:Champagne,s==1?3.37f:1.86f,
                        t=>V(-21+37.9f*t,-21+39.9f*t,(s==1?8.4f:11.3f)-5*Mathf.Pow(t,7)),30,s==1?RibbonSilk:WarmGold,
                        t=>Mathf.Min(1,Mathf.Min(t,1-t)*4.5f));
                }
                Bead(V(0,26,2.1f),5.1f,7.4f,3,Champagne,WarmGold,4);
                Bead(V(0,26,4.2f),2.9f,4.3f,1.7f,0x522631,RibbonSilk,4);
                Loop(V(0,1,-6.3f),17,17,1.28f,0xc69970,WarmGold,44);
                Bead(V(0,1,-6),5,8,2.6f,Antique,WarmGold,4);
                Bead(V(0,1,-7.3f),3.18f,5.1f,2.17f,0x4b202b,RibbonSilk,4);
                foreach(int s in new[]{-1,1})TailBow(s);
            }

            // A returned fold encloses the ends of each loop. Its edges and
            // the inset stitched stripe follow the same curve as the face.
            void SilkLoop(Vector3 pivot,float angle,float length,float width,bool rear){
                float a=angle*Mathf.Deg2Rad;
                var along=V(Mathf.Cos(a),Mathf.Sin(a));
                var transverse=V(-along.y,along.x);
                Vector3 P(float u,float t,float back=0){
                    float v=2*u-1, lift=Mathf.Sin(Mathf.PI*t);
                    float reach=t*length*(1-(rear?.38f:.135f)*v*v)+3;
                    float spread=width*(.22f+.78f*Mathf.Sin(t*(rear?1.91f:1.48f)));
                    float fold=Mathf.Cos(v*5.6f+.41f*t)*Mathf.Sin(2.55f*t+.27f);
                    float depth=7*lift+3.4f*fold-2.6f*t*v*v;
                    return pivot+along*reach+transverse*(v*spread)
                        +V(0,0,Mathf.Lerp(depth,-6-5*lift-1.2f*fold,back));
                }
                int steps=detail*2;
                Cloth((u,t)=>P(u,t),steps+4,steps,RibbonDye,
                    (u,t)=>.87f+.29f*Mathf.Cos((2*u-1)*5.6f+.41f*t)*Mathf.Sin(t*2.55f+.27f)
                        -.16f*(1-t)+.12f*t,RibbonSilk);
                Cloth((u,t)=>P(u,t,1),10,9,ShadowFold,type:RibbonSilk);
                foreach(float u in new[]{0f,1f}){
                    Cloth((v,t)=>P(u,t,v),4,steps,0x322228,(v,t)=>1-.45f*v,RibbonSilk);
                    Wire(ShadowFold,.84f,t=>P(u,t),steps,RibbonSilk);
                }
                Cloth((u,b)=>P(u,1,b)+along*(1.34f*Mathf.Sin(b*Mathf.PI)),steps+4,5,0x35262b,
                    (u,b)=>1-.28f*b,RibbonSilk);
                Wire(ShadowFold,.78f,u=>P(u,1),steps+4,RibbonSilk);
                if(!rear)Wire(0x9e7254,.47f,u=>P(u,.946f)+V(0,0,.28f),steps+4,WarmGold);
            }

            void SilkEnd(Vector3 a,Vector3 b,Vector3 c,float w,bool edge){
                Vector3 P(float u,float t){
                    var tangent=Vector3.Lerp(b-a,c-b,t);
                    var across=V(-tangent.y,tangent.x).normalized;
                    float v=u*2-1;
                    float tuck=2.9f*Mathf.Cos(4.85f*v+t*.94f)-1.64f*v*v;
                    float length=t-3.1f*t*t*t*(1-Mathf.Abs(v))/Mathf.Max((c-a).magnitude,15);
                    return Curve(a,b,c,length)+across*(v*w*(.57f+.43f*t))+V(0,0,tuck);
                }
                Cloth(P,16,14,0x37272e,(u,t)=>.87f+.17f*Mathf.Cos((u*2-1)*4.85f+.94f*t)+.12f*t,RibbonSilk);
                foreach(float u in new[]{0f,1f})Wire(ShadowFold,.8f,t=>P(u,t),15,RibbonSilk);
                if(!edge)return;
                Wire(Antique,.61f,t=>P(.90f,t)+V(0,0,.34f),16,WarmGold);
                Wire(Antique,.54f,u=>P(u,1)+V(0,0,.35f),16,WarmGold);
                var q=P(.63f,.81f)+V(0,0,1.13f);
                Bead(q,1.42f,4.4f,1,Champagne,WarmGold,4);
                Bead(q,3.55f,1.29f,1,Champagne,WarmGold,4);
            }

            void TailBow(int s){
                // A continuous ribbon goes over the tied hair between the knots.
                Frame(V(-103*s,1330,0),0);
                Vector3 Band(float u,float t){
                    float a=Mathf.PI*t, v=2*u-1, arc=Mathf.Sin(a);
                    float r=2.4f*Mathf.Cos(4*v)-v*v;
                    return V(s*(6-12*arc+v*14),2+(29+r)*arc,-56+(65+r)*Mathf.Cos(a));
                }
                Cloth(Band,16,32,RibbonDye,(u,t)=>.81f+.15f*Mathf.Cos(8*u-4),RibbonSilk);
                // Turn both selvages in so no piece floats free seen from the side.
                foreach(float u in new[]{0f,1f}){
                    Cloth((v,t)=>Band(u,t)+V(s*(1-2*u)*v*5,-v*13,0),4,32,
                        ShadowFold,(v,t)=>1-.32f*v,RibbonSilk);
                    Wire(ShadowFold,.94f,t=>Band(u,t),32,RibbonSilk);
                }
                Wire(0x956447,.50f,t=>Band(.115f,t)+V(0,.41f,0),32,WarmGold);
                // Extend the binding around each temple up to the last crown point.
                Vector3 Tab(float u,float t){
                    var a=V(-38*s,32,18);
                    var b=V(-23*s,27,19);
                    var c=V(5*s,8,9);
                    return Curve(a,b,c,t)+V(3*s*(u-1),16*(u-1),8*(1-u));
                }
                Cloth(Tab,5,14,CrownFace,(u,t)=>.68f+.28f*u,RibbonSilk);
                Cloth((u,t)=>Tab(1,t)+V(0,-13*u*u,-20*u),7,14,CrownInk,type:RibbonSilk);
                Wire(Antique,.86f,t=>Tab(.94f,t*.71f),12,WarmGold);
                Frame(V(-114*s,1331,16),s*46,0,s*-13);
                SilkEnd(V(0,0,-4),V(8*s,-45,19),V(23*s,-119,36),17,false);
                SilkEnd(V(7*s,0,-6),V(28*s,-23,9),V(43*s,-56,17),18,true);
                SilkLoop(V(0,5,-14),90+35*s,44,14,true);
                SilkLoop(V(0,3,-4),90-12*s,50,16,true);
                SilkLoop(V(0,0,3),s>0?17:163,37,25,false);
                SilkLoop(V(0,0,3),s>0?207:-27,29,20,false);
                Bead(V(0,0,5),10,13,7,ShadowFold,RibbonSilk);
                Bead(V(0,0,11),5.9f,9.9f,3.8f,Champagne,WarmGold,4);
                Bead(V(0,0,13.4f),3.4f,6.1f,2.5f,0x42232b,RibbonSilk,4);

                // Turn the ribbon over the gathered hair to the back knot.
                Frame(V(-100*s,1322,-130),s*158,0);
                SilkEnd(V(0,0,-3),V(7*s,-32,6),V(4*s,-68,-3),14,true);
                SilkEnd(V(0,0,-5),V(-17*s,-25,0),V(-22*s,-47,-3),12,false);
                SilkLoop(V(0,0,1),90-s*31,41,20,true);
                SilkLoop(V(0,0,1),90+s*30,38,17,true);
                Bead(V(0,0,4),12,13,7,0x3c2d32,RibbonSilk);
                Bead(V(0,0,10),5.1f,9.2f,3.7f,Champagne,WarmGold,4);
                Bead(V(0,0,12),3.1f,5.7f,2.56f,0x4d252c,RibbonSilk,4);
            }

            void Knot(){
                const int plum=0x382c4d;
                Frame(V(-102,1281,67),41,2);
                SilverBlossom(30.2f);
                Frame(V(-105,1258,64),34);
                for(int i=0;i<6;i++)Loop(V(i,-4-5.8f*i,2-.45f*i),i%2==0?2.6f:1,4.2f,.87f,
                    i%2==0?plum:Silver,Metal,14);
                var clasp=V(6,-43,0);
                Disc(clasp,10,4,plum,Satin,4);
                Disc(clasp+V(0,0,1),8,3,Pearl,Metal,4);
                Loop(clasp+V(0,0,2),3,3,.96f,plum);
                Bead(clasp+V(0,0,2),2.3f,2.3f,2,0xb5b4e3,Glass);
                Wire(plum,1.2f,t=>clasp+V(16*t,-6-21*t,0));
                Tassel(clasp+V(16,-26),15,4.7f,Moon,Pewter);
                Tassel(clasp+V(1,-12),36,7.1f,Pearl,Pewter);
            }

            public void Make(string id){
                switch(id){
                    case "glm": Fox(); break;
                    case "kimi": Moonlight(); break;
                    case "claude": Sun(); break;
                    case "qwen": Compass(); break;
                    case "xai": Crown(); break;
                    case "openai": Knot(); IvoryHorns(); break;
                }
            }
        }
    }
}
