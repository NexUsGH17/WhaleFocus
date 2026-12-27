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
        public static readonly string[] Labels={"鲸鱼娘","白银龙","圣教大小姐","狐狐","月月","国风大小姐","猫猫","嚣张真祖"};
        static readonly string[] Files={"ds","gpt","claude","glm","kimi","qwen","gemini","grok"};
        public string Id {get; private set;}
        internal Vector3 LipOffset {get;private set;}
        internal Vector3 CrownOffset {get;private set;} = new Vector3(0,.202f,.035f);
        Texture2D diffuse,collar;
        Material surface,neckline;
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
            if(DesktopQuality.Level==0)mat.SetShaderPassEnabled("Always",false);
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
            mat.SetFloat("_NeutralSpeech",Id=="openai"?1:0);
            CastHair.BindColour(mat,Id);
            CastTrim.Throat.For(Id).Paint(mat);
            mat.SetFloat("_QwenHair",Id=="qwen"?1:0);
            mat.SetFloat("_WhaleHair",Id=="deepseek"?1:0);
            // Project in the same bind-space units as the iris (1.12 units/mm).
            // Measure the canthi from each iris toward the nose and the temple.
            // The arch runs along the inside of the upper lashes, not their tips.
            var (aperture,lash,surfaceDepth)=Id switch{
                //                  inner outer  top bottom      rise  tilt width flick      face depth L/R, slope and clearance (mm)
                "openai"  => (new Vector4(18.5f,24.8f,9.3f,12.9f), new Vector4(4.5f,1.6f,4.1f,1.4f),new Vector4(76,76,.298f,6.4f)),
                "claude"  => (new Vector4(19.5f,24,10.8f,13.2f),new Vector4(7.6f,3.8f,4.15f,1.8f),new Vector4(91,93,.391f,8.4f)),
                "glm"     => (new Vector4(19.9f,25.8f,11.5f,14.4f),new Vector4(7.3f,3.5f,4.55f,2.1f),new Vector4(79,80,.398f,7.3f)),
                "kimi"    => (new Vector4(21,24.7f,11.0f,14.65f),new Vector4(7.1f,2.8f,3.85f,1.6f),new Vector4(74,74,.283f,6.7f)),
                "qwen"    => (new Vector4(18.6f,25.4f,11.85f,14.3f),new Vector4(9.1f,2.6f,4.45f,1.5f),new Vector4(101,103,.344f,6.6f)),
                "gemini"  => (new Vector4(20.6f,25.4f,13.45f,16.65f),new Vector4(10.8f,2.05f,4.68f,1.7f),new Vector4(97,97,.355f,11.25f)),
                "xai"     => (new Vector4(21.5f,25.4f,11.75f,15.6f),new Vector4(8.2f,5.8f,4.6f,1.65f),new Vector4(72,77,.337f,9.55f)),
                _         => (new Vector4(21,26.8f,12.1f,15.3f),new Vector4(8.7f,1.9f,4.38f,1.25f),new Vector4(107,106,.306f,7.1f))
            };
            mat.SetVector("_LidShape",aperture);
            mat.SetVector("_LashArc",lash);
            mat.SetVector("_EyeSurface",surfaceDepth);
            void Set(Vector4 left,Vector4 right,int hue,int other=-1){
                Vector4 Tint(int v)=>new Vector4((v>>16)/255f,((v>>8)&255)/255f,(v&255)/255f,1);
                mat.SetVector("_IrisLeft",left);
                mat.SetVector("_IrisRight",right);
                mat.SetVector("_TintLeft",Tint(hue));
                mat.SetVector("_TintRight",Tint(other<0?hue:other));
            }
            switch(Id){
                case "deepseek":Set(new(103.5f,225,15.7f,17.5f),new(197.5f,225,15.6f,17.5f),0x4790b5);break;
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
            if(neckline)Light(neckline,fill,day,work);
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
            if(collar)Destroy(collar);
            if(neckline)Destroy(neckline);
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
        internal WhaleFins Fins {get;private set;}
        CompanionMotion movement;
        SkinnedMeshRenderer portrait;
        int speechShape=-1,blinkShape=-1;
        static readonly int Expression=Shader.PropertyToID("_Expression");
        Vector4 previous;
        void SyncExpression()
        {
            if(!portrait)return;
            var gaze=movement && movement.isActiveAndEnabled?movement.Gaze/6f:Vector2.zero;
            var next=new Vector4(portrait.GetBlendShapeWeight(speechShape)*.01f,
                portrait.GetBlendShapeWeight(blinkShape)*.01f,gaze.x,gaze.y);
            if(next==previous)return;
            surface.SetVector(Expression,next);
            previous=next;
        }
        void Start()=>movement=GetComponent<CompanionMotion>();
        void LateUpdate(){
            SyncExpression();
            sleeves?.Pose();
            locks?.Animate(surface,movement,transform);
            Fins?.Animate(movement);
        }
        // The chin spans head, neck and chest. A midpoint has to interpolate
        // each joint by identity even when its order changes across an edge.
        static BoneWeight MidSkin(BoneWeight a,BoneWeight b)
        {
            if(a.Equals(b))return a;
            System.Span<int> bones=stackalloc int[8]{a.boneIndex0,a.boneIndex1,a.boneIndex2,a.boneIndex3,
                b.boneIndex0,b.boneIndex1,b.boneIndex2,b.boneIndex3};
            System.Span<float> values=stackalloc float[8]{a.weight0,a.weight1,a.weight2,a.weight3,
                b.weight0,b.weight1,b.weight2,b.weight3};
            for(int j=4;j<8 && values[j]>0;j++){
                for(int i=0;i<4;i++)if(bones[i]==bones[j] && values[i]>0){
                    values[i]+=values[j];values[j]=0;break;
                }
            }
            float sum=0;
            for(int i=0;i<4;i++){
                for(int j=i+1;j<8;j++){
                    if(values[j]<values[i] || (values[j]==values[i] && bones[j]>=bones[i]))continue;
                    (values[i],values[j])=(values[j],values[i]);
                    (bones[i],bones[j])=(bones[j],bones[i]);
                }
                sum+=values[i];
            }
            if(sum<=0)return a;
            return new BoneWeight{
                boneIndex0=bones[0],weight0=values[0]/sum,boneIndex1=bones[1],weight1=values[1]/sum,
                boneIndex2=bones[2],weight2=values[2]/sum,boneIndex3=bones[3],weight3=values[3]/sum
            };
        }
        void AnimateMesh(Vector3[] pos,Vector3[] normals,Vector2[] uv,BoneWeight[] weights,int[] triangles,float[] folds,Vector3[] guide,Vector4[] regions,int skull,Transform[] bones)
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
                float minEdge=pos[i].y>1.12f?.000043f:.00009f;
                if(d.sqrMagnitude<minEdge || d.sqrMagnitude>.0036f)return -1;
                // Project the two cubic Bezier control points onto the tangent
                // planes, then evaluate the curve at its midpoint. Limit overshoot
                // on elongated triangles commonly found in ribbon tips.
                var offset=(nj*Vector3.Dot(nj,d)-ni*Vector3.Dot(ni,d))*.125f;
                if(offset.sqrMagnitude<.000000011f)return -1;
                int index=Split(i,j);
                verts[index]+=Vector3.ClampMagnitude(offset,.00185f);
                return index;
            }
            int Split(int i,int j){
                int index=verts.Count;
                verts.Add((verts[i]+verts[j])*.5f);
                ns.Add((ns[i]+ns[j]).normalized);tex.Add((tex[i]+tex[j])*.5f);
                shading.Add((shading[i]+shading[j])*.5f);
                hairMap.Add((hairMap[i]+hairMap[j])*.5f);
                bw.Add(MidSkin(bw[i],bw[j]));
                return index;
            }
            // A UV split can carry two different normals at the same edge.
            // Reuse its curved midpoint so refinement cannot open the collar.
            var throatEdges=Id=="deepseek"?
                new System.Collections.Generic.Dictionary<(Vector3,Vector3),Vector3>():null;
            int RefineFace(int i,int j){
                int index=Split(i,j);
                if(Id=="deepseek" && verts[i].y>1.146f && verts[j].y>1.146f){
                    var p=verts[index];
                    if(p.z>.002f && p.z<.081f && p.y<1.187f && Mathf.Abs(p.x)<.041f){
                        // Follow the tangent planes at the throat. Leave sharp fabric
                        // edges and the rigid spans handled by Curve untouched.
                        if(throatEdges.TryGetValue((verts[i],verts[j]),out var shared) ||
                           throatEdges.TryGetValue((verts[j],verts[i]),out shared)){
                            verts[index]=shared;
                            return index;
                        }
                        var d=verts[j]-verts[i];
                        var a=ns[i];var b=ns[j];
                        float strength=FocusMotion.Ease(Vector3.Dot(a,b),.16f,.64f);
                        var offset=(b*Vector3.Dot(b,d)-a*Vector3.Dot(a,d))*.125f;
                        verts[index]+=Vector3.ClampMagnitude(offset,.0013f)*strength;
                        throatEdges[(verts[i],verts[j])]=verts[index];
                    }
                }
                return index;
            }
            var original=triangles;
            if(DesktopQuality.Level>0)triangles=CastFace.SplitEdges(triangles,Curve);
            var jaw=new CastSculpt.Mandible(Id);
            triangles=face.Refine(triangles,Sample,RefineFace,jaw.Contains);
            if(Id=="deepseek" && DesktopQuality.Level>0)
                triangles=CastSculpt.RoundWhaleLocks(verts,triangles,Split);
            if(Id=="xai")for(int i=0;i<verts.Count;i++)
                verts[i]+=Vector3.up*face.EyeLevel(Sample(i));
            locks.AddWisps(verts,ns,tex,bw,shading,hairMap,ref triangles);
            int seam=triangles.Length;
            if(Id=="deepseek")collar=CastSculpt.WhaleCollar(verts,tex,triangles,diffuse,Split,out seam);
            var speech=new Vector3[verts.Count];
            face.RestLips(original,verts.Count,Sample,(i,x,y,z)=>{
                var closed=new Vector3(x,y,z);
                speech[i]=verts[i]-closed;
                verts[i]=closed;
            });
            var contour=jaw.Fit(verts,ns,bw,skull);
            if(Id=="deepseek")CastSculpt.ShapeWhaleJaw(verts,ns,bw,skull);
            CastTrim.Throat.For(Id).Bind(Id,bones,skull,verts,ns,bw,hairMap);
            CastTrim.UnderFringe(Id,verts,ns);
            if(Id=="xai")CastTrim.BindTwinTails(verts,bw,skull,bones);
            CastTrim.FitLace(Id,verts,bw,bones,geometry.bindposes);
            var sleevePrint=Id=="claude"?verts.ToArray():null;
            if(sleevePrint!=null)CastTrim.CentreLacedSleeves(verts,bw,bones,geometry.bindposes);
            geometry.SetVertices(verts);geometry.SetUVs(0,tex);
            geometry.subMeshCount=collar?2:1;
            geometry.SetTriangles(triangles,0,seam,0);
            if(collar)geometry.SetTriangles(triangles,seam,triangles.Length-seam,1);
            Fins?.Skin(verts,bw);
            geometry.boneWeights=bw.ToArray();
            var zones=new System.Collections.Generic.List<Vector4>(verts.Count);
            // Preserve the original texture projection for the iris and lips.
            var projection=sleevePrint??verts.ToArray();
            // Values above one in the second mask lane identify sleeves.
            // This keeps embroidery off adjacent hair and the back skirts.
            var sleeveBones=Array.ConvertAll(bones,t=>t.name.EndsWith("Arm",StringComparison.Ordinal)
                || t.name.Contains("sleeve fold") || t.name.Contains("sleeve drape"));
            float rest=Id switch {"deepseek"=>2.5f,"glm"=>1.45f,"qwen"=>1.35f,"gemini"=>1.1f,"openai"=>.8f,"kimi"=>.95f,"xai"=>1.25f,_=>.68f};
            var blink=new Vector3[verts.Count];var smile=new Vector3[verts.Count];
            var gaze=new Vector3[verts.Count];
            var down=new Vector3[verts.Count];
            var browArc=new Vector3[verts.Count];var cheekRise=new Vector3[verts.Count];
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
                face.Reaction(sample,out browArc[i].y,out cheekRise[i].y);
                float ease=face.RestLid(sample,0,rest);
                blink[i].y+=face.RestLid(sample,lid,rest)-ease;
                verts[i]+=Vector3.up*(ease+face.BalanceEyes(sample));
                float skin=face.FaceWeight(sample);
                float hair=(1-skin)*Mathf.Max(FocusMotion.Ease(p.y,1.16f,1.36f),
                    FocusMotion.Ease(-p.z,.09f,.17f)*FocusMotion.Ease(p.y,.64f,1.06f));
                float fold=shading[i]*(1-skin);
                if(Id=="deepseek" && p.y>1.135f && p.y<1.186f && p.z>.006f && p.z<.079f){
                    // Round the small band of throat between collar and skull
                    // without lighting the white fabric like the face.
                    float Ease(float v,float lo,float hi)=>FocusMotion.Ease(v,lo,hi);
                    float rim=1.137f+Mathf.Max(0,.056f-p.z)*.24f;
                    float throat=(1-Ease(Mathf.Abs(p.x),.026f,.039f))*Ease(p.y,rim+.002f,rim+.011f)
                        *(1-Ease(p.y,1.167f,1.186f))*Ease(p.z,.006f,.017f)*(1-Ease(p.z,.060f,.079f));
                    if(throat>0){
                        float below=1-Ease(p.y,1.154f,1.172f);
                        var axis=new Vector3(p.x,-.0035f,p.z-.026f).normalized;
                        ns[i]=Vector3.Lerp(ns[i],axis,throat*below*.56f).normalized;
                        skin=Mathf.Max(skin,throat*.42f);
                        fold*=1-.62f*throat;
                    }
                }
                skin=Mathf.Max(skin,contour[i]);
                bool patch=Id=="glm" && Mathf.Abs(p.x)>.132f
                    && Mathf.Abs(p.x)<.299f && Mathf.Abs(p.y-1)<.093f && Mathf.Abs(p.z-.017f)<.093f;
                bool cloth=Id!="gemini" && (sleeveBones[bw[i].boneIndex0] || patch) && p.y<1.146f;
                bool lining=(Id=="qwen" || Id=="kimi") && p.z>-.136f && p.z<.192f &&
                    Mathf.Abs(p.x)<.395f && p.y>.345f && p.y<.975f && hairMap[i].x<.23f;
                zones.Add(new Vector4(skin,cloth?2:lining?3:contour[i]>0?-contour[i]:hair,shift/.00225f,fold));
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
            if(Id=="gemini")CastTrim.CombGemini(verts,ns);
            geometry.SetNormals(ns);
            geometry.SetUVs(1,zones);
            if(Id=="gemini")geometry.SetUVs(2,CastTrim.CatProjection(projection,tex));
            else geometry.SetUVs(2,projection);
            geometry.SetVertices(verts);
            geometry.SetUVs(3,hairMap);
            if(smirk!=null)geometry.AddBlendShapeFrame("CastSmirk",100,smirk,null,null);
            geometry.AddBlendShapeFrame("CastSpeech",100,speech,null,null);
            geometry.AddBlendShapeFrame("EA_blink",100,blink,null,null);
            geometry.AddBlendShapeFrame("EA_brow_happy",100,browArc,null,null);
            geometry.AddBlendShapeFrame("EA_happy_eye",100,cheekRise,null,null);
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
                // Read absolute bind coordinates first. Changing pivots here keeps
                // the resting mesh, mouth, headwear and child joints in place.
                if(sit && animate && (name=="Head"||name=="Neck")){
                    var pivot=CastTrim.Throat.For(Id).Pivot(name=="Head");
                    if(name=="Head")CrownOffset+=joint-pivot;
                    joint=pivot;
                }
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
            Vector4[] field=null;
            if(seated){
                CastTrim.FitCollar(Id,bones,pos,weights);
                int skull=Array.FindIndex(bones,t=>t.name=="mixamorig:Head");
                locks=new CastHair(Id,skull>=0?bones[skull]:null);
                var regions=field=locks.Map(pos,uv,weights,bones,diffuse,triangles);
                var folds=SmoothSurface(pos,normals,triangles,weights,out var guide);
                CastSculpt.Polish(pos,normals,guide,triangles,weights,folds,new CastFace(Id));
                if(Id=="deepseek")CastSculpt.ShapeWhaleLocks(pos);
                if(Id=="gemini")CastTrim.SeatStars(pos,normals,guide);
                // FitHands has already partitioned both sleeves on all eight meshes.
                int left=Array.FindIndex(bones,b=>b.name=="mixamorig:LeftUpLeg");
                int right=Array.FindIndex(bones,b=>b.name=="mixamorig:RightUpLeg");
                bool Thigh(int j)=>j==left||j==right;
                for(int i=0;i<count;i++){
                    var b=weights[i];
                    float leg=(Thigh(b.boneIndex0)?b.weight0:0)+(Thigh(b.boneIndex1)?b.weight1:0)
                        +(Thigh(b.boneIndex2)?b.weight2:0)+(Thigh(b.boneIndex3)?b.weight3:0);
                    if(Id=="gemini")pos[i].z=FocusMotion.Drape(pos[i].x,pos[i].y,pos[i].z,leg);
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
                if(Id=="gemini")CastTrim.GatherSides(pos,weights,bones,ref triangles);
                if(Id!="gemini")CastWardrobe.Seat(Id,bones,pos,normals,weights,regions,uv,diffuse,ref triangles);
                sleeves.BindFolds(ref bones,ref bind);
                locks.Bind(ref bones,ref bind,pos,weights,regions);
                if(skull>=0 && WhaleFins.Available(Id))Fins=new WhaleFins(Id,skull,ref bones,ref bind);
                geometry.bindposes=bind;
                AnimateMesh(pos,normals,uv,weights,triangles,folds,guide,regions,skull,bones);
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
            if(collar){
                neckline=new Material(surface){name="Whale collar",mainTexture=collar};
                neckline.SetShaderPassEnabled("Always",false);
                skin.sharedMaterials=new[]{surface,neckline};
            }
            skin.localBounds=new Bounds(new Vector3(0,.3f,0),new Vector3(2.6f,2.6f,2.6f));
            skin.quality=SkinQuality.Bone4;skin.updateWhenOffscreen=true;
            if(seated && surface.HasProperty("_IrisLeft"))
                trim=new CastTrim(pos,weights,triangles,Id=="gemini").Build(Id,rig,bones,bind,surface,uv,normals,diffuse,field,Fins);
            if(seated)diffuse.Apply(false,true);
            if(sit)foreach(var bone in bones){
                if(bone.name.EndsWith("UpLeg"))bone.localRotation=Quaternion.Euler(-89,0,0);
                else if(bone.name.EndsWith("Leg"))bone.localRotation=Quaternion.Euler(89,0,0);
            }
            rig.localRotation=Quaternion.Euler(0,-90,0);
        }
    }
}
