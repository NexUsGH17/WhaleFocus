using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace WhaleFocus
{
    [DefaultExecutionOrder(10025)]
    public sealed class CastModel : MonoBehaviour
    {
        public static readonly string[] Ids={"deepseek","openai","claude","glm","kimi","qwen","gemini","xai"};
        public static readonly string[] Labels={"鲸鱼娘","白银龙","Claude","GLM","Kimi","千问","Gemini","Grok"};
        static readonly string[] Files={"ds","gpt","claude","glm","kimi","qwen","gemini","grok"};
        public string Id {get; private set;}
        internal Vector3 LipOffset {get;private set;}
        Texture2D diffuse;
        Material surface;
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        Color fill;
        bool lit,initialized;
        internal void Relight(float sun,float wet,float work,float dt)
        {
            if(!lit||!surface)return;
            var p=StudyLight.Portrait(sun,wet,work,Id=="openai"||Id=="kimi");
            Color target=new Color(p.r,p.g,p.b);
            if(initialized && ((Vector4)(target-fill)).sqrMagnitude<1e-8f)return;
            fill=initialized?Color.Lerp(fill,target,1-Mathf.Exp(-3f*dt)):target;
            initialized=true;
            surface.SetColor(Emission,fill);
            if(hands)hands.Relight(fill);
            sleeves?.Relight(fill);
        }
        Mesh geometry;
        void OnDestroy()
        {
            sleeves?.Release();
            if(surface)Destroy(surface);
            if(geometry)Destroy(geometry);
            if(diffuse)Destroy(diffuse);
        }
        public static GameObject Spawn(string id,Transform parent,bool sit=true,bool animate=true)
        {
            int ix=Array.IndexOf(Ids,id);if(ix<0)ix=0;
            var go=new GameObject("Cast_"+Ids[ix]);
            try
            {
                go.transform.SetParent(parent,false);
                go.transform.position=SceneFactory.CharacterSpot;
                var owner=go.AddComponent<CastModel>();owner.Id=Ids[ix];
                using(var input=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"Cast",Files[ix]+".bytes"))))
                    owner.Read(input,sit,animate);
                // Scale around the cushion so the seated contact stays fixed.
                if(sit){
                    go.transform.localScale=Vector3.one*FocusMotion.SeatedScale;
                    go.transform.position+=Vector3.up*FocusMotion.SeatLift;
                }
                foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=SceneFactory.CharacterLayer;
                return go;
            }
            catch{go.SetActive(false);Destroy(go);throw;}
        }
        CastHands hands;
        SleeveFit sleeves;
        void LateUpdate()=>sleeves?.Pose();
        void AnimateMesh(Vector3[] pos,Vector3[] normals,Vector2[] uv,BoneWeight[] weights,int[] triangles)
        {
            var face=new CastFace(Id);
            var verts=new System.Collections.Generic.List<Vector3>(pos);
            var ns=new System.Collections.Generic.List<Vector3>(normals);
            var tex=new System.Collections.Generic.List<Vector2>(uv);
            var bw=new System.Collections.Generic.List<BoneWeight>(weights);
            CastFace.Sample Sample(int i){
                var p=verts[i];return new CastFace.Sample(p.x,p.y,p.z);
            }
            int Split(int i,int j){
                verts.Add((verts[i]+verts[j])*.5f);
                ns.Add((ns[i]+ns[j]).normalized);tex.Add((tex[i]+tex[j])*.5f);
                // Face refinement is rigidly attached to the head.
                bw.Add(bw[i].weight0>=bw[j].weight0?bw[i]:bw[j]);
                return verts.Count-1;
            }
            var original=triangles;
            triangles=face.Refine(triangles,Sample,Split);
            var speech=new Vector3[verts.Count];
            face.RestLips(original,verts.Count,Sample,(i,x,y,z)=>{
                var closed=new Vector3(x,y,z);
                speech[i]=verts[i]-closed;
                verts[i]=closed;
            });
            if(Id=="deepseek")for(int i=0;i<verts.Count;i++)
                verts[i]+=Vector3.up*face.JawLift(Sample(i));
            geometry.SetVertices(verts);geometry.SetNormals(ns);geometry.SetUVs(0,tex);
            geometry.triangles=triangles;geometry.boneWeights=bw.ToArray();
            var blink=new Vector3[verts.Count];var smile=new Vector3[verts.Count];
            var gaze=new Vector3[verts.Count];var tips=new Vector3[verts.Count];
            var sway=new Vector3[verts.Count];
            var smirk=Id=="kimi"?new Vector3[verts.Count]:null;
            for(int i=0;i<verts.Count;i++){
                face.Evaluate(Sample(i),out float lid,out float lip,out float shift);
                speech[i].y+=face.SpeechLift(Sample(i));
                if(smirk!=null){
                    float asym=FocusMotion.Ease(verts[i].x,-.005f,.009f);
                    smirk[i]=new Vector3(.55f*lip*asym,lip*(2.05f*asym-.26f),0);
                }
                blink[i].y=lid;smile[i].y=lip;gaze[i].x=shift;
                var p=verts[i];
                float back=FocusMotion.Ease(-p.z,.055f,.16f);
                float fall=1-FocusMotion.Ease(p.y,.62f,1.22f);
                float lockWeight=back*fall*FocusMotion.Ease(p.y,.31f,.6f);
                sway[i].x=.027f*lockWeight;
                tips[i].x=.017f*lockWeight*fall;
                if(Id=="deepseek"){
                    float tail=FocusMotion.Ease(-p.x,.405f,.64f)*(1-FocusMotion.Ease(p.y,.78f,1f));
                    tips[i].y+=tail*.064f;tips[i].z+=tail*.034f;
                }
            }
            if(smirk!=null)geometry.AddBlendShapeFrame("CastSmirk",100,smirk,null,null);
            geometry.AddBlendShapeFrame("CastSpeech",100,speech,null,null);
            geometry.AddBlendShapeFrame("EA_blink",100,blink,null,null);
            geometry.AddBlendShapeFrame("OD_corner_up",100,smile,null,null);
            geometry.AddBlendShapeFrame("CastLook",100,gaze,null,null);
            geometry.AddBlendShapeFrame("CastHair",100,sway,null,null);
            geometry.AddBlendShapeFrame("CastEnds",100,tips,null,null);
        }
        static Vector3 Vec(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        void Read(BinaryReader r,bool sit,bool animate)
        {
            if(r.ReadInt32()!=0x57464331)throw new InvalidDataException();
            int joints=r.ReadInt32();if(joints<10||joints>128)throw new InvalidDataException();
            var rig=new GameObject("Rig").transform;rig.SetParent(transform,false);
            var bones=new Transform[joints];var bind=new Matrix4x4[joints];
            for(int i=0;i<joints;i++){
                var name=r.ReadString();int parent=r.ReadInt32();
                var bone=bones[i]=new GameObject("mixamorig:"+name).transform;
                bone.SetParent(parent<0?rig:bones[parent],false);
                var joint=Vec(r);
                bone.position=rig.TransformPoint(joint);
                if(name=="Head"){
                    var lip=new CastFace(Id).LipPoint;
                    LipOffset=new Vector3(lip.x,lip.y,lip.z)-joint;
                }
                bind[i]=bone.worldToLocalMatrix*rig.localToWorldMatrix;
            }
            int count=r.ReadInt32();if(count<3||count>300000)throw new InvalidDataException();
            var pos=new Vector3[count];var normals=new Vector3[count];var uv=new Vector2[count];var weights=new BoneWeight[count];
            for(int i=0;i<count;i++){
                pos[i]=Vec(r);normals[i]=Vec(r);uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                weights[i]=new BoneWeight{boneIndex0=r.ReadByte(),weight0=r.ReadSingle(),
                    boneIndex1=r.ReadByte(),weight1=r.ReadSingle(),boneIndex2=r.ReadByte(),weight2=r.ReadSingle(),
                    boneIndex3=r.ReadByte(),weight3=r.ReadSingle()};
            }
            int n=r.ReadInt32();if(n!=240000)throw new InvalidDataException();
            var triangles=new int[n];for(int i=0;i<n;i++)triangles[i]=r.ReadInt32();
            int length=r.ReadInt32();if(length<1||length>64000000||length!=r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException();
            diffuse=new Texture2D(2,2,TextureFormat.RGBA32,true,false);
            if(!diffuse.LoadImage(r.ReadBytes(length),true))throw new InvalidDataException("Invalid base color");
            diffuse.filterMode=FilterMode.Trilinear;diffuse.anisoLevel=4;
            geometry=new Mesh{name=Id,indexFormat=IndexFormat.UInt32};
            geometry.bindposes=bind;
            if(animate && sit && Application.isPlaying){
                // FitHands has already partitioned both sleeves on all eight meshes.
                int left=Array.FindIndex(bones,b=>b.name=="mixamorig:LeftUpLeg");
                int right=Array.FindIndex(bones,b=>b.name=="mixamorig:RightUpLeg");
                bool Thigh(int j)=>j==left||j==right;
                for(int i=0;i<count;i++){
                    var b=weights[i];
                    float leg=(Thigh(b.boneIndex0)?b.weight0:0)+(Thigh(b.boneIndex1)?b.weight1:0)
                        +(Thigh(b.boneIndex2)?b.weight2:0)+(Thigh(b.boneIndex3)?b.weight3:0);
                    pos[i].z=FocusMotion.Drape(pos[i].x,pos[i].y,pos[i].z,leg);
                }
                hands=gameObject.AddComponent<CastHands>();
                hands.Build(Id,rig,bones,pos,weights,ref triangles);
                sleeves=new SleeveFit(Id,bones,pos,weights,ref triangles);
                AnimateMesh(pos,normals,uv,weights,triangles);
            }else{
                geometry.vertices=pos;geometry.normals=normals;geometry.uv=uv;geometry.triangles=triangles;
                geometry.boneWeights=weights;
            }
            geometry.RecalculateBounds();
            var shader=Shader.Find("Standard")??Shader.Find("Unlit/Texture");
            if(!shader)throw new InvalidOperationException("No body shader");
            surface=new Material(shader){name="Cast "+Id,mainTexture=diffuse};
            if(surface.HasProperty("_Glossiness")){
                surface.SetFloat("_Glossiness",.105f);surface.SetFloat("_Metallic",0);
                surface.EnableKeyword("_EMISSION");surface.SetTexture("_EmissionMap",diffuse);
                lit=true;Relight(0,0,0,0);
            }
            var skin=rig.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=geometry;skin.sharedMaterial=surface;skin.bones=bones;skin.rootBone=bones[0];
            skin.localBounds=new Bounds(new Vector3(0,.3f,0),new Vector3(2.6f,2.6f,2.6f));
            skin.quality=SkinQuality.Bone4;skin.updateWhenOffscreen=true;
            if(sit)foreach(var bone in bones){
                if(bone.name.EndsWith("UpLeg"))bone.localRotation=Quaternion.Euler(-89,0,0);
                else if(bone.name.EndsWith("Leg"))bone.localRotation=Quaternion.Euler(89,0,0);
            }
            rig.localRotation=Quaternion.Euler(0,-90,0);
        }
    }
}
