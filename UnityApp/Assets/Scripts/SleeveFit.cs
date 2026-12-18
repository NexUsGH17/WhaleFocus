using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // The whale's source mesh joins the top of the sleeve to the bodice and
    // a lock of hair. Those triangles cannot span the armpit on a raised arm.
    internal sealed class SleeveFit
    {
        readonly List<Mesh> meshes=new List<Mesh>(6);
        readonly Texture2D palette;
        readonly Material cloth;
        readonly Seam[] seams=new Seam[2];
        struct Seam
        {
            public Transform torso,upper,elbow,sleeve,fold,drape,shoulder;
            public Vector3 axis;
            public Vector3 socket;
            public float length;
            public void Fit(){
                if(fold){
                    var swing=Quaternion.FromToRotation(axis,elbow.localRotation*axis);
                    fold.localRotation=Quaternion.SlerpUnclamped(Quaternion.identity,swing,.5f);
                    // Allow cloth to turn with the wrist, without winding it around
                    // the elbow. Using sin(twist) keeps the seam continuous at +/-180.
                    var twist=Quaternion.Inverse(swing)*elbow.localRotation;
                    float roll=2*twist.w*Vector3.Dot(new Vector3(twist.x,twist.y,twist.z),axis);
                    drape.localRotation=swing*Quaternion.AngleAxis(38f*roll,axis);
                }
                Vector3 origin=upper.InverseTransformPoint(torso.TransformPoint(socket));
                var delta=elbow.localPosition-origin;
                float reach=delta.magnitude;
                float scale;
                if(shoulder){
                    // The exposed shoulder keeps its volume. Only the cloth
                    // between the armband and elbow can change length.
                    var outside=upper.InverseTransformDirection(torso.right*Mathf.Sign(socket.x));
                    shoulder.localPosition=origin;
                    shoulder.localRotation=Quaternion.LookRotation(delta,outside);
                    sleeve.localRotation=shoulder.localRotation;
                    scale=FocusMotion.WhaleSleeveScale(reach,length);
                    origin+=delta.normalized*(FocusMotion.WhaleBand*(1-scale));
                }else{
                    sleeve.localRotation=Quaternion.FromToRotation(Vector3.forward,delta.normalized);
                    scale=reach/length;
                }
                sleeve.localPosition=origin;
                sleeve.localScale=new Vector3(sleeve.localScale.x,sleeve.localScale.y,scale);
            }
        }
        // Use a half-bend joint at the elbow so a folded sleeve keeps its
        // thickness. Follow the hinge here and let the cuff take the axial roll.
        internal void BindFolds(ref Transform[] bones,ref Matrix4x4[] bind)
        {
            if(!seams[0].fold)return;
            int first=bones.Length;
            Array.Resize(ref bones,first+4);
            Array.Resize(ref bind,first+4);
            for(int i=0;i<2;i++){
                bones[first+i]=seams[i].fold;
                bones[first+i+2]=seams[i].drape;
                bind[first+i+2]=bind[first+i]=bind[Array.IndexOf(bones,seams[i].elbow)];
            }
        }
        internal void Pose(){
            for(int i=0;i<seams.Length;i++)seams[i].Fit();
        }
        const int Sides=32;
        const int Blue=0,Shadow=1,Trim=3,Ivory=4,Skin=5;
        internal SleeveFit(string id,Transform[] bones,Vector3[] vertices,BoneWeight[] weights,ref int[] triangles)
        {
            var white=new Color32(226,222,227,255);
            var ink=new Color32(40,39,81,255);
            var outer=id switch{
                "qwen"=>new Color32(44,51,99,255),"kimi"=>ink,
                "xai"=>new Color32(28,30,40,255),_=>white
            };
            var inner=id switch{
                "gemini"=>new Color32(37,27,85,255),"kimi"=>white,_=>outer
            };
            Color32[] shades={
                new Color32(32,36,80,255),new Color32(23,27,65,255),new Color32(41,46,92,255),
                new Color32(209,175,135,255),new Color32(227,220,224,255),new Color32(235,216,211,255),outer,inner
            };
            palette=new Texture2D(shades.Length,1,TextureFormat.RGBA32,false){name="Sleeve colours",wrapMode=TextureWrapMode.Clamp};
            palette.SetPixels32(shades);palette.Apply(false,true);
            cloth=CastModel.Portrait("Sleeves",palette,.11f);
            if(id!="deepseek"){
                Line(id,"Left",bones,vertices,weights);Line(id,"Right",bones,vertices,weights);
                return;
            }
            for(int i=0;i<vertices.Length;i++){
                var p=vertices[i];
                vertices[i].y-=FocusMotion.WhaleShoulderDrop(p.x,p.y,p.z);
            }
            var cut=new bool[vertices.Length];
            Fit("Left",bones,vertices,weights,cut);
            Fit("Right",bones,vertices,weights,cut);
            int k=0;
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(cut[a]||cut[b]||cut[c])continue;
                triangles[k++]=a;triangles[k++]=b;triangles[k++]=c;
            }
            Array.Resize(ref triangles,k);
        }
        internal void Relight(Color fill,float day,float work)=>CastModel.Light(cloth,fill,day,work);
        internal void Release(){
            foreach(var mesh in meshes)UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(cloth);
            UnityEngine.Object.Destroy(palette);
        }
        // The other outfits have long, embroidered outer panels. Back them
        // with a continuous opaque lining, leaving their cut and trim intact.
        void Line(string id,string side,Transform[] bones,Vector3[] vertices,BoneWeight[] weights){
            Transform Find(string name)=>Array.Find(bones,b=>b.name=="mixamorig:"+side+name);
            var upper=Find("Arm");var fore=Find("ForeArm");var hand=Find("Hand");
            float l=fore.localPosition.magnitude*1000,d=hand.localPosition.magnitude*1000;
            // In bind space several exported sleeves sit medial to the arm
            // centreline. Ease the correction out before the original cuff.
            var rig=bones[0].parent;
            var a=rig.InverseTransformPoint(upper.position);
            var e=rig.InverseTransformPoint(fore.position);
            var direction=(e-a).normalized;
            var onward=hand.localPosition.normalized;
            var offset=id switch{
                "gemini"=>new Vector3(.027f,0,-.015f),"xai"=>new Vector3(.012f,.009f,.012f),
                "kimi"=>new Vector3(.006f,0,.015f),"claude"=>new Vector3(.009f,0,-.019f),
                "glm"=>new Vector3(.002f,0,-.015f),"qwen"=>new Vector3(.006f,.006f,-.009f),
                _=>new Vector3(.011f,0,-.004f)
            };
            if(side=="Left")offset.x*=-1;
            int armIndex=Array.IndexOf(bones,upper),foreIndex=Array.IndexOf(bones,fore);
            int middle=bones.Length+(side=="Left"?0:1),clothFore=middle+2;
            for(int i=0;i<vertices.Length;i++){
                var w=weights[i];
                if(w.boneIndex0!=armIndex && w.boneIndex0!=foreIndex)continue;
                float t=Vector3.Dot(vertices[i]-a,direction);
                float fromElbow=Vector3.Dot(vertices[i]-e,onward);
                float fade=FocusMotion.Ease(t,.040f,.123f)*(1-FocusMotion.Ease(fromElbow,.025f,d*.00074f));
                vertices[i]+=fade*offset;
                // Limit the overhanging folds on the flared cuffs. An offset panel
                // should not become a long spike as the sleeve turns inside out.
                if(id=="xai"||id=="gemini"||id=="kimi"){
                    float f=FocusMotion.Ease(t,.088f,.172f);
                    var axis=fromElbow<0?direction:onward;
                    var radial=Vector3.ProjectOnPlane(vertices[i]-e,axis);
                    float limit=Mathf.Lerp(.054f,.077f,FocusMotion.Ease(fromElbow,.04f,.148f));
                    float extra=Mathf.Max(0,radial.magnitude-limit);
                    vertices[i]-=radial.normalized*(extra*.87f*f);
                }
                if(Mathf.Abs(fromElbow)<.080f && t>.102f){
                    float mix=1-FocusMotion.Ease(Mathf.Abs(fromElbow),.005f,.080f);
                    int outer=fromElbow<0?armIndex:clothFore;
                    weights[i]=mix>=.5f
                        ?new BoneWeight{boneIndex0=middle,weight0=mix,boneIndex1=outer,weight1=1-mix}
                        :new BoneWeight{boneIndex0=outer,weight0=1-mix,boneIndex1=middle,weight1=mix};
                }else if(w.boneIndex0==foreIndex && fromElbow>0){
                    float tip=FocusMotion.Ease(fromElbow,d*.00057f,d*.00087f);
                    weights[i]=tip<.5f
                        ?new BoneWeight{boneIndex0=clothFore,weight0=1-tip,boneIndex1=foreIndex,weight1=tip}
                        :new BoneWeight{boneIndex0=foreIndex,weight0=tip,boneIndex1=clothFore,weight1=1-tip};
                }
            }
            const int main=6,lower=7;
            int shoulder=(id=="openai"||id=="gemini"||id=="xai")?Skin:main;
            int end=id=="qwen"||id=="openai"?Skin:lower;
            int elbowTone=id=="kimi"?lower:main;
            var lining=Section(side+" arm lining",upper,fore.localPosition,
                (-32,1,shoulder,0),(-26,18,shoulder,0),(-15,30,shoulder,0),
                (4,34,shoulder,0),(46,33,shoulder,0),(47,34,main,0),
                (94,35,main,.5f),(l-65,35,main,.8f),(l-26,32,main,.4f),
                (l,32,elbowTone,0),(l+16,27.8f,elbowTone,0),(l+27,17,elbowTone,0),(l+32,1,elbowTone,0));
            float trim=id=="qwen"?.765f:.59f;
            var bottom=Section(side+" elbow lining",fore,hand.localPosition,
                (-31,1,lower,0),(-26,17,lower,0),(-15,27,lower,0),(0,32,lower,0),
                (40,34,lower,.6f),(d*(trim-.05f),31,lower,.4f),(d*trim,29,end,0),
                (d-32,24,end,0),(d-4,22,end,0),(d+7,17,end,0),(d+12,1,end,0));
            float width=id switch{"qwen"=>1,"kimi"=>.85f,"gemini"=>.89f,"xai"=>.90f,_=>.79f};
            float cuff=id=="glm"?1.11f:id=="kimi"?.78f:width*.88f;
            bottom.localScale=new Vector3(cuff,cuff,1);
            lining.localScale=new Vector3(width,width,1);
            var anchor=a+new Vector3(side=="Left"?.024f:-.024f,-.028f,id=="openai"?.036f:.023f);
            var fold=new GameObject(side+" sleeve fold").transform;
            fold.SetParent(upper,false);
            fold.localPosition=fore.localPosition;
            var drape=new GameObject(side+" sleeve drape").transform;
            drape.SetParent(upper,false);
            drape.localPosition=fore.localPosition;
            seams[side=="Left"?0:1]=new Seam{
                fold=fold,drape=drape,axis=onward,
                torso=Find("Shoulder").parent,upper=upper,elbow=fore,sleeve=lining,
                socket=Find("Shoulder").parent.InverseTransformPoint(rig.TransformPoint(anchor)),length=l*.001f
            };
        }
        void Fit(string side,Transform[] bones,Vector3[] v,BoneWeight[] weights,bool[] cut){
            int Index(string name)=>Array.FindIndex(bones,b=>b.name=="mixamorig:"+name);
            int upper=Index(side+"Arm"),fore=Index(side+"ForeArm"),hand=Index(side+"Hand"),spine=Index("Spine2");
            var axis=bones[hand].localPosition.normalized;
            var elbow=bones[0].parent.InverseTransformPoint(bones[fore].position);
            // Keep the actual embroidered wristband and lace. Tuck the last
            // row of cut fabric under the cuff. Unpin the bodice from the arm.
            for(int i=0;i<v.Length;i++){
                var w=weights[i];
                if(w.boneIndex0==fore){
                    float d=Vector3.Dot(v[i]-elbow,axis);
                    if(d<.045f)cut[i]=true;
                    else if(d<.085f){
                        var center=elbow+d*axis;
                        v[i]=Vector3.Lerp(center,v[i],Mathf.Lerp(.5f,1,FocusMotion.Ease(d,.055f,.085f)));
                    }
                }else if(w.boneIndex0==upper){
                    if(v[i].y>.930f && v[i].z<-.008f && Mathf.Abs(v[i].x)>.165f){
                        weights[i]=new BoneWeight{boneIndex0=spine,weight0=1};
                    }else cut[i]=true;
                }
                else if((w.boneIndex1==upper&&w.weight1>0)||(w.boneIndex2==upper&&w.weight2>0)||(w.boneIndex3==upper&&w.weight3>0))
                    weights[i]=new BoneWeight{boneIndex0=spine,weight0=1};
            }
            // Inner panel closes the opening left on the vest under the arm.
            var panel=Section(side+" side panel",bones[spine],Vector3.up,
                (0,1,Blue,0),(16,27,Blue,0),(46,42,Blue,0),(85,46,Blue,0),
                (114,41,Blue,0),(138,31,Blue,0),(149,1,Blue,0));
            var origin=new Vector3(side=="Left"?-.074f:.074f,.914f,.035f);
            panel.localPosition=bones[spine].InverseTransformPoint(bones[0].parent.TransformPoint(origin));
            panel.localRotation=Quaternion.LookRotation(new Vector3(side=="Left"?-.30f:.30f,1,0),Vector3.forward);
            panel.localScale=new Vector3(.60f,1.16f,.94f);
            float length=bones[fore].localPosition.magnitude*1000;
            // The cap ends just inside the raised band, covering the seam
            // even as the elbow moves in front of the torso.
            var shoulder=Section(side+" shoulder",bones[upper],bones[fore].localPosition,
                (-38,1,Skin,0),(-35,16,Skin,0),(-29,26,Skin,0),(-20,34,Skin,0),
                (-9,39,Skin,0),(3,40,Skin,0),(19,39,Skin,0),(36,37,Skin,0),(39,36,Skin,0));
            var sleeve=Section(side+" upper sleeve",bones[upper],bones[fore].localPosition,
                (FocusMotion.WhaleBand*1000,37,Skin,0),(37.5f,39,Ivory,0),
                (39,41,Ivory,0),(42,41,Ivory,0),(42.5f,41,Shadow,0),(44,42,Blue,0),
                (46,42,Blue,0),(46.4f,42,Trim,0),(48,42,Trim,0),(48.4f,42,Blue,0),
                (57,41,Blue,0),(59,40,Shadow,0),(63,42,Blue,.9f),(75,44,Blue,1.4f),
                (98,44,Blue,1.05f),(125,42,Blue,.75f),(159,39,Blue,.45f),
                (length-60,37,Blue,.8f),(length-51,36,Shadow,1.3f),(length-45,39,Blue,1.2f),
                (length-39,38,Blue,1.1f),(length-31,35,Shadow,1.4f),(length-25,37,Blue,1.5f),
                (length-17,36,Blue,.6f),(length,34,Blue,0),(length+9,32.8f,Blue,0),
                (length+17,29.5f,Blue,0),(length+24,24,Blue,0),(length+30,16,Blue,0),
                (length+33,8,Blue,0),(length+34,1,Blue,0));
            // Bring the crest under the ruffle. Let the exposed skin roll
            // down toward the outside of the arm, ending above the band.
            var cap=shoulder.GetComponent<MeshFilter>().sharedMesh;
            var shape=cap.vertices;
            for(int i=0;i<shape.Length;i++){
                float w=1-FocusMotion.Ease(shape[i].z,-.025f,.032f);
                shape[i].z+=.145f*shape[i].y*w;
                shape[i].y-=.002f*w;
            }
            cap.vertices=shape;
            cap.RecalculateNormals();cap.RecalculateBounds();
            // Place the top at the actual dress opening, which moves with the
            // chest. The animation shoulder pivot sits further back and lower.
            var anchor=new Vector3(side=="Left"?-.143f:.143f,1.059f,.031f);
            seams[side=="Left"?0:1]=new Seam{
                torso=bones[spine],shoulder=shoulder,upper=bones[upper],elbow=bones[fore],sleeve=sleeve,
                socket=bones[spine].InverseTransformPoint(bones[0].parent.TransformPoint(anchor)),
                length=length*.001f
            };
            Section(side+" fore sleeve",bones[fore],bones[hand].localPosition,
                (-33,1,Blue,0),(-32,8,Blue,0),(-29,16,Blue,0),(-23,24,Blue,0),
                (-16,29,Blue,0),(-9,32,Blue,0),(0,34,Blue,0),(17,35,Blue,.7f),(30,37,Blue,.9f),
                (47,38,Blue,.55f),(68,39,Blue,.75f),(77,40,Blue,.55f),(83,40,Shadow,.5f),
                (89,40,Blue,0),(99,37,Blue,0),(112,32,Blue,0),(132,1,Blue,0));
        }
        // Lengths are millimetres in bind space. The joints already carry the
        // seated scale. Generate once, with no per-frame mesh copies.
        Transform Section(string name,Transform parent,Vector3 direction,params (float z,float r,int color,float fold)[] rings)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            go.transform.localRotation=Quaternion.FromToRotation(Vector3.forward,direction.normalized);
            var p=new Vector3[Sides*rings.Length+2];var uv=new Vector2[p.Length];
            var tris=new List<int>(Sides*rings.Length*6);
            for(int row=0;row<rings.Length;row++){
                var (z,r,color,fold)=rings[row];
                for(int j=0;j<Sides;j++){
                    float a=j*(2*Mathf.PI/Sides),wave=Mathf.Sin(3*a+.02f*z)+.42f*Mathf.Sin(7*a);
                    float radius=r+wave*fold;
                    int i=row*Sides+j,n=row*Sides+(j+1)%Sides;
                    p[i]=new Vector3(radius*Mathf.Cos(a),radius*Mathf.Sin(a),z+3*fold*Mathf.Sin(2*a))*.001f;
                    uv[i]=new Vector2((color+.5f)/palette.width,.5f);
                    if(row>0){
                        tris.Add(i-Sides);tris.Add(n-Sides);tris.Add(i);
                        tris.Add(i);tris.Add(n-Sides);tris.Add(n);
                    }
                    if(row==0||row==rings.Length-1){
                        int center=p.Length-(row==0?2:1);
                        p[center]=Vector3.forward*(z*.001f);uv[center]=uv[i];
                        tris.Add(center);tris.Add(row==0?n:i);tris.Add(row==0?i:n);
                    }
                }
            }
            var mesh=new Mesh{name=name,vertices=p,uv=uv,triangles=tris.ToArray()};
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=cloth;
            meshes.Add(mesh);
            return go.transform;
        }
    }
}
