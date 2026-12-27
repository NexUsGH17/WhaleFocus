using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // Small raised settings fitted over the corresponding painted ornaments.
    // Coordinates are millimetres in the original, upright mesh. The backing
    // and the bevel share the local skin weights of the underlying garment.
    internal sealed partial class CastTrim
    {
        readonly List<Vector3> points=new();
        readonly List<Vector4> finish=new();
        readonly List<BoneWeight> skin=new();
        readonly List<int> indices=new();
        const int Brass=0xe4b672,Silver=0xd3ddf2,Ink=0x292448,White=0xeee4da;
        const int Metal=2,Glass=3,Enamel=4;
        const int Sides=32;
        enum Cut { Round, Square, Star }
        readonly Vector3[] pos;
        readonly BoneWeight[] weights;
        readonly List<int> patch=new();
        readonly List<int> crown=new();

        internal CastTrim(Vector3[] vertices,BoneWeight[] binding,int[] triangles,bool skirt=false)
        {
            pos=vertices;
            IndexHair(triangles);
            weights=binding;
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                bool Outside(Vector3 p)=>Mathf.Abs(p.x)>(skirt?.110f:.095f)||p.y<(skirt?.70f:.85f)||p.y>1.25f||p.z<-.01f;
                var o=pos[a];
                if(o.y>1.15f && o.y<1.46f && Mathf.Abs(o.x)<.116f && o.z>.028f){
                    crown.Add(a);crown.Add(b);crown.Add(c);
                }
                if(Outside(pos[a])&&Outside(pos[b])&&Outside(pos[c]))continue;
                patch.Add(a);patch.Add(b);patch.Add(c);
            }
        }

        // Measurements on the neutral mesh in millimetres. The chin overhangs
        // the collar. A height test alone mixes those surfaces on a nod.
        internal readonly struct Throat
        {
            readonly float cx,cz,radius,rim,chin,front,rise;
            readonly bool highFrill;
            public Throat(int x,int z,int r,int y,int jaw,int depth,int side,bool frill=false){
                highFrill=frill;
                cx=x;cz=z;radius=r;rim=y;chin=jaw;front=depth;rise=side;
            }
            internal static Throat For(string id)=>id switch {
                "openai"   => new( 0,  0,30,1152,1170, 52,10),
                "claude"   => new( 1,  8,34,1186,1207, 58,13,true),
                "glm"      => new( 5, -1,31,1159,1177, 51,10),
                "kimi"     => new(-8, -9,30,1168,1181, 46,10),
                "qwen"     => new( 0, 22,32,1160,1191, 70,20),
                "gemini"   => new(-2, -3,31,1129,1152, 48,24),
                "xai"      => new( 0, -6,31,1100,1111, 36,12),
                _          => new( 0, 26,33,1138,1149, 76,12)
            };
            internal void Paint(Material mat){
                mat.SetVector("_Throat",new Vector4(cx,cz,radius,rim));
                mat.SetVector("_Jaw",new Vector4(chin,front,rise,0));
            }
            internal Vector3 Pivot(bool head){
                return new Vector3(cx,head?chin+25:rim-16,cz+4)*.001f;
            }

            internal void Bind(string id,Transform[] bones,int head,List<Vector3> v,List<Vector3> normal,
                List<BoneWeight> skin,List<Vector4> locks)
            {
                int neck=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Neck");
                int chest=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Spine2");
                if(head<0||neck<0||chest<0)return;
                for(int i=0;i<v.Count;i++){
                    var p=v[i]*1000;
                    if(p.y<rim-41||p.y>chin+52||locks[i].w<0)continue;
                    float x=p.x-cx,z=p.z-cz;
                    if(Mathf.Abs(x)>72||z< -41||z>front-cz+30)continue;
                    var old=skin[i];
                    float Share(int joint)=>(old.boneIndex0==joint?old.weight0:0)+(old.boneIndex1==joint?old.weight1:0)
                        +(old.boneIndex2==joint?old.weight2:0)+(old.boneIndex3==joint?old.weight3:0);
                    float h=Share(head),n=Share(neck);
                    float r=Mathf.Sqrt(x*x+z*z);
                    float inside=1-Ramp(r,radius+1,radius+10);
                    // A continuous bend along the jaw, with extra travel for
                    // its forward overhang. A hard radius test leaves a shearing
                    // ring at the corner of the mandible on extreme turns.
                    float span=Mathf.Max(24,chin-rim+4);
                    float over=Mathf.Max(0,z-radius+2);
                    // Claude's high frill projects almost as far as her chin.
                    float height=p.y-chin+(highFrill?.65f:.77f)*over*
                        Ramp(p.y,chin-(highFrill?12:18),chin+12);
                    float skull=Ramp(height,-span+3,37);
                    float free=Ramp(height,-span,12);
                    float cervical=(1-skull)*free*.86f;
                    float area=(1-Ramp(Mathf.Abs(x),43,72))*Ramp(z,-41,-14)
                        *(1-Ramp(z,front-cz+9,front-cz+30))
                        *(1-Ramp(p.y,chin+23,chin+51))*Ramp(p.y,rim-34,rim-13);
                    if(area<=0)continue;
                    // Preserve a sidelock or shoulder bone in the transition
                    // zone. Dropping all secondary influences at one threshold
                    // creates a kink at the tips of the silver sidelocks.
                    float other=(1-area)*Mathf.Max(0,1-h-n-Share(chest));
                    bool Separate(int j)=>j!=neck && j!=head && j!=chest;
                    int anchor=Separate(old.boneIndex0)?old.boneIndex0:
                        Separate(old.boneIndex1)?old.boneIndex1:Separate(old.boneIndex2)?old.boneIndex2:old.boneIndex3;
                    h=Mathf.Lerp(h,skull,area);
                    n=Mathf.Min(1-h,Mathf.Lerp(n,cervical,area));
                    other=Mathf.Clamp(other,0,Mathf.Max(0,1-h-n));
                    skin[i]=CastHair.Blend(head,h,neck,n,chest,1-h-n-other,anchor,other);
                    float round=area*inside*free*(1-Ramp(p.y,chin-2,chin+15))*(1-skull);
                    if(r<6)continue;
                    var axis=new Vector3(x,0,z)/r;
                    normal[i]=Vector3.Lerp(normal[i],axis,.65f*round).normalized;
                    // Flatten the outer return of the scanned collar against
                    // the throat at its actual lip. This varies by up to 20 mm
                    // between costumes, independently of the painted opening.
                    (float lip,float rx,float width,float shift)=id switch{
                        "deepseek"=>(1157,27,38,0),
                        "openai"=>(1166,25,34,0),
                        "glm"=>(1181,29.3f,39,1.4f),
                        "qwen"=>(1189,25.1f,37,.2f),
                        "gemini"=>(1167,24,36,-1.3f),
                        _=>(0,0,0,0)
                    };
                    if(lip>0){
                        float a=x-shift;
                        float gap=lip-p.y;
                        float blend=Ramp(gap,-11,-3)*(1-Ramp(gap,10,30))*
                            (1-Ramp(Mathf.Abs(a),width,width+5))*Ramp(z,-36,-22)*(1-Ramp(z,21,33));
                        float limit=rx+.026f*Mathf.Max(0,gap)-.014f*z*z;
                        // The back of the mandarin collar sits inside
                        // the neck at the nape, particularly as she looks left.
                        if(id=="qwen")limit-=4.7f*(1-Ramp(z,-10,5))*Ramp(gap,-10,-1)*(1-Ramp(gap,2,17));
                        float edge=Mathf.Max(0,Mathf.Abs(a)-limit);
                        float soften=edge*edge/(edge+.19f);
                        v[i]=new Vector3(p.x-Mathf.Sign(a)*blend*soften,p.y,p.z)*.001f;
                    }else{
                        float wall=Ramp(p.y,rim-1,rim+10)*(1-Ramp(p.y,chin+1,chin+14))*
                            (1-Ramp(r,radius+5,radius+14))*Ramp(z,-26,-11);
                        float limit=radius-4.5f+1.4f*(1-Ramp(p.y,rim+2,chin+4));
                        v[i]-=axis*(.001f*Mathf.Clamp(r-limit,0,7.5f)*wall);
                    }
                }
            }
        }

        // Smooth the old relief under the new fringe, using a separate
        // envelope for each head. Keep the original lid and cheek plane.
        internal static void UnderFringe(string id,List<Vector3> points,List<Vector3> normals){
            SeatFittings(id,points);
            SeatSash(id,points,normals);
            SettleHair(id,points);
            if(id=="openai"){
                SeatHorns(points);
                SilverPleats(points,normals);
                RecessSilverPins(points,normals);
            }
            if(id=="glm" || id=="claude")
                for(int i=0;i<points.Count;i++)points[i]=SeatNeckwear(id,points[i]);
            if(id=="xai"){
                for(int i=0;i<points.Count;i++){
                    Vector3 p=points[i];
                    if(p.y>1.152f && p.z>.012f)points[i]=SeatBlondRoot(p*1000)*.001f;
                    // Stow the old knot behind the new collar and pin.
                    if(p.y>1.065f && p.y<1.095f && Mathf.Abs(p.x)<.055f && p.z>.002f){
                        float mask=Ramp(p.z,.002f,.016f)*(1-Ramp(Mathf.Abs(p.x),.046f,.055f))
                            *(1-Ramp(p.y,1.089f,1.095f));
                        p.y-=mask*Mathf.Max(0,p.y-1.068f-.067f*Mathf.Abs(p.x));
                        points[i]=p;
                    }
                }
            }
            if(id=="claude"){
                // The old fringe folds back across the eyebrow, at three
                // different depths on one scan. Ease that overlap into the
                // frontal arc without changing the eyelid or the new locks.
                for(int i=0;i<points.Count;i++){
                    var q=points[i]*1000;
                    float x=Mathf.Abs(q.x-1),h=q.y-1285;
                    if(q.z<69 || x>75 || h< -37 || h>93)continue;
                    float front=100.5f-.0061f*x*x+.05f*h;
                    float brow=Ramp(h,14,25)*(1-Ramp(h,52,82))*(1-Ramp(x,57,72));
                    float outer=Ramp(x,53,60)*(1-Ramp(x,64,74))*Ramp(h,-36,-18)*(1-Ramp(h,28,53));
                    float fade=Mathf.Max(brow,outer)*Ramp(q.z,69,82);
                    float lifted=front+.12f*(float)System.Math.Tanh((q.z-front)*.24f);
                    points[i]=Vector3.Lerp(points[i],new Vector3(q.x,q.y,lifted)*.001f,fade);
                }
            }

            if(id=="openai"){
                // A thin return on the inner left lock crosses the stand collar.
                // Curve its point back under the neighbouring lock. Work in
                // positions so that both sides of the atlas seam follow it.
                for(int j=0;j<points.Count;j++){
                    var b=points[j]*1000;
                    if(b.x>=-28 || b.x<=-68 || b.y<=1148 || b.y>=1181 || b.z<=34 || b.z>=72)continue;
                    float reach=Ramp(-b.x,28,33)*(1-Ramp(-b.x,36,65))*
                                Ramp(b.y,1148,1154)*(1-Ramp(b.y,1164,1181))*
                                Ramp(b.z,34,52)*(1-Ramp(b.z,64,72));
                    points[j]+=new Vector3(-.019f,-.010f,-.006f)*reach;
                }
            }
            // The scanned ends use the same atlas as the lashes. Tuck them
            // behind the separate, head-bound strands, clear of the lid.
            if(id=="glm" || id=="qwen"){
                for(int i=0;i<points.Count;i++){
                    var b=points[i]*1000;
                    float h=b.y-(id=="glm"?1261:1267);
                    if(h< -4 || h>55 || b.z<76 || Mathf.Abs(b.x)>70)continue;
                    if(id=="glm"){
                        float middle=1-Ramp(Mathf.Abs(b.x-6),20,30);
                        float weight=Ramp(b.z,94,100)*(1-Ramp(h,10,47))*middle;
                        points[i]+=new Vector3(.001f,.010f,-.0035f)*weight;
                        float side=Ramp(Mathf.Abs(b.x-6),37,47)*(1-Ramp(h,15,45));
                        float shell=90-.00445f*(b.x-4)*(b.x-4);
                        points[i]+=Vector3.up*(.008f*side*Ramp(b.z-shell,3,8));
                    }else{
                        float side=Ramp(b.z,101,115)*Ramp(b.x,32,42)*(1-Ramp(b.x,58,66))*(1-Ramp(h,14,41));
                        points[i]+=new Vector3(.003f,.014f,-.002f)*side;
                        // Narrow the inner, faceted lock around the part.
                        // Its tip used to emerge from behind the finer strands
                        // on a three-quarter turn even with an identical UV.
                        float middle=Ramp(b.z,115,122)*(1-Ramp(h,8,49))*(1-Ramp(Mathf.Abs(b.x-6),19,32));
                        float inward=(11-b.x)*.62f;
                        points[i]+=new Vector3(inward,22,2.7f)*(.001f*middle);
                    }
                }
            }
            if(id=="gemini"||id=="deepseek"||id=="glm")return;
            var g=Guide(id);
            float offset=id=="qwen"?8:id=="xai"?6:id=="kimi"?-5:0;
            for(int i=0;i<points.Count;i++){
                var p=points[i]*1000;
                float h=p.y-g.eye,x=p.x-offset;
                if(h< -6 || h>104 || Mathf.Abs(x)>68 || p.z<g.front-59)continue;
                float centre=1-Ramp(Mathf.Abs(x),14,25);
                float low=Mathf.Lerp(18,-6,centre);
                float zone=Ramp(h,low,low+9)*(1-Ramp(h,57,103))*(1-Ramp(Mathf.Abs(x),52,68));
                if(id=="qwen")zone*=Ramp(x,-30,-12);
                float back=g.front-10-.00855f*x*x-.0022f*(h-53)*(h-53);
                float fold=Ramp(p.z,back-3,back+8)*zone;
                if(fold<=0)continue;
                p.z-=Mathf.Clamp(p.z-back,0,10)*zone*.81f;
                points[i]=p*.001f;
                var outward=new Vector3(x*.012f,(h-44)*.005f,1);
                normals[i]=Vector3.Lerp(normals[i],outward.normalized,fold*.72f).normalized;
            }
        }

        // The auto-rig assigns part of the collar to the head. Remove this
        // pull locally; a nod must not shear the bow under its metal setting.
        internal static void FitCollar(string id,Transform[] bones,Vector3[] pos,BoneWeight[] weights)
        {
            int head=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Head");
            int body=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Spine2");
            int neck=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Neck");
            if(head<0||neck<0||body<0)return;
            for(int i=0;i<pos.Length;i++){
                var p=pos[i];
                var w=weights[i];
                float h=w.boneIndex0==head?w.weight0:w.boneIndex1==head?w.weight1:
                    w.boneIndex2==head?w.weight2:w.boneIndex3==head?w.weight3:0;
                if(h<=0)continue;

                var (hold,neckShare)=FocusMotion.Collar(id,p.x,p.y,p.z);
                // Keep the forward underside with the skull. The neck bends
                // behind it. Both meet the garment at its stationary upper edge.
                if(id=="deepseek" && p.y>1.142f && p.y<1.203f && p.z>.006f && Mathf.Abs(p.x)<.056f){
                    float Ease(float v,float lo,float hi)=>FocusMotion.Ease(v,lo,hi);
                    float middle=(1-Ease(Mathf.Abs(p.x),.031f,.056f))*Ease(p.z,.006f,.027f)
                        *(1-Ease(p.y,1.182f,1.203f));
                    float forward=Ease(p.z,.052f,.078f);
                    float lower=Ease(p.y,1.145f,1.184f);
                    float chin=Ease(p.y,1.144f,1.152f)*forward;
                    float share=Mathf.Lerp(lower,1,chin);
                    hold=Mathf.Lerp(hold,1-share,middle);
                    neckShare=Mathf.Lerp(neckShare,.78f*Ease(p.y,1.14f,1.16f),middle);
                }
                if(hold<=0)continue;
                // Preserve all arm/spine shares even on four-way seams.
                bool hasChest=w.boneIndex0==body||w.boneIndex1==body||
                    w.boneIndex2==body||w.boneIndex3==body;
                if(w.weight3>0 && !hasChest){
                    if(hold<.5f)continue;
                    hold=1;
                }
                if(w.weight3>0 || (w.weight2>0 && !hasChest))neckShare=0;
                float removed=h*hold;
                float chest=removed*(1-neckShare);
                BoneWeight fit=default;
                Keep(w.boneIndex0,w.weight0);
                Keep(w.boneIndex1,w.weight1);
                Keep(w.boneIndex2,w.weight2);
                Keep(w.boneIndex3,w.weight3);
                Add(body,chest);
                Add(neck,removed*neckShare);
                Add(head,h-removed);
                weights[i]=fit;

                void Keep(int index,float weight){
                    if(index==body)chest+=weight;
                    else if(index!=head)Add(index,weight);
                }
                // Keep the largest influence first, as expected by sleeve fitting.
                void Add(int index,float weight){
                    if(weight<=0)return;
                    if(weight>fit.weight0){
                        (index,fit.boneIndex0)=(fit.boneIndex0,index);
                        (weight,fit.weight0)=(fit.weight0,weight);
                    }
                    if(weight>fit.weight1){
                        (index,fit.boneIndex1)=(fit.boneIndex1,index);
                        (weight,fit.weight1)=(fit.weight1,weight);
                    }
                    if(weight>fit.weight2){
                        (index,fit.boneIndex2)=(fit.boneIndex2,index);
                        (weight,fit.weight2)=(fit.weight2,weight);
                    }
                    if(weight>fit.weight3){fit.boneIndex3=index;fit.weight3=weight;}
                }
            }
        }

        // Locate the front of the ribbon instead of attaching to the neck.
        float Front(float x,float y,out int nearest)
        {
            float top=0;
            nearest=-1;
            for(int i=0;i<patch.Count;i+=3){
                int a=patch[i],b=patch[i+1],c=patch[i+2];
                var p=pos[a];
                if((y<p.y && y<pos[b].y && y<pos[c].y)||(y>p.y && y>pos[b].y && y>pos[c].y))continue;
                var u=pos[b]-p;var v=pos[c]-p;
                float det=u.x*v.y-u.y*v.x;
                if(Mathf.Abs(det)<1e-10f)continue;
                float j=((x-p.x)*v.y-(y-p.y)*v.x)/det;
                float k=((y-p.y)*u.x-(x-p.x)*u.y)/det;
                if(j<0||k<0||j+k>1)continue;
                float depth=p.z+u.z*j+v.z*k;
                if(depth<=top)continue;
                top=depth;
                nearest=1-j-k>Mathf.Max(j,k)?a:j>k?b:c;
            }
            return top;
        }

        static Vector4 Surface(int rgb,float value,int type)=>
            new Vector4((rgb>>16)*value/255f,((rgb>>8)&255)*value/255f,(rgb&255)*value/255f,type);

        void Set(float mmX,float mmY,float size,int rim,int stone,Cut cut=Cut.Round,int type=Glass,float lift=0)
        {
            float x=.001f*mmX,y=.001f*mmY,r=.001f*size;
            float depth=Front(x,y,out int anchor);
            if(anchor<0)return;
            float h=.67f*r;
            float dx=Mathf.Clamp((Front(x+h,y,out _)-Front(x-h,y,out _))/(2*h),-.38f,.38f);
            float dy=Mathf.Clamp((Front(x,y+h,out _)-Front(x,y-h,out _))/(2*h),-1.1f,.55f);
            var normal=new Vector3(-dx,-dy,1).normalized;
            var origin=new Vector3(x,y,depth)+normal*(r*.034f)+Vector3.forward*lift;
            float relief=cut==Cut.Round?.88f:.55f;
            // Sample the curved backing once per spoke, then interpolate the
            // remaining rings so a star's four tips lie flush against the cloth.
            var backing=new float[Sides];
            for(int i=0;i<Sides;i++){
                float angle=i*(2*Mathf.PI/Sides);
                float cs=Mathf.Cos(angle),sn=Mathf.Sin(angle);
                float u=r*cs*Outline(cs,sn),v=r*sn*Outline(cs,sn);
                float projection=Front(x+u,y+v,out int vertex);
                float residual=projection-depth-u*dx-v*dy;
                if(vertex>=0)backing[i]=Mathf.Clamp(residual,-.50f*r,.28f*r);
            }
            float Outline(float cs,float sn){
                if(cut==Cut.Round)return 1;
                float d=Mathf.Abs(cs)+Mathf.Abs(sn);
                float diagonal=Mathf.Abs(cs*sn)*2;
                return (cut==Cut.Star?1-.34f*diagonal:1)/d;
            }
            void Panel(int outer,int inner){
                for(int i=0;i<Sides;i++){
                    int j=(i+1)%Sides;
                    indices.Add(outer+i);indices.Add(outer+j);indices.Add(inner+i);
                    indices.Add(inner+i);indices.Add(outer+j);indices.Add(inner+j);
                }
            }
            int last=-1;
            void Ring(float radius,float height,int rgb,float brightness,int material,bool start=false){
                int index=points.Count;
                for(int i=0;i<Sides;i++){
                    float a=i*(2*Mathf.PI/Sides),cs=Mathf.Cos(a),sn=Mathf.Sin(a);
                    float distance=r*radius*Outline(cs,sn);
                    float u=cs*distance,v=sn*distance;
                    float z=u*dx+v*dy+backing[i]*radius*radius*.89f;
                    points.Add(origin+new Vector3(u,v,z)+normal*(height*r*relief));
                    finish.Add(Surface(rgb,brightness,material));
                    skin.Add(weights[anchor]);
                }
                if(!start && last>=0)Panel(last,index);
                last=index;
            }
            // Rolled edge, highlight ridge and dark inner rebate. Lettered
            // plaques retain an open centre so their original art stays visible.
            Ring(1,-.56f,rim,.36f,Metal);
            Ring(1,.002f,rim,.69f,Metal);
            Ring(.94f,.10f,rim,1.10f,Metal);
            Ring(.85f,.126f,rim,1,Metal);
            Ring(.785f,.05f,rim,.60f,Metal);
            if(stone==0){
                Ring(.775f,-.30f,rim,.36f,Metal);
                return;
            }
            Ring(.785f,.05f,stone,.50f,type,true);
            Ring(.715f,.155f,stone,.80f,type);
            Ring(.545f,.255f,stone,1.02f,type);
            Ring(.30f,.315f,stone,1.08f,type);
            int centre=points.Count;
            points.Add(origin+normal*(r*.332f*relief));
            finish.Add(Surface(stone,1.08f,type));
            skin.Add(weights[anchor]);
            for(int i=0;i<Sides;i++){
                indices.Add(last+i);indices.Add(last+(i+1)%Sides);indices.Add(centre);
            }
        }

        // The small tufts are part of the skinned trim. Use the identical
        // socket falloff as the underlying ear, including across UV seams.
        void EarLining(string id,WhaleFins ears){
            if(id!="glm" && id!="gemini" && id!="openai")return;
            const int rings=15,sides=8;
            for(int sign=-1;sign<=1;sign+=2){
                Vector3 P(float x,float y,float z){
                    if(id=="glm")return new Vector3(sign*x+6,y,z+(sign<0?6:0));
                    if(id=="gemini")return new Vector3(sign*x-4.5f,y+(sign<0?4:0),z+(sign<0?12:5.6f));
                    return new Vector3(sign*x,y+(sign<0?4:0),z);
                }
                void Tuft(Vector3 a,Vector3 b,Vector3 c,float r,int tint,float depth=.38f){
                    for(int i=0;i<=rings;i++){
                        float t=i/(float)rings,k=1-t;
                        var p=k*k*a+2*t*k*b+t*t*c;
                        var along=Vector3.Lerp(b-a,c-b,t).normalized;
                        var axis=Vector3.Cross(Vector3.forward,along).normalized;
                        var front=Vector3.Cross(along,axis);
                        float radius=r*(.004f+Mathf.Sin(Mathf.PI*Mathf.Pow(t,.62f)));
                        int start=points.Count;
                        for(int j=0;j<sides;j++){
                            float u=j*(2*Mathf.PI/sides);
                            float x=Mathf.Sin(u),z=Mathf.Cos(u);
                            var q=p+radius*(axis*x+front*z*depth);
                            points.Add(q*.001f);
                            skin.Add(ears.Binding(q,out _));
                            finish.Add(Surface(tint,.82f+.17f*z+.08f*t+.055f*x,Satin));
                        }
                        if(i>0)Band(start-sides,sides,false);
                    }
                }
                if(id=="glm"){
                    Tuft(P(111,1361,2),P(132,1386,16),P(170,1388,-4),9.2f,0xb9afc9);
                    Tuft(P(112,1350,5),P(136,1377,15),P(163,1379,-4),6.6f,0xeee5f0);
                    Tuft(P(112,1363,5),P(133,1384,23),P(154,1392,1),6.1f,0xfbf2f7);
                    Tuft(P(121,1353,1),P(140,1368,16),P(152,1383,4),3.7f,0xece4f9);
                    Tuft(P(115,1369,14),P(128,1387,20),P(158,1383,8),2.9f,0xe8deed);
                }else if(id=="gemini"){
                    Tuft(P(94,1363,22),P(108,1387,37),P(123,1396,26),6.5f,0xfadbd0);
                    Tuft(P(92,1364,24),P(96,1383,36),P(112,1399,32),3.7f,0xffe5dc);
                    Tuft(P(98,1362,21),P(118,1370,32),P(126,1389,28),3.9f,0xffe6d9);
                    Tuft(P(98,1364,27),P(116,1370,37),P(117,1386,29),2.8f,0xffeedf);
                }else{
                    Tuft(P(102,1248,9),P(120,1244,9),P(150,1255,-4),6.1f,0xd396a8);
                    Tuft(P(101,1254,10),P(118,1249,13),P(152,1257,-7),2,0xffe5dd);
                    Tuft(P(103,1240,8),P(120,1248,11),P(132,1247,5),2.8f,0xf2c1bc);
                }
            }
        }

        internal Mesh Build(string id,Transform rig,Transform[] bones,Matrix4x4[] bind,Material material,Vector2[] uv,Vector3[] normals,Texture2D paint,Vector4[] field,WhaleFins ears)
        {
            if(ears!=null)EarLining(id,ears);
            if(id!="deepseek" && id!="gemini"){
                IndexBinding(bones,field);
                int head=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Head");
                if(head>=0)new Headwear(this,head).Make(id);
            }
            FramingLocks(id,bones);
            switch(id){
                case "deepseek":
                    WhaleRibbon();
                    Set(2,1104,10.6f,Brass,0x26bfdc,lift:.0118f);
                    foreach(float y in new[]{1024,996.5f,963})Set(-1.75f,y,5.1f,Ink,0x27284c,Cut.Round,Enamel);
                    Set(34.6f,931,6.4f,Brass,Brass,Cut.Round,Metal);
                    Set(-35,931,6.4f,Brass,Brass,Cut.Round,Metal);
                    Set(31.5f,895.5f,6.15f,Brass,Brass,Cut.Round,Metal);
                    Set(-31.5f,895.5f,6.15f,Brass,Brass,Cut.Round,Metal);
                    break;
                case "kimi":
                    Set(-11,1125,17.1f,Silver,0);
                    Set(-10.4f,1062,5.1f,Ink,Ink,Cut.Round,Enamel,lift:.002f);
                    Set(-11,1011,4.9f,Ink,Ink,Cut.Round,Enamel);
                    Set(30,957,7.7f,Silver,White);Set(-47,957,7.7f,Silver,White);
                    break;
                case "claude":
                    Set(45,921,6,Brass,Brass,Cut.Round,Metal);
                    Set(-41,921,6,Brass,Brass,Cut.Round,Metal);
                    break;
                case "glm":
                    foreach(float y in new[]{1057,1019,992,959})Set(6.6f,y,3.9f,Silver,0x435998,Cut.Round,Enamel);
                    break;
                case "gemini":
                    CatSkirt(bones);
                    Set(-1.5f,1080,22.2f,Brass,0x8656ee,Cut.Star,lift:.0012f);
                    Set(-1,1031,22.3f,Brass,0x5394ff,Cut.Star,lift:.0014f);
                    break;
            }
            if(id!="deepseek" && id!="gemini"){
                int chest=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Spine2");
                if(chest>=0)new Headwear(this,chest).Neckwear(id);
            }
            if(id=="openai")SilverAccessories(bones);
            Tailor(id);
            DressJewellery(id,bones);
            LaceCuffs(id,bones,bind);
            int layerStart=points.Count;
            if(id=="deepseek")WhaleLayers(bones);else PortraitLayers(id,bones);
            if(skull>=0 && spine>=0 && curlL>=0 && curlR>=0)AirLocks(id);
            if(points.Count==0)return null;
            var mesh=new Mesh{name="Cast garment settings"};
            if(points.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            var shaped=mesh.normals;
            var pigment=new Vector4[points.Count];
            var fields=new Vector4[points.Count];
            var strands=flow.Count==0?null:new Vector2[points.Count];
            for(int i=0;i<points.Count;i++){
                if(i>=layerStart){
                    int j=i-layerStart;
                    var colour=finish[i];var point=points[i];
                    pigment[i]=new Vector4(colour.x,colour.y,colour.z,0);
                    shaped[i]=layerNormals[j];
                    if(!ponytails && !twinBuns && cutGuide!=null && point.z>.055f && point.y>cutGuide.eye*.001f+.018f && flow[j].y<.58f){
                        // Blend out of the scanned root over several sections,
                        // including its normal, rather than cutting across a lock.
                        float weight=Ramp(point.y-cutGuide.eye*.001f,.018f,.046f)
                            *Ramp(point.z,.055f,.067f)*(1-Ramp(flow[j].y,.35f,.58f));
                        if(haircut!="glm")weight*=1-.83f*Ramp(flow[j].y,.08f,.31f);
                        var n=shaped[i];
                        var sample=MergeRoot(point,colour,ref n,uv,normals,paint);
                        pigment[i]=Vector4.Lerp(pigment[i],sample,weight);
                        shaped[i]=Vector3.Lerp(shaped[i],n,weight).normalized;
                    }
                    fields[i]=bend[j];
                    finish[i]=new Vector4(point.x,point.y,point.z,HairLayer);
                    strands[i]=flow[j];
                    continue;
                }
                if(finish[i].w!=Fringe)continue;
                var p=points[i];
                pigment[i]=MergeRoot(p,finish[i],ref shaped[i],uv,normals,paint);
                finish[i]=new Vector4(p.x,p.y,p.z,Fringe);
                fields[i].z=FocusMotion.Ease(-p.y,-1.325f,-1.240f)*(Mathf.Abs(p.x)>.041f?.19f:.61f);
            }
            if(strands!=null)mesh.SetUVs(0,strands);
            mesh.SetUVs(1,pigment);mesh.SetUVs(2,finish);
            // This renderer shares the portrait material with the animated hair.
            // Supply an explicit zero hair mask instead of a missing UV stream.
            mesh.SetUVs(3,fields);
            mesh.bindposes=bind;mesh.boneWeights=skin.ToArray();
            mesh.normals=shaped;mesh.RecalculateBounds();
            var go=new GameObject("Garment settings");
            go.transform.SetParent(rig,false);
            var renderer=go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=mesh;renderer.bones=bones;renderer.rootBone=bones[0];
            renderer.sharedMaterial=material;
            renderer.updateWhenOffscreen=true;
            return mesh;
        }
    }
}
