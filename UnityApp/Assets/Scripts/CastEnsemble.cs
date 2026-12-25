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
            "gemini"=>new(1244,-7,156,126,97,-1,0x7156c9,0x9782ee,0x493894,0xd17cdc),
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
            if(row==Row.Curl)return;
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
                    if(twinBuns)lift*=.63f;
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
        bool draped,twinBuns,braided,ponytails;
        CutGuide cutGuide;
        CastHair.Section[] leftGuide,rightGuide;
        void PortraitLayers(string id,Transform[] bones)
        {
            int Bone(string name)=>System.Array.FindIndex(bones,t=>t.name==name);
            skull=Bone("mixamorig:Head");spine=Bone("mixamorig:Spine2");lower=Bone("mixamorig:Spine");
            curlL=Bone("Left curl");curlR=Bone("Right curl");
            if(skull<0||spine<0||lower<0||curlL<0||curlR<0)return;
            var g=cutGuide=Guide(id);
            twinBuns=id=="gemini";braided=id=="qwen";ponytails=id=="xai";
            draped=id!="openai"&&!braided;
            leftGuide=CastHair.Path(id,true);rightGuide=id=="qwen"?CastHair.Path(id,false):leftGuide;
            float y=g.eye,x=g.part,z=g.front;
            // Keep the fringe centred between the eyes. The top of the part
            // follows each original whorl, well above the visible parting.
            float rootX=x+(id switch{
                "claude"=>6,"openai"=>-8,"kimi"=>10,"gemini"=>-11,"xai"=>12,"qwen"=>-7,_=>4
            });
            int turn=g.sweep;
            // Different partings: Qwen's forehead stays open beside the braid,
            // and the sleep mask on GLM sits immediately above the fringe.
            float arch=id=="glm"?69:id=="qwen"?100:id=="xai"?111:118;
            float dip=id=="gemini"?2:id=="glm"?2:id=="openai"?1:id=="claude"?1:4;
            float r=id=="glm"?4:id=="qwen"?21:id=="gemini"?24:18;
            Lock(Row.Crown,g.baseTone,.51f,
                new(rootX,y+arch+11,z-r-7,1),new(rootX-7*turn,y+arch*.76f,z-r*.53f,10),
                new(x-11*turn,y+arch*.46f,z+2,16),new(x-7*turn,y+25,z+5,13),
                new(x+1*turn,y+dip+9,z+4,7),new(x+11*turn,y+dip,z+2,0));
            Lock(Row.Crown,g.light,.36f,
                new(rootX,y+arch*.93f,z-r*.84f,1),new(x-2*turn,y+arch*.58f,z+5,4.6f),
                new(x+turn,y+31,z+8,5),new(x+7*turn,y+16,z+7,3),new(x+16*turn,y+9,z+1,0));
            Lock(Row.Crown,g.shade,.48f,
                new(rootX+4*turn,y+arch,z-r-8,1),new(x+11*turn,y+arch*.76f,z-r*.41f,7),
                new(x+13*turn,y+arch*.45f,z-2,11),new(x+16*turn,y+26,z+1,9),
                new(x+21*turn,y+(id=="qwen"?22:13),z-3,0));
            foreach(int sign in new[]{-1,1}){
                bool open=id=="qwen"&&sign<0;
                float c=id=="glm"?6:id=="kimi"?-7:0;
                if(id=="gemini")c-=7;
                float side=g.edge*sign+c;
                float d=g.temple;
                if(!open && id!="glm"){
                    float edge=(id=="xai"?36:41)*sign+c;
                    Lock(Row.Crown,g.baseTone,.43f,
                         new(rootX+sign*7,y+arch+10,z-r-9,1),new(x+sign*25,y+arch*.77f,z-r*.65f,10),
                         new(edge,y+arch*.49f,(z+d)*.5f,14),new(edge+sign*8,y+34,d+8,10),
                         new(edge+sign*14,y+16,d+4,0));
                }
                if(!open && id!="glm"){
                    float offset=id=="xai"?14:id=="claude"?20:9;
                    Lock(Row.Crown,g.light,.35f,new(rootX+sign*8,y+arch-6,z-r-8,1),
                        new(x+sign*29,y+arch*.70f,z-r*.45f,4.6f),new(c+sign*43,y+45,d+10,4),
                        new(c+sign*51,y+30,d+11,3.5f),new(c+sign*57,y+offset,d+7,0));
                }
                float fringe=id=="qwen"?62:id=="glm"?47:75;
                Lock(Row.Cheek,g.baseTone,.57f,
                    new(c+sign*52,y+fringe+22,d-9,1),new(c+sign*66,y+fringe,d+1,11),
                    new(c+sign*72,y+23,d+3,14),new(c+sign*(id=="gemini"?84:74),y-5,d+2,12),
                    new(c+sign*(id=="gemini"?76:65),y-21,d+3,8),new(c+sign*50,y-31,d+8,0));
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
            if(ponytails||twinBuns)TwinFalls(g,ponytails);
            else Mantle(g,id);
        }

        void Hanging(string id,CutGuide g,int sign,float centre)
        {
            var path=sign<0?leftGuide:rightGuide;
            bool braid=id=="qwen"&&sign<0;
            int strands=braid?2:5;
            for(int k=0;k<strands;k++){
                var keys=new Vector4[path.Length+1];
                float phase=k*2.41f+sign*.53f;
                for(int i=0;i<path.Length;i++){
                    float t=i/(float)(path.Length-1);
                    var v=path[i];
                    float dx=braid?(k==0?-.75f:.75f):Mathf.Clamp((k-2)*.33f+.23f*Mathf.Sin(5*t+phase),-.91f,.91f);
                    float dz=braid?.53f:Mathf.Sqrt(1-dx*dx)*(.60f+.13f*Mathf.Sin(t*6+phase));
                    float size=braid?3.8f:(k==0||k==4?3.7f:k==2?12.7f:7.3f);
                    keys[i]=new Vector4(centre+sign*(v.x+v.rx*dx),v.y,v.z+v.rz*dz,
                        i==0?1:i==path.Length-1?size*.32f:size*(.91f+.12f*Mathf.Sin(t*5+phase)));
                }
                var last=keys[path.Length-1];
                keys[path.Length]=new(last.x+sign*(braid?2:9*Mathf.Sin(phase)-4),last.y-(braid?2:10+5*k),last.z+1,0);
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
                    float size=Mathf.Lerp(15.1f,28.1f,fan)*(.94f+.21f*Mathf.Cos(phase+i*.52f));
                    if(i==count-1){size=0;x+=bend*1.24f*Mathf.Cos(phase);z+=11;y+=33*Mathf.Sin(phase);}
                    else if(i==count-2)size*=.68f;
                    path[i]=new(x,y,z,i==0?1:size);
                }
                Lock(Row.Mantle,j%4==0?g.light:j%3==1?g.shade:g.baseTone,.52f+.06f*Mathf.Sin(phase),path);
                if(j%3!=0){
                    for(int i=0;i<count;i++){
                        var v=path[i];
                        v.x+=v.w*.52f+Mathf.Sin(phase+i)*8;v.z-=v.w*.41f;
                        v.w*=.28f;if(i==count-1){v.y+=43;v.x-=14;}
                        path[i]=v;
                    }
                    Lock(Row.Mantle,g.light,.31f,path);
                }
            }
        }

        // Grok's tied tails must leave the nape visible. Gemini's two colours
        // fan apart below the buns and cross behind the head before separating.
        void TwinFalls(CutGuide g,bool tails)
        {
            foreach(int s in new[]{-1,1}){
                Vector3[] centre=tails?new Vector3[]{
                    new(112,1329,-62),new(138,1281,-104),new(153,1191,-132),
                    new(136,1123,-126),new(169,1058,-117),new(221,984,-99),
                    new(216,907,-76),new(250,843,-57),new(275,780,-68),new(247,729,-101)
                }:new Vector3[]{
                    new(38,1370,-92),new(46,1322,-128),new(48,1255,-153),
                    new(60,1178,-207),new(99,1106,-263),new(147,1030,-306),
                    new(194,960,-328),new(210,879,-321),new(168,813,-321),new(176,735,-336)
                };
                for(int j=-4;j<=4;j++){
                    int n=centre.Length-((s*j+4)%3);
                    var path=new Vector4[n];float phase=j*.85f+s*1.23f;
                    for(int i=0;i<n;i++){
                        var v=centre[i];
                        float t=i/(n-1f),f=Ramp(t,.01f,.38f);
                        float side=j*(tails?13f:12.8f)*(.33f+.67f*f);
                        float x=v.x+side+(6+17*t)*Mathf.Sin(phase+i*1.23f);
                        float z=v.z+.008f*side*side-10*Mathf.Cos(phase+i*.74f);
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
