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
            public Transform torso,upper,elbow,sleeve;
            public Vector3 socket;
            public float length;
            public void Fit(){
                Vector3 origin=upper.InverseTransformPoint(torso.TransformPoint(socket));
                var delta=elbow.localPosition-origin;
                sleeve.localPosition=origin;
                sleeve.localRotation=Quaternion.FromToRotation(Vector3.forward,delta.normalized);
                sleeve.localScale=new Vector3(sleeve.localScale.x,sleeve.localScale.y,delta.magnitude/length);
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
                "gemini"=>new Color32(37,27,85,255),_=>outer
            };
            Color32[] shades={
                new Color32(32,36,80,255),new Color32(23,27,65,255),new Color32(41,46,92,255),
                new Color32(209,175,135,255),new Color32(227,220,224,255),new Color32(235,216,211,255),outer,inner
            };
            palette=new Texture2D(shades.Length,1,TextureFormat.RGBA32,false){name="Sleeve colours",wrapMode=TextureWrapMode.Clamp};
            palette.SetPixels32(shades);palette.Apply(false,true);
            cloth=new Material(Shader.Find("Standard")??Shader.Find("Unlit/Texture")){name="Sleeves",mainTexture=palette};
            if(cloth.HasProperty("_Glossiness")){
                cloth.SetFloat("_Glossiness",.11f);
                cloth.EnableKeyword("_EMISSION");cloth.SetTexture("_EmissionMap",palette);
            }
            if(id!="deepseek"){
                Line(id,"Left",bones,vertices,weights);Line(id,"Right",bones,vertices,weights);
                return;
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
        internal void Relight(Color fill)=>cloth.SetColor("_EmissionColor",fill);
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
                "gemini"=>new Vector3(.027f,0,-.015f),"xai"=>new Vector3(.034f,0,.018f),
                "kimi"=>new Vector3(.015f,0,-.009f),"claude"=>new Vector3(.009f,0,-.019f),
                "glm"=>new Vector3(.002f,0,-.015f),"qwen"=>new Vector3(0,0,-.012f),
                _=>new Vector3(.011f,0,-.004f)
            };
            if(side=="Left")offset.x*=-1;
            int armIndex=Array.IndexOf(bones,upper),foreIndex=Array.IndexOf(bones,fore);
            for(int i=0;i<vertices.Length;i++){
                var w=weights[i];
                if(w.boneIndex0!=armIndex && w.boneIndex0!=foreIndex)continue;
                float t=Vector3.Dot(vertices[i]-a,direction);
                float fromElbow=Vector3.Dot(vertices[i]-e,onward);
                float fade=FocusMotion.Ease(t,.040f,.123f)*(1-FocusMotion.Ease(fromElbow,.025f,d*.00074f));
                vertices[i]+=fade*offset;
            }
            const int main=6,lower=7;
            int shoulder=(id=="openai"||id=="gemini"||id=="xai")?Skin:main;
            int end=id=="qwen"||id=="openai"?Skin:lower;
            var lining=Section(side+" arm lining",upper,fore.localPosition,
                (-32,1,shoulder,0),(-26,18,shoulder,0),(-15,30,shoulder,0),
                (4,34,shoulder,0),(46,33,shoulder,0),(47,34,main,0),
                (94,35,main,.5f),(l-65,35,main,.8f),(l-26,32,main,.4f),
                (l,32,main,0),(l+16,27.8f,main,0),(l+27,17,main,0),(l+32,1,main,0));
            var bottom=Section(side+" elbow lining",fore,hand.localPosition,
                (-31,1,lower,0),(-26,17,lower,0),(-15,27,lower,0),(0,32,lower,0),
                (40,34,lower,.6f),(d*.54f,31,lower,.4f),(d*.59f,29,end,0),
                (d-32,24,end,0),(d-4,22,end,0),(d+7,17,end,0),(d+12,1,end,0));
            float width=id switch{"qwen"=>1,"kimi"=>.92f,"gemini"=>.89f,"xai"=>.90f,_=>.79f};
            float cuff=id=="glm"?1.11f:id=="kimi"?1.06f:width*.88f;
            bottom.localScale=new Vector3(cuff,cuff,1);
            lining.localScale=new Vector3(width,width,1);
            var anchor=a+new Vector3(side=="Left"?.024f:-.024f,-.028f,id=="openai"?.036f:.023f);
            seams[side=="Left"?0:1]=new Seam{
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
            // Both rounded ends share the exact same pivot, retaining their
            // thickness at full flexion regardless of the forearm roll.
            var sleeve=Section(side+" upper sleeve",bones[upper],bones[fore].localPosition,
                (-39,1,Skin,0),(-34,19,Skin,0),(-26,30,Skin,0),(-13,37,Skin,0),(2,40,Skin,0),
                (19,39,Skin,0),(36,37,Skin,0),(37,37,Skin,0),(37.5f,39,Ivory,0),
                (39,41,Ivory,0),(42,41,Ivory,0),(42.5f,41,Shadow,0),(44,42,Blue,0),
                (46,42,Blue,0),(46.4f,42,Trim,0),(48,42,Trim,0),(48.4f,42,Blue,0),
                (57,41,Blue,0),(59,40,Shadow,0),(63,42,Blue,.9f),(75,44,Blue,1.4f),
                (98,44,Blue,1.05f),(125,42,Blue,.75f),(159,39,Blue,.45f),
                (length-60,37,Blue,.8f),(length-51,36,Shadow,1.3f),(length-45,39,Blue,1.2f),
                (length-39,38,Blue,1.1f),(length-31,35,Shadow,1.4f),(length-25,37,Blue,1.5f),
                (length-17,36,Blue,.6f),(length,34,Blue,0),(length+9,32.8f,Blue,0),
                (length+17,29.5f,Blue,0),(length+24,24,Blue,0),(length+30,16,Blue,0),
                (length+33,8,Blue,0),(length+34,1,Blue,0));
            // Place the top at the actual dress opening, which moves with the
            // chest. The animation shoulder pivot sits further back and lower.
            var anchor=new Vector3(side=="Left"?-.142f:.142f,1.064f,.032f);
            seams[side=="Left"?0:1]=new Seam{
                torso=bones[spine],upper=bones[upper],elbow=bones[fore],sleeve=sleeve,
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
