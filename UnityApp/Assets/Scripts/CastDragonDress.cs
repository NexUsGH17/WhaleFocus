using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        // The old palm extends 48 mm under the sleeve along the finger
        // direction. Align just that overlap with the forearm, independent
        // of hand rotation. The palm and all five digits keep their shape.
        internal static void FitSleevedWrist(Mesh hand,Vector3 axis){
            var vertices=hand.vertices;
            var align=Quaternion.FromToRotation(Vector3.forward,axis);
            for(int i=0;i<vertices.Length;i++){
                Vector3 p=vertices[i];
                if(p.z>=0)continue;
                float f=Ramp(-p.z,.001f,.024f);
                var wrist=align*new Vector3(p.x*.72f,p.y*.84f,p.z);
                vertices[i]=Vector3.Lerp(p,wrist,f);
            }
            hand.vertices=vertices;
            hand.RecalculateNormals();
            hand.RecalculateBounds();
        }

        // Mount the sleeve and its raised armband at the same socket.
        internal static Vector3 SilverSocket(bool left)=>new Vector3(left?-135:135,1054,11);
        static Vector3 Elbow(float side)=>new Vector3(side*220.8f,822,0);
        static Vector3 Forearm(float side)=>new Vector3(side*76.8f,-163.2f,38.4f);

        // Leave the drape behind the clasp intact. The old raised loops have
        // to sit inside the new braided pin, including at oblique angles.
        static void RecessSilverPins(List<Vector3> v,List<Vector3> normals){
            for(int i=0;i<v.Count;i++){
                var p=v[i]*1000;
                if(p.z<48 || p.y<650 || p.y>870 || Mathf.Abs(p.x)>190)continue;
                bool left=p.x<0;
                float x=left?-p.x-110:p.x-94;
                float y=left?p.y-741:p.y-783;
                float radius=new Vector2(x*(left?1.18f:.97f),y*(left?.84f:.92f)).magnitude;
                float amount=1-Ramp(radius,43,55);
                if(left ? radius>81 : (amount<=0 || p.z<74 || p.y<675 || p.y>845 || p.x>162))continue;
                float slope=left?.46f:.39f;
                float plane=(left?101:109)-slope*x-(left?.04f:.19f)*y;
                p.z-=amount*Mathf.Max(0,p.z-plane)*.88f;
                // Blend the raised petals into a continuous convex fold.
                // Curve away from the waist at the sides so the old lip
                // cannot protrude past the new, narrower metal contour.
                var delta=p-(left?new Vector3(-98,743,109):new Vector3(87,783,115));
                var across=left?new Vector3(.93969f,0,.34202f):new Vector3(.94552f,0,-.32557f);
                var axis=left?new Vector3(-.34155f,.05234f,.93840f):new Vector3(.31959f,.19081f,.92815f);
                var up=Vector3.Cross(axis,across);
                float u=Vector3.Dot(delta,across),h=Vector3.Dot(delta,up);
                float z=Vector3.Dot(delta,axis);
                float bend=left?.0017f:.0011f;
                float slopeX=left?-.08f:.037f;
                float target=-.5f-bend*u*u-.0009f*h*h+slopeX*u;
                float fit=amount*Ramp(z,target-20,target-2);
                p+=axis*(fit*Mathf.Clamp(target-z,-1.2f,6)*.82f);
                // Only the left appliqué has a tall lip. Gather it into
                // the clasp, leaving the folds and ties below it in place.
                if(left && h>0){
                    float tuck=Ramp(h,0,25)*Ramp(z,-32,-8)*(1-Ramp(radius,49,81));
                    p-=tuck*(up*h*.42f+across*u*.24f);
                }
                v[i]=p*.001f;
                var normal=axis+across*(2*bend*u-slopeX)+up*(.0018f*h);
                normals[i]=Vector3.Lerp(normals[i],normal.normalized,fit*.995f).normalized;
            }
        }

        // Horn centres, depth and radius measured along the unposed skull.
        // A continuous cubic centreline avoids steps at the ring boundaries.
        static readonly Vector3[] hornSections={
            new(86,3,30),new(98,2,33),new(101,-2,31),new(98,-9,28),
            new(91,-16,24),new(84,-22,21),new(81,-27,19),new(82,-32,16),
            new(85,-39,12),new(91,-46,7),new(100,-58,.15f)
        };
        static Vector3 HornSection(float t){
            t=Mathf.Clamp01(t)*10;
            int k=Mathf.Min((int)t,9);
            t-=k;
            Vector3 a=hornSections[Mathf.Max(k-1,0)],b=hornSections[k],
                c=hornSections[k+1],d=hornSections[Mathf.Min(k+2,10)];
            return b+.5f*t*(c-a+t*((2*a-5*b+4*c-d)+t*(3*(b-c)+d-a)));
        }
        static void SeatHorns(System.Collections.Generic.List<Vector3> vertices){
            for(int j=0;j<vertices.Count;j++){
                Vector3 p=vertices[j]*1000;
                if(p.y<1333 || p.y>1469 || Mathf.Abs(p.x)<52)continue;
                float side=Mathf.Sign(p.x);
                Vector3 q=HornSection((p.y-1327)/134);
                var radial=new Vector3(p.x-2.2f-side*q.x,0,p.z-q.y);
                float d=radial.magnitude;
                float amount=Ramp(p.y,1333,1350)*(1-Ramp(d,q.z+8,q.z+18));
                p-=radial.normalized*Mathf.Max(0,d-q.z*.65f)*amount;
                vertices[j]=p*.001f;
            }
        }
        sealed partial class Headwear
        {
            void IvoryHorns(){
                Frame(Vector3.zero,0);
                int around=detail*4;
                const int rows=88;
                foreach(int side in new[]{-1,1}){
                    int start=Count;
                    for(int i=0;i<=rows;i++){
                        float t=i/(float)rows;
                        Vector3 section=HornSection(t);
                        for(int j=0;j<around;j++){
                            float a=Tau*j/around;
                            float grain=.54f*Mathf.Cos(5*a+.7f*t)+.46f*Mathf.Sin(9*a-2*t);
                            float slant=.52f*side*Mathf.Cos(a)+.41f*Mathf.Sin(a);
                            float phase=4.7f*t+2.8f*t*t+slant*(1-t)+.045f*grain;
                            float ridge=Mathf.Repeat(phase,1);
                            float groove=Mathf.Exp(-70*(ridge-.20f)*(ridge-.20f));
                            float crest=Mathf.Exp(-24*(ridge-.42f)*(ridge-.42f));
                            float taper=Ramp(t,0,.12f)*(1-Ramp(t,.83f,.99f));
                            float radius=section.z*(1.011f+taper*(.024f*crest-.029f*groove+.009f*grain));
                            var point=V(-2.2f+side*section.x+radius*Mathf.Cos(a),
                                1327+134*t+radius*slant*(1-t)*.5f,section.y-radius*Mathf.Sin(a));
                            float value=.95f+.072f*Ramp(t,0,.89f)+.015f*grain+
                                taper*(.052f*crest-.124f*groove);
                            Put(point,0xfff9fa,Satin,value);
                        }
                        if(i>0)Join(Count-2*around,around);
                    }
                    for(int i=1;i<around-1;i++){
                        Tri(start,start+i,start+i+1);
                        int top=Count-around;
                        Tri(top,top+i+1,top+i);
                    }
                }
            }
        }

        sealed partial class Headwear
        {
            const int BraidEdge=0x403951, BraidSilver=0xb6afcd, BraidLight=0xfffbff;
            // The hair ornament retains its solid enamel backing.
            void BlossomSeat(Vector3[] outline,float unit){
                const int backing=0xfffbff;
                var seat=new Vector3[outline.Length];
                for(int j=0;j<seat.Length;j++)seat[j]=unit*1.064f*outline[j];
                Badge(V(0,0,27*unit),seat,50*unit,backing,Satin,.034f);
                // Bring the pale lip up to the edge of the dark inlay.
                for(int j=0;j<outline.Length;j++){
                    var p=outline[j];
                    float y=p.y/180.4f;
                    float glow=.93f+.07f*y;
                    int u=Count;
                    Put(unit*(p*.969f+V(0,0,41)),backing,Satin,glow);
                    Put(unit*(p*1.046f+V(0,0,41)),backing,Satin,glow);
                    Put(unit*(p*1.062f+V(0,0,36)),0xb4acc1,Metal,glow);
                    Put(unit*(p*1.061f+V(0,0,21)),backing,Satin,glow);
                    int v=j==outline.Length-1?u-4*j:u+4;
                    for(int k=0;k<3;k++){
                        Tri(u+k,u+k+1,v+k);Tri(v+k,u+k+1,v+k+1);
                    }
                }
            }

            // An unbacked pin needs a closed wall on every contour, including
            // the six lobes and the hexagon. Both rims stop at the rail edge.
            void PiercedRim(IList<Vector3> loop,Func<Vector3,float,Vector3> shape){
                int start=Count;
                const int trim=0xfffbff,side=0x938aa9,shadow=0x48405c;
                for(int j=0;j<loop.Count;j++){
                    var p=loop[j];
                    var before=(p-loop[(j+loop.Count-1)%loop.Count]).normalized;
                    var after=(loop[(j+1)%loop.Count]-p).normalized;
                    var tangent=(before+after).normalized;
                    var outwards=V(-tangent.y,tangent.x)/Mathf.Max(.78f,Vector3.Dot(before,tangent));
                    // A bright cut bevel, satin side and a darker rolled back.
                    // Duplicate the sharp edges to give each its own normals.
                    var crest=p+outwards*2.1f;
                    var lip=p+outwards*4.25f;
                    float shine=.91f+.13f*outwards.y-.07f*outwards.x;
                    Put(shape(p,47),0xe1daef,Metal,shine);
                    Put(shape(crest,46),trim,Metal,shine);
                    Put(shape(crest,46),0xe5ddf5,Metal,shine);
                    Put(shape(lip,41),0xa199b9,Metal,shine);
                    Put(shape(lip,41),side,Satin,shine);
                    Put(shape(lip,18),0x625873,Satin,shine);
                    Put(shape(lip,18),shadow,Metal);
                    Put(shape(p,14),shadow,Metal);
                }
                for(int j=0;j<loop.Count;j++){
                    int a=start+8*j,b=start+8*((j+1)%loop.Count);
                    for(int k=0;k<8;k+=2){
                        Tri(a+k,a+k+1,b+k);
                        Tri(a+k+1,b+k+1,b+k);
                    }
                }
            }

            // Blossom in a local, front-facing XY frame. The circular lobes
            // link to the central hexagon via straight, parallel rails.
            // The same 180.4-unit radius is used by BlossomStitch on fabric.
            // Split the face along the six short bridges between openings:
            // neither crossing tubes nor a cap over the centre are needed.
            void SilverBlossom(float radius,bool pierced=false){
                float unit=radius/180.4f;
                int steps=detail*3;
                const int ink=0x392f48, bevel=0x584c69;
                Vector3 Turn(Vector3 p,int n=1){
                    float a=-(n%6)*Tau/6;
                    return Circle(a,p.x)+Circle(a+Tau/4,p.y);
                }
                Vector3 Cubic(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){
                    float s=1-t;
                    return s*s*s*a+3*s*s*t*b+3*s*t*t*c+t*t*t*d;
                }
                var notch=V(-110.477f,110.476f);
                var crown=V(-46.689f,174.241f);
                var a=V(-93.061f,88.144f);
                var b=V(19.29f,142.264f);
                var c=V(-55.823f,98.90f);
                var d=V(-60.939f,90.04f);
                var e=V(-60.939f,-11.509f);
                var f=V(-89.772f,5.138f);
                var g=V(-93.061f,10.82f);
                var hex=V(-40.439f,-23.347f);
                Vector3 Outside(float t)=>t<.5f
                    ?Cubic(notch,V(-102.387f,140.545f),V(-78.931f,165.603f),crown,2*t)
                    :Cubic(crown,V(-14.447f,182.881f),V(18.394f,172.909f),Turn(notch),2*t-1);
                Vector3 Inside(float t)=>t<.5f
                    ?Cubic(a,V(-92.63f,118.532f),V(-72.193f,146.188f),V(-41.384f,154.445f),2*t)
                    :Cubic(V(-41.384f,154.445f),V(-19.537f,160.298f),V(2.668f,155.094f),b,2*t-1);
                Vector3 InnerBend(float t)=>Cubic(d,V(-60.939f,93.694f),V(-58.989f,97.073f),c,t);
                Vector3 OuterBend(float t)=>Cubic(f,V(-91.794f,6.306f),V(-93.061f,8.484f),g,t);

                var outline=new Vector3[steps*6];
                for(int j=0;j<outline.Length;j++)
                    outline[j]=Turn(Outside((j%steps)/(float)steps),j/steps);
                if(!pierced)BlossomSeat(outline,unit);

                Vector3 SurfacePoint(Vector3 p,float depth){
                    float dome=1-p.sqrMagnitude/32544;
                    if(!pierced)return unit*(p+V(0,0,depth+3*dome));
                    // Bow the front gently out of the cloth. Keep a flatter
                    // underside so the pin can rest on the two attachment pads.
                    float high=(depth-14)/33;
                    return unit*(p+V(0,0,10+high*26+(2+high*10)*dome));
                }
                int Top(Vector3 p){
                    float light=.981f+.057f*(p.y-.32f*p.x)/180.4f;
                    if(pierced){
                        float sheen=Mathf.Cos((p.y+.35f*p.x)*.044f);
                        light+=.12f*(1-p.sqrMagnitude/32544)+.11f*(p.y-p.x)/180.4f+.125f*sheen;
                    }
                    int top=Put(SurfacePoint(p,47),ink,BlackSilk,light);
                    if(pierced)Put(SurfacePoint(p,14),0x49405d,Satin);
                    return top;
                }
                void Strip(int l0,int l1,int r0,int r1){
                    Tri(l0,l1,r0);Tri(l1,r1,r0);
                }
                // Contours wind clockwise on the outside and counterclockwise
                // around openings. The bevel and wall have separate normals.
                void Edge(IList<Vector3> loop){
                    if(pierced){
                        PiercedRim(loop,SurfacePoint);
                        return;
                    }
                    int count=loop.Count;
                    int start=Count;
                    for(int j=0;j<count;j++){
                        var p=loop[j];
                        var tangent=(p-loop[(j+count-1)%count]).normalized+
                            (loop[(j+1)%count]-p).normalized;
                        var lip=p+V(-tangent.y,tangent.x).normalized*1.62f;
                        Put(SurfacePoint(p,47),ink,BlackSilk);
                        Put(SurfacePoint(lip,44.4f),bevel,BlackSilk);
                        Put(SurfacePoint(lip,44.4f),bevel,BlackSilk);
                        Put(SurfacePoint(lip,21),ink,BlackSilk);
                    }
                    for(int j=0;j<count;j++){
                        int u=start+j*4,v=start+((j+1)%count)*4;
                        Strip(u,u+1,v,v+1);Strip(u+2,u+3,v+2,v+3);
                    }
                }
                Edge(outline);
                var centre=new Vector3[6];
                for(int j=0;j<6;j++){
                    Vector3 P(Vector3 p)=>Turn(p,j);
                    centre[j]=Turn(hex,-j);
                    var cut=new List<Vector3>(steps+14){P(a),P(g)};
                    for(int k=1;k<=4;k++)cut.Add(P(OuterBend(1-k*.25f)));
                    cut.Add(P(e));cut.Add(P(d));
                    for(int k=1;k<=4;k++)cut.Add(P(InnerBend(k*.25f)));
                    cut.Add(P(b));
                    for(int k=steps-1;k>0;k--)cut.Add(P(Inside(k/(float)steps)));
                    Edge(cut);

                    int first=mesh.indices.Count;
                    int outer=Top(P(notch)),inner=Top(P(a));
                    for(int k=1;k<=steps;k++){
                        float t=k/(float)steps;
                        int end=Top(P(Outside(t))),start=Top(P(Inside(t)));
                        Strip(outer,end,inner,start);outer=end;inner=start;
                    }
                    int rail=Top(P(e)),bend=Top(P(d)),next=Top(P(Turn(f)));
                    int junction=Top(P(Turn(e))),upper=Top(P(Turn(hex))),bottom=Top(P(hex));
                    Tri(rail,bend,next);Tri(rail,next,junction);
                    Tri(rail,junction,upper);Tri(rail,upper,bottom);
                    for(int k=1;k<=4;k++){
                        int u=Top(P(InnerBend(k*.25f))),v=Top(P(Turn(OuterBend(k*.25f))));
                        Strip(bend,u,next,v);bend=u;next=v;
                    }
                    int foot=Top(P(Turn(a)));
                    Strip(bend,inner,next,foot);
                    Tri(inner,outer,foot);
                    if(pierced){
                        // Top emits pairs. Mirror only these rail triangles,
                        // leaving the windows open through the entire part.
                        int last=mesh.indices.Count;
                        for(int k=first;k<last;k+=3)
                            Tri(mesh.indices[k]+1,mesh.indices[k+2]+1,mesh.indices[k+1]+1);
                    }
                }
                Edge(centre);
            }

            void HipKnot(Vector3 position,float yaw,float rise,float scale){
                Frame(position,yaw,rise);
                float radius=30.2f*scale;
                SilverBlossom(radius,pierced:true);
                // Two short posts sit behind opposing rails, so the open
                // centre and the surrounding windows stay clear.
                for(int s=-1;s<=1;s+=2){
                    float x=s*.281f*radius;
                    Rod(V(x,0,-6),V(x,0,3.8f),1.55f,0x796f8a,Satin);
                }
            }

            void SilverDrop(Vector3 p,float radius){
                Disc(p,radius,2.25f,BraidEdge,Satin,4);
                Disc(p+V(0,0,1.6f),radius*.81f,2,BraidLight,Metal,4);
                Disc(p+V(0,0,3),radius*.57f,1.6f,0x706985,Satin,4);
                Disc(p+V(0,0,4.2f),radius*.37f,2.5f,0xded8ff,Glass,4);
            }

            // The standing scan sewed the long sleeves into the side seams.
            // A flared godet joins the bodice to the seated skirt on either
            // side. The lower edge transfers to the pelvis with the belt.
            void SilverGodet(float side){
                Vector3 Fabric(float u,float t){
                    float a=side*(u-.5f)*2.68f;
                    float wave=Mathf.Cos(11*a+.47f*t);
                    float c=Mathf.Cos(a),s=Mathf.Sin(a);
                    float cut=t*t*(22*c+6*wave-26*s*s);
                    float y=862-218*t-cut;
                    float flare=Mathf.SmoothStep(0,1,t*(1.25f-.25f*t));
                    float width=73+166*flare+8*wave*t;
                    float x=16*s*s+c*width;
                    float rim=Ramp(Mathf.Abs(s),.73f,.985f);
                    float z=4+9*t-s*(54+60*flare+5*wave*t)+s*rim*(14+24*t);
                    z-=26*Ramp(-s,.08f,.59f)*Ramp(y,659,737);
                    return V(-side*x,y,z);
                }
                Cloth(Fabric,54,21,0xf7f1f4,(u,t)=>.94f+.045f*t*Mathf.Cos(29.48f*side*(u-.5f)+.47f*t));
                Wire(BraidSilver,1.33f,u=>Fabric(u,1),58,Satin);
                Wire(BraidSilver,.71f,u=>Fabric(u,.965f),58,Satin);
            }

            public void DragonBelt(int hips){
                int start=Count;
                HipKnot(V(87,783,115),-19,11,1.265f);
                HipKnot(V(-98,743,109),20,3,1.315f);
                Frame(Vector3.zero,0);
                SilverGodet(-1);SilverGodet(1);
                void Braid(Vector3 a,Vector3 b,Vector3 c,float radius){
                    Wire(BraidEdge,radius,t=>Curve(a,b,c,t),18,Satin);
                    Wire(BraidLight,.62f*radius,t=>Curve(a,b,c,t)+V(0,0,.9f*radius),18,Metal);
                }
                // End at the lower rim, clear of the hollow centre.
                Braid(V(-68,761,129),V(8,694,138),V(130,656,119),3.6f);
                Braid(V(55,808,121),V(44,753,128),V(39,690,136),2.35f);
                Braid(V(119,713,106),V(135,687,115),V(113,657,125),2.25f);
                SilverDrop(V(52,795,131),10);
                SilverDrop(V(48,763,128),12);
                SilverDrop(V(39,692,137),13);
                SilverDrop(V(99,666,129),10);
                SilverDrop(V(129,655,124),12);
                Tassel(V(39,673,145),24,9.4f,Moon,Pewter);
                Tassel(V(99,652,139),16,8.3f,Moon,Pewter);
                // Match the seated cloth's gradual transfer from spine to
                // pelvis. Apply it to the complete braid, not each link.
                for(int i=start;i<Count;i++){
                    float spineWeight=Ramp(mesh.points[i].y*1000,562,767);
                    mesh.skin[i]=new BoneWeight{boneIndex0=hips,weight0=1-spineWeight,
                        boneIndex1=root.boneIndex0,weight1=spineWeight};
                }
            }

            // A fitted band with fluted silk mounted to the upper-arm joint.
            // The inner side ends high, leaving the elbow free to bend.
            public void DragonSleeve(bool left){
                float side=left?-1:1;
                center=SilverSocket(left);
                up=(center-Elbow(side)).normalized;
                facing=Vector3.ProjectOnPlane(V(.39f*side,0,1),up).normalized;
                right=Vector3.Cross(facing,up);
                int steps=detail*10;
                Vector3 Wrap(float a,float d,float radius){
                    return V(radius*Mathf.Sin(a),-d,radius*Mathf.Cos(a));
                }
                int first=Count;
                void Ring(float d,float r,int tint,float level){
                    for(int k=0;k<steps;k++)Put(Wrap(Tau*k/steps,d,r),tint,Satin,level);
                    if(Count-first>steps)Join(Count-2*steps,steps,true);
                }
                Ring(49,31,BraidSilver,.84f);Ring(47,37,BraidSilver,1);
                Ring(48,38,BraidLight,1);Ring(66,37,BraidLight,.96f);
                Ring(83,36.8f,BraidLight,1);Ring(85,34,BraidSilver,.82f);
                foreach(float d in new[]{49f,81f}){
                    float r=d<50?38:37;
                    Wire(Pewter,1.44f,t=>Wrap(t*Tau,d,r),steps,Satin);
                    Wire(BraidLight,.62f,t=>Wrap(t*Tau,d,r+1.15f),steps,Metal);
                }
                Wire(BraidSilver,.68f,t=>Wrap(t*Tau,65+11*Mathf.Cos(10*t*Tau),37.92f),steps*2,Satin);
                Vector3 Flounce(float a,float t){
                    float outside=.5f+.5f*Mathf.Cos(a+side*1.14f);
                    float ripple=Mathf.Sin(7*a+.8f*t);
                    float depth=81+t*(53+69*outside+t*(8*ripple+7*Mathf.Cos(4*a)));
                    float width=35.9f+t*(9+10*outside+4.4f*ripple);
                    return Wrap(a,depth,width);
                }
                Cloth((u,t)=>Flounce(-u*Tau,t),steps,16,BraidLight,
                    (u,t)=>.935f+.051f*Mathf.Sin(-7*Tau*u+.8f*t));
                Wire(Pewter,.91f,t=>Flounce(t*Tau,1),steps,Satin);
                Wire(BraidSilver,.61f,t=>Flounce(t*Tau,.946f),steps,Satin);
                center+=facing*39-up*64;
                SilverBlossom(12.1f);
                SilverDrop(V(0,-15.5f,1.5f),6.4f);
            }

            public void SilverCuff(bool left,int drape){
                int start=Count;
                float side=left?-1:1;
                Vector3 elbow=Elbow(side);
                Vector3 delta=Forearm(side);
                center=elbow;
                up=-delta.normalized;
                facing=Vector3.ProjectOnPlane(V(.91f*side,0,left?.08f:.31f),up).normalized;
                right=Vector3.Cross(facing,up);
                // Revolve a softly tapered bracer around the elbow-wrist axis.
                // The turned-in lips overlap both the sleeve and wrist lining.
                float Radius(float t)=>Mathf.Lerp(30.4f,23.6f,Ramp(t,85,168));
                Vector3 Wrap(float a,float t,float lift=0){
                    float scallop=Ramp(t,132,160)*1.67f*Mathf.Cos(6*a);
                    float radius=Radius(t)+lift+.43f*Mathf.Cos(12*a);
                    return V(radius*Mathf.Sin(a),-t-scallop,radius*Mathf.Cos(a));
                }
                int steps=detail*6;
                int first=Count;
                void Row(float t,float lift,float level){
                    for(int j=0;j<steps;j++){
                        float a=Tau*j/steps;
                        Put(Wrap(a,t,lift),BraidLight,Satin,level*(.976f+.024f*Mathf.Cos(12*a)));
                    }
                    if(Count-first>steps)Join(Count-steps*2,steps,true);
                }
                Row(98,-7,.67f);
                Row(91,-3.4f,.79f);
                Row(88,-2,.86f);
                Row(88.5f,-.55f,.96f);
                Row(89.5f,0,1);
                for(int j=0;j<=12;j++)Row(91+5.85f*j,0,1);
                Row(164,-.5f,.92f);
                Row(166,-2,.81f);
                Row(162,-9,.73f);
                foreach(float t in new[]{93f,160f}){
                    Wire(0x716986,2.06f,u=>Wrap(Tau*u,t),steps,Satin);
                    Wire(BraidLight,1.01f,u=>Wrap(Tau*u,t,1.72f),steps,Metal);
                    float inner=t<120?t+6:t-6;
                    Wire(BraidSilver,.78f,u=>Wrap(Tau*u,inner,.3f),steps,Metal);
                }
                for(int j=0;j<6;j++){
                    float a=Tau*j/6;
                    Wire(BraidSilver,.69f,t=>Wrap(a+Tau*t/6,122+14*Mathf.Cos(t*Tau),.36f),16,Satin);
                }
                var clasp=Wrap(0,126,2);
                SilverDrop(clasp,9.35f);
                Loop(V(0,-138,clasp.z),2.3f,4,1.12f,Pewter,Metal,12);
                Bead(V(0,-144,clasp.z-.2f),2.45f,2.25f,2.45f,BraidSilver);
                Bead(V(0,-151,clasp.z+.5f),3.7f,6.7f,3.7f,Moon,Glass,6);
                // SleeveFit splits the twist across the cuff. The two
                // anchors have the same bind pose but different roll.
                for(int i=start;i<Count;i++){
                    float t=Vector3.Dot(mesh.points[i]*1000-elbow,delta)/delta.sqrMagnitude;
                    float f=Ramp(t,.57f,.87f);
                    mesh.skin[i]=new BoneWeight{boneIndex0=drape,weight0=1-f,
                        boneIndex1=root.boneIndex0,weight1=f};
                }
            }
        }

        void SilverAccessories(Transform[] bones){
            int Index(string name)=>Array.FindIndex(bones,b=>b.name==name);
            int waist=Index("mixamorig:Spine"),hips=Index("mixamorig:Hips");
            if(waist>=0 && hips>=0)new Headwear(this,waist).DragonBelt(hips);
            foreach(string side in new[]{"Left","Right"}){
                int fore=Index("mixamorig:"+side+"ForeArm"),drape=Index(side+" sleeve drape");
                int upper=Index("mixamorig:"+side+"Arm");
                if(upper>=0)new Headwear(this,upper).DragonSleeve(side=="Left");
                if(fore>=0 && drape>=0)new Headwear(this,fore).SilverCuff(side=="Left",drape);
            }
        }
    }
}
