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
        static readonly int Loose=Shader.PropertyToID("_LooseHair");
        static readonly int Bangs=Shader.PropertyToID("_Bangs");

        // Same colour scale for scanned hair, animated wisps and shaped locks.
        // The fourth components are the two heights of the colour transition,
        // in metres in the unposed mesh. The dye stays put on a head turn.
        internal static void BindColour(Material mat,string actor)
        {
            (int root,int ends,float start,float finish,int style)=actor switch{
                "openai"=>(0xf1f2ff,0xd5dcfa,1.28f,.87f,1),
                "kimi"=>(0xeee9fb,0xc4c7f2,1.26f,.78f,2),
                "claude"=>(0xe47236,0xe88844,1.27f,.72f,3),
                "glm"=>(0x141728,0x273054,1.20f,.71f,4),
                "qwen"=>(0x6485df,0x668be8,1.26f,.80f,5),
                "gemini"=>(0x7974d7,0xd281e7,1.20f,.85f,6),
                "xai"=>(0xf5dabe,0xffe6c2,1.22f,.86f,7),
                "deepseek"=>(0x223d83,0x326fb0,1.23f,.84f,8),
                _=>(0,0,1f,0f,0)
            };
            Vector4 Dye(int c,float h)=>new Vector4((c>>16)/255f,((c>>8)&255)/255f,(c&255)/255f,h);
            mat.SetVector("_HairRoot",Dye(root,start));
            mat.SetVector("_HairEnds",Dye(ends,finish));
            mat.SetFloat("_HairStyle",style);
        }

        internal CastHair(string id,Transform head)
        {
            this.id=id;this.head=head;motion=new HairMotion(id);
            leftPath=Path(id,true);
            rightPath=id=="qwen"?Path(id,false):leftPath;
            centre=id=="glm"?6:id=="kimi"?-10:0;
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

        // Cross sections through the hanging locks in the unposed scan (mm).
        // The two pale cuts need geometry more than pigment: both dresses are
        // white. GLM and Kimi are off centre. Qwen has a braid on one side only.
        internal readonly struct Section
        {
            public readonly float y,x,z,rx,rz;
            public Section(float y,float x,float z,float rx=24,float rz=22){
                this.y=y;this.x=x;this.z=z;this.rx=rx;this.rz=rz;
            }
        }
        internal static Section[] Path(string id,bool braid)=>id switch{
            "deepseek"=>new Section[]{new(1210,79,57,30,41),new(1150,74,72,32,27),
                new(1120,66,89,29,29),new(1092,78,105,29,24),new(1060,71,114,30,18)},
            "openai"=>new Section[]{new(1210,70,31,23,27),new(1150,61,49,21,22),
                new(1120,56,65,20,19),new(1090,70,87,19,16),new(1050,92,108,19,16)},
            "claude"=>new Section[]{new(1210,69,38),new(1150,74,64),new(1090,89,89),
                new(1030,108,106,27,23),new(944,132,115,34,27),new(890,119,120,39,38),new(834,84,108,45,34)},
            "glm"=>new Section[]{new(1210,76,58,24,32),new(1145,75,82,19,24),
                new(1090,79,104,20,24),new(1030,88,135,27,27),new(959,99,157,29,32),
                new(896,94,157,28,25),new(852,75,147,26,19)},
            "xai"=>new Section[]{new(1170,83,22,20,19),new(1110,82,21,24,19),
                new(1060,65,43,22,20),new(1030,78,69,30,17),new(1003,103,82,23,23),
                new(962,115,108,24,26),new(911,104,116,21,19)},
            "gemini"=>new Section[]{new(1200,76,20,28,37),new(1130,73,28,24,42),
                new(1080,80,74,27,34),new(1018,99,112,28,30),new(958,116,106,24,32),
                new(894,103,94,22,24),new(862,85,93,22,26)},
            "kimi"=>new Section[]{new(1200,79,22,24,31),new(1150,77,41,23,26),
                new(1120,78,58,22,25),new(1090,85,83,19,19),new(1055,104,104,22,21),
                new(1000,112,116,39,21),new(964,101,115,35,20),new(932,84,114,25,18)},
            "qwen" when braid=>new Section[]{new(1210,83,26,34,38),new(1150,81,57,33,29),
                new(1090,76,99,31,28),new(1030,77,126,30,28),new(970,75,130,27,26),
                new(936,79,130,23,22)},
            "qwen"=>new Section[]{new(1210,78,20,20,25),new(1160,79,52,20,20),
                new(1115,83,89,18,16),new(1080,79,110,24,16),new(1054,65,113,24,14)},
            _=>throw new System.ArgumentException("Unknown hair style")
        };
        readonly Section[] leftPath,rightPath;
        readonly float centre;

        float Strand(Vector3 p,Color c)
        {
            float x=p.x*1000-centre,y=p.y*1000,z=p.z*1000;
            var path=x<0?leftPath:rightPath;
            if(y>path[0].y || y<path[path.Length-1].y-9 || z<0 || Mathf.Abs(x)<34)return 0;
            int k=1;
            while(k<path.Length-1 && y<path[k].y)k++;
            var a=path[k-1];var b=path[k];
            float t=Mathf.InverseLerp(a.y,b.y,y);
            float dx=(Mathf.Abs(x)-Mathf.Lerp(a.x,b.x,t))/Mathf.Lerp(a.rx,b.rx,t);
            float dz=(z-Mathf.Lerp(a.z,b.z,t))/Mathf.Lerp(a.rz,b.rz,t);
            float d=dx*dx+dz*dz;
            if(d>1.96f)return 0;
            float dye=Pigment(c);
            if(id=="deepseek")dye*=Ease(c.g,.17f,.33f);
            if(id=="qwen")dye=Mathf.Max(dye,Mathf.Clamp01((1-c.a)*2));
            if(id=="xai")dye*=Ease(c.g,.26f,.47f)*Ease(z,11,29);
            if(id=="glm")dye*=(1-Ease(c.r,.30f,.52f))*Ease(Mathf.Abs(x),57,73);
            if(id=="claude")dye*=Ease(y,839,882);
            if(id=="kimi"||id=="openai"){
                float near=1-Ease(d,.62f,1.20f);
                dye=Mathf.Max(near,(1-Ease(c.r-c.b,.015f,.085f))*Ease(c.b,.52f,.71f));
            }
            return (1-Ease(d,.94f,1.96f))*dye;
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

            float front=Strand(p,c);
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
                free[i]=name.EndsWith(":Head")||name.Contains(":Spine")||name.EndsWith(":Hips")||name.EndsWith(":Neck");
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
                v.y=Ease(v.y,.21f,.78f);
                v.w=mask[i].w;
                mask[i]=v;
            }
            // Limit the weight gradient along connected edges. A lock that
            // passes in front of a lapel can still move independently.
            var reach=new float[n];
            for(int i=0;i<n;i++)reach[i]=Ease(mask[i].y,.13f,.51f);
            var edges=new List<int>();
            for(int k=0;k<triangles.Length;k+=3){
                int a=group[triangles[k]],b=group[triangles[k+1]],c=group[triangles[k+2]];
                if(reach[a]+reach[b]+reach[c]<=0)continue;
                edges.Add(a);edges.Add(b);edges.Add(c);
            }
            void Relax(int a,int b){
                if(a==b)return;
                float step=Vector3.Distance(pos[a],pos[b])*23;
                reach[a]=Mathf.Min(reach[a],reach[b]+step);
                reach[b]=Mathf.Min(reach[b],reach[a]+step);
            }
            for(int pass=0;pass<5;pass++)
                for(int k=0;k<edges.Count;k+=3){
                    int a=edges[k],b=edges[k+1],c=edges[k+2];
                    Relax(a,b); Relax(b,c); Relax(c,a);
                }
            for(int i=0;i<n;i++)mask[i].y=reach[group[i]];
            return mask;
        }

        readonly Transform[] hanging=new Transform[4];
        Transform chest;
        int torso,skull,firstJoint;

        // Independent support for the two locks. A neck rotation moves the
        // roots, the bends slide in front of the garment and the ends lag.
        // No part of this path is driven by a sleeve, wrist or collar bone.
        internal void Bind(ref Transform[] bones,ref Matrix4x4[] bind,Vector3[] pos,BoneWeight[] weights,Vector4[] mask)
        {
            torso=System.Array.FindIndex(bones,x=>x.name=="mixamorig:Spine2");
            skull=System.Array.IndexOf(bones,head);
            if(torso<0 || skull<0)return;
            chest=bones[torso];
            int first=firstJoint=bones.Length;
            System.Array.Resize(ref bones,first+4);
            System.Array.Resize(ref bind,first+4);
            for(int k=0;k<4;k++){
                var joint=new GameObject((k<2?"Left":"Right")+(k%2==0?" curl":" tip")).transform;
                joint.SetParent(chest,false);
                hanging[k]=bones[first+k]=joint;
                bind[first+k]=bind[torso];
            }
            for(int i=0;i<pos.Length;i++){
                var p=pos[i];
                bool left=p.x*1000<centre;
                var path=left?leftPath:rightPath;
                float y=p.y*1000;
                float part=mask[i].y;
                if(part<=.001f)continue;
                float root=path[0].y,tip=path[path.Length-1].y;
                float span=root-tip;
                float distance=root-y;
                float middle=Mathf.Min(116,.63f*span);
                // Blend at both boundaries, especially where the scanner
                // welded a braid to a bow. Keep the bow on the sash.
                float bend=Ease(distance,0,middle);
                float tail=Ease(distance,.61f*middle,span);
                if(id=="qwen" && left)part*=Ease(y,938,999);
                if(id=="glm" || id=="gemini")part*=Ease(y,856,918);
                if(id=="xai")part*=Ease(y,907,947);
                float follow=part*bend;
                mask[i].z*=1-part;
                mask[i].y=part;
                if(follow<=0)continue;
                int j=first+(left?0:2);
                var old=weights[i];
                float h=old.boneIndex0==skull?old.weight0:old.boneIndex1==skull?old.weight1:
                        old.boneIndex2==skull?old.weight2:old.boneIndex3==skull?old.weight3:0;
                float pin=h*(1-follow);
                weights[i]=Blend(torso,(1-h)*(1-follow),skull,pin,j,follow*(1-tail),j+1,follow*tail);
            }
            PoseLocks();
        }

        internal static BoneWeight Blend(int a,float wa,int b,float wb,int c,float wc,int d,float wd)
        {
            var skin=new BoneWeight();
            Add(a,wa);Add(b,wb);Add(c,wc);Add(d,wd);
            return skin;
            void Add(int bone,float w){
                if(w<=0)return;
                if(w>skin.weight0){
                    (bone,skin.boneIndex0)=(skin.boneIndex0,bone);
                    (w,skin.weight0)=(skin.weight0,w);
                }
                if(w>skin.weight1){
                    (bone,skin.boneIndex1)=(skin.boneIndex1,bone);
                    (w,skin.weight1)=(skin.weight1,w);
                }
                if(w>skin.weight2){
                    (bone,skin.boneIndex2)=(skin.boneIndex2,bone);
                    (w,skin.weight2)=(skin.weight2,w);
                }
                if(w>0){skin.boneIndex3=bone;skin.weight3=w;}
            }
        }

        // The outside layer is real, tapered geometry. A few fine locks can
        // leave the chest completely without pulling the fused scan apart.
        // Share the existing skin, material, shadows and draw call.
        internal void AddWisps(List<Vector3> verts,List<Vector3> normals,List<Vector2> uv,
            List<BoneWeight> weights,List<float> folds,List<Vector4> fields,ref int[] triangles)
        {
            // Both have tailored tapered ends. Generic wisps cross their jaw on turns.
            if(!chest||id=="deepseek"||id=="gemini")return;
            (int baseColor,int ends)=id switch{
                "openai"=>(0xd1cdea,0xebe7ff),
                "claude"=>(0xca5826,0xf08a3d),"xai"=>(0xecc299,0xffe7be),
                "glm"=>(0x161929,0x283449),
                "qwen"=>(0x668be1,0x97bcfd),_=>(0xd3d9ef,0xeaf7ff)
            };
            Vector3 RGB(int rgb)=>new Vector3(rgb>>16,(rgb>>8)&255,rgb&255)/255;
            var faces=new List<int>(triangles.Length+5400);
            faces.AddRange(triangles);
            const int steps=32,sides=7;
            for(int side=0;side<2;side++){
                var path=side==0?leftPath:rightPath;
                float sign=side==0?-1:1;
                bool braid=id=="qwen" && side==0;
                int count=id=="qwen" || id=="glm"?1:2;
                for(int lane=0;lane<count;lane++){
                    bool outer=lane==0;
                    float length=braid?.89f:outer?.957f:.853f;
                    float phase=side*.59f+lane*1.8f;
                    Vector3 Point(float t){
                        float q=t*length*(path.Length-1);
                        int j=Mathf.FloorToInt(q);float s=q-j;
                        Vector3 At(int k){
                            var p=path[Mathf.Clamp(k,0,path.Length-1)];
                            return new Vector3(p.x,p.y,p.z);
                        }
                        var a=At(j-1);var b=At(j);var c=At(j+1);var d=At(j+2);
                        var center=b+.5f*s*(c-a+s*(2*a-5*b+4*c-d+s*(3*(b-c)+d-a)));
                        float spread=Ease(t,.068f,.46f);
                        float wave=Mathf.Sin(6.2f*t+phase);
                        float hook=Ease(t,.79f,1);
                        float gap=outer?12:-6;
                        if(braid)gap=18;
                        float x=center.x+spread*(gap+5*wave+(outer?9:-9)*hook);
                        float z=center.z+spread*(outer?14:19)+hook*6;
                        if(id=="claude"||id=="glm")z-=3*(1-spread);
                        if(id=="xai")x-=13*hook;
                        if(id=="glm")z+=spread*6;
                        if(id=="openai")z+=hook*10;
                        return new Vector3(centre+sign*x,center.y-hook*(outer?8:4),z)*.001f;
                    }
                    for(int u=0;u<=steps;u++){
                        float t=(float)u/steps;
                        var point=Point(t);
                        var tangent=(Point(Mathf.Min(1,t+.006f))-Point(Mathf.Max(0,t-.006f))).normalized;
                        var across=Vector3.Cross(Vector3.forward,tangent).normalized;
                        var outward=Vector3.Cross(tangent,across);
                        float radius=(outer?2.35f:1.43f)*(.02f+.98f*(1-Ease(t,.37f,1)))*.001f;
                        float free=Ease(t,0,.36f);
                        float anchor=Ease(point.y,path[0].y*.001f-.065f,path[0].y*.001f+.008f);
                        // Claude's side hair begins below the ear where the
                        // scan already shares the head and neck transforms.
                        if(id=="claude")anchor*=.48f;
                        float pin=(1-free)*anchor;
                        float tip=Ease(t,.28f,.91f);
                        var skin=Blend(skull,pin,firstJoint+2*side,free*(1-tip),firstJoint+2*side+1,free*tip,
                            torso,(1-free)*(1-anchor));
                        var pigment=Vector3.Lerp(RGB(baseColor),RGB(ends),Ease(t,.17f,1));
                        for(int k=0;k<sides;k++){
                            float angle=2*Mathf.PI*k/sides;
                            float x=Mathf.Cos(angle),z=Mathf.Sin(angle);
                            int i=verts.Count;
                            verts.Add(point+radius*(across*x+outward*z*.56f));
                            normals.Add((.56f*across*x+outward*z).normalized);
                            uv.Add(Vector2.zero);folds.Add(0);weights.Add(skin);
                            var dye=pigment*(.84f+.16f*z+.065f*x);
                            fields.Add(new Vector4(dye.x,dye.y,dye.z,-1));
                            if(u==0)continue;
                            int j=k==sides-1?i+1-sides:i+1;
                            faces.Add(i-sides);faces.Add(j-sides);faces.Add(i);
                            faces.Add(i);faces.Add(j-sides);faces.Add(j);
                        }
                    }
                }
            }
            triangles=faces.ToArray();
        }

        void PoseLocks()
        {
            if(!chest)return;
            var fwd=chest.InverseTransformDirection(head.forward);
            var right=chest.InverseTransformDirection(head.right);
            for(int k=0;k<4;k++){
                var offset=motion.Offset(k<2,k%2!=0,fwd.x,fwd.y,right.y);
                hanging[k].localPosition=new Vector3(offset.x,offset.y,offset.z)*.001f;
            }
        }

        static Vector4 Direction(HairMotion.Lock l)=>new(l.root.angle,l.mid.angle,l.tip.angle,l.depth.angle);
        internal void Animate(Material material,CompanionMotion actor,Transform body)
        {
            if(!head||!material||!actor||!actor.isActiveAndEnabled){
                if(sampled){
                    motion.Reset();sampled=false;PoseLocks();
                    if(material){
                        material.SetVector(Left,Vector4.zero);material.SetVector(Right,Vector4.zero);
                        material.SetFloat(Bangs,0);material.SetVector(Loose,Vector4.zero);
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
            PoseLocks();
            material.SetVector(Left,Direction(motion.left));
            material.SetVector(Right,Direction(motion.right));
            material.SetFloat(Bangs,motion.bangs.angle);
            material.SetVector(Loose,new Vector4(motion.flicker.angle,motion.follow.angle,
                motion.trailing.angle,motion.breath.angle));
        }
    }
}
