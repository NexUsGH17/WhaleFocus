using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        // Remove just the relief baked into the former sash. Keep the
        // braid above it, the white lap below and the sleeves to either side.
        static void SeatSash(string id,System.Collections.Generic.List<Vector3> points,
            System.Collections.Generic.List<Vector3> normals){
            if(id!="qwen" && id!="xai" && id!="claude" && id!="kimi" && id!="glm")return;
            for(int i=0;i<points.Count;i++){
                var p=points[i]*1000;
                if(p.y<679 || p.y>952 || (id=="qwen" ? p.x< -182 || p.x>153 : Mathf.Abs(p.x)>153) || p.z<65 || p.z>210)continue;
                float x=p.x,y=p.y;
                float limit,zone,slope;
                switch(id){
                    case "qwen":
                        zone=Ramp(y,698,759)*(1-Ramp(y,925,941))*(1-Ramp(Mathf.Abs(x+20),103,128));
                        limit=126+.07f*(920-y)-.0021f*x*x;
                        slope=.0042f*x;
                        break;
                    case "xai":
                        zone=Ramp(y,775,800)*(1-Ramp(y,853,875))*(1-Ramp(Mathf.Abs(x),23,46));
                        limit=111-.0046f*x*x;
                        slope=.0092f*x;
                        break;
                    case "claude":
                        zone=Ramp(y,762,794)*(1-Ramp(y,867,878))*(1-Ramp(Mathf.Abs(x),83,111));
                        limit=125+.21f*(870-y)-.0022f*x*x;
                        slope=.0044f*x;
                        break;
                    case "glm":
                        zone=Ramp(y,704,731)*(1-Ramp(y,794,812))*(1-Ramp(Mathf.Abs(x+90),35,58));
                        limit=161+.29f*(x+90);
                        slope=-.29f;
                        break;
                    default:
                        zone=Ramp(y,698,733)*(1-Ramp(y,835,864))*(1-Ramp(Mathf.Abs(x),76,97));
                        limit=137+.04f*(815-y)-.0016f*x*x;
                        slope=.0032f*x;
                        break;
                }
                if(id=="qwen"){
                    // Fold the outer lozenge and the old flared bow back
                    // under the new ribbon, clear of the moving plait.
                    float tuck=Ramp(-x,88,123)*Ramp(p.z,75,124)*Ramp(y,803,866)*(1-Ramp(y,932,953));
                    p.x+=tuck*43;
                    p.z-=tuck*19;
                    float loop=Ramp(x,46,85)*Ramp(p.z,97,116)*Ramp(y,749,807)*(1-Ramp(y,846,905));
                    p.z-=loop*15;
                    points[i]=p*.001f;
                }
                float press=zone*Ramp(p.z,limit-11,limit+4);
                if(press<=0)continue;
                float d=Mathf.Max(0,p.z-limit);
                p.z-=press*d*.88f;
                points[i]=p*.001f;
                normals[i]=Vector3.Lerp(normals[i],new Vector3(slope,.08f,1).normalized,.87f*press).normalized;
            }
        }

        // These parts use the same chest / waist / pelvis progression as
        // the seated dresses. A shared weight at each height keeps the links
        // intact across the fold, independent of nearby arm and hair bones.
        void DressJewellery(string id,Transform[] bones){
            if(id!="glm" && id!="kimi" && id!="qwen" && id!="xai" && id!="claude" && id!="deepseek")return;
            int Bone(string name)=>System.Array.FindIndex(bones,b=>b.name=="mixamorig:"+name);
            int chest=Bone("Spine2"),waist=Bone("Spine"),pelvis=Bone("Hips");
            if(chest<0 || waist<0 || pelvis<0)return;
            int start=points.Count;
            var pieces=new Headwear(this,chest);
            pieces.Sash(id);
            for(int i=start;i<points.Count;i++){
                float y=points[i].y*1000;
                float upper=Ramp(y,794,852);
                float lower=1-Ramp(y,748,807);
                skin[i]=new BoneWeight{boneIndex0=chest,weight0=upper,
                    boneIndex1=waist,weight1=1-lower-upper,boneIndex2=pelvis,weight2=lower};
            }
        }

        // Build both edge loops in the character's own bind frame. Sleeve-only
        // vertices can retreat below the hem without dragging a fingertip along.
        static void AtWrists(string id,Transform[] bones,Matrix4x4[] bind,
            System.Action<int,int,Vector3,Vector3> draw){
            if(id!="claude" && id!="glm" && id!="kimi" && id!="xai" && id!="deepseek")return;
            int Index(string name)=>System.Array.FindIndex(bones,b=>b.name==name);
            Vector3 At(int j)=>bind[j].inverse.MultiplyPoint3x4(Vector3.zero)*1000;
            foreach(string side in new[]{"Left","Right"}){
                int fore=Index("mixamorig:"+side+"ForeArm"),hand=Index("mixamorig:"+side+"Hand");
                if(fore<0 || hand<0)continue;
                var wrist=At(hand);
                var axis=At(fore)-wrist;
                if(axis.sqrMagnitude>1)draw(fore,Index(side+" sleeve drape"),wrist,axis.normalized);
            }
        }
        internal static void FitLace(string id,System.Collections.Generic.List<Vector3> verts,
            System.Collections.Generic.List<BoneWeight> weights,Transform[] bones,Matrix4x4[] bind){
            if(id=="deepseek")return;
            AtWrists(id,bones,bind,(fore,drape,wrist,axis)=>{
                for(int i=0;i<verts.Count;i++){
                    int joint=weights[i].boneIndex0;
                    if(joint!=fore && joint!=drape)continue;
                    var q=verts[i]*1000-wrist;
                    float t=Vector3.Dot(q,axis);
                    if(t< -25 || t>(id=="xai"?123:72))continue;
                    var radial=q-t*axis;
                    float blend=Ramp(t,-25,-10)*(1-(id=="xai"?Ramp(t,88,123):Ramp(t,43,72)));
                    float radius=10+9*Ramp(t,9,42);
                    if(id=="xai")radius+=21*Ramp(t,55,82);
                    verts[i]-=.001f*blend*Mathf.Max(0,radial.magnitude-radius)*radial.normalized;
                }
            });
        }
        // Project the embroidery before moving the cloth. Its crossed
        // cords and eyelets were laid out on the standing sleeve.
        internal static void CentreLacedSleeves(System.Collections.Generic.List<Vector3> verts,
            System.Collections.Generic.List<BoneWeight> weights,Transform[] bones,Matrix4x4[] bind){
            AtWrists("claude",bones,bind,(fore,drape,wrist,axis)=>{
                var front=Vector3.ProjectOnPlane(Vector3.forward,axis).normalized;
                var side=Vector3.Cross(front,axis)*Mathf.Sign(wrist.x);
                for(int i=0;i<verts.Count;i++){
                    int joint=weights[i].boneIndex0;
                    if(joint!=fore && joint!=drape)continue;
                    var q=verts[i]*1000-wrist;
                    float t=Vector3.Dot(q,axis);
                    if(t<=37 || t>=174)continue;
                    // Centre the flared edge on the wristband. Keep a little
                    // of the scanned drape and ease out below the elbow.
                    var radial=q-t*axis;
                    float offset=16.4f-6.7f*Ramp(t,76,154);
                    var section=radial-front*offset-side*4.2f;
                    float width=Mathf.Lerp(26.8f,33.7f,Ramp(t,49,157));
                    var aligned=section.normalized*Mathf.Lerp(width,section.magnitude,.31f);
                    verts[i]+=.001f*(aligned-radial)*Ramp(t,37,61)*(1-Ramp(t,135,174));
                }
            });
        }
        void LaceCuffs(string id,Transform[] bones,Matrix4x4[] bind){
            AtWrists(id,bones,bind,(fore,drape,wrist,axis)=>
                new Headwear(this,fore).ScallopedCuff(id,wrist,axis));
        }

        sealed partial class Headwear
        {
            public void ScallopedCuff(string id,Vector3 wrist,Vector3 axis){
                center=wrist;
                up=axis;
                facing=Vector3.ProjectOnPlane(Vector3.forward,axis).normalized;
                right=Vector3.Cross(facing,up);
                int band=id=="claude"?0xf1ddd1:id=="kimi"?0x22204d:0x1b1623;
                int piping=id=="claude" || id=="xai"?Gold:0xd0cfe5;
                int lace=id=="claude"?0xfff3de:0xf6f3ff;
                int folds=id=="xai"?8:10,steps=folds*detail;
                int first=Count;
                Vector3 Turn(float a,float y,float radius,float flute=0){
                    float c=Mathf.Cos(folds*a);
                    float r=radius+flute*(3.3f*c+.48f*Mathf.Cos(folds*a*2));
                    return V(r*Mathf.Sin(a),y-2.7f*c*flute,r*Mathf.Cos(a));
                }
                void Edge(float y,float radius,int color,float light,float flute=0){
                    for(int j=0;j<steps;j++){
                        float a=Tau*j/steps;
                        Put(Turn(a,y,radius,flute),color,Satin,light*(1+flute*.085f*Mathf.Cos(folds*a)));
                    }
                    if(Count-first>steps)Join(Count-2*steps,steps,true);
                }
                if(id=="deepseek"){
                    // Close the flare over the end of the bent sleeve. The trim
                    // and flutes share the same frame, independent of palm roll.
                    const int cloth=0x202450,blue=0x141848;
                    Edge(96,29,cloth,.89f);Edge(85,37.6f,cloth,1);
                    Edge(74,38.5f,cloth,1);Edge(64,39.4f,cloth,.96f);
                    Edge(61,41,blue,.91f);Edge(60,41,blue,1);
                    Edge(41,41,blue,1);Edge(40,39,blue,.87f);
                    Edge(40,36,Pearl,.82f);
                    Edge(35,36,Pearl,.92f,.32f);Edge(21,40,Pearl,.99f,.81f);
                    Edge(10,45,Pearl,1,1.12f);Edge(5,47,Pearl,.98f,1.16f);
                    Edge(4,46,Pearl,.89f,1.14f);Edge(7,44,Pearl,.77f,1);
                    Edge(18,15,Pearl,.75f);
                    Wire(Honey,1.04f,t=>Turn(t*Tau,60,41.4f),steps,Metal);
                    Wire(Honey,1.04f,t=>Turn(t*Tau,41,41.4f),steps,Metal);
                    Wire(0xe0daec,.74f,t=>Turn(t*Tau,5,47,1.16f),steps,Satin);
                    for(int j=0;j<11;j++){
                        float a=Tau*j/11;
                        int hub=Put(Turn(a,50.5f,42),Honey,Metal);
                        for(int k=0;k<10;k++){
                            float t=k*Tau/10;
                            float r=k%2==0?6.6f:3.25f;
                            Put(Turn(a+Mathf.Sin(t)*r/42,50.5f+Mathf.Cos(t)*r,41.65f),Honey,Metal);
                        }
                        for(int k=0;k<10;k++)Tri(hub,hub+1+k,hub+1+(k+1)%10);
                    }
                    return;
                }
                // Turn the bell sleeve back over its dark lining. This covers the
                // distressed hem without touching the chain on the bodice.
                if(id=="xai"){
                    Edge(79,27,band,.65f);
                    Edge(82,50,band,.81f);
                    Edge(77,55,band,.97f);
                    Edge(60,58,band,1);
                    Edge(55,59,band,.88f);
                    Edge(54,57,band,.74f);
                    Edge(57,40,band,.66f);
                    Edge(52,22,band,.58f);
                    Wire(Gold,1.42f,t=>Turn(t*Tau,56,59),steps,Metal);
                    Wire(Gold,.79f,t=>Turn(t*Tau,69+7*Mathf.Cos(10*t*Tau),
                        57-1.17f*Mathf.Cos(10*t*Tau)),steps*2,Satin);
                    first=Count;
                }
                Edge(49,15,band,.65f);Edge(50,30,band,.81f);
                Edge(47,31,band,1);Edge(36,27,band,1);Edge(30,26,band,.87f);
                Edge(30,25,lace,.78f);Edge(27,26,lace,.94f,.31f);
                Edge(19,31,lace,.99f,.79f);Edge(10,36,lace,.99f,1);
                Edge(8,36,lace,.86f,1);Edge(9,34,lace,.73f,1);
                Edge(14,16,lace,.72f);
                Wire(piping,1.1f,t=>Turn(t*Tau,45,30.6f),steps,Metal);
                Wire(piping,.94f,t=>Turn(t*Tau,31,26.3f),steps,Metal);
                Wire(piping,.75f,t=>Turn(t*Tau,9,36,1),steps,Satin);
                if(id=="xai" || id=="claude")
                    Wire(piping,.73f,t=>{
                        float y=38+5*Mathf.Cos(8*t*Tau);
                        return Turn(t*Tau,y,28.45f+(y-38)*.31f);
                    },steps*2,Satin);
            }

            // Alternating tilted oval links. Space by arc length, not Bézier
            // parameter, so the bend at the bottom retains an even pitch.
            void LinkedChain(Vector3 a,Vector3 b,Vector3 c,float pitch,int metal){
                const int samples=32;
                var steps=new float[samples+1];
                Vector3 Path(float t)=>Curve(a,b,c,t);
                Vector3 prev=a;
                for(int i=1;i<=samples;i++){
                    Vector3 q=Path(i/(float)samples);
                    steps[i]=steps[i-1]+(q-prev).magnitude;
                    prev=q;
                }
                int count=Mathf.Max(2,Mathf.RoundToInt(steps[samples]/pitch));
                float step=steps[samples]/count;
                for(int i=0,j=1;i<count;i++){
                    float s=(i+.5f)*step;
                    while(j<samples && steps[j]<s)j++;
                    float t=(j-1+Mathf.InverseLerp(steps[j-1],steps[j],s))/samples;
                    Vector3 p=Path(t),along=Vector3.Lerp(b-a,c-b,t).normalized;
                    var shortAxis=Vector3.Cross(Vector3.forward,along).normalized;
                    var tilted=Quaternion.AngleAxis(i%2==0?17:-59,along)*shortAxis;
                    Wire(metal,step*.132f,u=>p+step*(.682f*Mathf.Cos(Tau*u)*along+
                        .382f*Mathf.Sin(Tau*u)*tilted),detail+4);
                }
            }
            void Lozenge(Vector3 p,float radius,int edge,int fill){
                Disc(p,radius,4.3f,0x31263c,Satin,4);
                Disc(p+V(0,0,1),radius*.91f,2.1f,edge,Metal,4);
                Disc(p+V(0,0,2),radius*.68f,2,Midnight,Satin,4);
                Bead(p+V(0,0,2),radius*.56f,radius*.56f,3.7f,fill,Glass,4);
            }
            void FoxTag(){
                // This tag hangs from the belt, not the cuff in front of it.
                Frame(V(-104,750,173),24,6,10);
                Vector3[] Plate(float w,float h)=>new[]{V(-w,h-3),V(-w+3,h),V(w-3,h),V(w,h-3),
                    V(w,3-h),V(w-3,-h),V(3-w,-h),V(-w,3-h)};
                Badge(V(0,0,4),Plate(22,26),11,FoxEdge,FoxMark);
                Badge(V(0,0,5),Plate(20,24),2,FoxSilver,FoxMark);
                Badge(V(0,0,6),Plate(18.85f,22.85f),2,FoxBlack,FoxMark);
                Bar(V(-12,11,7),V(12,11,7),6.8f,FoxWhite,type:FoxMark);
                Bar(V(10,12,7),V(-10,-12,7),6.6f,FoxWhite,type:FoxMark);
                Bar(V(-12,-11,7),V(12,-11,7),6.8f,FoxWhite,type:FoxMark);
                Loop(V(0,27,0),4,6,1.52f,Silver);
            }
            void FoxBelt(){
                const int ice=0xd8e2f8,leather=0x1b1726;
                for(int s=-1;s<=1;s+=2){
                    // Silver eyelets are part of the placket. Their centres
                    // are already set by Tailor on the individual garment.
                    var hook=V(-6+s*68,854,122);
                    Disc(hook,6,5,leather);
                    Loop(hook+V(0,0,1),4,4,1.1f,ice);
                }
                LinkedChain(V(-74,853,125),V(-9,754,197),V(62,853,125),7.3f,ice);
                var mount=V(58,804,177);
                Wire(ice,1.6f,t=>Curve(V(62,853,124),V(79,826,153),mount,t));
                Lozenge(mount,23,ice,0x80beff);
                Loop(mount+V(0,-24,5),4,6,1.2f,ice);
                Lozenge(mount+V(0,-37,8),11.8f,ice,0x8cc6fc);
                Tassel(mount+V(0,-49,10),39,6.9f,Moon,Pewter);
                LinkedChain(mount+V(12,8,1),V(94,802,185),V(102,779,174),6.7f,ice);
                FoxTag();
            }
            void LunarBelt(){
                const int steel=0xc7cce9,navy=0x1e1e49;
                LinkedChain(V(-46,878,123),V(-18,763,184),V(63,864,121),7.4f,steel);
                LinkedChain(V(-53,851,130),V(5,737,194),V(72,849,127),6.4f,steel);
                foreach(var stud in new[]{V(-46,878,123),V(63,864,121),V(-53,851,130),V(72,849,127)}){
                    Disc(stud,5.2f,9,navy);
                    Bead(stud+V(0,0,1),4.8f,4.8f,3,Moon);
                }
                var medallion=V(-51,794,157);
                LinkedChain(V(-46,878,123),V(-70,840,149),medallion,6,steel);
                Disc(medallion,17,7,navy);
                Loop(medallion+V(0,0,1),16,16,1.45f,Moon);
                Vector3 K(float x,float y)=>medallion+V(x,y,2.2f);
                Bar(K(-6,10),K(-6,-10),3.2f,Moon);
                Bar(K(-6,-1),K(6,10),3.5f,Moon);
                Bar(K(-4,1),K(7,-10),3.5f,Moon);
                LinkedChain(K(0,-16),V(-42,742,174),V(-56,717,163),6.7f,steel);
                Lozenge(V(-56,714,163),12,Moon,0x877ddb);
                var moon=V(64,809,149);
                LinkedChain(V(63,864,121),V(65,832,142),moon,6.6f,steel);
                Loop(moon,14,14,1.9f,Moon);
                Loop(moon+V(0,0,1),7,18,1.22f,steel);
                LinkedChain(moon+V(0,-15,1),V(61,757,164),V(47,747,164),6,steel);
                Lozenge(V(47,742,164),9,steel,0x9881ee);
                Tassel(V(47,728,163),27,6.7f,navy,steel);
            }
            void SunBelt(){
                const int amber=0xe59745,ivory=0xffe7bf,copper=0xab5527;
                var p=V(53,846,157);
                LinkedChain(V(-44,879,117),V(-14,805,146),p,6.8f,amber);
                Wire(copper,1.63f,t=>Curve(V(39,878,118),V(41,844,146),p,t));
                for(int i=0;i<12;i++){
                    float a=i*Tau/12+.1f;
                    var u=Circle(a,1);var v=Circle(a+Tau/4,1);
                    Vector3 Petal(float w,float t)=>p+u*(4+15*t)+
                        v*((w*2-1)*3.48f*Mathf.Sin(Mathf.PI*t))+V(0,0,1+2*Mathf.Sin(Mathf.PI*w));
                    Cloth(Petal,5,6,i%2==0?0xf07a37:0xd75820);
                    Wire(amber,.68f,t=>Petal(.5f,t)+V(0,0,.68f),6);
                }
                Bead(p+V(0,0,4),6,6,4,Gold);
                Bead(p+V(0,0,6),3,3,3,ivory,Glass);
                Vector3 CordAt(float t)=>Curve(p+V(0,-10,1),V(60,795,182),V(58,756,172),t);
                Wire(copper,1.6f,CordAt);
                for(int i=1;i<=7;i++)Bead(CordAt(i*.132f),3.5f,4,3.5f,ivory);
                Tassel(CordAt(1),56,9,ivory,amber);
                Wire(amber,1.52f,t=>Curve(p,V(92,771,142),V(83,839,100),t),22);
            }
            void JadeBelt(){
                const int royal=0x41369d,blue=0x4e6ac0,sky=0x90b6fc;
                var p=V(57,906,146);
                Ribbon(p+V(-1,0,-2),V(50,852,163),V(52,792,156),9,15,blue,Honey);
                Ribbon(p,V(99,869,132),V(108,827,112),8,13,0x3653b0,Honey);
                Bow(p+V(8,0,1),55,25,blue,Gold,4);
                p+=V(0,-2,14);
                Disc(p,20,9,Bronze);
                Disc(p+V(0,0,1),19,3,Honey,Metal);
                Disc(p+V(0,0,2),16.9f,2,royal);
                for(int i=0;i<3;i++){
                    float a=i*Tau/3;
                    Vector3 Mark(float x,float y)=>p+Circle(a,x*.62f)+Circle(a+Tau/4,y*.62f)+V(0,0,3.5f);
                    var tip=Mark(-9,12);var fin=Mark(-4,18);var end=Mark(10,12);
                    Bar(tip,end,5.1f,Pearl);Bar(tip,fin,4.75f,Pearl);
                    foreach(var k in new[]{tip,fin,end})Disc(k+V(0,0,.21f),2.44f,2,Pearl,Satin,12);
                }
                var flower=V(-43,906,136);
                void Clover(Vector3 at,float r){
                    for(int i=0;i<4;i++){
                        float a=i*Tau/4;
                        Wire(Gold,1.6f,t=>at+Circle(a,r*(1+Mathf.Cos(Tau*t)))+
                            Circle(a+Tau/4,r*.68f*Mathf.Sin(Tau*t)),17);
                    }
                    Bead(at+V(0,0,1),4,4,3,sky,Glass);
                }
                Clover(flower,9);
                LinkedChain(flower+V(0,-14,0),V(-40,852,143),V(-49,814,137),6,Gold);
                Lozenge(V(-49,805,137),11,Gold,sky);
                Wire(Gold,1.35f,t=>Curve(V(52,795,156),V(65,742,158),V(58,707,157),t));
                Lozenge(V(56,754,163),9,Honey,sky);
                Clover(V(58,714,157),8);
                Tassel(V(58,695,156),34,7,blue,Gold);
            }
            void EclipseBelt(){
                const int rim=0xf2c485,black=0x211a24;
                var p=V(-1,815,127);
                Disc(p,23,10,black);
                Loop(p+V(0,0,1),23,23,2.7f,Bronze);
                Loop(p+V(0,0,2),22,22,1.6f,rim);
                Loop(p+V(0,0,2),16.2f,16.2f,1.7f,rim);
                var slash=V(20,24,0);
                Bar(p-slash+V(0,0,3),p+slash+V(0,0,3),6,black);
                Bar(p-slash+V(0,0,4),p+slash+V(0,0,4),3.3f,rim,2,Metal);
                Lozenge(p+V(0,-32,5),9.3f,rim,0xcb2854);
                foreach(int s in new[]{-1,1}){
                    LinkedChain(p+V(16*s,-12,0),V(35*s,768,146),V(82*s,758,111),7,Gold);
                    Lozenge(V(82*s,758,111),7,rim,0x9e2248);
                    LinkedChain(p+V(19*s,13,-3),V(45*s,844,111),V(49*s,855,103),6.4f,Gold);
                    Lozenge(V(49*s,855,106),9.2f,rim,0xbf2348);
                    Bead(p+V(0,24*s,1),2.9f,4.5f,2,rim,Metal,4);
                }
            }
            void WhaleBib(){
                // Trace the placket against the moving bodice at both edges,
                // raising each fold a little further at the free scalloped edge.
                foreach(int s in new[]{-1,1}){
                    const int rows=64;
                    var inner=new Vector3[rows+1];var outer=new Vector3[rows+1];
                    for(int j=0;j<=rows;j++){
                        float y=952+j*1.34375f;
                        float fold=Mathf.Cos(Tau*j*8/rows);
                        Vector3 Seat(float x,float rise){
                            float u=1.75f+x*s;
                            float z=mesh.Front(-.001f*u,y*.001f,out _)*1000;
                            return V(u,y,z+rise);
                        }
                        inner[j]=Seat(10.3f,2.85f);
                        outer[j]=Seat(26+1.73f*fold,4.12f+1.16f*fold);
                    }
                    Vector3 Along(Vector3[] edge,float t){
                        float q=Mathf.Clamp01(t)*rows;
                        int j=Mathf.Min((int)q,rows-1);
                        return Vector3.Lerp(edge[j],edge[j+1],q-j);
                    }
                    Vector3 Pleat(float u,float t){
                        float arch=4*u*(1-u);
                        float drift=s>0?2.36f*(1-Ramp(t,.22f,.54f))*Ramp(u,.06f,.58f):0;
                        return Vector3.Lerp(Along(inner,t),Along(outer,t),s>0?u:1-u)
                            +V(0,0,drift+arch*(1.62f+.43f*Mathf.Cos(t*Tau*8)));
                    }
                    Cloth(Pleat,6,rows,0xfffcf9,(u,t)=>.963f+.044f*Mathf.Cos(t*Tau*8));
                    Wire(0xddd5e0,.68f,u=>Pleat(u,1),6,Satin);
                    Wire(0xc0b6c7,.65f,t=>Along(inner,t),rows,Satin);
                    Wire(0xc7bed2,.85f,t=>Pleat(s>0?1:0,t),rows,Satin);
                }
                // Follow the curved upper and lower seams of the white sash.
                for(int j=0;j<2;j++){
                    Vector3 Hem(float t){
                        float x=2*t-1;
                        float u=69*x,y=(j==0?876:851)+1.8f*x*x;
                        float z=mesh.Front(-u*.001f,y*.001f,out _);
                        return V(u,y,z*1000+.51f);
                    }
                    Wire(0xb4aac1,.94f,Hem,36,Satin);
                    Wire(Pearl,.81f,t=>Hem(t)+V(0,.87f,.27f),36,Satin);
                }
            }
            public void Sash(string id){
                Frame(Vector3.zero,0);
                switch(id){
                    case "glm": FoxBelt(); break;
                    case "kimi": LunarBelt(); break;
                    case "claude": SunBelt(); break;
                    case "qwen": JadeBelt(); break;
                    case "xai": EclipseBelt(); break;
                    case "deepseek": WhaleBib(); break;
                }
            }
        }
    }
}
