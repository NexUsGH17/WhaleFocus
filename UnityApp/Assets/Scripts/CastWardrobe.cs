using System;
using UnityEngine;

namespace WhaleFocus
{
    // Seat the skirt in the pelvis frame once, at character load. The standing
    // mesh includes pleats, jewellery and multiple cloth layers. They have to
    // follow a common bend even when the exporter put them on opposite legs.
    internal static class CastWardrobe
    {
        static float Ease(float value,float low,float high)=>FocusMotion.Ease(value,low,high);
        readonly struct Dress
        {
            readonly float waist,hem,turn,fall,pleat;
            public Dress(float waist,float hem,float turn,float fall,float pleat=.45f){
                this.waist=waist;this.hem=hem;this.turn=turn;this.fall=fall;this.pleat=pleat;
            }

            public Vector3 Seat(Vector3 p)
            {
                float x=Mathf.Abs(p.x),y=p.y,z=p.z;
                float bias=turn-255;
                float v=y-bias*(1-Ease(y,310,645));
                float start=Ease(775-y,0,186);
                float center=Mathf.Lerp(waist,hem,Mathf.Clamp01((740-y)/515));
                // Keep the reverse side of the embroidered panel behind its
                // front, including the thickness of the toon outline.
                float knee=(1-Ease(x,96,207))*(1-Ease(Mathf.Abs(y-338),72,158));
                float relief=(z-center)*Mathf.Lerp(.45f,pleat,knee);
                // The route runs down the waist, along the thigh, around the
                // knee and then down again. Keep lateral fabric free to fall.
                float near=Ease(v,405,720);
                float reach=1-Ease(x,100,405);
                float side=1-reach;
                float h=639+8*near-3*Ease(460-v,0,210);
                // Quadratic fillet around the knee. A straight blend between
                // two directions can double back and expose the reverse side.
                float d=245-v;
                float corner=Mathf.Clamp01((d+82)/164);
                float round=82*corner*corner+Mathf.Max(0,d-82);
                float depth=476+(d-round)*.80f;
                float width=1-.16f*Ease(x,119,360);
                float surface=Ease(z,-142,144);
                float across=surface*(1-.75f*side);
                float nextY=h+relief*(1-corner)-round*fall-side*149;
                float nextZ=depth+relief*(.15f+.85f*corner)+round*.058f;
                float seatedZ=Mathf.Lerp(z,nextZ,across);
                float seatedY=Mathf.Lerp(y,nextY,across);
                return new Vector3(p.x*Mathf.Lerp(1,width,start),
                    Mathf.Lerp(y,seatedY,start),Mathf.Lerp(z,seatedZ,start));
            }
        }
        internal static void Seat(string id,Transform[] bones,Vector3[] pos,Vector3[] normals,BoneWeight[] weights,Vector4[] hair,Vector2[] uv,Texture2D diffuse,ref int[] triangles)
        {
            var dress=id switch{
                "deepseek"=>new Dress(224,273,280,1.16f),
                "claude"=>new Dress(162,290,309,1.12f,.78f),
                "glm"=>new Dress(187,267,255,.99f),
                "kimi"=>new Dress(159,220,206,.94f),
                "qwen"=>new Dress(164,232,270,.97f),
                "openai"=>new Dress(131,199,244,.91f),
                _=>new Dress(130,177,200,.88f)
            };
            int Bone(string name)=>Array.FindIndex(bones,b=>b.name=="mixamorig:"+name);
            int hips=Bone("Hips"),spine=Bone("Spine"),torso=Bone("Spine1");
            int l=Bone("LeftUpLeg"),r=Bone("RightUpLeg"),ll=Bone("LeftLeg"),rr=Bone("RightLeg");
            if(hips<0||spine<0)return;
            int chest=Bone("Spine2");
            int lf=Bone("LeftFoot"),rf=Bone("RightFoot");
            var cut=id=="xai"?new bool[pos.Length]:null;
            var shinWeight=new float[pos.Length];
            var lining=id=="xai"?new float[pos.Length]:null;
            var seam=new System.Collections.Generic.Dictionary<Vector3,int>();
            var weld=new int[pos.Length];
            for(int i=0;i<pos.Length;i++){
                var p=pos[i]*1000;
                weld[i]=i;
                if(p.y>551)continue;
                if(!seam.TryGetValue(pos[i],out var j))seam.Add(pos[i],j=i);
                weld[i]=j;
                float floor=Ease(-p.y,116,224);
                float back=id=="xai"?43:id=="openai"?15:27;
                float lateral=Mathf.Abs(Mathf.Abs(p.x)-84)-9;
                float extent=Mathf.Max(lateral,Mathf.Max(p.z-floor*108,-p.z-back));
                shinWeight[j]=(1-Ease(extent,60,116))*(1-Ease(p.y,385,548));
                if(lining!=null && p.y> -124 && p.y<372 && Mathf.Abs(p.x)<202 && p.z<56 && p.z> -146){
                    var c=diffuse.GetPixelBilinear(uv[i].x,uv[i].y,1);
                    lining[j]=Mathf.Max(lining[j],Ease(c.r-c.g,.125f,.264f)*(1-Ease(c.g,.21f,.46f)));
                }
            }
            // A coarsely sampled skirt can share a few vertices with the
            // stockings. Ease out the shift across connected edges, including
            // UV splits, so a single long triangle cannot bridge both poses.
            void Relax(int a,int b){
                int i=weld[a],j=weld[b];
                if(i==j)return;
                if(shinWeight[i]>shinWeight[j]+.124f)shinWeight[i]=shinWeight[j]+.124f;
                if(shinWeight[j]>shinWeight[i]+.124f)shinWeight[j]=shinWeight[i]+.124f;
            }
            for(int pass=0;pass<6;pass++){
                for(int i=0;i<triangles.Length;i+=3){
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    if(pos[a].y>.551f||pos[b].y>.551f||pos[c].y>.551f)continue;
                    Relax(a,b);Relax(b,c);Relax(c,a);
                }
            }
            // The bell sleeves are open strips. Give both faces a fabric
            // surface rather than letting the silhouette pass fill the inside.
            var open=id=="qwen"||id=="openai"||id=="kimi"?new bool[pos.Length]:null;
            for(int i=0;i<pos.Length;i++){
                int b=weights[i].boneIndex0;
                var p=pos[i]*1000;
                if(open!=null)open[i]=(Mathf.Abs(p.x)>142 || (id=="kimi" && p.y>565 && p.y<742 && p.z<0))
                        && p.y<1000 && p.y>104 && p.z> -156;
                if(p.y>775)continue;
                bool foot=b==lf||b==rf;
                bool leg=b==l||b==r||b==ll||b==rr||foot;
                float x=Mathf.Abs(p.x);
                if(!leg&&b!=hips&&b!=spine&&b!=torso&&b!=chest)continue;
                // The old sleeves were fused with the hip flounces in the
                // standing scan, leaving a second pair underneath the new ones.
                if(cut!=null && x>204 && x<440 && p.y>498 && p.y<742
                         && p.z> -106 && p.z<123 && x>.38f*(662-p.y)+200){
                    var color=diffuse.GetPixelBilinear(uv[i].x,uv[i].y,1);
                    if(x>330 && (color.r-color.b>.018f && color.g>.19f || hair[i].x>.055f))continue;
                    cut[i]=true;
                    continue;
                }
                if(b==chest || (cut!=null && x>320 && p.y>546 && p.z<-38))continue;
                // Blend to the existing leg rig in a short annulus inside the
                // hem. Keep the moving foot separate from the train.
                float shin=p.y>551?0:shinWeight[weld[i]];
                if(leg && shin>.9999f && (p.y< -68 || p.y>381))continue;
                var bent=dress.Seat(p);
                var q=bent;
                if(shin>0){
                    // Round the stocking around the knee instead of interpolating
                    // the two rigid poses through one another.
                    float a=Mathf.Clamp01((p.y-47)/173)*Mathf.PI*.5f;
                    float radius=Mathf.Max(9,81+p.z);
                    var legPos=new Vector3(p.x,453+radius*Mathf.Sin(a)+Mathf.Min(0,p.y-47),
                        314+radius*Mathf.Cos(a)-Mathf.Max(0,p.y-220));
                    if(lining!=null)legPos.z-=lining[weld[i]]*109;
                    q=Vector3.Lerp(q,legPos,shin);
                }
                pos[i]=q*.001f;
                // Inverse transpose of the local bend, including the lateral
                // taper. No recalculation across UV splits or hard piping.
                var dx=dress.Seat(p+Vector3.right)-bent;
                var dy=dress.Seat(p+Vector3.up)-bent;
                var dz=dress.Seat(p+Vector3.forward)-bent;
                var n=normals[i];
                var rotated=n.x*Vector3.Cross(dy,dz)+n.y*Vector3.Cross(dz,dx)+n.z*Vector3.Cross(dx,dy);
                if(rotated.sqrMagnitude>1e-7f)normals[i]=rotated.normalized;
                float blend=Ease(p.y,562,767);
                weights[i]=new BoneWeight{boneIndex0=hips,weight0=1-blend,boneIndex1=spine,weight1=blend};
                hair[i]=Vector4.zero;
            }
            if(id=="kimi"||id=="xai"||id=="openai"){
                var sum=new Vector3[pos.Length];
                var hits=new int[pos.Length];
                for(int pass=0;pass<4;pass++){
                    Array.Clear(sum,0,sum.Length);Array.Clear(hits,0,hits.Length);
                    for(int i=0;i<triangles.Length;i+=3){
                        int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                        if(weights[a].boneIndex0!=hips||weights[b].boneIndex0!=hips||weights[c].boneIndex0!=hips)continue;
                        if(pos[a].y>.65f||pos[b].y>.65f||pos[c].y>.65f)continue;
                        sum[weld[a]]+=pos[b]+pos[c];hits[weld[a]]+=2;
                        sum[weld[b]]+=pos[c]+pos[a];hits[weld[b]]+=2;
                        sum[weld[c]]+=pos[a]+pos[b];hits[weld[c]]+=2;
                    }
                    for(int i=0;i<pos.Length;i++){
                        int g=weld[i];
                        if(hits[g]<2||shinWeight[g]<.32f||weights[i].boneIndex0!=hips)continue;
                        float amount=Ease(pos[i].y,.345f,.422f)*(1-Ease(pos[i].y,.53f,.585f));
                        pos[i]+=Vector3.ClampMagnitude(sum[g]/hits[g]-pos[i],.017f)*amount*.48f;
                    }
                }
            }
            // Tuck the old flounce's torn top edge inside the side panels.
            // Keep the forward lap, rear hair and wings in their own frames.
            if(id=="openai"){
                for(int i=0;i<pos.Length;i++){
                    var p=pos[i];
                    float x=Mathf.Abs(p.x);
                    if(x<.092f || x>.276f || p.y<.596f || p.y>.812f || p.z<-.061f || p.z>.116f)continue;
                    float f=Ease(x,.092f,.165f)*(1-Ease(x,.205f,.276f))
                        *Ease(p.y,.596f,.691f)*(1-Ease(p.y,.757f,.812f))
                        *Ease(p.z,-.061f,-.023f)*(1-Ease(p.z,.084f,.116f));
                    p.x*=1-.48f*f;
                    p.z*=1-.44f*f;
                    pos[i]=p;
                }
            }
            if(cut==null&&open==null)return;
            int count=triangles.Length,k=0;
            if(open!=null)Array.Resize(ref triangles,count*2);
            for(int i=0;i<count;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(cut!=null && (cut[a]||cut[b]||cut[c]))continue;
                triangles[k++]=a;triangles[k++]=b;triangles[k++]=c;
            }
            if(open!=null)for(int i=0;i<count;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(!(open[a]||open[b]||open[c]))continue;
                triangles[k++]=a;triangles[k++]=c;triangles[k++]=b;
            }
            if(cut!=null){
                // Drop isolated flecks left between the hem and the twin
                // tails. Filter only within the old cuff region.
                var links=new int[pos.Length];var size=new int[pos.Length];
                for(int i=0;i<links.Length;i++){links[i]=i;size[i]=1;}
                int Root(int a){
                    while(links[a]!=a){links[a]=links[links[a]];a=links[a];}
                    return a;
                }
                void Join(int a,int b){
                    a=Root(a);b=Root(b);
                    if(a==b)return;
                    if(size[b]>size[a]){int swap=a;a=b;b=swap;}
                    links[b]=a;size[a]+=size[b];
                }
                for(int i=0;i<k;i+=3){
                    Join(triangles[i],triangles[i+1]);
                    Join(triangles[i+1],triangles[i+2]);
                }
                int kept=0;
                for(int i=0;i<k;i+=3){
                    int a=triangles[i];
                    var p=pos[a];
                    if(size[Root(a)]<24 && p.y>.49f && p.y<.753f &&
                        Mathf.Abs(p.x)>.223f && p.z<.137f && p.z>-.125f)continue;
                    triangles[kept++]=a;triangles[kept++]=triangles[i+1];triangles[kept++]=triangles[i+2];
                }
                k=kept;
            }
            Array.Resize(ref triangles,k);
        }
    }

    internal sealed partial class SleeveFit
    {
        // A loose return hangs behind the arm. Its origin follows the outer
        // sleeve, while its fall stays vertical when the wrist turns over.
        Transform ReturnPanel(string id,Transform upper,string side)
        {
            bool silk=id=="qwen";
            float sign=side=="Left"?-1:1;
            int columns=silk?30:50;
            var verts=new System.Collections.Generic.List<Vector3>();
            var tex=new System.Collections.Generic.List<Vector2>();
            var tris=new System.Collections.Generic.List<int>();
            void Point(Vector3 v,int shade){
                verts.Add(v*.001f);
                tex.Add(new Vector2((shade+.5f)/palette.width,.5f));
            }
            Vector3 Fabric(float u,float v)
            {
                float flare=FocusMotion.Ease(v,0,.48f);
                float pleat=Mathf.Cos(4.2f*Mathf.PI*u+1.7f*v+.29f);
                float gather=Mathf.Sin(8.4f*Mathf.PI*u-.6f*v);
                float edge=silk?42*u-25*u*u:5.4f*pleat+1.3f*gather-28*u*u;
                float y=-(silk?310:242)*v-v*v*edge;
                float x=17+(silk?52:40)*flare-18*u*u+v*(silk?16:12)+(silk?6*pleat+3*gather:4.7f*pleat+1.1f*gather)*(.35f+v);
                float z=(silk?64:57)*u*(.53f+flare*.76f+v*.19f)-20-v*(silk?35:20);
                return new Vector3(sign*x,y,z);
            }
            void Row(float v,int shade){
                int row=verts.Count;
                for(int k=0;k<=columns;k++){
                    float u=k*2f/columns-1;
                    Point(Fabric(u,v),shade);
                    if(k==0||row==0)continue;
                    int a=row+k-1,b=a-columns-1;
                    tris.Add(b);tris.Add(a);tris.Add(a+1);
                    tris.Add(b);tris.Add(a+1);tris.Add(b+1);
                }
            }
            int field=silk?6:Ivory;
            int piping=silk?Trim:8;
            for(int k=0;k<18;k++)Row(k*.05f,field);
            Row(.876f,field);Row(.880f,piping);Row(.886f,piping);Row(.89f,field);
            if(silk){
                Row(.903f,field);Row(.906f,piping);Row(.911f,piping);Row(.916f,field);
            }
            Row(.940f,field);Row(.945f,piping);Row(.956f,piping);Row(.962f,field);
            Row(.988f,field);Row(.992f,piping);Row(1,piping);
            var mesh=new Mesh{name=side+" hanging sleeve",vertices=verts.ToArray(),uv=tex.ToArray(),triangles=tris.ToArray()};
            mesh.RecalculateNormals();
            var normals=mesh.normals;
            for(int i=0;i<normals.Length;i++)if(normals[i].x*sign<0)normals[i]*=-1;
            mesh.normals=normals;
            for(int i=tris.Count-1;i>=0;i--)tris.Add(tris[i]);
            mesh.triangles=tris.ToArray();
            var panel=new GameObject(mesh.name);
            panel.transform.SetParent(upper,false);
            panel.AddComponent<MeshFilter>().sharedMesh=mesh;
            panel.AddComponent<MeshRenderer>().sharedMaterial=cloth;
            meshes.Add(mesh);
            return panel.transform;
        }
    }
}
