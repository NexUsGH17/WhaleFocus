using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // The scans have a single skin and texture, including hair, sleeves, face
    // and ornaments. Derive the moving regions once, before posing the arms.
    internal sealed class CastHair
    {
        readonly string id;
        readonly float end,root;
        readonly HairMotion motion;
        readonly Transform head;
        bool sampled;
        float lastTime;
        static readonly int Left=Shader.PropertyToID("_LockLeft");
        static readonly int Right=Shader.PropertyToID("_LockRight");
        static readonly int Front=Shader.PropertyToID("_LockFront");

        internal CastHair(string id,Transform head)
        {
            this.id=id;this.head=head;motion=new HairMotion(id);
            (end,root)=id switch{
                "xai"=>(.60f,1.23f),"deepseek"=>(.70f,1.24f),
                "qwen"=>(.66f,1.24f),"claude"=>(.45f,1.25f),
                "glm"=>(.479f,1.25f),"gemini"=>(.53f,1.26f),
                "kimi"=>(.63f,1.25f),_=>(.812f,1.25f)
            };
        }

        static float Ease(float v,float a,float b)=>FocusMotion.Ease(v,a,b);
        float Pigment(Color c)
        {
            // Colour is only a secondary check within the geometric envelopes.
            float blue=Ease(c.b-c.r,.025f,.133f);
            float pale=Ease(c.b,.42f,.75f)*(1-Ease(c.r-c.b,.035f,.14f));
            return id switch {
                "xai"=>Ease(c.r,.44f,.80f)*Ease(c.g,.28f,.55f)*Ease(c.r-c.b,.045f,.175f),
                "deepseek"=>blue,
                "glm"=>Mathf.Max(1-Ease(c.r,.24f,.53f),blue),
                "qwen"=>blue,
                "gemini"=>Ease(c.b-c.g,.085f,.29f)*Ease(c.b,.35f,.70f),
                "claude"=>Ease(c.r-c.b,.18f,.43f)*Ease(c.r,.41f,.86f),
                _=>pale
            };
        }

        Vector4 Regions(Vector3 p,Color c)
        {
            float x=Mathf.Abs(p.x),y=p.y,z=p.z;
            float tone=Pigment(c);
            float length=Mathf.Clamp01((root-y)/(root-end));
            float outer=Ease(x,.085f,.175f);
            float back=Ease(-z,.036f,.122f);
            float panel=Ease(y,end-.060f,end+.020f);
            float loose=Ease(-z,.042f,.105f)*outer;
            float rear=Mathf.Max(back*Ease(-z,.078f,.145f),loose);
            if(id=="xai"){
                // Keep the central cape, dark bat wings and ribbon knots still.
                rear=Ease(x,.122f,.193f)*Ease(-z,.008f,.068f)*Ease(y,.49f,.59f);
            }else if(id=="gemini"){
                rear=Mathf.Max(rear,outer*Ease(-z,.002f,.089f))*Ease(x,.033f,.115f);
            }else if(id=="openai"){
                rear*=(1-Ease(x,.237f,.326f))*Ease(y,.787f,.844f);
            }else if(id=="glm"){
                // The tail is nearly black. Blue ends cross its upper edge.
                rear*=Mathf.Max(Ease(y,.525f,.635f),Ease(c.b-c.r,.052f,.148f));
            }else if(id=="deepseek"){
                // The dark blue tail has its own motion and crosses behind the hair.
                rear*=Ease(y,.665f,.766f)*(1-Ease(x,.354f,.413f));
            }
            rear*=panel*Ease(length,.005f,.20f)*(.12f+.88f*tone);
            if(id=="xai"||id=="gemini")rear*=tone;

            // The braid and the two small curls draped over the shoulders can
            // slide a little, but should never take the neckline along with them.
            float gap=id=="qwen"?.035f:.047f;
            float ends=id switch{
                "qwen"=>.948f,"xai"=>.917f,"claude" or "glm"=>.935f,_=>1.036f
            };
            float front=Ease(z,.046f,.098f)*Ease(x,gap,gap+.033f)*
                (1-Ease(x,.145f,.208f))*Ease(y,ends-.045f,ends+.020f)*
                (1-Ease(y,1.120f,1.253f))*tone;
            if(id=="openai"||id=="kimi")front*=Ease(z,.094f,.152f)*.78f;
            if(id=="qwen")front*=Ease(-p.x,.029f,.072f)+(p.x>0?Ease(y,1.017f,1.103f):0);
            if(id=="claude"||id=="glm")front*=Ease(x,.064f,.101f);
            float fringe=Ease(y,1.099f,1.162f)*(1-Ease(y,1.246f,1.351f))*
                (1-Ease(x,.112f,.159f))*Ease(z,.071f,.120f)*tone;
            return new Vector4(rear,front,fringe,length);
        }

        internal Vector4[] Map(Vector3[] pos,Vector2[] uv,BoneWeight[] weights,Transform[] bones,
            Texture2D paint,int[] triangles)
        {
            var free=new bool[bones.Length];
            for(int i=0;i<free.Length;i++){
                string name=bones[i].name;
                free[i]=name.EndsWith(":Head")||name.Contains(":Spine")||name.EndsWith(":Hips");
            }
            int n=pos.Length;
            var index=new Dictionary<Vector3,int>(n);
            var group=new int[n];var amount=new int[n];
            var mask=new Vector4[n];
            for(int i=0;i<n;i++){
                var p=pos[i];
                // FitHands can split a fused sleeve from a lock at exactly the
                // same point. Never weld the two moving surfaces back together.
                if(!free[weights[i].boneIndex0]){group[i]=i;amount[i]=1;continue;}
                if(!index.TryGetValue(p,out int j))index.Add(p,j=i);
                group[i]=j;
                amount[j]++;
                if(p.y<end-.08f||p.y>1.36f)continue;
                var c=paint.GetPixelBilinear(uv[i].x,uv[i].y,2);
                mask[j]+=Regions(p,c);
            }
            // Shared positions must still meet after wind, even at texture cuts.
            for(int i=0;i<n;i++)if(i==group[i])mask[i]/=amount[i];
            var sum=new Vector4[n];var count=new int[n];
            void Touch(int a,int b){
                a=group[a];b=group[b];
                sum[a]+=mask[b];sum[b]+=mask[a];
                count[a]++;count[b]++;
            }
            for(int k=0;k<triangles.Length;k+=3){
                int a=triangles[k],b=triangles[k+1],c=triangles[k+2];
                Touch(a,b);Touch(b,c);Touch(c,a);
            }
            for(int i=0;i<n;i++){
                int j=group[i];
                if(i!=j){mask[i]=mask[j];continue;}
                if(count[i]==0||!free[weights[i].boneIndex0])continue;
                var v=Vector4.Lerp(mask[i],sum[i]/count[i],.42f);
                v.w=mask[i].w;
                mask[i]=v;
            }
            return mask;
        }

        static Vector4 Direction(HairMotion.Lock l)=>new(l.root.angle,l.mid.angle,l.tip.angle,l.depth.angle);
        internal void Animate(Material material,CompanionMotion actor,Transform body)
        {
            if(!head||!material||!actor||!actor.isActiveAndEnabled){
                if(sampled){
                    motion.Reset();sampled=false;
                    if(material){
                        material.SetVector(Left,Vector4.zero);material.SetVector(Right,Vector4.zero);
                        material.SetVector(Front,Vector4.zero);
                    }
                }
                return;
            }
            float t=actor.MotionTime;
            float dt=sampled?t-lastTime:1f/60;
            sampled=true;lastTime=t;
            if(dt<=0)return;
            var v=head.forward;
            float yaw=Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
            float tilt=Mathf.Asin(Mathf.Clamp(head.right.y,-1,1))*Mathf.Rad2Deg;
            float nod=Mathf.Asin(Mathf.Clamp(v.y,-1,1))*Mathf.Rad2Deg;
            motion.Step(dt,yaw,nod,tilt,body.eulerAngles.y,actor.Rest.brush*actor.Rest.sweep,actor.app?actor.app.ArmBlend:0);
            material.SetVector(Left,Direction(motion.left));
            material.SetVector(Right,Direction(motion.right));
            material.SetVector(Front,new Vector4(motion.frontLeft.angle,motion.frontRight.angle,
                motion.bangs.angle,motion.frontLift.angle));
        }
    }
}
