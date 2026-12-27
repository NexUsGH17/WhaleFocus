using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        // A few locks cross the same depth as the bodice. Tag their UV
        // islands once, so changing the pose cannot paint a seam on the hair.
        internal static Vector4[] CatProjection(Vector3[] rest,List<Vector2> uv)
        {
            var result=new Vector4[rest.Length];
            for(int i=0;i<rest.Length;i++){
                var p=rest[i];var t=uv[i]*4096;
                bool In(int l,int r,int b,int top)=>t.x>=l&&t.x<=r&&t.y>=b&&t.y<=top;
                bool curl=p.y>.82f&&p.y<1.24f&&Mathf.Abs(p.x)>.042f && (p.x>0?
                    (In(1769,1843,1276,1490)||In(1804,1905,3989,4041)||In(416,911,1971,2072)||
                     In(347,492,1385,1424)||In(1245,1490,2189,2261)||In(369,649,633,684)||
                     In(940,1090,3882,3922)||(In(0,352,12,188)&&p.z>.102f)||In(611,862,3098,3187)):
                    (In(1412,1734,2884,2953)&&p.z>.046f||In(77,355,3043,3190)||
                     In(788,1217,2314,2417)||In(2867,3081,3374,3458)||In(4022,4067,0,43)));
                result[i]=new Vector4(p.x,p.y,p.z,curl?1.25f:1f);
            }
            return result;
        }

        // The side panels of the original skirt were welded to the discarded
        // cuffs. Remove their triangles rather than stretching them as the
        // wrists move. Leave the legs, the front bib and rear curls in place.
        internal static void GatherSides(Vector3[] pos,BoneWeight[] weights,Transform[] bones,ref int[] triangles)
        {
            int hips=Array.FindIndex(bones,b=>b.name=="mixamorig:Hips");
            int spine=Array.FindIndex(bones,b=>b.name=="mixamorig:Spine");
            int torso=Array.FindIndex(bones,b=>b.name=="mixamorig:Spine2");
            int left=Array.FindIndex(bones,b=>b.name=="mixamorig:LeftUpLeg");
            int right=Array.FindIndex(bones,b=>b.name=="mixamorig:RightUpLeg");
            var cut=new bool[pos.Length];
            for(int i=0;i<pos.Length;i++){
                int j=weights[i].boneIndex0;
                var p=pos[i]*1000;float x=Mathf.Abs(p.x);
                // Tuck the scan's old sloping shoulder under the new contour.
                // Keep the collar edge and the independent hanging curls intact.
                if(j==torso && x>48 && x<163 && p.y>1012 && p.y<1126 && p.z> -46 && p.z<70){
                    float tuck=Ramp(x,48,83)*Ramp(p.y,1012,1065)*(1-Ramp(p.y,1113,1126))
                        *Ramp(p.z,-46,-24)*(1-Ramp(p.z,45,67));
                    float roof=1084-.28f*(x-74)-.005f*(x-84)*(x-84);
                    pos[i].y-=.001f*tuck*Mathf.Max(0,p.y-roof);
                    pos[i].z+=.001f*tuck*(Mathf.Max(0,-14-p.z)*.74f-
                        Mathf.Max(0,p.z-25)*.54f*Ramp(x,79,101));
                }
                if(j==torso && x>114 && x<178 && p.y>902 && p.y<1019 && p.z> -12 && p.z<54){
                    cut[i]=true;
                    continue;
                }
                // Keep the lap below the new skirt fall, with clearance for
                // rotation between the lower spine and the pelvis.
                if((j==hips||j==spine) && x<166 && p.y>565 && p.y<735 && p.z>65){
                    float press=Ramp(p.y,565,613)*(1-Ramp(p.y,662,715))*Ramp(p.z,65,118);
                    pos[i].z-=.001f*press*(19+30*Ramp(x,78,113));
                }
                if(x<133||p.y>812)continue;
                if(x>178 && p.y<567 && p.z> -208) {cut[i]=true;continue;}
                if(p.y>561 && p.y<780 && p.z< -43 && x>230 && (j==torso||j==spine||j==hips)){
                    float taper=Ramp(777-p.y,0,200)*Ramp(x,230,294)*Ramp(p.y,561,597);
                    pos[i].y+=taper*Mathf.Max(0,723-p.y)*.71f*.001f;
                    pos[i].x*=1-.083f*taper;
                }
                if(j==left||j==right){
                    cut[i]=x>158 && (p.y>300||x>186);
                    continue;
                }
                if(j!=hips&&j!=spine&&j!=torso)continue;
                // Keep the two high swept ends at the back of the dress.
                if((p.z< -52 && p.y>550 && p.x>345)||(p.z< -117 && p.y>570 && p.x>270)
                    ||(p.z< -106 && p.y>726)||(p.z< -113 && p.x< -345 && p.y>579))continue;
                if((x>185 && p.z>-122 && p.y<792)||(x>167 && p.z>-169 && p.y<715)){
                    cut[i]=true;
                    continue;
                }
                float weight=Ramp(x,133,170)*Ramp(p.y,500,595)*(1-Ramp(p.y,753,812))*Ramp(p.z,-124,-58);
                if(weight<=0||x>202||p.z< -61)continue;
                p.x=Mathf.Lerp(p.x,Mathf.Sign(p.x)*(133+.33f*(x-133)),weight);
                p.y=Mathf.Lerp(p.y,595+(p.y-600)*.38f,weight);
                p.z*=1-weight*.4f;
                pos[i]=p*.001f;
            }
            int dst=0;
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(cut[a]||cut[b]||cut[c])continue;
                triangles[dst++]=a;triangles[dst++]=b;triangles[dst++]=c;
            }
            Array.Resize(ref triangles,dst);
        }

        // Front tabard lies on top of the pale gathered skirt. The gold
        // edge and the turned-up indigo border follow the point over the lap.
        void CatApron(int spine,int pelvis)
        {
            const int segments=64;
            void BandRow(float t,int rgb,bool first=false){
                int start=points.Count;
                for(int i=0;i<=segments;i++){
                    float q=2f*i/segments-1;
                    float x=(133+18*t)*q;
                    float edge=Mathf.Abs(q);
                    float pleat=Mathf.Sin(39*edge+.75f*t);
                    float inset=Ramp(edge,.56f,.81f);
                    float h=703-103*t+20*edge*edge*t+inset*(3+4*pleat)*t;
                    float curve=6*edge*edge;
                    h+=curve*(1-t);
                    float z=119+101*t-.00166f*x*x+inset*(5*pleat+3)*t;
                    // A slight turn-under keeps the hem on top of the thighs.
                    h+=Ramp(t,.68f,.99f)*Ramp(edge,.24f,.57f)*8;
                    z+=8*Ramp(t,.25f,.63f);
                    points.Add(new Vector3(x,h,z)*.001f);
                    float w=.44f-.135f*t;
                    skin.Add(new BoneWeight{boneIndex0=spine,weight0=w,boneIndex1=pelvis,weight1=1-w});
                    var ink=Surface(rgb,t<.73f?.394f+.044f*Mathf.Cos(x*.088f):.92f,Satin);
                    if(edge>=.625f)ink=Surface(t>.96f?0xc9b4dc:0xffedf6,.85f+.116f*pleat,Satin);
                    else if(i==13||i==51)ink=Surface(0xffcd94,.82f,Satin);
                    finish.Add(ink);
                    if(first||i==0)continue;
                    int a=start+i-1,b=a-segments-1;
                    indices.Add(b);indices.Add(a);indices.Add(a+1);
                    indices.Add(b);indices.Add(a+1);indices.Add(b+1);
                }
            }
            BandRow(0,0x302756,true);BandRow(.14f,0x322a56);BandRow(.26f,0x302751);BandRow(.48f,0x342962);
            BandRow(.64f,0x302961);BandRow(.73f,0x251d46);BandRow(.742f,0xffc880);
            BandRow(.779f,0xffdf9e);BandRow(.79f,0x332c52);BandRow(.914f,0x392858);
            BandRow(.94f,0xe4dcfa);BandRow(1,0xb2a5cf);
        }

        // Separate side falls so the light petticoat can show through.
        // The seated version sweeps out around the wrists; the pointed ends
        // and their faceted pendants share the skirt's hip binding.
        void CatTails(int spine,int pelvis,int side)
        {
            Vector4[] path={
                new(79,855,78,9),new(95,830,64,11),new(113,804,10,14),
                new(151,769,-26,20),new(199,728,6,25),new(231,691,61,27),
                new(246,651,123,27),new(263,608,138,25),new(272,564,146,20),
                new(285,527,143,11),new(295,499,142,0)
            };
            float[] lanes={-1,-.954f,-.88f,-.75f,-.67f,-.63f,-.55f,-.30f,0,.35f,.61f,.73f,.79f,.87f,.95f,1};
            int n=lanes.Length;
            BoneWeight Weights(float t){
                float w=.91f-.60f*Ramp(t,0,.90f);
                return new BoneWeight{boneIndex0=spine,weight0=w,boneIndex1=pelvis,weight1=1-w};
            }
            const int steps=44;
            for(int i=0;i<=steps;i++){
                float f=(float)i/steps;
                float u=f*(path.Length-1);
                int k=Mathf.Min((int)u,path.Length-2);
                var a=path[Mathf.Max(k-1,0)];var b=path[k];
                var c=path[k+1];var d=path[Mathf.Min(k+2,path.Length-1)];
                float t=u-k;
                var p=b+.5f*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*b-3*c+d-a)));
                var tangent=new Vector2(b.y-c.y,c.x-b.x).normalized;
                float turn=Mathf.Sin(6*f+.17f);
                for(int j=0;j<n;j++){
                    float q=lanes[j],dx=q*p.w;
                    var v=new Vector3(side*(p.x+dx*tangent.x),p.y+dx*tangent.y,
                            p.z+dx*.46f*turn+(.32f-.39f*q*q)*p.w);
                    int index=points.Count;
                    points.Add(v*.001f);
                    float glow=.91f+.08f*Mathf.Cos(4*q+f*10)-.07f*q;
                    var satin=Surface(0x242046,glow,Satin);
                    var lining=Surface(0xc08aff,glow,Satin);
                    float sheen=Ramp(f,.14f,.74f)*(.36f+.50f*Ramp(q,-.64f,.95f));
                    var dye=Vector4.Lerp(satin,lining,sheen);
                    if(j==1||j==14)dye=Vector4.Lerp(dye,Surface(0xffc881,.96f,Satin),Ramp(f,.34f,.42f));
                    if(j==5)dye=Surface(0xc9bdff,.81f,Satin);
                    if(j==0||j==15)dye=Surface(0x1e1736,.85f,Satin);
                    finish.Add(dye);skin.Add(Weights(f));
                    if(j==0||i==0)continue;
                    void Add(int x,int y,int z){indices.Add(x);indices.Add(side>0?y:z);indices.Add(side>0?z:y);}
                    Add(index-n-1,index-1,index);Add(index-n-1,index,index-n);
                }
            }
            var tip=path[path.Length-1];
            var centre=new Vector3(tip.x*side,tip.y-22,tip.z);
            Vector3 Corner(int i,float radius){
                float theta=i*Mathf.PI*.25f;
                float h=(i%2==0?1:.45f)*radius;
                return new Vector3(Mathf.Cos(theta)*h,Mathf.Sin(theta)*h*1.26f,0);
            }
            int[] tints={0x7a76d6,0x99dfff,0xc5f8ff,0x8a9ffa,0x8776ec,0xe2a4fc,0xd878fa,0x9e87ff};
            void Face(Vector3 a,Vector3 b,Vector3 c,int tint,int material){
                void Point(Vector3 p){
                    indices.Add(points.Count);points.Add((centre+p)*.001f);
                    finish.Add(Surface(tint,1,material));skin.Add(Weights(1));
                }
                Point(a);Point(b);Point(c);
            }
            for(int i=0;i<8;i++){
                var a=Corner(i,21);var b=Corner(i+1,21);
                var c=Corner(i,16);var d=Corner(i+1,16);
                Face(a,b,d,Brass,Metal);Face(a,d,c,0xffde95,Metal);
                Face(c,d,Vector3.forward*6,tints[i],Glass);
                Face(b,a,Vector3.back*3,0x845584,Metal);
            }
        }

        // Cut an open overskirt around the seated lap, with a short scalloped
        // petticoat beneath it. The two layers share a waist and rig weights.
        void CatSkirt(Transform[] bones)
        {
            int spine=Array.FindIndex(bones,b=>b.name=="mixamorig:Spine");
            int pelvis=Array.FindIndex(bones,b=>b.name=="mixamorig:Hips");
            CatApron(spine,pelvis);
            const int steps=112;
            for(int s=-1;s<=1;s+=2){
                CatTails(spine,pelvis,s);
                void Panel(bool lace,params (float v,int tint)[] rows){
                    for(int i=0;i<rows.Length;i++){
                        var (v,tone)=rows[i];
                        int row=points.Count;
                        for(int j=0;j<=steps;j++){
                            float f=(float)j/steps;
                            float start=.65f-.255f*v;
                            float a=Mathf.Lerp(start,3.17f,f);
                            float phase=2*Mathf.PI*(f*9+.064f*v+.059f*Mathf.Sin(14*f));
                            float fan=Mathf.Sin(a),front=Mathf.Cos(a);
                            float wave=Mathf.Cos(phase),frill=Mathf.Cos(phase*3);
                            float t=Mathf.Min(1,v),drape=Mathf.Sin(t*1.7f);
                            float relief=wave*(3+12*t)+2*Mathf.Cos(2*phase);
                            float width=125+149*drape+relief;
                            float reach=119+76*drape+relief;
                            float hem=589-47*fan*fan+9*wave;
                            float top=812-28*fan*fan;
                            if(lace){
                                width-=8-4*frill;reach-=6-4*frill;
                                hem+=4*frill;
                            }
                            // Ivory pleats are the skirt. Only the two long
                            // overskirt tails and the centre fall are dark.
                            float outer=Ramp(a,1.16f-.20f*t,1.27f-.20f*t);
                            float cascade=Ramp(a,.85f,1.24f)*Ramp(v,.28f,1.02f);
                            float depth=front*reach;
                            float height=Mathf.LerpUnclamped(top,hem,v)-cascade*(34+27*fan);
                            var p=new Vector3(s*fan*(width+16*cascade),height,depth);
                            points.Add(.001f*p);
                            float brightness=.933f+.173f*wave+.058f*Mathf.Sin(2*phase);
                            float weight=.88f-.52f*t;
                            int lining=lace?0xf8e7f3:0xffeff3;
                            if(lace){
                                brightness+=.072f*frill;
                                lining=i switch {0=>0x9583af,1=>0xcab5d6,4=>0xc4a8cf,_=>0xffeef4};
                            }else{
                                if(v<.14f)lining=0x8f7b9e;
                                else if(v<.30f)lining=0xcfc0de;
                                else if(v>.95f)lining=0xe1c9e4;
                                if(v>=.814f && v<=.824f)lining=0xeccfa4;
                            }
                            var silk=Surface(lining,brightness,Satin);
                            var violet=Surface(tone,brightness,Satin);
                            finish.Add(Vector4.Lerp(silk,violet,outer));
                            skin.Add(new BoneWeight{boneIndex0=spine,weight0=weight,boneIndex1=pelvis,weight1=1-weight});
                            if(i==0||j==0)continue;
                            int x=row+j-1,y=x-steps-1;
                            void Tri(int a,int b,int c){indices.Add(a);indices.Add(s>0?b:c);indices.Add(s>0?c:b);}
                            Tri(y,x,x+1);Tri(y,x+1,y+1);
                        }
                    }
                }
                Panel(false,(0,0x221a4c),(.11f,0x34266e),(.23f,0x523594),(.35f,0x342577),
                    (.53f,0x2a2060),(.69f,0x2e246d),(.78f,0x51378e),(.81f,0x533687),
                    (.814f,0xebb680),(.824f,0xffdf99),(.83f,0x2b2161),(.88f,0x312071),
                    (.94f,0x3f3379),(.958f,0x292055),(.962f,0xd3acfb),(.976f,0xb789ee),(1,0x432874));
                Panel(true,(.88f,0x5e5299),(1,0xb3a1dc),(1.046f,0xffedff),(1.075f,0xe6cef5),(1.084f,0x9074b2));
            }
        }

        // The scan includes two swollen, painted stars under the actual
        // fittings. Match the cloth on either side in bind-space millimetres.
        // Compress excess relief monotonically so the upper and lower faces
        // cannot collapse onto the same surface.
        internal static void SeatStars(Vector3[] pos,Vector3[] normals,Vector3[] guide)
        {
            for(int i=0;i<pos.Length;i++){
                Vector3 p=1000*pos[i];
                float x=Mathf.Abs(p.x);
                // Press down the previous armband at the underarm seam.
                float cap=Ramp(x,103,125)*(1-Ramp(x,162,179))*Ramp(p.y,966,992)
                    *(1-Ramp(p.y,1017,1038))*Ramp(p.z,12,37)*(1-Ramp(p.z,54,75));
                if(cap>0)pos[i].z-=.029f*cap;
                if(p.y<1000 || p.y>1116 || x>39 || p.z<24)continue;
                float d=1100-p.y;
                float height=43.6f+1.12f*d+3.8f*Ramp(d,40,72);
                float lower=132+.32f*(d-77);
                float curve=Ramp(d,72,82);
                float cloth=Mathf.Lerp(height,lower,curve);
                float excess=p.z-cloth;
                float mask=(1-Ramp(Mathf.Abs(p.x+1.5f),25,37))*
                    Ramp(p.y,1000,1010)*(1-Ramp(p.y,1107,1116));
                if(excess>0)pos[i].z-=.001f*mask*excess*excess/(excess+1.55f);
                float weight=mask*Ramp(excess,-8,1);
                var tangent=new Vector3(0,Mathf.Lerp(1.12f,.32f,curve),1).normalized;
                normals[i]=Vector3.Lerp(normals[i],tangent,weight).normalized;
                guide[i]=Vector3.Lerp(guide[i],tangent,weight).normalized;
            }
        }

        // This scan has a raised loop crossing the brow and a second set of
        // fringe tips on the forehead. Nest them under the new part without
        // moving the facial projection, eyelids or the two ear silhouettes.
        internal static void CombGemini(List<Vector3> verts,List<Vector3> normals)
        {
            for(int i=0;i<verts.Count;i++){
                var p=verts[i]*1000;
                if(p.y<1180 || p.y>1400 || p.z<-73)continue;
                float x=p.x+5;
                float radial=Mathf.Abs(x);
                float floor=108-.0023f*x*x;
                float front=Ramp(p.z,floor+1,floor+9)*Ramp(p.y,1236,1248)
                    *(1-Ramp(radial,54,83))*(1-Ramp(p.y,1371,1407));
                if(front>0){
                    float height=p.y-1295;
                    float cap=113.8f-.00225f*x*x-.0025f*height*height;
                    float relief=Mathf.Max(0,p.z-cap);
                    p.z-=front*relief*.984f;
                    p.y+=front*(1-Ramp(p.y,1253,1293))*(8+4*Ramp(radial,16,32));
                    var soft=new Vector3(.006f*x,.004f*height,1).normalized;
                    normals[i]=Vector3.Lerp(normals[i],soft,.78f*front).normalized;
                }
                // Fold the old, fused setting towards the bun, behind its
                // new bezel. Preserve the continuous surface at the temple.
                float pin=Ramp(-p.x,76,114)*Ramp(p.z,-70,-31)*Ramp(p.y,1220,1252)*(1-Ramp(p.y,1328,1370));
                if(pin>0){
                    p.x=Mathf.Lerp(p.x,-92,.85f*pin);
                    p.y=Mathf.Lerp(p.y,1306,.66f*pin);
                    p.z=Mathf.Lerp(p.z,21,.55f*pin);
                }
                verts[i]=p*.001f;
            }
        }

        // The brooch is angled around the temple. Build eight separate facets
        // and a closed, bevelled gold rim so it also reads in profile.
        void CatPin(BoneWeight root)
        {
            Vector3 normal=new Vector3(-.65f,.10f,.76f).normalized;
            Vector3 right=Vector3.Cross(Vector3.up,normal).normalized;
            Vector3 up=Vector3.Cross(normal,right);
            int[] stones={0x6adfff,0x478bff,0xd97aff,0xffbedc,0xca63ee,0x4622bf,0x3438cb,0x7363e8};
            void Star(Vector3 o,float size,float tilt){
                Vector3 At(int k,float scale,float z){
                    float a=k*Mathf.PI*.25f+tilt;
                    var dir=right*Mathf.Cos(a)+up*Mathf.Sin(a);
                    return (o+size*(dir*(scale*((k&1)==0?1:.435f))+normal*z))*.001f;
                }
                void Tri(Vector3 a,Vector3 b,Vector3 c,int rgb,int material,float light){
                    int j=points.Count;
                    points.Add(a);points.Add(b);points.Add(c);
                    for(int k=0;k<3;k++){indices.Add(j+k);skin.Add(root);finish.Add(Surface(rgb,light,material));}
                }
                for(int i=0;i<8;i++){
                    var a=At(i,1,0);var b=At(i+1,1,0);
                    var c=At(i,.885f,.052f);var d=At(i+1,.885f,.052f);
                    var e=At(i,.94f,-.122f);var f=At(i+1,.94f,-.122f);
                    Tri(a,b,c,0xffcf87,Metal,1.12f);Tri(c,b,d,0xffdf95,Metal,1);
                    Tri(e,f,a,0xa26561,Metal,.88f);Tri(a,f,b,0xa26561,Metal,.88f);
                    Tri(c,d,At(0,0,.25f),stones[i],Glass,1.04f);
                    Tri(f,e,At(0,0,-.59f),0x5c5188,Metal,.94f);
                }
            }
            Star(new(-115,1313,99),39,-.17f);
            Star(new(-102,1279,121),12,.10f);
            // Face the pendants outwards so the long temple locks only
            // occlude them from the far side of the face.
            for(int s=-1;s<=1;s+=2){
                normal=new Vector3(s*.71f,0,.70f).normalized;
                right=Vector3.Cross(Vector3.up,normal).normalized;
                up=Vector3.up;
                var tip=new Vector3(s<0?-124:109,1185,s<0?32:44);
                Star(tip,13,s*.09f);
                Star(tip+up*32,5.1f,0);
                for(int j=0;j<8;j++){
                    Vector3 End(int k,float h){
                        float a=k*Mathf.PI*.25f;
                        return .001f*(tip+up*h+1.05f*(right*Mathf.Cos(a)+normal*Mathf.Sin(a)));
                    }
                    int start=points.Count;
                    points.Add(End(j,10));points.Add(End(j,38));points.Add(End(j+1,38));points.Add(End(j+1,10));
                    for(int k=0;k<4;k++){finish.Add(Surface(Brass,1,Metal));skin.Add(root);}
                    indices.Add(start);indices.Add(start+1);indices.Add(start+2);
                    indices.Add(start);indices.Add(start+2);indices.Add(start+3);
                }
            }
        }

        // Hand-set depths, in millimetres. Each ribbon has a single outer
        // arc running from the whorl to its own point between the eyes.
        void CatLocks(CutGuide g)
        {
            // Preserve the original eye-length silhouette in X/Y. Flatten the
            // cross-sections and follow the forehead in depth, leaving just
            // enough clearance above the brow when the fringe moves.
            Lock(Row.Crown,0x807ad7,.255f,new(0,1404,84,1),new(-16,1376,109,14),
                new(-26,1342,118,18),new(-32,1302,118,13),new(-33,1277,116,6.4f),
                new(-26,1260,115,3.1f),new(-18,1251,114,0));
            Lock(Row.Crown,0x958dee,.265f,new(5,1416,64,2),new(1,1371,113,14),
                new(5,1337,121,18),new(2,1300,124,14.3f),new(-4,1272,122,8.3f),
                new(-11,1258,119,4.15f),new(-17,1247,116,0));
            Lock(Row.Crown,0x8a84e6,.25f,new(-2,1404,92,1),new(21,1375,107,10),
                new(30,1340,117,17),new(30,1303,119,12),new(26,1277,118,7.4f),
                new(18,1259,116,3.9f),new(4,1248,114,0));
            Lock(Row.Crown,0x8579d6,.24f,new(8,1391,88,1),new(18,1365,113,2),
                new(22,1330,123,2.7f),new(18,1292,125,2.5f),new(15,1275,122,1.4f),new(13,1266,118,0));
            Lock(Row.Crown,0x8982dd,.23f,new(-7,1401,85,1),new(-14,1360,117,2),
                new(-17,1325,122,3.8f),new(-18,1295,122,4.3f),new(-20,1276,121,2.3f),new(-11,1258,117,0));
            Lock(Row.Crown,0x7974d4,.26f,new(-16,1397,76,2),new(-36,1363,110,11),
                new(-52,1332,113,14),new(-55,1302,113,10),new(-56,1281,111,6.2f),new(-56,1271,109,3.7f),new(-53,1262,108,0));
            foreach(int s in new[]{-1,1}){
                // The side with the pendant is shorter and hugs the face.
                float c=s>0?-5:-8;
                float o=s>0?5:-3;
                Vector4 P(float x,float y,float z,float w)=>new(c+s*x,y,z,w);
                Lock(Row.Cheek,g.baseTone,.55f,P(14,1403,78,1),P(40,1363,114,13),
                    P(59,1325,119,17),P(68,1282,115,15),P(76,1246,108,13),
                    P(71,1227+o,107,10),P(60,1216+o,103,5),P(42,1214+o,102,0));
                Lock(Row.Cheek,0x7a71cf,.47f,P(32,1387,79,1),P(66,1340,109,15),
                    P(82,1300,108,18),P(93,1255,96,16),P(84,1221,103,16),
                    P(70,1204+o,104,11),P(48,1198+o,102,0));
                Lock(Row.Cheek,0x9583e8,.37f,P(61,1374,92,0),P(70,1345,115,1.6f),P(79,1307,119,3.2f),
                    P(86,1262,117,3.6f),P(80,1225,116,2.3f),P(64,1209+o,112,0));
                Lock(Row.Cheek,0x615db4,.46f,P(58,1368,72,1),P(86,1322,104,14),P(95,1283,98,16),
                    P(103,1241,81,13),P(98,1208,89,12),P(74,1193,95,10),P(49,1188,95,0));
                Lock(Row.Cheek,0x8c86de,.28f,P(35,1380,96,.15f),P(52,1340,120,1.8f),
                    P(65,1308,123,2.6f),P(69,1274,121,2.3f),P(72,1244,115,1.6f),P(65,1232,117,0));
                // Wrap the temple behind the pin and round the two buns.
                Lock(Row.Cheek,0x736bc1,.62f,P(63,1361,64,2),P(88,1336,84,14),
                    P(102,1308,81,18),P(105,1275,75,17),P(107,1240,66,11),P(98,1220,59,0));
                Lock(Row.Cheek,g.baseTone,.49f,P(91,1311,27,1),P(120,1309,4,9),
                    P(145,1290,-22,12),P(151,1260,-26,10),P(136,1245,-23,8),
                    P(112,1243,-6,5),P(101,1254,12,0));
                // Loose forelocks follow the existing two-segment curl rigs.
                Lock(Row.Curl,0x7f80e7,.52f,P(93,1224,42,1),P(84,1177,55,14),
                    P(69,1120,68,17),P(77,1071,104,15),P(99,1014,133,13),
                    P(109,954,130,10),P(100,906,119,6),P(74,889,117,0));
                Lock(Row.Curl,g.light,.36f,P(91,1219,43,1),P(75,1175,56,4),
                    P(57,1122,68,6),P(64,1073,103,5),P(88,1015,135,4),
                    P(99,965,132,3),P(92,931,126,0));
            }
            // Fan out at the shoulder blades and split over the chair.
            // Depth here is measured on the seated mesh, after draping.
            for(int s=-1;s<=1;s+=2){
                // Stagger the exposed ends of the two cascades over the skirt.
                Vector4 Strand(float x,float y,float z,float w)=>new(s*x,y,z,w);
                float lift=s<0?16:-3;
                Lock(Row.Outside,g.shade,.46f,Strand(168,1012,-132,1),Strand(218,946,-109,17),
                    Strand(237,853,-108,23),Strand(258,779,-94,29),Strand(272,693,-91,23),
                    Strand(285,657+lift,-78,15),Strand(280,607+lift,-96,8),Strand(256,596+lift,-110,0));
                Lock(Row.Outside,g.baseTone,.54f,Strand(182,1040,-86,1),
                    Strand(242,960,-111,14),Strand(279,870,-104,24),Strand(304,798,-74,27),
                    Strand(305,717,-66,23),Strand(324,641+lift,-68,23),Strand(316,579+lift,-98,14),
                    Strand(280,547+lift,-125,7),Strand(249,550+lift,-141,0));
                Lock(Row.Outside,g.shade,.53f,Strand(243,960,-118,0),Strand(288,886,-91,14),
                    Strand(335,850,-81,22),Strand(362,789,-76,25),Strand(350,736,-53,21),
                    Strand(344,673,-43,22),Strand(365,631-lift,-41,17),Strand(397,627-lift,-57,8),
                    Strand(413,650-lift,-76,0));
                Lock(Row.Outside,g.baseTone,.57f,Strand(323,854,-119,0),Strand(360,807,-97,13),
                    Strand(400,756,-82,20),Strand(425,706,-69,19),Strand(412,655,-51,16),
                    Strand(380,620+lift,-61,12),Strand(336,592+lift,-71,5),Strand(327,577+lift,-96,0));
                Lock(Row.Outside,g.light,.38f,Strand(308,847,-119,0),Strand(332,803,-53,6),
                    Strand(321,736,-46,9),Strand(305,680,-43,7),Strand(324,629,-48,5),
                    Strand(357,618,-36,0));
                for(int k=0;k<6;k++){
                    float t=k/5f,phase=k*1.86f+s*1.58f;
                    float wave=Mathf.Sin(phase),curl=Mathf.Cos(phase);
                    float w=k==1||k==4?10:k==3?25:22;
                    // Stagger depth as well as width. The cushion compresses
                    // the broad locks most strongly at shoulder height.
                    float d=k==1||k==4?-19:k==2?-9:k==3?4:-6;
                    float shift=16*wave;
                    Vector4 Lane(float x,float h,float z,float width)=>new(s*x,h,z+d,width*w);
                    Lock(Row.Mantle,k==4?g.light:k==2?g.shade:g.baseTone,.41f,
                        Lane(t*49,1380,-74-d,0),
                        Lane(t*85+3,1323,-130+7*t-d*.67f,.67f),
                        Lane(t*119+8,1252,-158+17*t-d*.25f,.94f),
                        Lane(t*129+5*wave+4,1184,-207+36*t,.99f),
                        Lane(t*161+shift*.66f+9,1115,-229+22*t,1.16f),
                        Lane(t*162+27+shift,1052,-228+6*t,1.15f),
                        Lane(t*158+69+shift,1000,-228+8*t,1.11f),
                        Lane(t*129+113+12*curl,938+8*wave,-225+11*t,.93f),
                        Lane(t*114+133-shift,872+20*wave,-220+7*t,.78f),
                        Lane(t*101+146-shift,813+27*wave,-211,.5f),
                        Lane(t*83+152+26*curl,756+39*wave,-196,0));
                }
            }
        }
    }

    internal sealed partial class SleeveFit
    {
        // Cross-sections run from the clavicle over the deltoid and down
        // into the gathered sleeve. Each ring has an outer crest, an inner
        // armpit and its own depth; the arm does not rotate a rigid cap.
        void CatShoulder(int side,Transform rig,Transform spine,Transform sleeve,Vector3 socket)
        {
            (float x,float y,float inside,float armpit,float depth,float share)[] rows={
                (35,1105,37,991,36,0),
                (54,1111,52,989,44,0),
                (72,1107,66,988,47,0),
                (89,1102,77,988,46,.015f),
                (105,1097,85,987,44,.04f),
                (120,1093,91,986,42,.09f),
                (132,1089,95,985,41,.16f),
                (143,1083,98,984,39,.24f),
                (152,1074,100,983,38,.33f),
                (159,1062,101,981,36,.47f),
                (163,1047,102,977,34,.61f),
                (165,1031,102,971,33,.77f),
                (165,1016,102,964,32,.93f),
                (164, 999,102,956,32,1),
                (164, 981,102,948,31,1),
                (163, 965,103,940,30,1),
                (161, 943,104,933,29,1)
            };
            var points=new Vector3[rows.Length*Sides];
            var paint=new Vector4[points.Length];
            var weight=new BoneWeight[points.Length];
            var tris=new List<int>();
            for(int k=0;k<rows.Length;k++){
                var r=rows[k];
                for(int j=0;j<Sides;j++){
                    float a=j*2*Mathf.PI/Sides,front=Mathf.Sin(a);
                    float t=.5f+.5f*Mathf.Cos(a);
                    int i=k*Sides+j;
                    float x=Mathf.Lerp(r.inside,r.x,t);
                    float h=Mathf.Lerp(r.armpit,r.y,t);
                    float z=6+front*r.depth-14*Mathf.Max(front,0)*(1-FocusMotion.Ease(k,2,6));
                    float blend=r.share;
                    points[i]=new Vector3(side*x,h,z)*.001f;
                    weight[i]=new BoneWeight{boneIndex0=0,weight0=1-blend,boneIndex1=1,weight1=blend};
                    float occlusion=(1-t)*(1-t);
                    float shade=.996f-.12f*occlusion+.006f*Mathf.Cos(a)-.045f*(1-FocusMotion.Ease(k,3,8));
                    paint[i]=new Vector4(1.007f*shade,.841f*shade-.074f*occlusion,.796f*shade-.044f*occlusion,5);
                    if(k==0)continue;
                    int n=k*Sides+(j+1)%Sides;
                    void Tri(int a,int b,int c){tris.Add(a);tris.Add(side>0?b:c);tris.Add(side>0?c:b);}
                    Tri(i-Sides,n-Sides,i);Tri(i,n-Sides,n);
                }
            }
            var mesh=new Mesh{name="Clavicle to sleeve",vertices=points,triangles=tris.ToArray()};
            mesh.SetUVs(2,paint);
            mesh.RecalculateNormals();
            var local=Matrix4x4.TRS(socket,Quaternion.LookRotation(Vector3.down,Vector3.forward),Vector3.one);
            mesh.bindposes=new[]{spine.worldToLocalMatrix*rig.localToWorldMatrix,local.inverse};
            mesh.boneWeights=weight;
            meshes.Add(mesh);
            var renderer=new GameObject(side<0?"Left shoulder":"Right shoulder").AddComponent<SkinnedMeshRenderer>();
            renderer.transform.SetParent(spine,false);
            renderer.bones=new[]{spine,sleeve};
            renderer.rootBone=spine;
            renderer.sharedMesh=mesh;renderer.sharedMaterial=cloth;
            renderer.localBounds=new Bounds(spine.InverseTransformPoint(rig.TransformPoint(socket)),Vector3.one*.45f);
        }

        // Keep the ruffle's lip higher on the outside of the arm. The bell
        // flares on the free edge only, leaving room above the keyboard.
        void ShapeSleeve(Transform part,int side,bool bell,float length)
        {
            var mesh=part.GetComponent<MeshFilter>().sharedMesh;
            var p=mesh.vertices;
            for(int i=0;i<p.Length-2;i++){
                int row=i/Sides;
                float a=i%Sides*2*Mathf.PI/Sides;
                float lateral=side*Mathf.Cos(a),up=Mathf.Sin(a);
                float z=p[i].z*1000;
                float rad=new Vector2(p[i].x,p[i].y).magnitude*1000;
                if(!bell){
                    float pleat=Mathf.Cos(7*a+.014f*z);
                    float band=1-FocusMotion.Ease(z,65,126);
                    float flare=1-FocusMotion.Ease(z,46,69);
                    float tuck=1-FocusMotion.Ease(z,154,length-22);
                    float ripple=Mathf.Cos(5*a-.026f*z)+.45f*pleat;
                    if(row>=9 && row<=15){
                        float fold=Mathf.Sin(3*a+z*.10f);
                        rad+=2.3f*fold;
                        z+=4.5f*Mathf.Sin(3*a+z*.05f);
                    }
                    rad+=flare*4*pleat+Mathf.Lerp(3.35f,1.7f,band)*ripple*tuck;
                    z+=band*(-12*lateral+4*up+pleat*(1+4*flare))+
                        (1-band)*tuck*(-9*lateral+4*up+2*ripple);
                    if(row>22 && row<32)rad+=1.8f*ripple;
                }else if(row<=24){
                    float f=FocusMotion.Ease(z,28,142);
                    float outside=Mathf.Clamp01(.50f+.23f*lateral-.46f*up);
                    float tip=outside*outside;
                    float ridge=Mathf.Sin(4*a+z*.014f);
                    rad+=f*(39*tip-11+6*ridge);
                    z+=f*(59*tip-18+8*ridge);
                }else if(row<38){
                    float wave=Mathf.Cos(7*a+.9f);
                    float frill=FocusMotion.Ease(z,length-41,length-16);
                    rad+=wave*(1.9f+2.7f*frill);
                    z+=wave*(1+4.2f*frill);
                }
                p[i]=new Vector3(rad*Mathf.Cos(a),rad*Mathf.Sin(a),z)*.001f;
            }
            mesh.vertices=p;mesh.RecalculateNormals();mesh.RecalculateBounds();
            CatFabric(part,bell);
        }

        // The scan fused each sleeve with the bodice. Retain the shoulder and
        // the independent hands, and replace just the two arm-weighted shells.
        void CatSleeves(Transform[] bones,BoneWeight[] weights,ref int[] triangles)
        {
            var removed=new bool[bones.Length];
            for(int side=-1;side<=1;side+=2){
                string name=side<0?"Left":"Right";
                int Joint(string part)=>Array.FindIndex(bones,b=>b.name=="mixamorig:"+name+part);
                int a=Joint("Arm"),e=Joint("ForeArm"),h=Joint("Hand");
                removed[a]=removed[e]=true;
                var upper=bones[a];var fore=bones[e];var hand=bones[h];
                float l=fore.localPosition.magnitude*1000,d=hand.localPosition.magnitude*1000;
                var spine=Array.Find(bones,b=>b.name=="mixamorig:Spine2");
                var rig=bones[0].parent;
                var socket=new Vector3(side*.133f,1.058f,.008f);
                var sleeve=Section(name+" gathered sleeve",upper,fore.localPosition,
                    (58,28,7,0),(56,38,7,0),(48,42,7,0),(46,44,8,0),(46,45,8,0),
                    (49,46,8,0),(62,39,8,0),(68,36,7,0),(69,36,7,0),
                    (70,35,9,0),(78,38,Ivory,0),(99,39,Ivory,0),(114,39,Ivory,0),
                    (126,40,Ivory,0),(135,38,Ivory,0),(137,37,9,0),
                    (138,38,Shadow,0),(139,43,Shadow,0),(141,44,6,0),(145,44,6,0),
                    (146,44,Trim,0),(148,44,Trim,0),(149,44,6,0),(163,42,6,0),
                    (168,39,Shadow,0),(174,43,6,0),(185,45,6,0),(l-31,39,6,0),
                    (l-24,37,Shadow,0),(l-17,39,6,0),(l-7,39,6,0),
                    (l,37,6,0),(l+14,34,6,0),(l+25,26,6,0),(l+32,15,6,0),(l+35,1,6,0));
                ShapeSleeve(sleeve,side,false,l);
                CatShoulder(side,rig,spine,sleeve,socket);
                seams[side<0?0:1]=new Seam{torso=spine,upper=upper,elbow=fore,sleeve=sleeve,
                    socket=spine.InverseTransformPoint(rig.TransformPoint(socket)),length=l*.001f,followChest=true};
                // Inner sleeve, flared outer bell and folded-back lining.
                var cuff=Section(name+" bell cuff",fore,hand.localPosition,
                    (-36,1,6,0),(-33,15,6,0),(-26,26,6,0),(-13,35,6,0),(0,38,6,0),
                    (25,40,6,0),(56,43,6,0),(83,47,6,0),(101,50,6,0),(116,53,6,0),
                    (117,53,Trim,0),(119,54,Trim,0),(120,54,6,0),(129,57,6,0),(135,60,6,0),
                    (136,61,7,0),(138,61,7,0),(139,60,9,0),(138,58,Ivory,0),(135,54,Ivory,0),
                    (129,49,9,0),(125,45,7,0),(119,41,6,0),(106,33,Shadow,0),(105,30,9,0),
                    (120,32,Ivory,0),(135,34,Ivory,0),(151,33,Ivory,0),
                    (d-43,30,Ivory,0),(d-40,29,9,0),(d-39,30,7,0),(d-35,30,8,0),
                    (d-33,30,9,0),(d-29,33,Ivory,0),(d-19,37,Ivory,0),
                    (d-16,37,9,0),(d-15,35,9,0),(d-22,22,9,0),
                    (d-22,20,Skin,0),(d-16,16,Skin,0),(d-10,10,Skin,0),(d-8,1,Skin,0));
                ShapeSleeve(cuff,side,true,d);
                CatCuffStar(sleeve,side,151);
            }
            int dst=0;
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(removed[weights[a].boneIndex0]||removed[weights[b].boneIndex0]||removed[weights[c].boneIndex0])continue;
                triangles[dst++]=a;triangles[dst++]=b;triangles[dst++]=c;
            }
            Array.Resize(ref triangles,dst);
        }

        // Use actual vertex colours for the gradients. Interpolating palette
        // indices introduces an ivory stripe between shadow and dark blue.
        void CatFabric(Transform part,bool bell)
        {
            var mesh=part.GetComponent<MeshFilter>().sharedMesh;
            var uv=mesh.uv;var positions=mesh.vertices;
            var paint=new Vector4[uv.Length];
            for(int i=0;i<uv.Length;i++){
                int code=Mathf.FloorToInt(uv[i].x*palette.width);
                int rgb=code switch{
                    Skin=>0xf3cfbf,Shadow=>0x181446,Trim=>0xffda90,Ivory=>0xffeffe,
                    7=>0x775aa4,8=>0xb498e0,9=>0xc1b1d8,_=>0x292349
                };
                float t=2*Mathf.PI*(i%Sides)/Sides;
                float light=code==6?.94f+.085f*Mathf.Cos(5*t+i/Sides*.29f):
                    code==Ivory?.92f+.100f*Mathf.Cos(5*t-i/Sides*.24f):1;
                int row=i/Sides;
                if(!bell&&row>=3&&row<8)light=.95f+.098f*Mathf.Cos(7*t+.014f*positions[i].z*1000);
                if(bell&&row>=19&&row<=24){
                    float facet=Mathf.Cos(3*t+.45f);
                    light=.79f+.10f*facet;
                    rgb=row<=20?0xe4d5ed:row==21?0xa48bc9:row==22?0x8366ad:0x6a5089;
                }
                if(!bell&&row>=9&&row<=15){
                    float fold=Mathf.Sin(3*t+positions[i].z*100);
                    light=(.93f+.102f*fold+.053f*Mathf.Cos(5*t-row*.42f));
                }
                paint[i]=new Vector4((rgb>>16)*light/255,((rgb>>8)&255)*light/255,(rgb&255)*light/255,5);
            }
            mesh.SetUVs(2,paint);
        }

        void CatCuffStar(Transform cuff,int side,float z)
        {
            var obj=new GameObject("Cuff star");
            obj.transform.SetParent(cuff,false);
            var normal=new Vector3(side*.50f,.866f,0).normalized;
            var up=Vector3.back;var across=Vector3.Cross(up,normal);
            var p=new List<Vector3>();var finish=new List<Vector4>();var triangles=new List<int>();
            Vector3 At(int i,float scale,float depth){
                float a=i*Mathf.PI/4+.13f*side;
                float size=scale*((i&1)==0?21f:9.3f);
                float x=size*Mathf.Cos(a),y=size*Mathf.Sin(a);
                return .001f*(normal*(46+depth-.009f*x*x+.10f*y)+across*x+up*y+Vector3.forward*z);
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,int tint,int style){
                var rgb=(Color)new Color32((byte)(tint>>16),(byte)(tint>>8),(byte)tint,255);
                int j=p.Count;p.Add(a);p.Add(b);p.Add(c);
                for(int k=0;k<3;k++){
                    finish.Add(new Vector4(rgb.r,rgb.g,rgb.b,style));triangles.Add(j+k);
                }
            }
            int[] hues={0xac8af9,0x92cbff,0xb8f3ff,0x6291ff,0x7962da,0x9358de,0xd572f1,0xffabdb};
            for(int i=0;i<8;i++){
                var a=At(i,1,2);var b=At(i+1,1,2);
                var c=At(i,.80f,3);var e=At(i+1,.80f,3);
                var f=At(i,1,-4);var g=At(i+1,1,-4);
                Face(a,b,c,0xffcf81,2);Face(c,b,e,0xffe5aa,2);
                Face(f,g,a,0xb77557,2);Face(a,g,b,0xb77557,2);
                Face(c,e,At(i,0,8),hues[i],3);
                Face(g,f,At(i,0,-5),0x885173,2);
            }
            var mesh=new Mesh{name="Prismatic cuff clasp"};
            mesh.SetVertices(p);mesh.SetUVs(2,finish);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
            meshes.Add(mesh);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial=cloth;
        }
    }
}
