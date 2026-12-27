using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        // Hair uses the same renderer as the costume trim. Each cross section
        // has an explicit comb direction, so the pigment follows even a curl
        // that doubles back. Control points are millimetres in the bind pose.
        const int HairLayer=7;
        enum Row { Crown, Cheek, Curl, Mantle, Outside, Side, Gather, Tie }
        readonly List<Vector2> flow=new();
        readonly List<Vector4> bend=new();
        readonly List<Vector3> layerNormals=new();
        int skull,spine,lower,curlL,curlR;
        static float Ramp(float t,float a,float b)=>FocusMotion.Ease(t,a,b);

        BoneWeight BindLayer(Row row,Vector3 p)
        {
            if(row==Row.Crown || row==Row.Cheek || row==Row.Gather)
                return new BoneWeight{boneIndex0=skull,weight0=1};
            if(row==Row.Curl){
                if(cutGuide!=null)return HangingBind(p);
                int stem=p.x<0?curlL:curlR;
                float f=Ramp(1210-p.y,0,95);
                float tip=Ramp(1210-p.y,58,150);
                float anchor=Ramp(p.y,1128,1206);
                return CastHair.Blend(skull,(1-f)*anchor,spine,(1-f)*(1-anchor),stem,f*(1-tip),stem+1,f*tip);
            }
            float edge=Ramp(Mathf.Abs(p.x),50,144);
            float head=Ramp(p.y,Mathf.Lerp(994,1094,edge),Mathf.Lerp(1248,1212,edge));
            if(twinBuns)head=Ramp(p.y,1034,1274);
            float low=Ramp(958-p.y,0,161)*.35f;
            return CastHair.Blend(skull,head,spine,(1-head)*(1-low),lower,(1-head)*low,0,0);
        }

        // Sample along the curve, not only at its control points. A crest
        // between two points used to punch an angular hole in a back lock.
        // Use a soft envelope so a tip that doubles back can still tuck in.
        float Clearance(Vector3 p,float width,float t)
        {
            float offset=Mathf.Max(width*.43f,2);
            float a=Shell(p.x-offset,p.y,p.z,-1);
            float b=Shell(p.x,p.y,p.z,-1);
            float c=Shell(p.x+offset,p.y,p.z,-1);
            float front=Mathf.Min(b,.5f*(a+c));
            float need=p.z-front;
            if(need==0 && a==p.z && b==p.z && c==p.z)return 0;
            float fade=Ramp(t,.046f,.18f)*(1-Ramp(t,.79f,1f));
            return Mathf.Clamp(need+2.6f,0,18)*fade;
        }

        // A narrow, independent edge curl with the same joints as the parent
        // section. Build it from transported frames, not another projection on
        // the original scan. The tip can peel off without sliding on a turn.
        readonly struct Filament
        {
            public readonly Vector3 centre,axis,normal;
            public readonly float width,depth;
            public readonly BoneWeight binding;
            public readonly Vector4 bend;
            public Filament(Vector3 p,Vector3 a,Vector3 n,float w,float d,BoneWeight bone,Vector4 motion){
                centre=p;axis=a;normal=n;width=w;depth=d;binding=bone;bend=motion;
            }
        }

        void SplitLock(Filament[] spine,Row row,int rgb,float seed,float sign)
        {
            bool longLock=row==Row.Mantle||row==Row.Outside||row==Row.Curl;
            bool rear=row==Row.Mantle;
            float lobe=Mathf.Sin(seed*1.73f);
            int count=spine.Length-1;
            int begin=Mathf.RoundToInt(count*(.115f+.069f*lobe));
            int end=count-Mathf.FloorToInt((longLock?.09f:.13f)*(1+lobe)*count);
            int steps=6;
            // Spacing, curl and tip colour belong to the particular haircut.
            (float air,float arc,int glint)=haircut switch {
                "openai"=>(9,4.6f,0xe0e6ff),   // silver, loose and light
                "claude"=>(13,6.8f,0xff9253), // long copper waves
                "glm"=>(7,2.8f,0x414663),   // straight, midnight blue underlayer
                "kimi"=>(10,5.5f,0xf6edff),
                "qwen"=>(8,3.7f,0x8ac4ff),   // keep the plait compact
                "gemini"=>(15,6.5f,0xb1a3ff),
                _=>(15,8.1f,0xffedc8)
            };
            float flip=(seed>0?1:-1)*sign;
            if(!longLock){air*=.28f;arc*=.30f;}
            if(row==Row.Curl){air*=.62f;arc*=.63f;}
            int last=-1;
            Vector3 tip=spine[end].centre-spine[end-1].centre;
            tip.Normalize();
            for(int k=begin;k<=end;k++){
                var s=spine[k];
                float t=(k-begin)/(float)(end-begin);
                float progress=k/(float)count;
                float release=Ramp(t,.53f,.99f);
                float wave=Mathf.Sin(6.3f*t+seed);
                float u=.40f+.21f*wave+.41f*release;
                float z=Mathf.Sqrt(Mathf.Max(.014f,1-u*u));
                float width=Mathf.Min(s.width*.172f,longLock?2.85f:1.61f);
                float swell=Ramp(t,.01f,.22f)*(1-Ramp(t,.71f,1));
                width=Mathf.Max(.015f,(width+release*.92f)*swell);
                float horizontal=flip*(u*s.width+release*air*(.81f+.23f*wave));
                float lift=z*s.depth+arc*release+(Ramp(t,.02f,.36f)-.70f)*width
                    -1.9f*(1-Ramp(t,.04f,.26f));
                Vector3 axis=s.axis;
                Vector3 o=s.centre+axis*horizontal+s.normal*lift+tip*(release*air*(.43f+.36f*lobe));
                float glimmer=(.19f+.28f*Ramp(t,.2f,.84f))*(.80f+.2f*wave);
                var color=Vector4.Lerp(Surface(rgb,1,HairLayer),Surface(glint,1,HairLayer),glimmer);
                if(longLock)color=Vector4.Lerp(color,Surface(cutGuide.end,1,HairLayer),.66f*Ramp(cutGuide.eye-o.y,90,430));
                int start=points.Count;
                for(int j=0;j<steps;j++){
                    float theta=j*Mathf.PI*2/steps;
                    float x=Mathf.Sin(theta),y=Mathf.Cos(theta);
                    points.Add((o+width*(x*axis+.47f*y*s.normal))*.001f);
                    skin.Add(s.binding);
                    layerNormals.Add((s.normal*y+axis*(.47f*x)).normalized);
                    var tint=color*(.922f+.125f*y+.046f*x);
                    tint.w=HairLayer;
                    finish.Add(tint);
                    var floating=s.bend;
                    floating.y=-2+(.79f*flip+.21f*seed*.2f)*Ramp(t,.14f,.89f);
                    if(!longLock)floating.z*=1.24f;
                    bend.Add(floating);
                    flow.Add(new Vector2(x,progress));
                }
                if(last>=0)Band(last,steps,false);
                last=start;
            }
        }

        // A narrow curved leaf peels away from the parent section and
        // catches up later. Its root is buried inside the main lock.
        void Feather(Filament[] path,int rgb,float seed,bool fringe,bool second){
            int n=path.Length-1;
            float side=seed<0?-1:1;
            if(second)side=-side;
            int first=Mathf.Max(1,(int)(n*(second?.34f:.13f)));
            int end=n-(int)(n*((fringe?.122f:.063f)+(second?.04f:.085f)*Mathf.Abs(seed)));
            int previous=-1;
            const int sides=7;
            for(int k=first;k<=end;k++){
                var f=path[k];
                float t=(k-first)/(float)(end-first);
                float grow=Ramp(t,0,.22f),free=Ramp(t,.30f,.97f);
                float spread=fringe?(second?3.2f:5.6f):second?5:7.5f;
                float drift=side*(.46f+Mathf.Abs(seed)*.54f);
                float fan=spread*free*drift;
                float hook=Mathf.Sin(t*3.5f+seed*1.9f);
                float width=(second?1.12f:fringe?2.5f:2.1f)*grow*(1-Ramp(t,.48f,1));
                width=Mathf.Max(.025f,width*(1+.15f*hook));
                var along=(path[k].centre-path[k-1].centre).normalized;
                float reach=second?.64f:.48f;
                var p=f.centre+f.axis*(side*f.width*(reach+.18f*hook)+fan)
                    +f.normal*(f.depth*(second?.79f:.96f)*grow+1.7f*free+.69f*grow*hook)
                    +along*(free*(fringe?.9f:2.4f)*(1+seed));
                var field=f.bend;
                field.y=-2+drift*Ramp(t,.09f,.85f);
                field.z*=second?1.27f:1.08f;
                int start=points.Count;
                for(int j=0;j<sides;j++){
                    float a=2*Mathf.PI*j/sides,u=Mathf.Sin(a),v=Mathf.Cos(a);
                    points.Add((p+width*(f.axis*u+.39f*f.normal*v))*.001f);
                    skin.Add(f.binding);
                    layerNormals.Add((f.normal*v+.39f*f.axis*u).normalized);
                    finish.Add(Surface(rgb,.94f+.079f*v+.033f*u,HairLayer));
                    flow.Add(new Vector2(u,(float)k/n));
                    bend.Add(field);
                }
                if(previous>=0)Band(previous,sides,false);
                previous=start;
            }
        }

        void Lock(Row row,int rgb,float scale,params Vector4[] path)
        {
            // FitGuide mutates its input. The fine companion is derived from
            // the main lock; start both fits in the original guide space.
            bool bound=row==Row.Gather || row==Row.Tie;
            if(cutGuide!=null && !bound){
                if(row==Row.Mantle)path=(Vector4[])path.Clone();
                if(row!=Row.Crown || twinBuns)FitGuide(row,path);
            }
            bool back=row==Row.Mantle, free=row==Row.Outside;
            bool longHair=back||free||row==Row.Side;
            bool fine=scale<.36f;
            int samples=DesktopQuality.Level==0?3:bound?4:cutGuide!=null?(fine?5:6):(fine || longHair?4:5);
            int sides=bound || fine || DesktopQuality.Level==0?8:cutGuide!=null?12:longHair?10:12;
            int length=(path.Length-1)*samples;
            float phase=(rgb%89)*.071f;
            float sign=path[0].x<0?-1:1;
            var guide=row==Row.Side?new Vector3(sign,0,-.38f):
                      back?new Vector3(sign*.18f,0,-1):free?new Vector3(sign*.38f,0,1):
                      row==Row.Cheek?new Vector3(sign*.48f,0,1):Vector3.forward;
            Vector3 previous=Vector3.zero;
            int serial=++lockSerial;
            float offset=Mathf.Sin(serial*2.39996f+phase);
            bool detailed=cutGuide!=null && DesktopQuality.Level>0;
            bool escort=detailed && !fine && (back||row==Row.Curl||row==Row.Outside||
                (!ponytails && row==Row.Cheek && serial%2==0));
            bool leaf=!ponytails && DesktopQuality.Level>0 && !fine && (row==Row.Crown || row==Row.Cheek)
                && System.Array.Exists(path,section=>section.w>=9);
            var edge=escort||leaf?new Filament[length+1]:null;
            bool follow=back && cutGuide!=null && !braided && !twinBuns;
            var sections=new Vector4[length+1];
            var tangents=new Vector3[length+1];
            var lift=follow?new float[length+1]:null;
            for(int i=0;i<=length;i++){
                int k=Mathf.Min(i/samples,path.Length-2);
                float t=(i-k*samples)/(float)samples;
                var a=path[Mathf.Max(0,k-1)];var b=path[k];
                var c=path[k+1];var d=path[Mathf.Min(path.Length-1,k+2)];
                var f=2*a-5*b+4*c-d;var g=3*(b-c)+d-a;
                Vector4 section=b+.5f*t*(c-a+t*(f+t*g));
                sections[i]=section;
                tangents[i]=(Vector3)(c-a+t*(2*f+t*3*g));
                if(follow){
                    lift[i]=Clearance(section,section.w,i/(float)length);
                    if(dragon){
                        // Three short, upturned tips cross the long locks on
                        // the left of the nape. Keep the outer layer clear
                        // over the whole turn, including the gaps between tips.
                        float over=Ramp(section.y,807,907)*(1-Ramp(section.y,978,1095));
                        float lane=1-Ramp(Mathf.Abs(section.x+48),44,88);
                        float limit=-228+.26f*(section.y-940);
                        float liftOver=Mathf.Clamp(section.z-limit,0,49);
                        lift[i]=Mathf.Max(lift[i],over*lane*liftOver*Ramp(section.w,0,3));
                    }
                }
            }
            if(follow){
                for(int i=1;i<length;i++){
                    float shoulder=(lift[Mathf.Max(i-2,0)]+lift[Mathf.Min(i+2,length)])*.0625f;
                    sections[i].z-=shoulder+.25f*(lift[i-1]+lift[i+1])+.375f*lift[i];
                }
            }
            bool comb=back && cutGuide!=null && !ponytails;
            if(comb){
                CombRoots(sections,samples,fine);
                ClearNape(sections);
            }
            bool braidPath=back && braided && cutGuide!=null;
            if(braidPath){
                // Project over the braid first. A tapered smoothing kernel
                // removes the abrupt depth steps of its overlapping ridges.
                float[] profile=new float[length+1];
                for(int i=0;i<=length;i++){
                    Vector3 p=sections[i];
                    float clearance=19+8*(1-Ramp(Mathf.Abs(p.x),18,78));
                    profile[i]=Ridge(p)+clearance*Ramp(p.y,820,947)*(1-Ramp(p.y,1032,1140));
                }
                for(int i=1;i<length;i++){
                    float avg=0, weight=0;
                    for(int j=Mathf.Max(0,i-4);j<=Mathf.Min(length,i+4);j++){
                        float f=1-Mathf.Abs(j-i)/5f;
                        avg+=profile[j]*f;weight+=f;
                    }
                    sections[i].z-=avg/weight;
                }
            }
            for(int i=0;i<=length;i++){
                Vector4 section=sections[i];
                Vector3 p=section;
                Vector3 tangent=follow||braidPath?((Vector3)(sections[Mathf.Min(length,i+1)]-sections[Mathf.Max(0,i-1)])).normalized:tangents[i].normalized;
                // Pulled-back hair follows the curvature of the skull or the
                // ponytail instead of facing the front camera at every point.
                if(row==Row.Gather)guide=new Vector3(p.x*1.14f,(p.y-1257)*.95f,p.z+10);
                if(row==Row.Tie){
                    float axisX=Mathf.Lerp(133,154,Ramp(1350-p.y,0,126));
                    guide=new Vector3(p.x-sign*axisX,Mathf.Max(p.y-1312,0),p.z+87);
                }
                float emerge=comb?Ramp(i/(float)samples,.08f,twinBuns?1.95f:4.4f):1;
                if(comb){
                    float sideBend=(p.x-cutGuide.part)*.0071f;
                    float crownBend=(p.y-cutGuide.eye)*.006f;
                    guide=Vector3.Lerp(new Vector3(sideBend,crownBend,-1),new Vector3(sign*.18f,0,-1),Ramp(cutGuide.eye-p.y,-33,148));
                }
                var across=Vector3.Cross(guide,tangent).normalized;
                if(i>0){
                    // Transport the section around the returning ends without
                    // rolling the lock over when the tangent points at the viewer.
                    var transport=Vector3.ProjectOnPlane(previous,tangent).normalized;
                    if(Vector3.Dot(transport,across)<0)across=-across;
                    across=Vector3.Lerp(transport,across,bound?.61f:.32f).normalized;
                }
                previous=across;
                var normal=Vector3.Cross(tangent,across);
                float width=Mathf.Max(.035f,section.w);
                float depth=scale*width*(back?.74f:row==Row.Crown?.78f:.83f);
                if(cutGuide!=null)depth*=back?.85f:.80f;
                if(comb)depth*=.16f+.84f*emerge;
                bool tied=ponytails && (back||row==Row.Tie);
                var binding=tied?TailSkin(p.y,skull,spine):BindLayer(row,p);
                float progress=i/(float)length;
                float trail=Mathf.Clamp01((1240-p.y)/540f);
                float swing=longHair?Ramp(1240-p.y,5,124)*Ramp(-p.z,20,113):0;
                // The back hair spans the gap between two separately
                // skinned pigtails. Sampling either side can abruptly switch
                // bones. Use the continuous neck-to-spine curve in BindLayer.
                if(cutGuide!=null && back && !twinBuns && !tied){
                    var anchor=p;
                    if(braidPath)anchor.z+=(19+8*(1-Ramp(Mathf.Abs(p.x),18,78)))*Ramp(p.y,820,947)*(1-Ramp(p.y,1032,1140));
                    Support(anchor*.001f,ref binding,ref swing,ref trail);
                }
                if(free)swing=Mathf.Max(swing,Ramp(1205-p.y,10,239)*.82f);
                float fringe=0;
                // Ease in an asymmetrical, flattened cross section. Preserve
                // Gemini's established fringe length and its diaphanous ends.
                bool shaped=(detailed || cutGuide==null) && (longHair||row==Row.Curl||row==Row.Cheek||(!twinBuns && row==Row.Crown));
                // Distribute the tip responses along each individual spline.
                // Negative y is exclusive to cut strands. The source scan uses
                // [0,1] for its front locks. Keep the root fixed in both paths.
                float freedom=Ramp(progress,.14f,.98f);
                bool fringeLock=row==Row.Crown || row==Row.Cheek;
                float weight=braided && row==Row.Curl && sign<0?.32f:1;
                if(fringeLock)fringe=freedom*(row==Row.Cheek?1.06f:.76f);
                if(row==Row.Curl)fringe=weight*freedom*(fine?1.24f:.59f);
                if(row==Row.Tie)swing=.81f*Ramp(1260-p.y,0,178);
                if(longHair)swing=Mathf.Max(swing,Ramp(progress,.14f,.85f)*(free?.91f:.55f));
                float slip=(.67f*offset+.33f*Mathf.Sin(2.12f*serial))*freedom*weight;
                var motionField=new Vector4(swing,-2+slip,fringe,trail);
                float ribbon=shaped?Ramp(progress,.04f,.30f)*(1-Ramp(progress,.77f,1)):0;
                float roll=ribbon*(.22f*Mathf.Sin(6*progress+phase)+.18f*offset);
                var axis=across*Mathf.Cos(roll)+normal*Mathf.Sin(roll);
                var outward=normal*Mathf.Cos(roll)-across*Mathf.Sin(roll);
                width*=1+ribbon*(.082f*offset+.059f*Mathf.Sin(9*progress+phase));
                depth*=1-.24f*ribbon;
                if(fringeLock && !fine){
                    // Thin the trailing edge only. Keep the measured endpoint
                    // (and the coverage over the underlying face) unchanged.
                    width*=1-.15f*Ramp(progress,.41f,.88f);
                    depth*=1-.19f*Ramp(progress,.29f,.92f);
                }
                if(edge!=null)edge[i]=new Filament(p,axis,outward,width,depth,binding,motionField);
                int start=points.Count;
                for(int j=0;j<sides;j++){
                    float theta=2*Mathf.PI*j/sides;
                    float u=Mathf.Sin(theta),v=Mathf.Cos(theta);
                    float fold=ribbon*.102f*Mathf.Sin(7.1f*u+2.3f*progress+phase);
                    var vertex=p+axis*(width*u)+outward*(depth*v*(1+fold));
                    if(ponytails)vertex=SeatBlondRoot(vertex);
                    points.Add(vertex*.001f);skin.Add(binding);
                    float slope=ribbon*.19f*Mathf.Cos(7.1f*u+2.3f*progress+phase);
                    var strandNormal=(outward*v+axis*(scale*u-slope*v*v)).normalized;
                    if(comb && emerge<1)strandNormal=Vector3.Lerp(guide.normalized,strandNormal,.09f+.91f*emerge).normalized;
                    layerNormals.Add(strandNormal);
                    float stripe=.5f+.5f*Mathf.Sin(phase+progress*5.1f+u*4);
                    float diff=twinBuns?.93f+.07f*v+.045f*stripe:.82f+.115f*v+.093f*stripe;
                    diff*=cutGuide!=null?1.01f-.07f*Ramp(progress,.06f,.38f):.83f+.17f*Ramp(progress,.04f,.29f);
                    diff*=1-.065f*Ramp(Mathf.Abs(u),.60f,.97f);
                    var tone=Surface(rgb,diff,HairLayer);
                    if(cutGuide!=null && (longHair||row==Row.Curl)){
                        float tint=Ramp(cutGuide.eye-p.y,115,416);
                        if(twinBuns){
                            tint=Ramp(cutGuide.eye-p.y,34,266);
                            if(back){
                                tint=Ramp(cutGuide.eye-p.y,54+phase*6,355);
                                tone=Vector4.Lerp(tone,Surface(0x8070d9,diff,HairLayer),
                                    .50f*(1-Ramp(cutGuide.eye-p.y,51,239)));
                            }
                        }
                        tone=Vector4.Lerp(tone,Surface(cutGuide.end,diff,HairLayer),tint*.83f);
                    }
                    finish.Add(tone);
                    bend.Add(motionField);
                    flow.Add(new Vector2(u,progress));
                }
                if(i>0)Band(start-sides,sides,false);
            }
            if(escort)SplitLock(edge,row,rgb,offset*4.2f,sign);
            if(leaf){
                Feather(edge,rgb,offset,row==Row.Crown,false);
                if(serial%2==0 && DesktopQuality.Level==2)Feather(edge,rgb,offset,row==Row.Crown,true);
            }
        }

        void WhaleLayers(Transform[] bones)
        {
            int Bone(string name)=>System.Array.FindIndex(bones,t=>t.name==name);
            skull=Bone("mixamorig:Head");spine=Bone("mixamorig:Spine2");lower=Bone("mixamorig:Spine");
            curlL=Bone("Left curl");curlR=Bone("Right curl");
            if(skull<0||spine<0||lower<0||curlL<0||curlR<0)return;
            // Parting, staggered fringe and short, asymmetric split ends.
            Lock(Row.Crown,0x4265af,.48f,
                new(-4,1390,76,1),new(7,1375,106,6),new(12,1340,134,13),new(14,1310,149,14),
                new(13,1282,152,11),new(7,1262,151,7),new(-2,1251,148,3),new(-15,1246,140,0));
            Lock(Row.Crown,0x5374b6,.41f,
                new(5,1380,91,2),new(21,1357,118,6),new(28,1330,134,6),new(28,1300,141,6),
                new(26,1276,141,4),new(23,1263,139,2.5f),new(17,1254,137,0));
            Lock(Row.Crown,0x33549d,.32f,
                new(0,1370,100,1),new(0,1341,130,1.6f),new(1,1311,151,3),new(-2,1287,155,2.4f),
                new(-8,1265,151,2),new(-15,1256,145,1.2f),new(-23,1251,137,0));
            Lock(Row.Crown,0x4b71b8,.48f,
                new(-4,1390,78,1),new(-14,1363,115,7),new(-19,1334,132,10),
                new(-21,1302,144,10),new(-19,1276,145,9),new(-14,1258,142,5),new(-8,1254,138,0));
            Lock(Row.Crown,0x3a579c,.39f,
                new(-10,1379,89,1),new(-27,1357,115,5),new(-31,1338,123,6),new(-31,1312,137,5),
                new(-29,1291,139,3.5f),new(-28,1274,138,2.4f),new(-24,1262,137,0));
            Lock(Row.Crown,0x5477b8,.47f,
                new(-8,1390,76,1),new(-35,1361,108,7),new(-48,1336,117,10),new(-54,1307,125,10),
                new(-58,1282,121,7),new(-61,1267,117,4),new(-61,1257,112,0));
            Lock(Row.Crown,0x4969ad,.46f,
                new(8,1386,78,2),new(33,1360,109,7),new(48,1335,120,10),new(54,1310,125,11),
                new(59,1286,122,8),new(59,1271,117,5),new(56,1259,114,0));
            Lock(Row.Crown,0x3e5fa1,.32f,
                new(23,1370,92,2),new(32,1344,120,3),new(35,1320,134,3.5f),
                new(35,1302,136,3),new(33,1283,135,1.8f),new(36,1270,130,0));
            for(int s=-1;s<=1;s+=2){
                Vector4 P(float x,float y,float z,float width)=>new Vector4(x*s,y,z,width);
                float dy=s>0?4:-1;
                Lock(Row.Crown,0x3e5fa3,.43f,
                    P(23,1381,85,2),P(51,1358,104,10),P(65,1330,110,11),P(68,1305,116,10),
                    P(68,1276,118,7),P(68,1258,113,4),P(70,1247+dy,109,0));
                Lock(Row.Cheek,0x5174b9,.54f,
                    P(48,1365,91,1),P(74,1335,95,9),P(84,1306,102,12),P(85,1271,109,12),
                    P(81,1244,116,10),P(73,1225+dy,121,7),P(62,1216+dy,124,3.7f),P(50,1216+dy,121,0));
                Lock(Row.Cheek,0x3c5fa9,.44f,
                    P(56,1360,78,1),P(88,1320,87,8),P(96,1280,99,11),P(97,1247,100,10),
                    P(89,1222,103,9),P(78,1206+dy,113,7),P(60,1196+dy,119,3.9f),P(42,1196+dy,122,0));
                Lock(Row.Cheek,0x577fbf,.31f,
                    P(80,1311,84,1),P(91,1277,105,3),P(93,1245,110,4.5f),
                    P(88,1221,113,4),P(78,1204,117,2.5f),P(57,1188+dy,119,0));
                Lock(Row.Cheek,0x405fa5,.38f,
                    P(84,1271,89,2),P(102,1246,91,6),P(99,1210,86,7),
                    P(88,1191,96,5),P(71,1179+dy,103,2.6f),P(58,1173+dy,108,0));
                Lock(Row.Cheek,0x426aaa,.40f,
                    P(57,1350,67,1),P(83,1329,80,9),P(100,1292,87,10),P(108,1250,83,11),
                    P(109,1215,70,7),P(106,1194,67,5),P(99,1179+dy,71,3),P(88,1170+dy,81,0));
                Lock(Row.Cheek,0x607db8,.28f,
                    P(80,1334,75,1),P(99,1301,87,3),P(108,1264,90,3.4f),
                    P(112,1232,86,2.5f),P(109,1205+dy,81,1.6f),P(101,1186+dy,79,0));
                // Split front spirals attach to the two existing animated curl joints.
                Lock(Row.Curl,0x517cb8,.53f,
                    P(90,1230,74,1),P(96,1194,71,6),P(85,1159,81,9),P(71,1133,99,9),
                    P(64,1112,116,8),P(66,1092,124,6),P(80,1081,127,4),P(96,1085+dy,123,0));
                Lock(Row.Curl,0x3f65ab,.38f,
                    P(85,1208,72,1),P(92,1178,76,5),P(80,1147,94,6),P(73,1126,106,6),
                    P(77,1103,118,5),P(88,1081,121,5),P(86,1063,127,4),P(72,1053-dy,130,2),P(60,1055-dy,129,0));
                Lock(Row.Curl,0x668ac4,.32f,
                    P(76,1179,69,1),P(77,1150,91,3),P(65,1129,107,3.5f),P(58,1102,122,2.9f),
                    P(65,1083,128,2.2f),P(80,1071+dy,131,0));

                // Stagger the arcs around the shoulders, keeping holes between
                // them from the room camera. The two halves differ at the ends.
                float m=s>0?1:-1;
                Lock(Row.Outside,0x4168aa,.57f,
                    P(85,1278,-4,1),P(102,1215,4,13),P(118,1169,7,18),P(145,1126,2,20),
                    P(182,1096,-1,19),P(224,1070,-8,16),P(251,1040,-18,12),P(254,1010,-29,8),
                    P(235,990+dy,-50,4),P(215,987+dy,-65,0));
                Lock(Row.Outside,0x5079bb,.43f,
                    P(102,1218,-20,1),P(120,1172,0,7),P(139,1139,8,9),P(167,1113,9,8),
                    P(198,1100+m*6,11,6),P(219,1101+m*4,7,3.6f),P(234,1108+m*4,5,1.8f),P(239,1116+m*4,2,0));
                Lock(Row.Outside,0x385b9f,.49f,
                    P(103,1203,-32,1),P(127,1156,-14,14),P(159,1107,-17,19),
                    P(207,1079,-34,18),P(260,1051,-65,15),P(292+m*7,1017,-88,12),
                    P(297,981,-110,10),P(277,957+m*5,-127,6),P(249,947+m*6,-140,0));
                Lock(Row.Outside,0x4e75b2,.39f,
                    P(143,1126,-45,1),P(180,1091,-34,5),P(227,1066,-49,8),
                    P(269,1044,-65,7),P(304,1017,-95,5.5f),P(309,995,-102,3),P(300,975+m*9,-103,0));
                Lock(Row.Outside,0x385d9c,.53f,
                    P(160,1073,-62,2),P(203,1028,-61,12),P(226,987,-56,18),P(247,946,-72,21),
                    P(283,904,-93,19),P(301,864,-113,15),P(298,824,-122,12),
                    P(274,802,-133,8),P(244,798+m*12,-142,5),P(224,813+m*13,-152,0));
                Lock(Row.Outside,0x5781bb,.43f,
                    P(175,1052,-57,1),P(215,1011,-48,7),P(227,967,-49,11),P(253,925,-61,10),
                    P(275,892,-75,10),P(270,851,-85,9),P(248,831,-100,7),P(218,820,-120,4),
                    P(202,803+m*8,-133,0));
                Lock(Row.Outside,0x4a70b2,.42f,
                    P(215,982,-89,1),P(252,951,-72,5),P(282,924,-80,8),P(309,889,-106,7),
                    P(320,845,-132,5),P(309,812,-151,3),P(283,787+m*9,-165,0));
                Lock(Row.Outside,0x4167a6,.54f,
                    P(171,985,-122,2),P(201,940,-104,12),P(218,888,-101,14),P(217,854,-114,11),
                    P(193,816,-128,10),P(191,775,-145,8),P(215,749+m*10,-164,5),P(246,757+m*14,-180,0));

                // A split curl in front of the coarse shoulder ends. The
                // outside lip passes the tip before peeling back in depth.
                Lock(Row.Outside,0x4266a6,.51f,
                    P(117,1176,-12,1),P(136,1135,10,9),P(175,1096,17,15),
                    P(224,1060,14,19),P(239,1033,18,21),P(237,1008,10,17),
                    P(221,980+m*7,2,11),P(198,970+m*8,-9,6),P(178,972+m*12,-20,0));
                Lock(Row.Outside,0x567ab7,.47f,
                    P(146,1130,3,1),P(187,1089,18,8),P(236,1067,14,11),
                    P(264,1048,13,13),P(272,1024,7,11),P(262,1001,-2,9),
                    P(247,978+m*4,-14,7),P(248,954+m*5,-37,4),P(267,943+m*4,-59,0));
                Lock(Row.Outside,0x375c9c,.46f,
                    P(137,1136,-11,1),P(168,1093,7,9),P(198,1062,10,11),
                    P(215,1031,7,12),P(212,1006,5,9),P(198,988,-1,6),
                    P(173,981+m*5,-12,3.7f),P(161,987+m*7,-20,0));
                Lock(Row.Outside,0x6088c2,.34f,
                    P(172,1106,12,1),P(210,1078,22,3.2f),P(247,1053,23,5),
                    P(255,1025,23,5),P(248,1000,13,4),P(228,976,3,2.6f),
                    P(207,966+m*7,-6,0));
                Lock(Row.Outside,0x486da8,.45f,
                    P(96,1221,-20,1),P(125,1176,-8,13),P(149,1153,2,18),P(180,1131,2,17),
                    P(208,1123+m*3,-4,12),P(234,1125+m*5,-10,5),P(254,1134+m*8,-22,0));
                Lock(Row.Outside,0x355b97,.39f,
                    P(98,1220,0,1),P(126,1177,1,9),P(154,1153,5,12),P(177,1141,7,10),
                    P(201,1139+m*3,4,7),P(222,1145+m*4,1,4),P(231,1156+m*4,-4,0));
                Lock(Row.Outside,0x5a80ba,.31f,
                    P(108,1209,-1,1),P(136,1157,12,3.2f),P(161,1137,14,4),
                    P(192,1122+m*4,10,3),P(215,1121+m*3,8,1.6f),P(230,1127+m*5,5,0));
                Lock(Row.Outside,0x5d81bd,.33f,
                    P(201,1087,1,1),P(238,1072,17,3),P(272,1050,15,5),
                    P(290,1017+m*8,6,4.7f),P(286,987+m*8,-7,3),P(273,966+m*5,-13,0));
                // Carry the parting around the back of the ear. Side sections
                // use a lateral normal to avoid going edge-on in the work pose.
                Lock(Row.Side,0x4267a9,.44f,
                    P(39,1390,-10,1),P(78,1372,-30,7),P(100,1341,-32,12),
                    P(114,1303,-31,17),P(120,1257,-32,17),P(122,1210,-32,16),
                    P(116,1168,-40,11),P(119,1134,-58,7),P(145,1109+m*6,-72,0));
                Lock(Row.Side,0x4b74af,.48f,
                    P(47,1387,-27,1),P(75,1364,-51,9),P(94,1323,-56,12),
                    P(107,1271,-54,15),P(107,1222,-57,17),P(106,1180,-65,15),
                    P(114,1131,-71,12),P(148,1097,-74,9),P(179,1086+m*8,-80,0));
                Lock(Row.Side,0x395b9b,.41f,
                    P(35,1378,-42,2),P(61,1358,-67,9),P(77,1316,-78,12),
                    P(84,1265,-81,12),P(87,1214,-83,12),P(93,1170,-91,10),
                    P(112,1119,-91,7),P(143,1085+m*10,-95,0));
                Lock(Row.Side,0x6486c0,.31f,
                    P(75,1350,-45,1),P(106,1320,-47,3),P(115,1283,-45,4),
                    P(118,1236,-46,4),P(115,1195,-50,3),P(111,1168+m*5,-55,0));

                // Broad, shallow ribbons combed over the rear dome.
                Lock(Row.Mantle,0x436bb0,.52f,
                    P(4,1392,-29,1),P(16,1366,-76,11),P(23,1303,-102,16),P(25,1241,-105,19),
                    P(20,1176,-115,23),P(31,1116,-121,22),P(49,1069,-133,21),P(73,1011,-165,17),
                    P(73,959,-194,13),P(57,913,-229,9),P(30,876+m*16,-242,0));
                Lock(Row.Mantle,0x5277b6,.41f,
                    P(28,1386,-33,1),P(42,1336,-84,11),P(60,1264,-93,17),P(66,1206,-95,19),
                    P(63,1158,-105,19),P(72,1106,-115,18),P(115,1045,-112,18),
                    P(132,984,-144,15),P(126,938,-190,14),P(99,889,-222,10),
                    P(99,854,-238,6),P(117,818+m*14,-240,0));
                Lock(Row.Mantle,0x3a5da0,.5f,
                    P(60,1345,-45,2),P(81,1283,-81,13),P(95,1228,-75,19),P(96,1153,-82,20),
                    P(115,1104,-93,21),P(159,1058,-92,20),P(198,1008,-120,17),
                    P(209,956,-155,16),P(198,912,-184,14),P(171,877,-212,12),
                    P(161,844,-222,8),P(183,809+m*11,-219,0));
                Lock(Row.Mantle,0x6286bc,.32f,
                    P(42,1344,-60,1),P(48,1284,-96,4),P(53,1225,-106,6),P(45,1163,-115,6),
                    P(56,1106,-127,6),P(91,1054,-133,6),P(109,1004,-153,4),P(102,952+m*14,-194,0));
            }
        }
    }
}
