using UnityEngine;
using System.Collections.Generic;

namespace WhaleFocus
{
    // Smooth the scanned surface in bind space. A split atlas vertex must see
    // the same patch on both sides of a seam, including the underside of the jaw.
    static class CastSculpt
    {
        // Keep the neck opening in bind space. The scanned atlas scatters
        // this lip over several UV islands with conflicting skin and cloth.
        static Vector2 CollarUV(Vector3 p,float source)
        {
            p*=1000;
            float depth=p.z-21;
            float angle=Mathf.Atan2(p.x,depth);
            float side=Mathf.Sin(angle);
            // The back lip rises behind the narrower sides of the throat.
            float rise=Mathf.Min(Mathf.Sqrt(angle*angle+.004f),1.54f);
            float top=1135.65f+14.1f*rise-1.05f*side;
            float inset=37.6f-8.8f*side*side-FocusMotion.Ease(rise,1.24f,1.54f)-Mathf.Sqrt(p.x*p.x+depth*depth);
            float distance=(p.y-top)*.74f+inset*.85f;
            // Match the existing jaw shadow and join the bodice at the far
            // edges. Never sample the stained atlas at the opening itself.
            float tone=distance>0
                ? Mathf.Lerp(.90f,Mathf.Clamp01((source-196)/34),FocusMotion.Ease(p.y,1151,1160))
                : Mathf.Lerp(.67f,Mathf.Clamp01((source-221)/32),1-FocusMotion.Ease(p.y,1117,1135));
            return new Vector2(.5f+distance/64f,tone);
        }

        internal static Texture2D WhaleCollar(List<Vector3> points,List<Vector2> uv,int[] triangles,Texture2D atlas,
            System.Func<int,int,int> split,out int start)
        {
            // Separate the triangles without adding overlapping geometry.
            start=triangles.Length;
            for(int k=triangles.Length-3;k>=0;k-=3){
                var p=(points[triangles[k]]+points[triangles[k+1]]+points[triangles[k+2]])*(1000f/3);
                if(p.y>1163 || p.y<1110+Mathf.Clamp((50-p.z)*.65f,0,22) ||
                    p.z< -6 || p.z>72 || Mathf.Abs(p.x)>45 || p.x*p.x+(p.z-21)*(p.z-21)>51*51)continue;
                start-=3;
                for(int i=0;i<3;i++)(triangles[k+i],triangles[start+i])=(triangles[start+i],triangles[k+i]);
            }
            if(start==triangles.Length)return null;

            // Split just the UV border. Both sides inherit the same skin and
            // blend shapes, including during the heaviest head movement.
            var used=new bool[points.Count];
            for(int k=0;k<start;k++)used[triangles[k]]=true;
            var mapped=new Dictionary<int,int>();
            for(int k=start;k<triangles.Length;k++){
                int i=triangles[k];
                if(!mapped.TryGetValue(i,out int j)){
                    j=used[i]?split(i,i):i;
                    float green=atlas.GetPixelBilinear(uv[i].x,uv[i].y).g*255;
                    uv[j]=CollarUV(points[i],green);
                    mapped.Add(i,j);
                }
                triangles[k]=j;
            }
            const int width=512,height=32;
            var paint=new Texture2D(width,height,TextureFormat.RGBA32,true,false){
                name="Whale neckline",wrapMode=TextureWrapMode.Clamp,anisoLevel=4,filterMode=FilterMode.Trilinear
            };
            var ramp=new Color32[width*height];
            for(int j=0;j<height;j++)
            for(int i=0;i<width;i++){
                float level=(j+.5f)/height;
                float d=((i+.5f)/width-.5f)*64;
                float hem=1-FocusMotion.Ease(Mathf.Abs(d+1.4f),.2f,1.6f);
                var cotton=Color.Lerp(new Color32(228,221,221,255),new Color32(253,253,254,255),level);
                var white=Color.Lerp(cotton,Color.white,hem);
                var neck=Color.Lerp(new Color32(251,196,184,255),new Color32(253,230,218,255),level);
                var shade=Color.Lerp(white,neck,FocusMotion.Ease(d,-.15f,.15f));
                float shadow=(1-FocusMotion.Ease(Mathf.Abs(d),0,.80f))*.32f+
                    (1-FocusMotion.Ease(Mathf.Abs(d-.72f),0,3.3f))*.12f;
                ramp[j*width+i]=Color.Lerp(shade,new Color32(102,62,81,255),shadow);
            }
            paint.SetPixels32(ramp);paint.Apply(true,true);
            return paint;
        }

        // In the blue-haired portrait the jaw recedes under the cheeks.
        // Fit a rounded chin and a tangent rise towards the lip and throat.
        // Measurements in millimetres, relative to each portrait's mouth
        // and chin. The lower contour is independent of the expression rig.
        internal readonly struct Mandible
        {
            readonly float centre,baseY,radius,slope,chinZ,retreat,curve;
            public Mandible(string id)
            {
                (centre,baseY,radius,slope,chinZ,retreat,curve)=id switch{
                    "openai"=>(1f,1167.5f,22f,.715f,70.5f,.0135f,.022f),
                    "claude"=>(2f,1208.5f,24f,.744f,81.5f,.0112f,.022f),
                    "glm"=>(6f,1178.2f,19f,.782f,70f,.0102f,.024f),
                    "kimi"=>(-6f,1181.4f,24f,.735f,73f,.013f,.026f),
                    "qwen"=>(1f,1188.7f,22f,.762f,85f,.0108f,.019f),
                    "gemini"=>(-6f,1158.3f,25f,.675f,79f,.0103f,.018f),
                    "xai"=>(3f,1114.7f,21f,.738f,58f,.0092f,.0175f),
                    _=>default
                };
            }
            static float Ease(float f,float lo,float hi)=>FocusMotion.Ease(f,lo,hi);
            float Height(float x)=>baseY+slope*(Mathf.Sqrt(x*x+radius*radius)-radius)+.00134f*x*x;
            float Surface(float x,float z)
            {
                float d=z-chinZ+retreat*x*x;
                // The underside rolls gently into the neck. Approach the
                // front steeply enough to retain the original lip projection.
                float u=d/(1+.00023f*x*x);
                return Height(x)+(d<0?.0087f*d*d:curve*u*u*(1+.093f*u));
            }

            internal bool Contains(float x,float y,float z)
            {
                x-=centre;
                return radius>0 && Mathf.Abs(x)<73 && y>baseY-18 && y<baseY+74 &&
                    z>chinZ-56 && z<chinZ+37 && y<Height(x)+34;
            }

            internal float[] Fit(List<Vector3> v,List<Vector3> ns,List<BoneWeight> skin,int skull)
            {
                var coverage=new float[v.Count];
                if(skull<0 || radius==0)return coverage;
                for(int i=0;i<v.Count;i++){
                    var p=v[i]*1000;
                    if(!Contains(p.x,p.y,p.z))continue;
                    float x=p.x-centre,z=p.z;
                    float side=Mathf.Abs(x);
                    float above=p.y-Height(x);
                    float along=z-chinZ+retreat*x*x;
                    var w=skin[i];
                    float head=w.boneIndex0==skull?w.weight0:w.boneIndex1==skull?w.weight1:
                               w.boneIndex2==skull?w.weight2:w.boneIndex3==skull?w.weight3:0;
                    float reach=Ease(z,chinZ-51,chinZ-29)*(1-Ease(side,53,71))*
                        Ease(above,-15,-5)*(1-Ease(above,23,33))*(1-Ease(along,28,41));
                    float hold=reach*Ease(head,.16f,.48f);
                    if(hold<=0)continue;

                    // Keep all forward skin with the skull. Fade back into
                    // the existing throat weights underneath, never the collar.
                    float pin=hold*Ease(along,-36,-16);
                    if(pin>0){
                        if(pin>.9999f)skin[i]=new BoneWeight{boneIndex0=skull,weight0=1};
                        else{
                            // A previously secondary head influence can become
                            // dominant. Keep Unity's descending weight order.
                            var sorted=new BoneWeight();
                            int slot=0;
                            void Push(int joint,float value){
                                if(slot==0){sorted.boneIndex0=joint;sorted.weight0=value;}
                                if(slot==1){sorted.boneIndex1=joint;sorted.weight1=value;}
                                if(slot==2){sorted.boneIndex2=joint;sorted.weight2=value;}
                                if(slot==3){sorted.boneIndex3=joint;sorted.weight3=value;}
                                slot++;
                            }
                            float fixedHead=head*(1-pin)+pin;
                            void Keep(int joint,float value){
                                if(value<=0 || joint==skull)return;
                                float moved=value*(1-pin);
                                if(fixedHead>=moved){Push(skull,fixedHead);fixedHead=0;}
                                Push(joint,moved);
                            }
                            Keep(w.boneIndex0,w.weight0);Keep(w.boneIndex1,w.weight1);
                            Keep(w.boneIndex2,w.weight2);Keep(w.boneIndex3,w.weight3);
                            if(fixedHead>0)Push(skull,fixedHead);
                            skin[i]=sorted;
                        }
                    }
                    float seal=hold*Ease(along,-31,-13)*(1-Ease(along,22,35));
                    coverage[i]=seal*(1-Ease(above,12,26));
                    float weight=hold*Ease(along,-32,-13)*(1-Ease(above,6,18))*(1-Ease(along,15,28));
                    if(weight==0)continue;
                    Vector3 start=new Vector3(x,p.y,z),q=start,normal=ns[i];
                    // Nearest-point iterations avoid a vertical step where the
                    // contour becomes steep at either cheek.
                    for(int step=0;step<3;step++){
                        float u=q.x,h=q.z;
                        float dx=Surface(u+.5f,h)-Surface(u-.5f,h);
                        float dz=Surface(u,h+.5f)-Surface(u,h-.5f);
                        var gradient=new Vector3(dx,-1,dz);
                        normal=gradient.normalized;
                        q+=gradient*((q.y-Surface(u,h))/gradient.sqrMagnitude);
                    }
                    v[i]+=Vector3.ClampMagnitude(q-start,10.5f)*(.001f*weight);
                    ns[i]=Vector3.Lerp(ns[i],normal,weight*.82f).normalized;
                }
                return coverage;
            }
        }

        // Coordinates below are millimetres in this model's bind pose.
        static float ChinLine(float x){
            float xx=x*x;
            return 1155.3f+.72f*(Mathf.Sqrt(xx+484)-22)+.00118f*xx;
        }

        static float JawSurface(float x,float z){
            float xx=x*x;
            float delta=z-97+.010f*xx;
            float d=delta/(1+.00034f*xx);
            return ChinLine(x)+(delta<0?.0088f*delta*delta:d*d*(.012f+.0018f*d));
        }

        internal static void ShapeWhaleJaw(List<Vector3> points,List<Vector3> normals,List<BoneWeight> skin,int skull)
        {
            for(int i=0;i<points.Count;i++){
                var p=points[i]*1000;
                float x=p.x,y=p.y,z=p.z,side=Mathf.Abs(x);
                if(y<1147 || y>1202 || side>=64 || z<=59 || z>=120 || skin[i].boneIndex0!=skull)continue;
                float above=y-ChinLine(x);
                float band=FocusMotion.Ease(z,59,81)*FocusMotion.Ease(skin[i].weight0,.55f,.85f)*
                    FocusMotion.Ease(above,-9,-3)*(1-FocusMotion.Ease(above,8,24))*
                    (1-FocusMotion.Ease(z+.006f*x*x,108,120));
                if(band<=0)continue;

                // Neck and chest weights varied across the silhouette. Let the
                // jaw follow the head as a unit, tapering back into the throat.
                float pin=band*(1-FocusMotion.Ease(side,47,64));
                var b=skin[i];
                b.weight0+=pin*(1-b.weight0);
                b.weight1*=1-pin;b.weight2*=1-pin;b.weight3*=1-pin;
                skin[i]=b;

                float weight=band*(1-FocusMotion.Ease(side,43,59))*(1-FocusMotion.Ease(z+.01f*x*x,110,124));
                if(weight<=0)continue;
                // Project along the surface normal to avoid stretching the skin
                // vertically where the front of the chin becomes steep.
                float dx=JawSurface(x+.5f,z)-JawSurface(x-.5f,z);
                float dz=JawSurface(x,z+.5f)-JawSurface(x,z-.5f);
                var gradient=new Vector3(dx,-1,dz);
                float length=gradient.magnitude;
                var normal=gradient/length;
                float correction=(y-JawSurface(x,z))/length;
                points[i]+=normal*(correction*weight*.001f);
                normals[i]=Vector3.Lerp(normals[i],normal,weight*.75f).normalized;
            }
        }

        // The short ends on either side are part of the scanned skin.
        // Taper them in bind space so movement cannot expose a second edge.
        internal static void ShapeWhaleLocks(Vector3[] vertices)
        {
            float Ease(float x,float lo,float hi)=>FocusMotion.Ease(x,lo,hi);
            for(int i=0;i<vertices.Length;i++){
                var p=vertices[i]*1000;
                float x=Mathf.Abs(p.x),y=p.y,z=p.z;
                if(z<80||x>124||y<1055||y>1265)continue;
                if(p.x< -5 && x<30 && z>122 && y>1240){
                    // Recess only the corner under the central forelock.
                    float amount=Ease(z,122,131)*(1-Ease(Mathf.Abs(p.x+17),2,12))*(1-Ease(y,1249,1265));
                    vertices[i]+=new Vector3(.003f,.005f,-.002f)*amount;
                }else if(x>45 && x<81 && y>1172 && y<1198){
                    // Lower cheek. Draw the last few vertices into the same arc.
                    float a=Ease(x,45,51)*(1-Ease(x,53,76))*Ease(z,85,102)
                        *Ease(y,1172,1180)*(1-Ease(y,1188,1198));
                    if(a<=0)continue;
                    p.x-=Mathf.Sign(p.x)*5*a*a;
                    p.y=Mathf.Lerp(y,1179.9f+.21f*(x-51),.62f*a);
                    p.z=Mathf.Lerp(z,108-.42f*(x-51),.66f*a);
                    vertices[i]=p*.001f;
                }else if(x>49 && x<82 && y<1080 && z>114){
                    // The lower curl turns back toward the ribbon.
                    float a=Ease(x,49,57)*(1-Ease(x,58,76))*Ease(z,114,126)
                        *Ease(y,1055,1062)*(1-Ease(y,1069,1080));
                    if(a<=0)continue;
                    p.x-=Mathf.Sign(p.x)*8*a;
                    p.y=Mathf.Lerp(y,1069.2f-.48f*(x-57),.64f*a);
                    p.z=Mathf.Lerp(z,130-.34f*(x-57),.85f*a);
                    vertices[i]=p*.001f;
                }else if(x>84 && x<104 && y>1063 && y<1084 && z>93 && z<112){
                    // Curl the short back edge under the main lock, above the cuff.
                    float a=Ease(x,84,93)*(1-Ease(x,100,104))*Ease(z,93,99)*(1-Ease(z,105,112))
                        *Ease(y,1063,1066)*(1-Ease(y,1070,1084));
                    if(a<=0)continue;
                    p.x-=Mathf.Sign(p.x)*(x-87)*.77f*a;
                    p.y-=1.6f*a;
                    p.z+=2.2f*a;
                    vertices[i]=p*.001f;
                }else if(x>90 && y>1086 && y<1119 && z>86){
                    // The upper hook flicks up and away from the shoulder.
                    float a=Ease(x,92,110)*Ease(z,86,94)*(1-Ease(z,107,115))
                        *Ease(y,1086,1095)*(1-Ease(y,1107,1119));
                    if(a<=0)continue;
                    p.x+=Mathf.Sign(p.x)*5*a;
                    p.y=Mathf.Lerp(y,1109+.82f*(x-110),.68f*a);
                    p.z=Mathf.Lerp(z,95+.32f*(110-x),.8f*a);
                    vertices[i]=p*.001f;
                }
            }
        }

        // One local subdivision pass. Average by geometric position so
        // duplicate vertices at UV seams stay together without blending UVs.
        internal static int[] RoundWhaleLocks(List<Vector3> points,int[] faces,System.Func<int,int,int> split)
        {
            float Ease(float x,float lo,float hi)=>FocusMotion.Ease(x,lo,hi);
            float Blend(Vector3 p){
                if(p.z<.084f || p.y>1.205f || p.y<1.055f)return 0;
                float x=Mathf.Abs(p.x)*1000,y=p.y*1000,z=p.z*1000;
                if(y>1174 && x<86)
                    return Ease(x,42,52)*(1-Ease(x,71,86))*Ease(z,84,96)
                        *Ease(y,1174,1180)*(1-Ease(y,1193,1205));
                if(y<1086){
                    float front=Ease(x,47,56)*(1-Ease(x,90,99))*Ease(z,109,120)
                        *Ease(y,1055,1061)*(1-Ease(y,1074,1086));
                    float back=Ease(x,82,89)*(1-Ease(x,97,103))*Ease(z,94,100)*(1-Ease(z,106,113))
                        *Ease(y,1063,1068)*(1-Ease(y,1080,1086));
                    return Mathf.Max(front,back);
                }
                if(y>1082 && y<1120)
                    return Ease(x,77,91)*(1-Ease(x,112,121))*Ease(z,88,99)
                        *Ease(y,1082,1094)*(1-Ease(y,1106,1120));
                return 0;
            }
            int count=points.Count;
            var blend=new List<float>(count+256);
            for(int i=0;i<count;i++)blend.Add(Blend(points[i]));
            int Divide(int i,int j){
                if(blend[i]+blend[j]<=0)return -1;
                int k=split(i,j);
                blend.Add(Blend(points[k]));
                return k;
            }
            var tris=CastFace.SplitEdges(faces,Divide);
            var ring=new Dictionary<Vector3,(Vector3 sum,int n)>();
            void Gather(int i,int j,int k){
                if(blend[i]<=0)return;
                var v=points[i];
                ring.TryGetValue(v,out var r);
                ring[v]=(r.sum+points[j]+points[k],r.n+2);
            }
            for(int i=0;i<tris.Length;i+=3){
                int a=tris[i],b=tris[i+1],c=tris[i+2];
                Gather(a,b,c);Gather(b,c,a);Gather(c,a,b);
            }
            for(int i=0;i<points.Count;i++){
                if(blend[i]<=0||!ring.TryGetValue(points[i],out var r))continue;
                var delta=Vector3.ClampMagnitude(r.sum/r.n-points[i],.0024f);
                points[i]+=delta*(.76f*blend[i]);
            }
            return tris;
        }

        internal static void Polish(Vector3[] p,Vector3[] n,Vector3[] guides,int[] indices,BoneWeight[] skin,
            float[] crease,CastFace face)
        {
            int count=p.Length;
            var seam=new Dictionary<Vector3,int>(count);
            var join=new int[count];var locked=new bool[count];
            var gain=new float[count];var cheek=new float[count];
            for(int i=0;i<count;i++){
                var v=p[i];
                if(!seam.TryGetValue(v,out int j))seam.Add(v,j=i);
                else if(skin[j].boneIndex0!=skin[i].boneIndex0||Vector3.Dot(n[i],n[j])<.52f)locked[j]=true;
                join[i]=j;
                if(j!=i)continue;
                var f=new CastFace.Sample(v.x,v.y,v.z);
                float jaw=face.JawRegion(f);
                float soft=Mathf.Max(jaw,face.FaceWeight(f));
                cheek[i]=soft;
                float high=FocusMotion.Ease(v.y,.845f,1.08f);
                gain[i]=Mathf.Lerp(.34f*high*(1-.8f*crease[i]),.9f,soft);
            }
            var sum=new Vector3[count];var weight=new float[count];var deviation=new float[count];
            void Edge(int i,int j,int pass){
                int a=join[i],b=join[j];
                if(a==b||gain[a]+gain[b]==0)return;
                var d=p[b]-p[a];float span=d.magnitude;
                if(span<.00003f||span>.056f)return;
                float dot=Vector3.Dot(n[i],n[j]);
                float soft=Mathf.Min(cheek[a],cheek[b]);
                float affinity=FocusMotion.Ease(dot,Mathf.Lerp(.62f,.09f,soft),.94f);
                if(affinity<=0)return;
                float w=affinity/(.003f+span);
                sum[a]+=n[j]*w;sum[b]+=n[i]*w;weight[a]+=w;weight[b]+=w;
                if(pass!=0)return;
                deviation[a]+=Vector3.Dot(n[i],d)*w;
                deviation[b]-=Vector3.Dot(n[j],d)*w;
            }
            // Two bilateral sweeps keep intentional creases on pleats, collars and cuffs.
            for(int pass=0;pass<2;pass++){
                if(pass!=0){System.Array.Clear(sum,0,count);System.Array.Clear(weight,0,count);}
                for(int k=0;k<indices.Length;k+=3){
                    int a=indices[k],b=indices[k+1],c=indices[k+2];
                    Edge(a,b,pass);Edge(b,c,pass);Edge(c,a,pass);
                }
                for(int i=0;i<count;i++){
                    int a=join[i];
                    if(locked[a]||weight[a]<=0||gain[a]<=0)continue;
                    if(i!=a){p[i]=p[a];n[i]=n[a];guides[i]=guides[a];continue;}
                    float q=gain[i];
                    if(pass==0){
                        float bias=deviation[i]/weight[i];
                        // Tangential coordinates locate the painted facial features.
                        // Correct normal displacement only, under 1.1 mm.
                        p[i]+=n[i]*Mathf.Clamp(q*bias*.48f,-.0011f,.0011f);
                    }
                    var avg=sum[i].normalized;
                    n[i]=Vector3.Lerp(n[i],avg,q*(pass==0?.73f:.54f)).normalized;
                    if(p[i].y>.93f)guides[i]=n[i];
                }
            }
        }
    }
}
