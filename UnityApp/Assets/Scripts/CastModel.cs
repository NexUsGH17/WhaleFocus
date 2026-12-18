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
        static readonly int Day=Shader.PropertyToID("_Day");
        static readonly int Desk=Shader.PropertyToID("_Desk");
        internal static Material Portrait(string name,Texture2D paint,float gloss){
            var shader=Resources.Load<Shader>("CastPortrait");
            if(!shader || !shader.isSupported)shader=Shader.Find("Standard")??Shader.Find("Unlit/Texture");
            if(!shader)throw new InvalidOperationException("No character shader");
            var mat=new Material(shader){name=name,mainTexture=paint};
            if(mat.HasProperty("_Glossiness")){
                mat.SetFloat("_Glossiness",gloss);
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap",paint);
            }
            return mat;
        }
        internal static void Light(Material material,Color fill,float day,float desk){
            if(!material || !material.HasProperty(Emission))return;
            material.SetColor(Emission,fill);
            if(material.HasProperty(Day)){
                material.SetFloat(Day,day);
                material.SetFloat(Desk,desk);
            }
        }
        // Ellipses in the same bind projection as CastFace. Keep these
        // independent of the wider lid contours and of the two eye colours.
        void FitEyes(Material mat)
        {
            if(!mat.HasProperty("_IrisLeft"))return;
            var lips=new CastFace(Id).LipLine;
            mat.SetVector("_LipLine",new Vector4(lips.x,lips.y,lips.radius,lips.curve));
            mat.SetFloat("_QwenHair",Id=="qwen"?1:0);
            mat.SetFloat("_WhaleHair",Id=="deepseek"?1:0);
            void Set(Vector4 left,Vector4 right,int hue,int other=-1){
                Vector4 Tint(int v)=>new Vector4((v>>16)/255f,((v>>8)&255)/255f,(v&255)/255f,1);
                mat.SetVector("_IrisLeft",left);
                mat.SetVector("_IrisRight",right);
                mat.SetVector("_TintLeft",Tint(hue));
                mat.SetVector("_TintRight",Tint(other<0?hue:other));
            }
            switch(Id){
                case "deepseek":Set(new(103.5f,225,15.7f,17.5f),new(197.5f,225,15.6f,17.5f),0x269de4);break;
                case "kimi":Set(new(110.4f,210.6f,14.7f,15.8f),new(201.3f,209.5f,14.6f,16),0x918add);break;
                case "claude":Set(new(104.8f,180.5f,12.5f,14),new(188.2f,179.2f,12.5f,14),0xe4783c);break;
                case "glm":Set(new(96.8f,208.6f,13.8f,15.8f),new(187.5f,207.3f,14,15.8f),0x918eb9);break;
                case "openai":Set(new(108.2f,232.7f,13.8f,13),new(188.2f,231.5f,13.8f,13),0x979bde);break;
                case "qwen":Set(new(105.5f,201.6f,14.4f,16.8f),new(190.4f,200.5f,14.4f,16.8f),0x777eda);break;
                case "gemini":Set(new(108.6f,227.4f,15.1f,16.1f),new(206.4f,225.6f,15.1f,16.1f),0xe24594,0xf0923c);break;
                case "xai":Set(new(99.6f,276.4f,14.9f,17.1f),new(193.6f,276.4f,14.9f,17.1f),0x26aadb);break;
            }
        }
        float daylight,monitor;
        internal void Relight(float sun,float wet,float work,float dt)
        {
            if(!lit||!surface)return;
            var p=StudyLight.Portrait(sun,wet,work,Id=="openai"||Id=="kimi");
            Color target=new Color(p.r,p.g,p.b);
            if(Id=="kimi")target+=new Color(.071f,.054f,.049f,0);
            float day=FocusMotion.Ease(sun,0,.90f)*(1-.22f*wet);
            if(initialized && ((Vector4)(target-fill)).sqrMagnitude<1e-8f &&
               Mathf.Abs(daylight-day)<.001f && Mathf.Abs(monitor-work)<.001f)return;
            daylight=day;
            monitor=work;
            fill=initialized?Color.Lerp(fill,target,1-Mathf.Exp(-3f*dt)):target;
            initialized=true;
            Light(surface,fill,day,work);
            if(hands)hands.Relight(fill,day,work);
            sleeves?.Relight(fill,day,work);
        }
        Mesh geometry,trim;
        void OnDestroy()
        {
            sleeves?.Release();
            if(surface)Destroy(surface);
            if(geometry)Destroy(geometry);
            if(trim)Destroy(trim);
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
        CastHair locks;
        CompanionMotion movement;
        SkinnedMeshRenderer portrait;
        int speechShape=-1,blinkShape=-1;
        static readonly int Expression=Shader.PropertyToID("_Expression");
        Vector4 previous;
        void SyncExpression()
        {
            if(!portrait)return;
            var next=new Vector4(portrait.GetBlendShapeWeight(speechShape)*.01f,
                portrait.GetBlendShapeWeight(blinkShape)*.01f,0,0);
            if(next==previous)return;
            surface.SetVector(Expression,next);
            previous=next;
        }
        void Start()=>movement=GetComponent<CompanionMotion>();
        void LateUpdate(){
            SyncExpression();
            sleeves?.Pose();
            locks?.Animate(surface,movement,transform);
        }
        void AnimateMesh(Vector3[] pos,Vector3[] normals,Vector2[] uv,BoneWeight[] weights,int[] triangles,float[] folds,Vector3[] guide,Vector4[] regions)
        {
            var face=new CastFace(Id);
            var verts=new System.Collections.Generic.List<Vector3>(pos);
            var ns=new System.Collections.Generic.List<Vector3>(normals);
            var tex=new System.Collections.Generic.List<Vector2>(uv);
            var bw=new System.Collections.Generic.List<BoneWeight>(weights);
            CastFace.Sample Sample(int i){
                var p=verts[i];return new CastFace.Sample(p.x,p.y,p.z);
            }
            // Reconstruct curved spans on the rigid parts of the scan. A UV cut
            // can duplicate an edge. Use the same geometric normal on both sides,
            // and keep split normals and all articulated boundaries untouched.
            var shading=new System.Collections.Generic.List<float>(folds);
            var hairMap=new System.Collections.Generic.List<Vector4>(regions);
            int Curve(int i,int j){
                var wi=weights[i];var wj=weights[j];
                if(wi.weight0<.99999f || wj.weight0<.99999f || wi.boneIndex0!=wj.boneIndex0)return -1;
                var ni=guide[i];var nj=guide[j];
                float facing=Vector3.Dot(ni,nj);
                if(facing<.56f || facing>.998f)return -1;
                var d=pos[j]-pos[i];
                if(d.sqrMagnitude<.00010f || d.sqrMagnitude>.0036f)return -1;
                // Project the two cubic Bezier control points onto the tangent
                // planes, then evaluate the curve at its midpoint. Limit overshoot
                // on elongated triangles commonly found in ribbon tips.
                var offset=(nj*Vector3.Dot(nj,d)-ni*Vector3.Dot(ni,d))*.125f;
                if(offset.sqrMagnitude<.000000030f)return -1;
                int index=Split(i,j);
                verts[index]+=Vector3.ClampMagnitude(offset,.00185f);
                return index;
            }
            int Split(int i,int j){
                verts.Add((verts[i]+verts[j])*.5f);
                ns.Add((ns[i]+ns[j]).normalized);tex.Add((tex[i]+tex[j])*.5f);
                shading.Add((shading[i]+shading[j])*.5f);
                hairMap.Add((hairMap[i]+hairMap[j])*.5f);
                // Only subdivide rigid spans. Keep the existing facial binding.
                bw.Add(bw[i].weight0>=bw[j].weight0?bw[i]:bw[j]);
                return verts.Count-1;
            }
            var original=triangles;
            if(DesktopQuality.Level>0)triangles=CastFace.SplitEdges(triangles,Curve);
            triangles=face.Refine(triangles,Sample,Split);
            if(Id=="xai")for(int i=0;i<verts.Count;i++)
                verts[i]+=Vector3.up*face.EyeLevel(Sample(i));
            locks.AddWisps(verts,ns,tex,bw,shading,hairMap,ref triangles);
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
            var zones=new System.Collections.Generic.List<Vector4>(verts.Count);
            var blink=new Vector3[verts.Count];var smile=new Vector3[verts.Count];
            var gaze=new Vector3[verts.Count];
            var down=new Vector3[verts.Count];
            var tips=Id=="deepseek"?new Vector3[verts.Count]:null;
            var smirk=Id=="kimi"?new Vector3[verts.Count]:null;
            for(int i=0;i<verts.Count;i++){
                if(hairMap[i].w<0){zones.Add(Vector4.zero);continue;}
                face.Evaluate(Sample(i),out float lid,out float lip,out float shift);
                speech[i].y+=face.SpeechLift(Sample(i));
                if(smirk!=null){
                    float asym=FocusMotion.Ease(verts[i].x,-.005f,.009f);
                    smirk[i]=new Vector3(.55f*lip*asym,lip*(2.05f*asym-.26f),0);
                }
                blink[i].y=lid;smile[i].y=lip;gaze[i].x=shift;
                var p=verts[i];
                down[i].y=-.59f*shift;
                var sample=Sample(i);
                float skin=face.FaceWeight(sample);
                float hair=(1-skin)*Mathf.Max(FocusMotion.Ease(p.y,1.16f,1.36f),
                    FocusMotion.Ease(-p.z,.09f,.17f)*FocusMotion.Ease(p.y,.64f,1.06f));
                float fold=shading[i]*(1-skin);
                zones.Add(new Vector4(skin,hair,shift/.00225f,fold));
                // Keep gaze, speech and eyelid vertices independent of nearby hair.
                var region=hairMap[i];
                region.y*=1-skin;
                region.z*=(1-skin)*(1-Mathf.Clamp01(shift/.00225f));
                hairMap[i]=region;
                if(tips!=null){
                    float tail=FocusMotion.Ease(-p.x,.405f,.64f)*(1-FocusMotion.Ease(p.y,.78f,1f));
                    tips[i].y+=tail*.064f;tips[i].z+=tail*.034f;
                }
            }
            geometry.SetUVs(1,zones);
            geometry.SetUVs(2,verts);
            geometry.SetUVs(3,hairMap);
            if(smirk!=null)geometry.AddBlendShapeFrame("CastSmirk",100,smirk,null,null);
            geometry.AddBlendShapeFrame("CastSpeech",100,speech,null,null);
            geometry.AddBlendShapeFrame("EA_blink",100,blink,null,null);
            geometry.AddBlendShapeFrame("OD_corner_up",100,smile,null,null);
            geometry.AddBlendShapeFrame("CastLook",100,gaze,null,null);
            geometry.AddBlendShapeFrame("CastLookDown",100,down,null,null);
            if(tips!=null)geometry.AddBlendShapeFrame("CastEnds",100,tips,null,null);
        }
        // Average only short, smooth spans. Use a shared displacement for UV
        // duplicates, without welding the separate sleeve weights or texture seams.
        static float[] SmoothSurface(Vector3[] pos,Vector3[] normals,int[] triangles,BoneWeight[] weights,out Vector3[] guide)
        {
            int count=pos.Length;
            var first=new System.Collections.Generic.Dictionary<Vector3,int>(count);
            var group=new int[count];
            var split=new bool[count];
            guide=new Vector3[count];
            for(int i=0;i<count;i++){
                if(!first.TryGetValue(pos[i],out int j))first.Add(pos[i],j=i);
                else if(Vector3.Dot(normals[i],normals[j])<.86f ||
                        weights[i].boneIndex0!=weights[j].boneIndex0 ||
                        weights[i].weight0<.99999f || weights[j].weight0<.99999f)split[j]=true;
                group[i]=j;
            }
            var delta=new Vector3[count];
            var light=new Vector3[count];
            var total=new float[count];
            var bend=new float[count];
            void Edge(int i,int j){
                int a=group[i],b=group[j];
                if(a==b)return;
                var d=pos[j]-pos[i];
                float length=d.magnitude;
                if(length<.0001f || length>.045f)return;
                float weight=Mathf.Clamp01((Vector3.Dot(normals[i],normals[j])-.64f)/.30f)/length;
                if(weight==0)return;
                total[a]+=weight;total[b]+=weight;
                delta[a]+=weight*d;delta[b]-=weight*d;
                // Curvature is signed. Only concave spans catch ambient shadow.
                float crease=weight*Vector3.Dot(normals[i]-normals[j],d)/length;
                bend[a]+=crease;bend[b]+=crease;
                light[a]+=weight*normals[j];light[b]+=weight*normals[i];
            }
            for(int k=0;k<triangles.Length;k+=3){
                int a=triangles[k],b=triangles[k+1],c=triangles[k+2];
                Edge(a,b);Edge(b,c);Edge(c,a);
            }
            for(int i=0;i<count;i++){
                int j=group[i];
                if(total[j]<=0)continue;
                bend[i]=i==j?FocusMotion.Ease(bend[j]/total[j],.022f,.27f):bend[j];
                if(split[j])continue;
                var p=pos[i];
                // Leave hands, the seated skirt, and painted facial landmarks in place.
                if(p.y<.82f || (p.y>1.08f && p.y<1.36f && Mathf.Abs(p.x)<.107f && p.z>.025f))continue;
                if(j==i){
                    var n=normals[i];
                    float amount=Vector3.Dot(n,delta[j])/total[j];
                    // Small isolated dents tolerate a stronger correction than
                    // carved grooves. Bound displacement in metres, not UV space.
                    float smooth=1-FocusMotion.Ease(bend[j],.30f,.90f);
                    delta[j]=n*Mathf.Clamp((.30f+.39f*smooth)*amount,-.00165f,.00165f);
                    light[j]=Vector3.Lerp(n,light[j].normalized,.38f+.21f*smooth).normalized;
                }
                pos[i]+=delta[j];
                normals[i]=light[j];
                if(p.y>.865f)guide[i]=light[j];
            }
            return bend;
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
            bool seated=animate && sit && Application.isPlaying;
            if(!diffuse.LoadImage(r.ReadBytes(length),!seated))throw new InvalidDataException("Invalid base color");
            diffuse.filterMode=FilterMode.Trilinear;diffuse.anisoLevel=4;
            if(DesktopQuality.Level>0)diffuse.mipMapBias=DesktopQuality.Level==2?-.45f:-.32f;
            geometry=new Mesh{name=Id,indexFormat=IndexFormat.UInt32};
            if(seated){
                CastTrim.FitCollar(Id,bones,pos,weights);
                locks=new CastHair(Id,Array.Find(bones,t=>t.name=="mixamorig:Head"));
                var regions=locks.Map(pos,uv,weights,bones,diffuse,triangles);
                diffuse.Apply(false,true);
                var folds=SmoothSurface(pos,normals,triangles,weights,out var guide);
                // FitHands has already partitioned both sleeves on all eight meshes.
                int left=Array.FindIndex(bones,b=>b.name=="mixamorig:LeftUpLeg");
                int right=Array.FindIndex(bones,b=>b.name=="mixamorig:RightUpLeg");
                bool Thigh(int j)=>j==left||j==right;
                for(int i=0;i<count;i++){
                    var b=weights[i];
                    float leg=(Thigh(b.boneIndex0)?b.weight0:0)+(Thigh(b.boneIndex1)?b.weight1:0)
                        +(Thigh(b.boneIndex2)?b.weight2:0)+(Thigh(b.boneIndex3)?b.weight3:0);
                    pos[i].z=FocusMotion.Drape(pos[i].x,pos[i].y,pos[i].z,leg);
                    // Long locks rest against the cushion instead of hanging
                    // through the seat. Leave the neck, skirt front and arms free.
                    if (pos[i].z<-.105f && (Id=="kimi" || Id=="gemini" || Id=="glm" || Id=="claude" || Id=="xai")){
                        var v=pos[i];
                        float back=-v.z-.105f;
                        float fold=FocusMotion.Ease(v.y,.14f,.40f)*(1-FocusMotion.Ease(v.y,1.02f,1.25f));
                        float pull=fold*back*back/(back+.152f);
                        v.z+=pull;
                        v.x+=Mathf.Clamp(v.x*5,-1,1)*pull*.23f;
                        pos[i]=v;
                    }
                }
                hands=gameObject.AddComponent<CastHands>();
                hands.Build(Id,rig,bones,pos,weights,ref triangles);
                sleeves=new SleeveFit(Id,bones,pos,weights,ref triangles);
                sleeves.BindFolds(ref bones,ref bind);
                locks.Bind(ref bones,ref bind,pos,weights,regions);
                geometry.bindposes=bind;
                AnimateMesh(pos,normals,uv,weights,triangles,folds,guide,regions);
            }else{
                geometry.bindposes=bind;
                geometry.vertices=pos;geometry.normals=normals;geometry.uv=uv;geometry.triangles=triangles;
                geometry.boneWeights=weights;
            }
            geometry.RecalculateBounds();
            surface=Portrait("Cast "+Id,diffuse,.105f);
            FitEyes(surface);
            if(surface.HasProperty("_Sculpt"))surface.SetFloat("_Sculpt",1f);
            lit=surface.HasProperty(Emission);
            Relight(0,0,0,0);
            var skin=rig.gameObject.AddComponent<SkinnedMeshRenderer>();
            if(seated && surface.HasProperty(Expression)){
                speechShape=geometry.GetBlendShapeIndex("CastSpeech");
                blinkShape=geometry.GetBlendShapeIndex("EA_blink");
                if(speechShape>=0 && blinkShape>=0)portrait=skin;
            }
            skin.sharedMesh=geometry;skin.sharedMaterial=surface;skin.bones=bones;skin.rootBone=bones[0];
            skin.localBounds=new Bounds(new Vector3(0,.3f,0),new Vector3(2.6f,2.6f,2.6f));
            skin.quality=SkinQuality.Bone4;skin.updateWhenOffscreen=true;
            if(seated && surface.HasProperty("_IrisLeft"))
                trim=new CastTrim(pos,weights,triangles).Build(Id,rig,bones,bind,surface);
            if(sit)foreach(var bone in bones){
                if(bone.name.EndsWith("UpLeg"))bone.localRotation=Quaternion.Euler(-89,0,0);
                else if(bone.name.EndsWith("Leg"))bone.localRotation=Quaternion.Euler(89,0,0);
            }
            rig.localRotation=Quaternion.Euler(0,-90,0);
        }
    }
}
