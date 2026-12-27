using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        // Positions in millimetres on each upright scan. The two offsets after eye
        // height are the centre part and the depth of the ridge above the brow.
        sealed class CutGuide
        {
            public readonly int eye,part,front,temple,edge,sweep,baseTone,light,shade,end;
            public readonly int[] back;
            public CutGuide(int y,int x,int z,int tz,int reach,int turn,int body,int sheen,int shadow,int ends,params int[] rear){
                eye=y;part=x;front=z;temple=tz;edge=reach;sweep=turn;
                baseTone=body;light=sheen;shade=shadow;end=ends;back=rear;
            }
        }

        static CutGuide Guide(string id)=>id switch{
            "openai"=>new(1239,1,109,84,81,-1,0xe9e4ed,0xfff9f2,0xb6b6dc,0xd2c8ed,95,109,114,117,132,182,215,201),
            "claude"=>new(1285,3,123,99,86,-1,0xdd6a3a,0xf58746,0xbb542a,0xe58349,75,106,111,125,149,168,201,240,277,309,329),
            "glm"=>new(1261,6,108,92,87,-1,0x13141d,0x25252e,0x11121a,0x191b28,127,139,152,170,189,222,266,333,397,435),
            "kimi"=>new(1259,-7,112,86,85,-1,0xe6e2f1,0xfff9fa,0xbab8df,0xc8c3ec,99,121,136,152,183,231,276,329,335),
            "qwen"=>new(1267,10,141,112,90,-1,0x7993ef,0x91b6ff,0x5672bf,0x789eee,84,98,115,133,151,195,233,262,249),
            "gemini"=>new(1244,-7,156,126,97,-1,0x817adf,0x9c97ef,0x5c57b7,0xd986ed),
            "xai"=>new(1200,3,112,88,85,-1,0xf1d8bf,0xffefdf,0xdbb9a0,0xffdfbd),
            _=>throw new System.ArgumentException(id)
        };

        // Project the guides onto the seated, draped mesh. Bin triangles by
        // height once. A median across the strand prevents a stray flyaway
        // or an edge of a hat from pulling the entire lock outwards.
        readonly System.Collections.Generic.List<int>[] bands=new System.Collections.Generic.List<int>[101];
        void IndexHair(int[] triangles)
        {
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(pos[a].y<.53f)continue;
                float low=Mathf.Min(pos[a].y,Mathf.Min(pos[b].y,pos[c].y));
                float high=Mathf.Max(pos[a].y,Mathf.Max(pos[b].y,pos[c].y));
                for(int j=Mathf.Max(0,(int)(low*100)-50);j<=Mathf.Min(100,(int)(high*100)-50);j++){
                    var list=bands[j]??=new();
                    list.Add(a);list.Add(b);list.Add(c);
                }
            }
        }
        float Shell(float x,float y,float fallback,int sign)
        {
            var list=bands[Mathf.Clamp((int)(y*.1f)-50,0,100)];
            if(list==null)return fallback;
            x*=.001f;y*=.001f;
            float best=-999;
            for(int i=0;i<list.Count;i+=3){
                var a=pos[list[i]];var b=pos[list[i+1]];var c=pos[list[i+2]];
                if((a.x<x && b.x<x && c.x<x)||(a.x>x && b.x>x && c.x>x))continue;
                var u=b-a;var v=c-a;
                float d=u.x*v.y-u.y*v.x;
                if(Mathf.Abs(d)<1e-10f)continue;
                float j=((x-a.x)*v.y-(y-a.y)*v.x)/d;
                float k=((y-a.y)*u.x-(x-a.x)*u.y)/d;
                if(j<0||k<0||j+k>1)continue;
                float z=1000*(a.z+u.z*j+v.z*k);
                if(Mathf.Abs(z-fallback)>(sign>0?23:49))continue;
                best=Mathf.Max(best,z*sign);
            }
            return best<0?fallback:best*sign;
        }
        void FitGuide(Row row,Vector4[] path)
        {
            if(row==Row.Curl || twinBuns)return;
            int sign=row==Row.Mantle?-1:1;
            int count=path.Length;
            var surface=new float[count];
            for(int i=0;i<count;i++){
                var v=path[i];
                if(sign<0 && draped && v.z<-105){
                    float back=-v.z-105;
                    float push=(1-Ramp(v.y,1020,1250))*back*back/(back+152);
                    v.z+=push;v.x+=Mathf.Clamp(v.x*.005f,-1,1)*push*.23f;
                }
                float w=Mathf.Max(v.w*.46f,3);
                float a=Shell(v.x-w,v.y,v.z,sign),b=Shell(v.x,v.y,v.z,sign),c=Shell(v.x+w,v.y,v.z,sign);
                float surf=Mathf.Max(Mathf.Min(a,b),Mathf.Min(Mathf.Max(a,b),c));
                float lift=sign>0?Mathf.Lerp(-3.7f,1.8f,Ramp(i,0,2.3f)):5.2f+6*Ramp(1250-v.y,0,91)*(1-Ramp(1110-v.y,0,140));
                if(sign<0){
                    lift+=8*Ramp(1080-v.y,0,70)*(1-Ramp(999-v.y,0,69));
                    lift+=3.8f*Mathf.Sin(i*1.26f+v.x*.043f);
                    if(ponytails && i==1)lift+=4;
                    if(braided && i>=3)lift+=Mathf.Lerp(1,6,Ramp(i,4,6));
                    if(i==1)lift-=4;
                }
                if(i==0)lift=-5;
                if(i==count-1)lift=sign<0?0:2;
                surface[i]=surf+sign*lift;
                path[i]=v;
            }
            for(int i=0;i<count;i++){
                float z=surface[i];
                if(i>0 && i<count-1){
                    float delta=(surface[i-1]+surface[i+1])*.5f-z;
                    z+=Mathf.Clamp(delta*.26f,-4,4);
                }
                if(sign>0){
                    float t=i/(count-1f);
                    z=Mathf.Lerp(z,path[i].z,.54f*Ramp(t,.45f,1));
                    if(row==Row.Cheek)path[i].w*=.86f;
                }
                path[i].z=z;
            }
        }
        // Qwen's raised centre ridge is narrower than the spacing of the
        // control points. Track it at the interpolated rings as well.
        float Ridge(Vector3 p)
        {
            if(!braided || p.y<830 || p.y>1170)return 0;
            float z=Shell(p.x,p.y,p.z,-1);
            return Mathf.Clamp(p.z-z+6,0,24)*Ramp(p.y,830,887)*(1-Ramp(p.y,1110,1170));
        }

        // Follow the original skin directly under a back lock, including its
        // collar-to-spine transition. A smooth neighbourhood avoids snapping
        // to one side of a UV seam or transferring a stray sleeve weight.
        readonly System.Collections.Generic.List<int>[] rows=new System.Collections.Generic.List<int>[52];
        Vector4[] motionField;
        float[] shares;
        bool[] followBone;
        void IndexBinding(Transform[] bones,Vector4[] field){
            motionField=field;
            shares=new float[bones.Length];followBone=new bool[bones.Length];
            for(int j=0;j<bones.Length;j++){
                string n=bones[j].name;
                followBone[j]=n.EndsWith(":Head")||n.EndsWith(":Neck")||n.Contains(":Spine")||n.EndsWith(":Hips");
            }
            for(int i=0;i<pos.Length;i++){
                Vector3 p=pos[i];
                if(p.z>-.021f||p.y<.49f||p.y>1.49f||!followBone[weights[i].boneIndex0])continue;
                int k=Mathf.Clamp((int)(p.y*50)-24,0,51);
                (rows[k]??=new()).Add(i);
            }
        }
        void Support(Vector3 p,ref BoneWeight binding,ref float swing,ref float trail)
        {
            System.Array.Clear(shares,0,shares.Length);
            float total=0,spread=0,t=0;
            int row=(int)(p.y*50)-24;
            for(int k=Mathf.Max(0,row-3);k<=Mathf.Min(51,row+3);k++){
                if(rows[k]==null)continue;
                foreach(int i in rows[k]){
                    float u=1-(pos[i]-p).sqrMagnitude/(.058f*.058f);
                    if(u<=0)continue;
                    float m=u*u*u;
                    var w=weights[i];
                    shares[w.boneIndex0]+=w.weight0*m;shares[w.boneIndex1]+=w.weight1*m;
                    shares[w.boneIndex2]+=w.weight2*m;shares[w.boneIndex3]+=w.weight3*m;
                    total+=m;spread+=motionField[i].x*m;t+=motionField[i].w*m;
                }
            }
            if(total<.0001f)return;
            // A loose tip can leave the search radius. Crossfade to the
            // analytic rig there, otherwise the last ring snaps to the neck.
            float trust=Ramp(total,.0001f,.55f);
            if(trust<.0001f)return;
            float extra=total*(1-trust)/trust;
            shares[binding.boneIndex0]+=extra*binding.weight0;
            shares[binding.boneIndex1]+=extra*binding.weight1;
            shares[binding.boneIndex2]+=extra*binding.weight2;
            shares[binding.boneIndex3]+=extra*binding.weight3;
            int a=-1,b=-1,c=-1,d=-1;
            for(int j=0;j<shares.Length;j++){
                if(!followBone[j]||shares[j]<=0)continue;
                if(a<0||shares[j]>shares[a]){d=c;c=b;b=a;a=j;}
                else if(b<0||shares[j]>shares[b]){d=c;c=b;b=j;}
                else if(c<0||shares[j]>shares[c]){d=c;c=j;}
                else if(d<0||shares[j]>shares[d])d=j;
            }
            float W(int j)=>j<0?0:shares[j];
            float sum=W(a)+W(b)+W(c)+W(d);
            if(sum<.001f)return;
            binding=new BoneWeight{boneIndex0=a,boneIndex1=Mathf.Max(0,b),boneIndex2=Mathf.Max(0,c),boneIndex3=Mathf.Max(0,d),
                weight0=W(a)/sum,weight1=W(b)/sum,weight2=W(c)/sum,weight3=W(d)/sum};
            swing=Mathf.Lerp(swing,spread/total,trust);trail=Mathf.Lerp(trail,t/total,trust);
        }
        bool draped,twinBuns,braided,ponytails,dragon;
        CutGuide cutGuide;
        string haircut;
        int lockSerial;
        CastHair.Section[] leftGuide,rightGuide;
        void PortraitLayers(string id,Transform[] bones)
        {
            int Bone(string name)=>System.Array.FindIndex(bones,t=>t.name==name);
            skull=Bone("mixamorig:Head");spine=Bone("mixamorig:Spine2");lower=Bone("mixamorig:Spine");
            curlL=Bone("Left curl");curlR=Bone("Right curl");
            if(skull<0||spine<0||lower<0||curlL<0||curlR<0)return;
            haircut=id;
            var g=cutGuide=Guide(id);
            twinBuns=id=="gemini";braided=id=="qwen";ponytails=id=="xai";
            dragon=id=="openai";draped=!dragon&&!braided;
            leftGuide=CastHair.Path(id,true);rightGuide=id=="qwen"?CastHair.Path(id,false):leftGuide;
            if(twinBuns){
                CatLocks(g);
                return;
            }
            float y=g.eye;
            if(!ponytails)Parting(g,id);
            foreach(int sign in new[]{-1,1}){
                float c=id=="glm"?6:id=="kimi"?-7:0;
                float side=g.edge*sign+c;
                float d=g.temple;
                float fringe=id=="qwen"?62:id=="glm"?47:75;
                Lock(Row.Cheek,g.baseTone,.57f,
                    new(c+sign*52,y+fringe+22,d-9,1),new(c+sign*66,y+fringe,d+1,11),
                    new(c+sign*72,y+23,d+3,14),new(c+sign*74,y-5,d+2,12),
                    new(c+sign*65,y-21,d+3,8),new(c+sign*50,y-31,d+8,0));
                Lock(Row.Cheek,g.light,.42f,
                    new(side-sign*14,y+58,d-7,1),new(side-sign*7,y+28,d,7),
                    new(side-sign*7,y-7,d-1,6),new(side-sign*17,y-25,d+6,3.6f),
                    new(side-sign*33,y-35,d+10,0));
                Lock(Row.Cheek,g.baseTone,.55f,
                    new(side-sign*12,y+72,d-18,1),new(side,y+38,d-12,9),
                    new(side+sign*4,y-4,d-13,12),new(side-sign*1,y-28,d-10,9),
                    new(side-sign*12,y-44,d-4,6),new(side-sign*29,y-51,d+3,0));
                Lock(Row.Cheek,g.shade,.38f,
                    new(side+sign*5,y+38,d-29,2),new(side+sign*11,y-6,d-25,6),
                    new(side+sign*6,y-33,d-24,5),new(side-sign*15,y-64,d-11,0));
                // Short, offset flyaways arc away from the jawline. Leave the
                // outside of the braid and the pendants unobstructed.
                if(!(braided && sign<0)){
                    float tail=id=="xai"?46:id=="glm"?64:id=="claude"?84:57;
                    Lock(Row.Cheek,g.light,.38f,new(side-sign*5,y+43,d-19,1),new(side+sign*9,y+16,d-24,5),
                        new(side+sign*13,y-18,d-22,5),new(side+sign*7,y-tail*.84f,d-12,3),
                        new(side-sign*10,y-tail,d-4,0));
                }
                Hanging(id,g,sign,c);
            }
            // The fused tips over the cheeks on these scans are forward
            // of the usual side locks. Follow their arc around the cheekbone,
            // from behind the temple to a fine point clear of the lower lid.
            if(id=="openai" || id=="qwen" || id=="kimi"){
                foreach(int s in new[]{-1,1}){
                    float start=id=="kimi"?73:id=="qwen"?72:70;
                    float front=id=="kimi"?81:id=="qwen"?108:93;
                    float a=id=="kimi"?-6:0;
                    float fall=id=="kimi"?43:id=="qwen"?39:41;
                    Vector4 P(float x1,float delta,float bend,float w)=>new(a+x1*s,y+delta,front+bend,w);
                    if(s>0 && dragon){
                        Lock(Row.Crown,g.baseTone,.43f,
                            P(71,62,-18,.3f),P(70,39,-6,5),
                            P(66,15,-4,9),P(62,-2,-4,9.7f),P(56,-15,-2,10),
                            P(50,-26,1,9.2f),P(45,-38,3,6.1f),P(33,-46,5,.05f));
                    }else if(s>0 && braided){
                        Lock(Row.Crown,g.baseTone,.47f,
                            P(70,68,-13,.3f),P(72,32,-5,6),
                            P(70,5,-1,9.4f),P(66,-12,-2,9.4f),P(60,-21,-1,8.8f),
                            P(52,-29,-1,5.8f),P(39,-33,3,.05f));
                    }else{
                        Lock(Row.Crown,g.baseTone,.47f,
                            P(start,66,-15,.3f),P(start+2,36,-6,5),
                            P(start,9,-2,7.5f),P(start-3,-10,1,9),
                            P(start-10,-24,2,7),P(53,-fall+6,3,4.2f),
                            P(id=="qwen"?47:41,-fall,6,.05f));
                    }
                }
            }
            if(ponytails){
                TwinFalls(g);GatheredHair(g);VampireFringe(g);TwinPart(g);
                // The high curl was welded through the imported diadem.
                // Give the blonde lock a continuous surface behind the new metal.
                Lock(Row.Crown,g.baseTone,.84f,new(8,1366,9,2),new(16,1389,12,8.7f),
                    new(38,1401,12,8.9f),new(50,1422,11,7.6f),new(44,1445,11,5.2f),
                    new(27,1463,12,3.7f),new(10,1472,11,2.6f),new(-4,1472,11,0));
            }
            else Mantle(g,id);
            if(dragon){
                // Fill the opening between the two long locks that split
                // around the three short underlayer tips when seated.
                Lock(Row.Mantle,g.baseTone,.46f,
                    new(-16,1150,-113,1),new(-27,1071,-147,10),
                    new(-45,996,-194,16),new(-53,946,-213,20),
                    new(-47,899,-217,16),new(-42,857,-210,10),
                    new(-55,823,-192,0));
            }
        }

        // Loose outer locks turn away from the draped front section. Broad
        // curls carry the shape, the thin returning ends can move independently.
        void AirLocks(string id)
        {
            var g=cutGuide;
            float y=g?.eye??1246, edge=g?.edge??96, d=g?.temple??110;
            int baseTone=g?.baseTone??0x284995, glint=g?.light??0x4371b5;
            (float spread,float fall,float arc,float centre)=id switch{
                "openai"=>(28,112,23,0), "claude"=>(42,173,23,1),
                "glm"=>(23,147,13,6), "kimi"=>(31,143,25,-7),
                "qwen"=>(27,125,21,0), "gemini"=>(39,153,30,-4),
                "xai"=>(32,124,22,0), _=>(24,109,20,0)
            };
            for(int sign=-1;sign<=1;sign+=2){
                bool pinned=sign==(id=="qwen"?1:-1);
                float h=fall+(pinned?-15:9);
                float w=spread*(pinned?.72f:1);
                float v=d-(id=="gemini"?27:14);
                Vector4 P(float x,float drop,float z,float r)=>new(centre+sign*x,y-drop,z,r);
                Lock(Row.Curl,baseTone,.42f,
                    P(edge-22,-70,d-19,1),P(edge-9,-32,d+2,7),
                    P(edge,8,v+7,8),P(edge-2,h*.39f,v+3,6),
                    P(edge+w*.37f,h*.65f,v-3,5.7f),P(edge+w,h*.84f,v-11,4),
                    P(edge+w+3,h,v-14,2),P(edge+w-arc,h+17,v-10,0));
                Lock(Row.Curl,glint,.31f,
                    P(edge-17,-50,d-9,.2f),P(edge-7,-25,d+4,2.4f),
                    P(edge+6,8,v+8,2.9f),P(edge+7,h*.42f,v+4,2.1f),
                    P(edge+w*.63f,h*.68f,v+2,2),P(edge+w+10,h*.84f,v-10,.9f),
                    P(edge+w+7,h-1,v-16,0));
                if(id=="claude"){
                    // Cover the baked sideburn at a three-quarter angle. It
                    // sits between the cheek and the long front layer.
                    Lock(Row.Crown,baseTone,.35f,P(76,-29,71,1),P(74,-3,86,6),
                        P(68,14,94,8.5f),P(61,24,97,7.6f),P(51,30,100,4.7f),
                        P(sign>0?39:43,33,102,0));
                    // Frame the temple but leave the eyebrow and lashes clear.
                    Lock(Row.Crown,baseTone,.46f,P(20,-104,91,.5f),P(35,-83,109,9),
                        P(47,-59,114,10.1f),P(55,-35,108,7),P(61,-13,102,3),P(68,1,96,0));
                    Lock(Row.Crown,glint,.28f,P(28,-96,99,1),P(43,-72,112,2.9f),
                        P(55,-48,110,2.4f),P(63,-29,105,1.2f),P(64,-12,99,0));
                }
                if(id!="claude"&&id!="glm"&&id!="kimi"&&id!="gemini")continue;
                // Light contour crossing away from the straight chest lock.
                float end=id=="glm"?321:id=="claude"?340:277;
                float outX=edge+spread;
                Lock(Row.Curl,baseTone,.39f,P(74,68,34,1),P(72,114,67,6.6f),
                    P(83,158,99,7.5f),P(outX-13,201,132,6.6f),
                    P(outX+21,end-35,156,4.1f),P(outX+24,end,154,2.5f),
                    P(outX+6,end+29,144,0));
            }
        }

        // Qwen's plait crosses the shoulder. Each visible interlock starts
        // under the previous one, wraps toward the centre and dives behind
        // the next. Use the same curl weights as the core, including the tie.
        void OverhandPlait(CutGuide g){
            Vector4 Centre(float y){
                int k=0;
                while(k<leftGuide.Length-2 && y<leftGuide[k+1].y)k++;
                var a=leftGuide[k];var b=leftGuide[k+1];
                float t=Mathf.InverseLerp(a.y,b.y,y);
                return new Vector4(-Mathf.Lerp(a.x,b.x,t),y,
                    Mathf.Lerp(a.z,b.z,t),Mathf.Lerp(a.rx,b.rx,t));
            }
            for(int i=0;i<10;i++){
                int side=i%2==0?1:-1;
                float h=1194-i*24.5f;
                Vector4 Wrap(float drop,float x,float z,float w){
                    var q=Centre(h-drop);
                    float lift=Ramp(1188-q.y,0,64)*(1-Ramp(939-q.y,-14,16));
                    float face=q.z+Mathf.Lerp(14,21,lift)+z;
                    return new Vector4(q.x+side*q.w*x,q.y,face,w*q.w);
                }
                var path=new[]{Wrap(0,.24f,-17,.05f),Wrap(12,.54f,-8,.31f),
                    Wrap(23,.58f,-1,.421f),Wrap(34,.32f,3,.395f),
                    Wrap(45,-.12f,1,.346f),Wrap(57,-.36f,-9,.25f),Wrap(67,-.23f,-16,.014f)};
                Lock(Row.Curl,i%3==0?0x819feb:side<0?0x6e8edb:0x7897e4,.61f,path);
            }
        }

        void Hanging(string id,CutGuide g,int sign,float centre)
        {
            var path=sign<0?leftGuide:rightGuide;
            bool braid=id=="qwen"&&sign<0;
            if(braid)OverhandPlait(g);
            int strands=braid?2:5;
            for(int k=0;k<strands;k++){
                var keys=new Vector4[path.Length+1];
                float phase=k*2.41f+sign*.53f;
                for(int i=0;i<path.Length;i++){
                    float t=i/(float)(path.Length-1);
                    var v=path[i];
                    float dx=braid?(k==0?-.75f:.75f):Mathf.Clamp((k-2)*.33f+.23f*Mathf.Sin(5*t+phase),-.91f,.91f);
                    float dz=braid?.53f:Mathf.Sqrt(1-dx*dx)*(.60f+.13f*Mathf.Sin(t*6+phase));
                    // Break the straight scanner edge into overlapping S
                    // curves. Preserve the heavier plait on Qwen's left.
                    float swing=braid?0:Ramp(t,0,.37f);
                    float outward=k==4?1:k==0?-.65f:.24f;
                    float dip=Mathf.Sin(t*6.6f+phase*.62f);
                    float air=id=="claude"?1.32f:id=="glm"?.81f:id=="openai"?.72f:1;
                    float reach=swing*air*(outward*(12+7*dip)+5*dip);
                    float size=braid?3.8f:(k==0||k==4?3.7f:k==2?12.7f:7.3f);
                    keys[i]=new Vector4(centre+sign*(v.x+v.rx*dx+reach),v.y,v.z+v.rz*dz+swing*(5+4*dip),
                        i==0?1:i==path.Length-1?size*.32f:size*(.91f+.12f*Mathf.Sin(t*5+phase)));
                }
                var last=keys[path.Length-1];
                keys[path.Length]=new(last.x+sign*(braid?2:14*Mathf.Sin(phase)-6),last.y-(braid?2:11+6*k),last.z+(braid?1:5),0);
                Lock(Row.Curl,k==1?g.light:k==3?g.shade:g.baseTone,k%2==0?.40f:.47f,keys);
            }
        }

        BoneWeight HangingBind(Vector3 p)
        {
            bool left=p.x<0;
            var path=left?leftGuide:rightGuide;
            float span=path[0].y-path[path.Length-1].y;
            float distance=path[0].y-p.y;
            float bend=Ramp(distance,0,Mathf.Min(116,.63f*span));
            float tip=Ramp(distance,.61f*span,span);
            float anchor=Ramp(p.y,1136,1210);
            int stem=left?curlL:curlR;
            return CastHair.Blend(skull,(1-bend)*anchor,spine,(1-bend)*(1-anchor),stem,bend*(1-tip),stem+1,bend*tip);
        }

        // Measured along the back of each head. Vary the parting, ribbon width,
        // arc length and the free tips individually rather than mirroring one wave.
        // Front locks are fitted to the crown, not to the ridged relief of
        // the previous baked fringe. Offsets below are in millimetres from
        // the eye line, so a narrow part can stay clear of a raised brow.
        void Parting(CutGuide g,string id)
        {
            float y=g.eye;
            float z=g.front+(id=="kimi"?1:id=="claude"?4:id=="openai"?1:3);
            float offset=id=="kimi"?-5:id=="claude"?4:id=="qwen"?8:0;
            float crown=id=="qwen"?110:112;
            void Sweep(int dye,float root,float bend,float end,float drop,float width,float lift,float depth=.42f){
                float top=crown+Mathf.Sin(.37f*bend)*5;
                float Arch(float x)=>-.00865f*(x-offset)*(x-offset);
                float X(float t)=>Mathf.Lerp(root,end,t)+(bend-(root+end)*.5f)*4*t*(1-t)
                    +Mathf.Sin(t*Mathf.PI*2)*Mathf.Clamp((end-root)*.08f,-3,3)*t;
                Vector4 S(float t,float h,float rise,float size){
                    float x=X(t);
                    return new(x,y+h,z+Arch(x)+rise+lift,size);
                }
                float fall=id=="qwen"?3:0;
                float tip=(id=="qwen"?6:8);
                Lock(Row.Crown,dye,depth,
                    S(0,top,-27,1),S(.15f,top*.81f,-10,width*.56f),
                    S(.39f,top*.58f,-2,width*.92f),S(.59f,Mathf.Lerp(drop,top,.34f),2,width),
                    S(.77f,drop+17,2.3f-fall*.18f,width*.64f),
                    S(.905f,drop+6,0,width*.28f),S(1,drop,-tip*.48f,0));
            }
            int mid=g.baseTone,shine=g.light,low=g.shade;
            switch(id){
                case "openai":
                    Sweep(mid,8,38,57,12,15,-1);
                    Sweep(shine,12,52,61,29,8,-.8f,.35f);
                    Sweep(mid,-2,-38,-53,15,15,-.5f);
                    Sweep(low,-3,-18,-14,13,11,-1);
                    Sweep(mid,4,12,-8,0,17,1.5f);
                    Sweep(shine,1,24,6,9,6,4,.31f);
                    Sweep(mid,-4,-14,-10,2,4f,6.6f,.31f);
                    break;
                case "claude":
                    Sweep(mid,6,-34,-51,13,14,1);
                    Sweep(shine,8,-42,-55,21,6,2.3f,.34f);
                    Sweep(mid,10,41,55,14,14,.7f);
                    Sweep(low,8,-7,-13,10,12,.1f);
                    Sweep(mid,14,19,-4,0,17,2.8f);
                    Sweep(shine,12,30,16,11,6.5f,5,.31f);
                    Sweep(shine,6,-8,-7,7,3.4f,6.7f,.28f);
                    break;
                case "kimi":
                    Sweep(mid,2,36,47,11,14,0);
                    Sweep(shine,0,24,29,22,9,2,.36f);
                    Sweep(mid,-10,-45,-58,15,16,-1);
                    Sweep(low,-8,-22,-21,9,12,.9f);
                    Sweep(mid,-4,8,-15,2,17,2);
                    Sweep(shine,-3,16,-2,11,7,5,.33f);
                    Sweep(mid,-9,-16,-21,4,4,6.7f,.29f);
                    break;
                case "glm":
                    // The fringe begins beneath the sleep mask. A broad lock
                    // sweeps to one side, leaving two small brow windows.
                    void Fox(int colour,float size,params Vector4[] path){
                        for(int i=0;i<path.Length;i++){
                            float root=Ramp(path[i].y,38,83);
                            path[i].y+=y+17*root;
                            path[i].x=Mathf.Lerp(path[i].x,g.part,.22f*root);
                            path[i].z+=root*(6.5f-14*root);
                        }
                        Lock(Row.Crown,colour,size,path);
                    }
                    Fox(0x191d33,.44f,new(0,87,106,1),new(-6,68,111,9),
                        new(-8,47,113,11),new(-8,31,112,10),new(-10,19,110,6),new(-17,10,107,0));
                    Fox(0x24273e,.41f,new(16,85,104,1),new(24,66,110,9),
                        new(26,44,111,10),new(24,28,110,8),new(20,18,109,5),new(11,9,106,0));
                    Fox(0x1d223b,.47f,new(9,84,107,1),new(11,69,114,10),
                        new(12,48,118,15),new(11,30,119,14),new(6,14,116,10),
                        new(-2,6,111,5),new(-14,1,107,0));
                    Fox(0x292e48,.33f,new(8,76,111,1),new(4,60,118,3.4f),
                        new(2,45,121,4),new(1,27,122,3.5f),new(-5,13,116,2),new(-10,7,111,0));
                    for(int s=-1;s<=1;s+=2){
                        Vector4 P(float x,float h,float front,float width)=>new(6+s*x,h,front,width);
                        float up=s>0?0:3;
                        Fox(0x171b30,.43f,P(20,88,99,1),P(31,70,104,9),
                            P(43,55,104,11),P(51,37,99,10),P(56,25,93,6),P(59,18+up,86,0));
                        Fox(0x232943,.34f,P(22,84,98,1),P(29,65,107,5),
                            P(35,51,108,6),P(42,36,104,5),P(46,30,99,3),P(46,20+up,92,0));
                    }
                    break;
                case "qwen":
                    // A narrow swept lock traces the exposed temple, from
                    // the side part to the brow, without shortening the fringe.
                    Lock(Row.Crown,mid,.38f,
                        new(-6,y+109,113,.45f),new(-14,y+96,119,5),
                        new(-28,y+80,118,8.8f),new(-43,y+65,113,8.4f),
                        new(-55,y+47,104,5.2f),new(-61,y+24,101,.08f));
                    // Continue the small forelock over the flyaway on the
                    // braid side, and taper the opposite edge beside the brow.
                    Lock(Row.Crown,0x688bdc,.39f,
                        new(30,y+81,118,1),new(43,y+62,125,7),
                        new(47,y+43,126,8.2f),new(47,y+27,125,6.1f),
                        new(44,y+22,124,3.5f),new(40,y+17,123,0));
                    Lock(Row.Crown,0x7b9df3,.36f,
                        new(-7,y+98,117,1),new(-14,y+78,132,5.6f),
                        new(-18,y+57,138,6.7f),new(-17,y+37,138,5.1f),
                        new(-15,y+25,135,2.6f),new(-11,y+17,132,0));
                    Lock(Row.Crown,0x7394df,.34f,
                        new(60,y+92,103,.3f),new(68,y+68,115,3.8f),new(72,y+46,118,5.4f),
                        new(73,y+27,116,6),new(72,y+12,116,6.3f),
                        new(71,y-7,117,5),new(65,y-23,121,2.5f),new(57,y-30,120,0));
                    Lock(Row.Crown,0x6586d1,.34f,
                        new(-58,y+94,103,.3f),new(-64,y+69,119,3.2f),new(-66,y+42,121,5.5f),
                        new(-66,y+21,117,5.8f),new(-66,y+2,118,5.1f),
                        new(-63,y-16,120,3.8f),new(-52,y-28,118,0));
                    Lock(Row.Crown,0x617ecb,.44f,
                        new(18,y+76,128,2),new(27,y+57,134,8),
                        new(26,y+40,138,11),new(23,y+26,138,11),
                        new(18,y+16,136,7.1f),new(8,y+9,133,0));
                    Sweep(mid,-8,43,57,17,14,-1);
                    Sweep(shine,-5,32,36,17,7,1,.35f);
                    Sweep(low,-10,-10,-3,13,10,.4f);
                    Sweep(mid,-6,17,-4,1,17,2.2f);
                    Sweep(shine,-3,31,10,9,7,5,.35f);
                    Sweep(mid,-9,-3,0,9,3.65f,7,.26f);
                    break;
            }
        }

        // Only the foundation of the haircut is recessed. The strand guides
        // sample the original surface; the outer silhouette and curl tips stay
        // put. The shoulder ridge is largest on Qwen and on the long gowns.
        static void SettleHair(string id,System.Collections.Generic.List<Vector3> verts){
            float depth=id switch{
                "openai"=>17,"glm"=>19,"claude"=>21,"qwen"=>29,"kimi"=>17,"gemini"=>10,_=>0
            };
            if(depth<=0)return;
            int eye=Guide(id).eye;
            for(int i=0;i<verts.Count;i++){
                Vector3 p=verts[i]*1000;
                float h=eye-p.y;
                if(h< -105 || h>494 || p.z> -64 || Mathf.Abs(p.x)>187)continue;
                float lift=Ramp(h,-105,13)*(1-Ramp(h,348,494));
                float side=Mathf.Abs(p.x)/(1+.0021f*Mathf.Max(0,h));
                float coverage=(1-Ramp(side,62,108))*Ramp(-p.z,69,112);
                float delta=depth*(.37f+.63f*Ramp(h,71,194));
                p.z+=coverage*lift*delta;
                // Conceal the buried tip of the former pin, which protrudes
                // through the right root of the bob when viewed from behind.
                if(id=="gemini" && p.x>50 && p.x<96 && p.y>1272 && p.y<1325){
                    float tip=(1-Ramp(Mathf.Abs(p.x-73),9,22))*(1-Ramp(Mathf.Abs(p.y-1299),9,24));
                    p.z+=tip*Mathf.Max(0,-p.z-106);
                }
                verts[i]=p*.001f;
            }
        }

        // Fan out from each character's part, keeping neighbouring roots
        // ordered until they clear the crown. The lower guide is still free
        // to curl and to pick up motion from the shoulder and spine.
        Vector4[] CrownFan(Vector4[] path,int lane,CutGuide g,float part,float phase){
            var rows=new Vector4[path.Length+3];
            System.Array.Copy(path,2,rows,5,path.Length-2);
            float v=lane/6f,e=Mathf.Abs(v);
            float spread=haircut=="glm"?112:haircut=="openai"?109:haircut=="kimi"?104:99;
            float curl=haircut=="claude"?10:haircut=="qwen"?-6:haircut=="openai"?6:-3;
            float start=haircut=="qwen"?145:haircut=="glm"?171:163;
            float parting=part+(haircut=="qwen"?-13:haircut=="claude"?6:0);
            // Locate the leading edge of the lock below hats, horns and bows.
            float height=start-8*e+4*Mathf.Sin(phase);
            float width=1+.14f*Mathf.Sin(phase);
            Vector4 RowAt(float t,float h,float w,float z){
                float x=parting+v*spread*t+curl*Mathf.Sin(t*3.1f)*(.96f-e*.38f);
                x+=2.6f*t*Mathf.Sin(phase+t*2);
                return new(x,g.eye+h,z+e*e*(5+26*t),w*width);
            }
            rows[0]=RowAt(.095f,height,.25f,-g.back[0]+40);
            rows[1]=RowAt(.31f,height-13,5.6f,-g.back[0]+19);
            rows[2]=RowAt(.58f,height-35,10.8f,-g.back[0]+5);
            rows[3]=RowAt(.81f,81-8*e,13.2f,-g.back[1]);
            rows[4]=RowAt(.96f,43-6*e,15,-g.back[2]+4);
            rows[5].x=Mathf.Lerp(rows[5].x,part+v*spread,.66f);
            rows[5].w*=1.12f;
            rows[6].x=Mathf.Lerp(rows[6].x,part+v*spread*1.04f,.41f);
            return rows;
        }

        // Match the underside and the local surface normal of a root to
        // the scan. A raised cylinder at this junction reads as a cut end.
        void CombRoots(Vector4[] sections,int samples,bool fine){
            int last=sections.Length-1;
            int end=Mathf.Min(last-1,(twinBuns?3:7)*samples);
            float span=twinBuns?1.85f:3.7f;
            for(int i=0;i<=end;i++){
                float t=i/(float)samples;
                var p=sections[i];
                float lift=Ramp(t,.06f,span);
                float h=Shell(p.x,p.y,p.z,-1);
                if(i>samples && i<end){
                    float half=p.w*.48f;
                    float l=Shell(p.x-half,p.y,p.z,-1),r=Shell(p.x+half,p.y,p.z,-1);
                    h=Mathf.Min(h,.5f*(l+r));
                }
                float delta=Mathf.Clamp(h-p.z,-22,23);
                float offset=Mathf.Lerp(-2.9f,fine?6.7f:4.9f,lift);
                offset+=(twinBuns?5.4f:7.2f)*Ramp(t,.36f*span,span+.9f);
                float fade=1-Ramp(t,span,end/(float)samples);
                p.z+=(delta-offset)*fade;
                sections[i]=p;
            }
            for(int pass=0;pass<5;pass++){
                float prev=sections[0].z;
                for(int i=1;i<end;i++){
                    float next=sections[i+1].z,z=sections[i].z;
                    sections[i].z=z+.215f*(prev+next-2*z);
                    prev=z;
                }
            }
        }

        // Ease the outer layer past the raised nape of the original hair.
        // Keep both ends free so the tips can cross back under the base.
        void ClearNape(Vector4[] sections){
            float amount=haircut switch{
                "openai"=>14,"qwen"=>16,"kimi"=>13,"claude"=>21,"glm"=>11,
                "gemini"=>9,_=>0
            };
            int end=sections.Length-1;
            for(int i=1;i<end;i++){
                var p=sections[i];
                float height=cutGuide.eye-p.y;
                float ease=Ramp(height,-4,144)*(1-Ramp(height,332,472))*
                    (1-Ramp(Mathf.Abs(p.x),91,169))*(1-Ramp(i/(float)end,.70f,1));
                sections[i].z-=amount*ease;
            }
        }

        void Mantle(CutGuide g,string id)
        {
            int[] fall={-119,-76,-10,78,155,245,330,433,539,625,707};
            float width=id=="openai"?126:id=="glm"?204:id=="kimi"?219:id=="qwen"?174:233;
            float bend=id=="glm"?13:id=="qwen"?19:id=="claude"?21:23;
            float part=id=="kimi"?-9:id=="glm"?5:id=="qwen"?12:0;
            for(int j=-6;j<=6;j++){
                float lane=j/6f, edge=Mathf.Abs(lane),phase=1.32f*j+g.eye*.07f;
                int count=g.back.Length-(j%4==1||j%3==-1?2:0);
                var path=new Vector4[count];
                for(int i=0;i<count;i++){
                    float fan=Ramp(fall[i],42,421);
                    float reach=Mathf.Lerp(101,width,fan);
                    float root=Ramp(i,0,2);
                    float curl=Mathf.Sin(phase+fall[i]*.016f);
                    float x=part+lane*reach*(.47f+.53f*root)+bend*(.30f+.89f*fan)*curl;
                    x+=root*7*Mathf.Sin(phase*.79f+fall[i]*.013f);
                    float bias=-1.4f+4.5f*Mathf.Sin(phase*.51f);
                    float z=-g.back[i]+edge*edge*(27+25*fan)+bias-4*curl+7*(1-root);
                    float y=g.eye-fall[i]-edge*10+Mathf.Sin(phase)*14;
                    // Place the part under the crown with staggered roots.
                    // Let the finer edge locks surface between the long waves.
                    if(i==1 && (id=="claude"||id=="qwen"||id=="glm"))
                        y+=6+7*Mathf.Sin(phase*2.27f);
                    float size=Mathf.Lerp(15.1f,28.1f,fan)*(.94f+.21f*Mathf.Cos(phase+i*.52f));
                    if(i==count-1){size=0;x+=bend*1.24f*Mathf.Cos(phase);z+=11;y+=33*Mathf.Sin(phase);}
                    else if(i==count-2)size*=.68f;
                    path[i]=new(x,y,z,i==0?1:size);
                }
                path=CrownFan(path,j,g,part,phase);
                count=path.Length;
                Lock(Row.Mantle,j%4==0?g.light:j%3==1?g.shade:g.baseTone,.49f+.052f*Mathf.Sin(phase),path);
                if(j%3!=0){
                    for(int i=0;i<count;i++){
                        var v=path[i];
                        float loosen=Ramp(i,1,6);
                        v.x+=v.w*.48f+Mathf.Sin(phase+i)*8*loosen;v.z-=v.w*(.18f+.23f*loosen);
                        v.w*=.28f;if(i==count-1){v.y+=43;v.x-=14;}
                        path[i]=v;
                    }
                    Lock(Row.Mantle,g.light,.31f,path);
                }
            }
        }

        // One envelope for the original head, side locks and new front.
        // Coordinates here are in the unposed model's millimetres.
        static float FringeDepth(float x,float y)
        {
            float a=Mathf.Abs(x-2),h=Mathf.Max(0,y-1266);
            float temples=17*Ramp(a,56,97)*(1-Ramp(y,1260,1356)) + 5*Ramp(a,50,77)*(1-Ramp(y,1220,1260));
            float z=115-.0054f*a*a-.000000094f*a*a*a*a+temples
                -h*h*(.0039f+.00000017f*h*h)+6*Ramp(y,1310,1350);
            // Roll the new roots and the hair underneath around the same
            // rail. Its tilt is included in the projected arc.
            float rim=1378.5f-.00438f*x*x;
            float seat=Ramp(y,rim-14,rim+1)*(1-Ramp(Mathf.Abs(x),66,85));
            return z-seat*Mathf.Max(0,z-(46-.00535f*x*x));
        }

        static Vector3 SeatBlondRoot(Vector3 p)
        {
            if(p.y<1152 || p.y>1384 || p.z<12 || Mathf.Abs(p.x)>110)return p;
            float a=Mathf.Abs(p.x-2);
            float outer=Ramp(a,45,63);
            float fade=Ramp(p.y,1227-75*outer,1249-73*outer)
                *(1-Ramp(p.y,1371,1384))*(1-Ramp(a,92,108))*Ramp(p.z,12,35);
            float limit=FringeDepth(p.x,p.y)-7-4*outer-5*Ramp(p.y,1348,1373);
            p.z-=fade*Mathf.Max(0,p.z-limit);
            return p;
        }

        // The part is a single surface up to the split line. Neighbouring
        // panels duplicate only the UV seam, sampling the same edge position,
        // head weight and displacement. No overlapping tubes at the roots.
        void VampireFringe(CutGuide g)
        {
            // Ordered in unposed head space, millimetres, from her left to right.
            float[] edge={-106,-89,-64,-51,-19,-8,27,39,62,72,92,107};
            float[] tip={-98,-73,-63,-46,-17,-8,38,60,69,75,96};
            float[] hem={1158,1161,1208,1219,1207,1198,1213,1221,1210,1164,1154};
            const float split=1250;
            int lateral=DesktopQuality.Level==0?8:14;
            int roots=DesktopQuality.Level==0?18:32;
            int ends=DesktopQuality.Level==0?9:16;
            int width=lateral+1,rows=roots+ends;
            var weight=new BoneWeight{boneIndex0=skull,weight0=1};
            for(int lane=0;lane<tip.Length;lane++){
                float lo=edge[lane],hi=edge[lane+1];
                float phase=Mathf.Sin(lane*2.37f+.31f);
                int start=points.Count;
                for(int j=0;j<=rows;j++){
                    float t=Mathf.Min(1,j/(float)roots);
                    float release=Mathf.Max(0,(j-roots)/(float)ends);
                    bool side=lane<2 || lane>=tip.Length-2;
                    float taper=Mathf.Pow(release,side?2.56f:1.95f+.61f*phase);
                    float f=Mathf.Sin(Mathf.PI*t);
                    float path=t*.65f+.35f*release;
                    for(int i=0;i<=lateral;i++){
                        float s=i/(float)lateral;
                        float u=2*s-1;
                        float e=Mathf.Lerp(lo,hi,s);
                        // A narrow part under the circlet fans around the skull.
                        // Farther from the part the path starts horizontally,
                        // then turns down beside the eye. Both sides of every
                        // seam evaluate the same curve from the same e.
                        float q=(e-3)/109;
                        float origin=3+5*q;
                        float spread=1-Mathf.Pow(1-t,1.48f+1.81f*q*q);
                        float outer=Ramp(Mathf.Abs(q),.56f,1);
                        float wave=7.8f*Mathf.Sin(2.65f*t+2.18f*q+.32f)+3.1f*q-.8f;
                        float x=Mathf.Lerp(origin,e,spread)+f*f*wave*(1-outer);
                        // Let the two wider locks turn out early and fold back at
                        // the brow, leaving the centre forelock on a slight bend.
                        float arc=f*(1-t)*Ramp(t,0,.24f);
                        x+=arc*(8.2f*Mathf.Sin(5.9f*q+.15f)+5.4f*Mathf.Sin(9.1f*q+1.44f))*(1-outer);
                        float y=1381-131*t+109*q*q*t*(1-t)*(1-t)+outer*3*f*f;
                        if(j>roots){
                            float mid=.5f*(lo+hi);
                            x=Mathf.Lerp(e,Mathf.Lerp(mid,tip[lane],.67f+.33f*release),taper);
                            y=Mathf.Lerp(split,hem[lane],release);
                            // Curl the entire lock around the cheek together.
                            // Its inner edge must not cut across the eyelid.
                            if(side){
                                float curl=Mathf.Clamp01((1212-y)/58);
                                x-=Mathf.Sign(x)*curl*curl*(18+14*curl);
                            }
                        }
                        // Keep the converging tips inside the rail's thickness.
                        float z=FringeDepth(x,y);
                        if(t<.20f)z=Mathf.Max(z,45.5f-.006f*x*x);
                        z-=5*Ramp(Mathf.Abs(q),.81f,1)*Ramp(t,.08f,.30f)*(1-Ramp(t,.50f,.98f));
                        float across=u+.32f*Mathf.Sin(4.2f*path+phase*2)*(1-u*u);
                        float crest=Mathf.Pow(Mathf.Max(0,1-across*across),1.25f);
                        float grain=crest*(1+.24f*phase+.14f*u+.06f*Mathf.Sin(7*u+4*path));
                        float trough=across-.36f*phase-.13f*Mathf.Sin(6*t+phase);
                        float splitLight=Ramp(hi-lo,14,27)*(1-Ramp(Mathf.Abs(trough),0,.32f));
                        float lift=Ramp(t,.015f,.26f)*(1-taper);
                        grain*=1-.44f*splitLight*Ramp(path,.03f,.24f)*(1-Ramp(path,.57f,.96f));
                        z+=4.75f*grain*lift-4*release*release;
                        if(side)z-=7*Ramp(release,.6f,1);
                        points.Add(new Vector3(x,y,z)*.001f);
                        skin.Add(weight);
                        float luster=.88f+.106f*grain+.043f*phase+.025f*Mathf.Sin(path*8+lane);
                        luster-=lift*(.083f*splitLight+.124f*Ramp(Mathf.Abs(across),.75f,1));
                        luster-=.109f*(1-Ramp(t,0,.39f));
                        luster+=.074f*lift*crest*Mathf.Cos(8*across+2*path+.52f*phase);
                        finish.Add(Surface(g.baseTone,luster,HairLayer));
                        flow.Add(new Vector2(across*.91f,path));
                        // Use distance from the shared split, not the fraction
                        // of a lock, or short strands overtake the long ones.
                        float loose=Ramp(split-y,4,69);
                        bend.Add(new Vector4(0,-2+.15f*phase*loose*loose,.19f*Ramp(t,.63f,1)+.44f*loose,0));
                        layerNormals.Add(Vector3.forward);
                        if(i==0||j==0)continue;
                        int a0=points.Count-width-2;
                        indices.Add(a0);indices.Add(a0+width);indices.Add(a0+1);
                        if(j<rows){
                            indices.Add(a0+1);indices.Add(a0+width);indices.Add(a0+width+1);
                        }
                    }
                }
                // Sample the actual surface in both directions. Keep the
                // normals at gathering lines closer to the scalp curvature.
                int first=layerNormals.Count-width*(rows+1);
                for(int j=0;j<=rows;j++)for(int i=0;i<=lateral;i++){
                    int a=start+j*width+i;
                    if(j==rows){layerNormals[first+j*width+i]=layerNormals[first+(j-1)*width+i];continue;}
                    var dx=points[i<lateral?a+1:a]-points[i>0?a-1:a];
                    var dy=points[a+width]-points[j>0?a-width:a];
                    var normal=Vector3.Cross(dy,dx).normalized;
                    Vector3 p=points[a]*1000;
                    var baseNormal=new Vector3(.012f*(p.x-4),.010f*Mathf.Max(0,p.y-1266),1).normalized;
                    layerNormals[first+j*width+i]=Vector3.Lerp(baseNormal,normal,.53f).normalized;
                }
            }
        }


        // The two sides of a gathered tail must turn together. On the
        // imported mesh the inner edge jumped to the spine at collar height
        // while the outside still followed the head, folding the tail over.
        static float TailFollow(float y)=>Ramp(y,942,1240);
        static BoneWeight TailSkin(float y,int head,int torso){
            float h=TailFollow(y);
            return CastHair.Blend(head,h,torso,1-h,0,0,0,0);
        }

        internal static void BindTwinTails(System.Collections.Generic.List<Vector3> vertices,
            System.Collections.Generic.List<BoneWeight> skin,int head,Transform[] bones)
        {
            int torso=System.Array.FindIndex(bones,t=>t.name=="mixamorig:Spine2");
            if(head<0 || torso<0)return;
            for(int k=0;k<vertices.Count;k++){
                var p=vertices[k]*1000;
                float x=Mathf.Abs(p.x);
                if(p.y<933 || p.y>1280 || x<83 || p.z>-7)continue;
                var old=skin[k];
                if(old.boneIndex0!=head && old.boneIndex0!=torso)continue;
                float lower=1-Ramp(p.y,1030,1134);
                float area=Ramp(x,90,108)*Ramp(-p.z,9+34*lower,32+43*lower)
                    *Ramp(p.y,933,1008)*(1-Ramp(p.y,1240,1280));
                if(area<=0)continue;
                if(area>=1){skin[k]=TailSkin(p.y,head,torso);continue;}
                float follow=TailFollow(p.y);
                float h=(old.boneIndex0==head?old.weight0:0)+(old.boneIndex1==head?old.weight1:0);
                float chest=(old.boneIndex0==torso?old.weight0:0)+(old.boneIndex1==torso?old.weight1:0);
                float extra=Mathf.Max(0,1-h-chest)*(1-area);
                int other=old.boneIndex1!=head && old.boneIndex1!=torso?old.boneIndex1:old.boneIndex2;
                skin[k]=CastHair.Blend(head,Mathf.Lerp(h,follow,area),torso,Mathf.Lerp(chest,1-follow,area),
                    other,extra,0,0);
            }
        }

        // The meridian runs from the nape, over the occiput, to the crown.
        // Each section sweeps around the head towards its own bow. Adjacent
        // sections use the same edge positions, but have independent grain.
        void TwinPart(CutGuide g)
        {
            float[] cuts={-99,-79,-64,-50,-36,-20,-9,11,24,35,54,66,78,92,104,115};
            int along=DesktopQuality.Level==0?18:30;
            int across=DesktopQuality.Level==0?8:12;
            int stride=across+1;
            foreach(int side in new[]{-1,1}){
                for(int lockId=0;lockId<cuts.Length-1;lockId++){
                    float phase=Mathf.Sin(2.31f*lockId+1.6f*side);
                    int first=points.Count,normalStart=layerNormals.Count;
                    for(int j=0;j<=along;j++){
                        float step=j/(float)along;
                        float t=step*(.46f+.54f*step);
                        float dist=103*t;
                        float root=Ramp(dist,0,10);
                        float bow=Ramp(dist,69,103);
                        float gather=t*(.20f+.53f*t);
                        // Fade side differences as the lines converge. Continuing
                        // the full wave underneath the bow would invert the last rings.
                        float stagger=side*Ramp(dist,0,38)*3.83f*(1-bow);
                        for(int i=0;i<=across;i++){
                            float u=i/(float)across,v=2*u-1;
                            float phi=Mathf.Lerp(cuts[lockId],cuts[lockId+1],u);
                            float part=2.6f*Mathf.Sin(.092f*phi+.31f)+1.44f*Mathf.Sin(.267f*phi+.61f);
                            float x=side*dist+part*(1-Ramp(t,0,.39f));
                            float sweep=2.65f*Mathf.Sin(.046f*phi+1.6f*t+side*.49f)
                                +1.26f*Mathf.Sin(.108f*phi+2.2f*t+side);
                            float angle=Mathf.Lerp(phi,47,gather)+4*t*(1-t)+Mathf.Sin(Mathf.PI*t)*sweep
                                +stagger*Mathf.Sin(.074f*phi+1.4f);
                            float a=angle*Mathf.Deg2Rad;
                            float sin=Mathf.Sin(a),cos=Mathf.Cos(a);
                            float x2=x*x;
                            float radius=124.9f+5.1f*sin+1.12f*Mathf.Sin(2*a)
                                -.0017f*x2-.00000049f*x2*x2;
                            float strand=v+(.36f*phase+.21f*Mathf.Sin(5*t+phase))*(1-v*v);
                            float body=1-strand*strand;
                            float ridge=body*(.88f+.12f*phase+.06f*strand);
                            float trace=strand-.33f*phase-.18f*Mathf.Sin(3*t+phase);
                            float split=(1-Ramp(Mathf.Abs(trace),0,.31f))*Ramp(cuts[lockId+1]-cuts[lockId],10,20);
                            ridge*=1-.38f*split*Ramp(t,0,.31f)*(1-Ramp(t,.56f,1));
                            float shape=root*(1-bow);
                            radius+=shape*2.5f*ridge+1.95f*root-7*bow-.82f*(1-Ramp(dist,0,5));
                            // The outer edges return beneath the original hairline.
                            float hairline=-52+13*Ramp(dist,24,85);
                            radius-=25*(1-Ramp(angle,hairline-12,hairline+13))+16*Ramp(phi,100,115);
                            float y=1255+radius*sin,z=-9-radius*cos;
                            var p=new Vector3(x,y,z)*.001f;
                            points.Add(p);
                            skin.Add(new BoneWeight{boneIndex0=skull,weight0=1});
                            float tone=.928f+.086f*shape*ridge+.029f*phase*shape
                                -.062f*(1-Ramp(dist,0,4.4f))-.081f*bow-.091f*split*shape;
                            float thread=strand-.56f*phase+.16f*Mathf.Sin(5*t+phase);
                            tone+=shape*(.039f*Mathf.Sin(9.4f*strand+1.2f*t+phase)+.029f*Mathf.Cos(15*strand-4*t));
                            tone-=.135f*shape*(1-Ramp(Mathf.Abs(thread),.016f,.195f));
                            tone-=.048f*Ramp(Mathf.Abs(strand),.69f,1)*(.60f+.40f*shape);
                            finish.Add(Surface(g.baseTone,tone,HairLayer));
                            // Keep the part just inside the 2..3 UV range for SweptBlonde.
                            flow.Add(new Vector2(strand,2.018f+.982f*t));
                            bend.Add(Vector4.zero);
                            layerNormals.Add(new Vector3(.0086f*x,sin,-cos).normalized);
                            if(i==0 || j==0)continue;
                            int k=points.Count-stride-2;
                            int b=k+(side>0?1:stride),c=k+(side>0?stride:1);
                            indices.Add(k);indices.Add(b);indices.Add(c);
                            indices.Add(c);indices.Add(b);indices.Add(k+stride+1);
                        }
                    }
                    for(int j=0;j<=along;j++)for(int i=0;i<=across;i++){
                        int k=j*stride+i,m=first+k;
                        Vector3 dx=points[j==along?m:m+stride]-points[j==0?m:m-stride];
                        Vector3 dy=points[i==across?m:m+1]-points[i==0?m:m-1];
                        // The narrowest faces are a fraction of a square millimetre.
                        Vector3 n=Vector3.Cross(dy*1000,dx*1000).normalized*side;
                        int h=normalStart+k;
                        layerNormals[h]=Vector3.Lerp(layerNormals[h],n,.32f).normalized;
                    }
                }
            }
        }

        // A few raised sections cross the flatter swept grain, leading to
        // the knot. Keep the nape clear and the crown under the diadem.
        void GatheredHair(CutGuide g)
        {
            foreach(int s in new[]{-1,1}){
                Vector4 P(float x,float y,float z,float w)=>new(s*x,y,z,w);
                for(int i=0;i<3;i++){
                    float a=i*15;
                    Lock(Row.Gather,i==1?g.light:g.baseTone,.36f,
                        P(85,1219+a,60-a,0),P(104,1266+a,45-a,9),
                        P(102,1308+a*.65f,19-a,12),P(92,1332+a*.42f,-18-a*.61f,10),
                        P(91,1336,-70,0));
                }
                Lock(Row.Gather,g.baseTone,.37f,P(58,1346,33,1),P(87,1313,57,12),
                    P(100,1277,56,14),P(103,1244,53,13),P(103,1211,44,10),
                    P(105,1182,34,6),P(92,1163,33,0));
                Lock(Row.Gather,g.shade,.34f,P(72,1340,23,1),P(98,1303,33,12),
                    P(109,1275,35,15),P(110,1244,35,12),P(110,1219,32,8),
                    P(110,1192,22,0));
                Lock(Row.Gather,g.light,.31f,P(74,1328,42,1),P(95,1297,55,5),
                    P(106,1261,49,7),P(108,1227,44,6),P(106,1190,35,0));
                // Front and outside of the tie. The small wing is in front
                // of this layer, so the hair must tuck behind it at eye level.
                Lock(Row.Tie,g.baseTone,.39f,P(104,1334,-53,1),P(125,1350,-33,10),
                    P(142,1324,-26,12),P(153,1281,-29,14),P(155,1230,-35,12),
                    P(152,1194,-38,10),P(155,1140,-45,6),P(171,1080,-40,0));
                Lock(Row.Tie,g.light,.32f,P(106,1336,-50,1),P(134,1349,-33,6),
                    P(154,1315,-32,10),P(165,1277,-29,9),P(171,1235,-36,7),
                    P(173,1166,-44,5),P(174,1089,-41,0));
                Lock(Row.Tie,g.baseTone,.43f,P(106,1338,-61,1),P(134,1360,-39,9),
                    P(155,1340,-37,13),P(170,1303,-38,14),P(178,1264,-42,12),
                    P(174,1227,-45,10),P(174,1185,-42,7),P(183,1120,-42,0));
                Lock(Row.Tie,g.baseTone,.37f,P(113,1342,-67,1),P(141,1362,-43,10),
                    P(165,1341,-45,13),P(181,1300,-49,14),P(189,1251,-50,12),
                    P(182,1188,-47,8),P(179,1132,-45,5),P(198,1072,-39,0));
                Lock(Row.Tie,g.light,.30f,P(124,1365,-71,0),P(151,1354,-48,5),
                    P(177,1326,-49,6),P(194,1278,-56,7),P(197,1237,-51,5),
                    P(188,1173,-45,3),P(194,1129,-47,0));
                for(int j=0;j<6;j++){
                    float phase=1.56f+.44f*j;
                    float u=Mathf.Sin(phase),v=Mathf.Cos(phase);
                    float offset=4*Mathf.Sin(j*3.63f+s);
                    float width=j==1||j==4?9:13;
                    Lock(Row.Tie,j==1?g.light:j==3?g.shade:g.baseTone,.39f,
                        P(112,1332,-76,1),P(131+12*u,1368+u*4,-79+32*v,9),
                        P(140+29*u,1352+offset,-84+48*v,width),
                        P(145+41*u,1310+offset,-84+62*v,width*1.12f),
                        P(150+47*u,1265,-87+62*v,width),
                        P(154+43*u,1211,-91+51*v,width*.83f),
                        P(153+44*u,1152+offset,-92+47*v,width*.54f),
                        P(168+47*u,1090+offset*5,-88+49*v,0));
                }
            }
        }

        // Grok's tied tails must leave the nape visible.
        void TwinFalls(CutGuide g)
        {
            foreach(int s in new[]{-1,1}){
                Vector3[] centre=new Vector3[]{
                    new(122,1332,-81),new(136,1304,-132),new(149,1201,-141),
                    new(136,1123,-126),new(169,1058,-117),new(221,984,-99),
                    new(216,907,-76),new(250,843,-57),new(275,780,-68),new(247,729,-101)
                };
                for(int j=-4;j<=4;j++){
                    int n=centre.Length-((s*j+4)%3);
                    var path=new Vector4[n];float phase=j*.85f+s*1.23f;
                    for(int i=0;i<n;i++){
                        var v=centre[i];
                        float t=i/(n-1f),f=Ramp(t,.01f,.38f);
                        float side=j*13f*(.33f+.67f*f);
                        float x=v.x+side+(6+17*t)*Mathf.Sin(phase+i*1.23f);
                        float z=v.z+.008f*side*side-8*Mathf.Cos(phase+i*.74f);
                        if(i==1 || i==2)z-=9;
                        float y=v.y+9*Mathf.Cos(phase)*t;
                        if(i==n-1){x+=Mathf.Sin(phase+4)*33;y+=29*Mathf.Cos(phase);z+=17;}
                        path[i]=new(s*x,y,z,i==0?1:i==n-1?0:(10f+7*t)*((j==1||j==-3||Mathf.Abs(j)==4?.51f:1.12f)+.17f*Mathf.Cos(phase+i)));
                    }
                    Lock(Row.Mantle,j%3==1?g.light:j==-2?g.shade:g.baseTone,.52f,path);
                }

            }
        }
    }
}
