using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // The whale's source mesh joins the top of the sleeve to the bodice and
    // a lock of hair. Those triangles cannot span the armpit on a raised arm.
    internal sealed partial class SleeveFit
    {
        readonly List<Mesh> meshes=new List<Mesh>(6);
        readonly Texture2D palette;
        readonly Material cloth;
        readonly Seam[] seams=new Seam[2];
        // One continuous elbow surface from the upper sleeve into the cuff.
        // The two end rings follow the actual upper and forearm directions.
        // Transport the section through the bend without adding wrist roll.
        sealed class ElbowCurve
        {
            readonly Mesh mesh;
            readonly Transform upper,elbow,wrist,top;
            readonly Vector3[] vertices;
            readonly bool bare;
            const int Rows=25;
            readonly Vector2[] circle=new Vector2[Sides];
            public ElbowCurve(SleeveFit owner,Transform fore,Transform hand,Transform section,bool bare){
                upper=fore.parent;elbow=fore;wrist=hand;top=section;this.bare=bare;
                var go=new GameObject(fore.name+" bend");
                go.transform.SetParent(upper,false);
                vertices=new Vector3[Rows*Sides];
                var uv=new Vector2[vertices.Length];
                var triangles=new List<int>((Rows-1)*Sides*6);
                for(int j=0;j<Sides;j++){
                    float a=j*(2*Mathf.PI/Sides);
                    circle[j]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                }
                for(int i=0;i<Rows;i++){
                    for(int j=0;j<Sides;j++){
                        int k=i*Sides+j,l=i*Sides+(j+1)%Sides;
                        uv[k]=new Vector2(((bare?Skin:Blue)+.5f)/owner.palette.width,.5f);
                        if(i==0)continue;
                        triangles.Add(k-Sides);triangles.Add(l-Sides);triangles.Add(k);
                        triangles.Add(k);triangles.Add(l-Sides);triangles.Add(l);
                    }
                }
                mesh=new Mesh{name=go.name};
                mesh.MarkDynamic();
                mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles.ToArray();
                mesh.bounds=new Bounds(fore.localPosition,Vector3.one*.52f);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial=owner.cloth;
                owner.meshes.Add(mesh);
                Fit();
            }
            // The forearm is widest just below the elbow. Taper towards
            // the wrist before the silver cuff begins, even in a deep bend.
            static float DragonRadius(float d){
                return .0325f-.0056f*FocusMotion.Ease(d,-.087f,.002f)
                    +.0028f*FocusMotion.Ease(d,-.012f,.036f)
                    -.0059f*FocusMotion.Ease(d,.031f,.113f);
            }
            public void Fit(){
                Vector3 e=elbow.localPosition;
                Vector3 end=upper.InverseTransformPoint(wrist.position);
                Vector3 a=(e-top.localPosition).normalized,b=(end-e).normalized;
                Vector3 side=Vector3.Cross(a,b);
                if(side.sqrMagnitude<.000001f)side=Vector3.Cross(a,Mathf.Abs(a.z)<.9f?Vector3.forward:Vector3.up);
                side.Normalize();
                float reach=Mathf.Lerp(.038f,.078f,FocusMotion.Ease(Vector3.Angle(a,b),24,98));
                for(int i=0;i<Rows;i++){
                    float d= -.118f+i*.010f;
                    // The first four rings hide under the gold upper band,
                    // even when the shoulder slides forward during typing.
                    if(!bare && i<4)d=Mathf.Lerp(.107f*top.localScale.z-(e-top.localPosition).magnitude,-.078f,i*.25f);
                    float f=Mathf.Clamp01(.5f+.5f*d/reach);
                    Vector3 centre=e+a*Mathf.Min(0,d+reach)+b*Mathf.Max(0,d-reach)
                        +reach*(b*(f*f)-a*((1-f)*(1-f)));
                    Vector3 along=Vector3.Lerp(a,b,f).normalized;
                    Vector3 normal=Vector3.Cross(along,side);
                    float baseRadius=bare?
                        DragonRadius(d):
                        .036f-.003f*Mathf.Sin(3.14f*f)+.0019f*FocusMotion.Ease(d,.02f,.069f);
                    float under=bare?FocusMotion.Ease(d,-.118f,-.081f)*(1-FocusMotion.Ease(d,.098f,.122f))
                        :1-FocusMotion.Ease(d,.079f,.122f);
                    float radius=baseRadius*under;
                    for(int j=0;j<Sides;j++){
                        Vector2 q=circle[j];
                        float crease=bare?0:Mathf.Max(0,-q.y)*Mathf.Sin(184*d+q.x*1.65f)*.00125f*
                            (1-FocusMotion.Ease(Mathf.Abs(d),.006f,.049f));
                        vertices[i*Sides+j]=centre+(q.x*side+q.y*normal)*(radius+crease);
                    }
                }
                mesh.vertices=vertices;
                mesh.RecalculateNormals();
            }
        }

        struct Seam
        {
            public Transform torso,upper,elbow,sleeve,fold,drape,shoulder;
            public Transform panel;
            public float panelRoot;
            public Vector3 axis;
            public Vector3 socket;
            public float length;
            public bool followChest;
            public ElbowCurve curve;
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
                    sleeve.localRotation=followChest
                        ?Quaternion.LookRotation(delta,upper.InverseTransformDirection(torso.forward))
                        :Quaternion.FromToRotation(Vector3.forward,delta.normalized);
                    scale=reach/length;
                }
                if(panel){
                    panel.localPosition=Vector3.Lerp(origin,elbow.localPosition,panelRoot);
                    panel.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(torso.forward,Vector3.up),Vector3.up);
                }
                sleeve.localPosition=origin;
                sleeve.localScale=new Vector3(sleeve.localScale.x,sleeve.localScale.y,scale);
                curve?.Fit();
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
                "kimi"=>white,_=>outer
            };
            Color32[] shades={
                new Color32(32,36,80,255),new Color32(23,27,65,255),new Color32(41,46,92,255),
                new Color32(209,175,135,255),new Color32(227,220,224,255),new Color32(235,216,211,255),outer,inner
            };
            if(id=="gemini"){
                Array.Resize(ref shades,10);
                shades[6]=new Color32(42,34,102,255);
                shades[7]=new Color32(109,76,180,255);
                shades[8]=new Color32(185,132,221,255);
                shades[9]=new Color32(173,157,208,255);
            }
            if(id=="openai"){
                Array.Resize(ref shades,9);
                shades[8]=new Color32(162,162,199,255);
            }
            palette=new Texture2D(shades.Length,1,TextureFormat.RGBA32,false){name="Sleeve colours",wrapMode=TextureWrapMode.Clamp};
            palette.SetPixels32(shades);palette.Apply(false,true);
            cloth=CastModel.Portrait("Sleeves",palette,.11f);
            if(id=="gemini"){
                CatSleeves(bones,weights,ref triangles);
                return;
            }
            if(id=="openai"){
                DragonArms(bones,vertices,weights,ref triangles);
                return;
            }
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
        // In this scan the right armband and most of one sleeve were weighted
        // to Spine2. Remove the fused shell by rest position as well as joint.
        void DragonArms(Transform[] bones,Vector3[] vertices,BoneWeight[] weights,ref int[] triangles){
            var limb=Array.ConvertAll(bones,b=>b.name.EndsWith("Arm",StringComparison.Ordinal)
                || b.name.EndsWith("Hand",StringComparison.Ordinal));
            var cut=new bool[vertices.Length];
            for(int i=0;i<vertices.Length;i++){
                var p=vertices[i]*1000;
                float x=Mathf.Abs(p.x);
                float inner=111+Mathf.Max(0,923-p.y)*.14f;
                float outside=202+Mathf.Max(0,1000-p.y)*.48f;
                bool stray=p.y<1025 && p.y>723 && x>inner && x<outside
                    && p.z> -42 && p.z<119;
                cut[i]=limb[weights[i].boneIndex0]||stray;
            }
            int write=0;
            for(int j=0;j<triangles.Length;j+=3){
                int l=triangles[j],m=triangles[j+1],r=triangles[j+2];
                if(cut[l]||cut[m]||cut[r])continue;
                triangles[write++]=l;triangles[write++]=m;triangles[write++]=r;
            }
            Array.Resize(ref triangles,write);
            foreach(string side in new[]{"Left","Right"}){
                Transform Joint(string name)=>Array.Find(bones,t=>t.name=="mixamorig:"+side+name);
                var upper=Joint("Arm");var elbow=Joint("ForeArm");var wrist=Joint("Hand");
                var anchor=CastTrim.SilverSocket(side=="Left")*.001f;
                var local=upper.InverseTransformPoint(bones[0].parent.TransformPoint(anchor));
                var delta=elbow.localPosition-local;
                float length=delta.magnitude*1000;
                var arm=Section(side+" dragon arm",upper,delta,
                    (-31,1,Skin,0),(-25,19,Skin,0),(-16,29,Skin,0),(-4,35,Skin,0),
                    (14,37,Skin,0),(40,36.5f,Skin,0),(64,34,Skin,0),(95,33,Skin,0),
                    (length-103,33,Skin,0),(length-78,32,Skin,0),(length-66,29,Skin,0),(length-56,1,Skin,0));
                arm.localPosition=local;
                Transform Pivot(string suffix){
                    var node=new GameObject(side+suffix).transform;
                    node.SetParent(upper,false);node.localPosition=elbow.localPosition;
                    return node;
                }
                seams[side=="Left"?0:1]=new Seam{
                    upper=upper,elbow=elbow,sleeve=arm,torso=upper,socket=local,length=delta.magnitude,
                    fold=Pivot(" sleeve fold"),drape=Pivot(" sleeve drape"),axis=wrist.localPosition.normalized,
                    panel=ReturnPanel("openai",upper,side),panelRoot=.395f,
                    curve=new ElbowCurve(this,elbow,wrist,arm,true)
                };
            }
        }

        // Back the embroidered outer panels with a soft lining.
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
                "xai"=>new Vector3(.012f,.009f,.012f),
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
                if(id=="xai"||id=="kimi"||id=="qwen"){
                    float f=FocusMotion.Ease(t,.088f,.172f);
                    var axis=fromElbow<0?direction:onward;
                    var radial=Vector3.ProjectOnPlane(vertices[i]-e,axis);
                    float limit=Mathf.Lerp(.054f,.077f,FocusMotion.Ease(fromElbow,.04f,.148f));
                    if(id=="qwen")limit=Mathf.Lerp(.057f,.032f,FocusMotion.Ease(fromElbow,d*.00048f,d*.00089f));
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
            int shoulder=id=="xai"?Skin:main;
            int end=id=="qwen"?Skin:lower;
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
            // The outer cloth already models the shoulder. Keep a small core only
            // inside the joint where the scan opens when the elbow flexes.
            var (width,cuff)=id switch{
                "qwen"=>(.37f,.43f), "kimi"=>(.33f,.48f), "xai"=>(.29f,.44f),
                "glm"=>(.57f,.62f), _=>(.53f,.54f)
            };
            if(id=="qwen"){
                Section(side+" ivory undersleeve",fore,hand.localPosition,
                    (d-42,19,Ivory,0),(d-30,28,Ivory,.42f),(d-20,30,Ivory,.55f),
                    (d-19,30,Trim,.55f),(d-17,30,Trim,.55f),(d-16,30,Ivory,.55f),
                    (d-7,31,Ivory,.74f),(d-5,28,Ivory,.64f),(d-4,18,Ivory,0));
            }
            bottom.localScale=new Vector3(cuff,cuff,1);
            lining.localScale=new Vector3(width,width,1);
            // These three closed sleeves already have continuous shoulders.
            // Even a slim core would emerge through the outer embroidery.
            if(id=="xai"||id=="kimi"||id=="qwen")lining.GetComponent<MeshRenderer>().enabled=false;
            var anchor=a+new Vector3(side=="Left"?.024f:-.024f,-.028f,.023f);
            var fold=new GameObject(side+" sleeve fold").transform;
            fold.SetParent(upper,false);
            fold.localPosition=fore.localPosition;
            var drape=new GameObject(side+" sleeve drape").transform;
            drape.SetParent(upper,false);
            drape.localPosition=fore.localPosition;
            seams[side=="Left"?0:1]=new Seam{
                fold=fold,drape=drape,axis=onward,
                panel=id=="qwen"?ReturnPanel(id,upper,side):null,
                panelRoot=.33f,
                torso=Find("Shoulder").parent,upper=upper,elbow=fore,sleeve=lining,
                socket=Find("Shoulder").parent.InverseTransformPoint(rig.TransformPoint(anchor)),length=l*.001f
            };
        }
        void Fit(string side,Transform[] bones,Vector3[] v,BoneWeight[] weights,bool[] cut){
            int Index(string name)=>Array.FindIndex(bones,b=>b.name=="mixamorig:"+name);
            int upper=Index(side+"Arm"),fore=Index(side+"ForeArm"),hand=Index(side+"Hand"),spine=Index("Spine2");
            // Both the lower sleeve and its star cuff now follow the arm.
            for(int i=0;i<v.Length;i++){
                var w=weights[i];
                if(w.boneIndex0==fore || w.boneIndex0==hand)cut[i]=true;
                else if(w.boneIndex0==upper){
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
                (53,43,Blue,0),(56,42,Shadow,0),(59,46,Blue,.85f),(65,50,Blue,1.3f),
                (76,53,Blue,1.6f),(87,52,Blue,1.8f),(97,48,Blue,1.65f),
                (104,42,Blue,1.15f),(108,39,Shadow,.55f),(112,38,Blue,.3f),
                (114,38,Trim,.25f),(115,38,Trim,.25f),(117,38,Shadow,.3f),
                (118,38,Shadow,.22f),(119,35,Blue,.1f),(120,1,Blue,0));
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
            seams[side=="Left"?0:1].curve=new ElbowCurve(this,bones[fore],bones[hand],sleeve,false);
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
