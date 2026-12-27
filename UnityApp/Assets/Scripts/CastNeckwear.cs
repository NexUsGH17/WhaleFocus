using System;
using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        // Recess only the raised part of the old scan underneath the new
        // mounts. Keep the neck, side curls and the back of the collar free.
        static Vector3 SeatNeckwear(string id,Vector3 point){
            if(point.z<.034f || point.y<.992f || point.y>1.186f || Mathf.Abs(point.x)>.089f)return point;
            var p=point*1000;
            if(id=="glm"){
                float x=Mathf.Abs(p.x-6);
                float fade=Ramp(p.y,1070,1090)*(1-Ramp(p.y,1134,1143))*(1-Ramp(x,61,74));
                p.z-=Mathf.Max(0,p.z-(89+.48f*(1115-p.y)))*fade;
                // At the neckline the old knot sticks up behind the V strap.
                float lip=Ramp(p.y,1111,1130)*(1-Ramp(x,28,48))*(1-Ramp(p.y,1136,1144));
                p.z-=Mathf.Max(0,p.z-48)*lip;
            }
            if(id=="claude"){
                float d=new Vector2(p.x-1,p.y-1146).magnitude;
                float radius=1-Ramp(d,30,40);
                p.z-=radius*Mathf.Max(0,p.z-(69+.53f*(1146-p.y)));
            }
            return p*.001f;
        }

        // Broad folds need actual relief in a three-quarter view. The thin
        // lip of each valley is shaded by DragonSilk. Displace only the
        // front panel, leaving the centre free for the eyelets and jewellery.
        static void SilverPleats(System.Collections.Generic.List<Vector3> points,
                                 System.Collections.Generic.List<Vector3> normals){
            static float Depth(float x,float y){
                static float Valley(float distance,float span){
                    float u=distance/span;
                    return .47f*Mathf.Exp(-(u-1.05f)*(u-1.05f))-Mathf.Exp(-1.6f*u*u);
                }
                float a=Mathf.Abs(x);
                float hand=Mathf.Clamp(x/65,-1,1);
                float d=0;
                if(y>955){
                    float u=Mathf.Max(0,a-11),t=u/(1+.009f*u),w=4.5f+.09f*u;
                    d=Valley(y-1069-(.61f-.21f*hand)*t,w)
                      +.82f*Valley(y-1046-(.27f+.19f*hand)*t,w)
                      +.75f*Valley(y-1022+(.08f-.17f*hand)*t,w)
                      +Valley(y-997+(.43f+.14f*hand)*t,w);
                    d*=1.14f*Ramp(a,11,24)*(1-Ramp(a,32,62))*Ramp(y,955,979)*(1-Ramp(y,1082,1101));
                }
                if(y<978 && y>853){
                    float q=Mathf.Abs(x+3);
                    d+=1.21f*(Valley(y-946+.44f*q+.0009f*q*q,5.4f+.11f*q)
                      +.7f*Valley(y-933+.68f*q-.12f*hand*q,5+.16f*q))
                      *Ramp(a,6,16)*(1-Ramp(a,35,52))*Ramp(y,853,885)*(1-Ramp(y,951,978));
                }
                if(y<861){
                    float drop=.0087f*x*x+3.5f*hand;
                    d+=1.84f*(Valley(y-799-drop,7.4f)+.82f*Valley(y-775-1.17f*drop,9.1f)
                        +.52f*Valley(y-751-.93f*drop,7.9f))*Ramp(y,737,771)*(1-Ramp(y,831,861))
                        *(1-Ramp(a,32,54));
                }
                return d;
            }
            for(int i=0;i<points.Count;i++){
                var p=points[i]*1000;
                if(p.y<735 || p.y>1104 || Mathf.Abs(p.x-1)>64 || p.z<55)continue;
                float mask=Ramp(p.z,55,84);
                float x=p.x-1,y=p.y;
                float height=Depth(x,y);
                float dx=(Depth(x+1,y)-Depth(x-1,y))*.5f;
                float dy=(Depth(x,y+1)-Depth(x,y-1))*.5f;
                var n=normals[i];
                points[i]+=Vector3.forward*(mask*height*.001f);
                normals[i]=(n-new Vector3(dx,dy,0)*(mask*n.z)).normalized;
            }
        }

        sealed partial class Headwear
        {
            public void Neckwear(string id){
                switch(id){
                    case "glm": FoxRibbon(); break;
                    case "qwen": CloudNecklace(); break;
                    case "openai": DragonLacing(); break;
                    case "claude": Sunburst(); break;
                    case "kimi": MoonTab(); break;
                    case "xai": Cravat(); IvoryFrill(); break;
                }
            }

            // The visible edge and the lining meet along a rolled seam.
            void ReturnEdge(Func<float,float,Vector3> face,int colour,float depth){
                Vector3 Back(float u,float t){
                    var p=face(u,t);
                    return new Vector3(p.x*.96f,p.y*.87f,p.z-depth);
                }
                Cloth(Back,10,10,colour,type:BlackSilk);
                foreach(float u in new[]{0f,1f}){
                    Cloth((v,t)=>Vector3.Lerp(face(u,t),Back(u,t),v)
                        +V(0,(u-.5f)*2.5f*Mathf.Sin(Mathf.PI*v),0),6,16,colour,type:BlackSilk);
                }
                Cloth((v,u)=>Vector3.Lerp(face(u,1),Back(u,1),v),4,14,colour,type:BlackSilk);
            }

            void FoxRibbon(){
                const int onyx=0x1b1715,shadow=0x120e0d,blue=0x376cbb,stitch=0xcfd5ef;
                Frame(V(6,1115,0),0);
                float[] foldDepth={110,103,90,73,59,45,31,16,2};
                for(int s=-1;s<=1;s+=2){
                    // The neck band recedes steeply behind the front loops.
                    // Curve it around the upright collar instead of projecting
                    // a black stroke onto the shirt.
                    Vector3 BandPoint(float u,float t){
                        float v=2*u-1;
                        float x=3+40*t-2.6f*Mathf.Sin(t*Mathf.PI)+v*(5.6f+2.6f*t);
                        float y=-4+42*t-v*(3.4f+2*t);
                        float z=Profile((y+4)*8/42,foldDepth)-9*v*t;
                        return V(s*x,y,z);
                    }
                    Cloth(BandPoint,8,32,0x151110,(u,t)=>.89f+.23f*Mathf.Sin(Mathf.PI*u),BlackSilk);
                    Wire(0xdde2f6,.58f,t=>BandPoint(.93f,t)+V(0,0,.85f),32);
                    Vector3 Wing(float u,float t){
                        float v=2*u-1;
                        float x=7+t*(69-5*v*v+1.5f*v);
                        float y=(10+17*t+3*Mathf.Sin(Mathf.PI*t))*v-4*t-11*t*t;
                        float fold=Mathf.Cos(5.8f*v+.41f)*Mathf.Sin(2.84f*t+.3f);
                        return V(s*x,y,107-.48f*y+8*Mathf.Sin(Mathf.PI*t)+3*fold-1.5f*v*v);
                    }
                    ReturnEdge(Wing,shadow,15);
                    Cloth(Wing,24,18,onyx,(u,t)=>.95f+.36f*Mathf.Cos(u*11.6f-5.39f)-.29f*(1-t),BlackSilk);
                    Cloth((u,t)=>Wing(.45f+.067f*u+.021f*t,t)+V(0,0,.7f),5,20,blue,
                        (u,t)=>.46f+.51f*Mathf.Sin(Mathf.PI*t)+.22f*u);
                    Wire(0x689dda,.48f,t=>Wing(.518f+.021f*t,t)+V(0,0,1.1f),22);
                    Wire(0x40538c,.95f,t=>Wing(.023f,t)+V(0,0,.76f),20,Satin);
                    Wire(shadow,.95f,u=>Wing(u,1),22,BlackSilk);
                    Vector3 Tail(float u,float t){
                        float v=2*u-1;
                        float d=8+87*t-7*v*t*t;
                        float x=9+30*t+(6+14*t)*v-2*Mathf.Sin(5*t);
                        float z=103+.515f*d+.00104f*d*d+2*Mathf.Cos(v*3.3f+.3f*t);
                        return V(s*x,-d,z);
                    }
                    Cloth(Tail,16,25,0x211c1b,(u,t)=>.96f+.34f*Mathf.Sin(5*u+1.7f*t),BlackSilk);
                    foreach(float u in new[]{.06f,.94f})
                        Wire(0x686979,.51f,t=>Tail(u,t)+V(0,0,.64f),29,Satin);
                    foreach(float t in new[]{.934f,.97f})
                        Wire(stitch,.51f,u=>Tail(u,t)+V(0,0,.8f),17);
                    var star=Tail(.72f,.86f)+V(0,0,1.6f);
                    Bead(star,2.6f,4,.92f,Pearl,Metal,4);
                    Bead(star,4,1.25f,.92f,Pearl,Metal,4);
                }
                Frame(V(6,1115,119),0,23,-4);
                Vector3[] Facet(float r)=>new[]{V(0,r),V(r,0),V(0,-r),V(-r,0)};
                Badge(V(0,0),Facet(23.6f),10,FoxEdge,FoxMark);
                Badge(V(0,0,1),Facet(22),1.3f,FoxSilver,FoxMark,.043f);
                Badge(V(0,0,2),Facet(20.2f),1.4f,FoxBlack,FoxMark);
                // Top and bottom rails meet a single diagonal, as on the sleeve.
                Bar(V(-8.6f,6.3f,3),V(8.6f,6.3f,3),3.65f,FoxWhite,1.2f,FoxMark);
                Bar(V(7.4f,6,3),V(-7.4f,-6,3),3.7f,FoxWhite,1.2f,FoxMark);
                Bar(V(-8.6f,-6.3f,3),V(8.6f,-6.3f,3),3.65f,FoxWhite,1.2f,FoxMark);
                Bead(V(0,-14.8f,3),3,3.5f,1.6f,blue,Glass,4);
            }

            // Cubic interpolation of measured front depths. All wires for
            // a fitting use one profile so they do not jump to a front curl.
            static float Profile(float t,float[] depth){
                t=Mathf.Clamp(t,0,depth.Length-1);
                int i=Mathf.Min((int)t,depth.Length-2);
                float a=depth[Mathf.Max(0,i-1)], b=depth[i], c=depth[i+1],
                    d=depth[Mathf.Min(depth.Length-1,i+2)];
                float u=t-i;
                return b+.5f*u*(c-a+u*(2*a-5*b+4*c-d+u*(3*b-3*c+d-a)));
            }

            void CloudNecklace(){
                const int gilt=0xdbb378,brass=0x92664c,lapis=0x4058b3;
                Frame(V(1,0,0),0);
                float[] depths={51,62,67,77,89,108,125,141};
                Vector3 P(float x,float y,float lift=0)=>V(x,y,Profile((1180-y)/20,depths)+lift);
                // Two frog closures and two embroidered lapels. The necklace
                // crosses these seams and attaches to the blue stone beneath.
                for(int sign=-1;sign<=1;sign+=2){
                    int s=sign;
                    // Raised collar rim turns back alongside the neck.
                    Vector3 RimPoint(float t)=>V(s*(.5f+24*t),1162+10*t+6*t*t,64-2*t-20*t*t);
                    Wire(0x875441,1.05f,RimPoint,20);
                    Wire(gilt,.72f,t=>RimPoint(t)+V(0,-1.6f,1),20);
                    foreach(float y in new[]{1151f,1134f}){
                        Vector3 Knot(float t)=>P(s*(2+14*t),y+t*t*2,3.8f-4*t*t);
                        Wire(brass,1.35f,Knot,10);
                        Bead(Knot(1),3.9f,2.5f,1.65f,gilt,Metal,8);
                        Bead(Knot(1)+V(0,0,1.6f),1.9f,1.15f,.58f,0x75492f,Satin,8);
                    }
                    Vector3 Hem(float t)=>P(s*(5+64*t),1133-50*t+4*t*t,4.2f-11*t*t-10*Ramp(t,.74f,1));
                    Vector3 Lapel(float u,float t){
                        float h=9.5f*u*(.48f+.52f*Mathf.Sin(Mathf.PI*t));
                        return Hem(t)+V(0,h,-.74f*h+1.1f*Mathf.Sin(Mathf.PI*u));
                    }
                    Cloth(Lapel,6,26,0xe6e2fd,(u,t)=>.84f+.16f*u);
                    Wire(0x7d7296,1.12f,Hem,26,Satin);
                    Wire(0xd4cfee,.82f,t=>Lapel(1,t),26,Satin);
                    for(int j=0;j<6;j++)
                        Bead(Lapel(.5f,(j+.6f)/6)+V(0,0,.55f),2.65f,2.4f,1.27f,0xbbb7ed,Satin,4);
                    Vector3 Chain(float t){
                        float x=6+41*t;
                        return P(s*(x-17*t*t*t*t),1090+74*t,8-9*t*t-22*t*t*t*t*t);
                    }
                    Wire(brass,1.08f,Chain,28);
                    Wire(brass,1.08f,t=>Curve(Chain(1),V(s*30,1168,29),V(s*21,1165,16),t),14);
                    for(int j=1;j<=7;j++){
                        var p=Chain(j/8f);
                        Bead(p,1.83f,1.95f,1.74f,j%3==0?Pearl:gilt,Metal,8);
                    }
                }
                Wire(0x96724e,.69f,t=>P(0,1136+26*t,1.7f),12,Satin);
                Bead(P(0,1151,3),2.7f,2.3f,1.5f,gilt);
                Bead(P(0,1134,3),6.4f,6.5f,3.5f,brass);
                Bead(P(0,1134,6),4.9f,5.1f,3,lapis,Glass,8);
                Frame(V(1,1082,115),0,40);
                for(int j=0;j<8;j++){
                    float a=j*Tau/8;
                    float length=j%2==0?23:21.5f;
                    Vector3 Petal(float u,float t){
                        float v=u*2-1;
                        float w=Mathf.Sin(Mathf.PI*t)*4.7f;
                        var p=Circle(a,Mathf.Lerp(5,length,t))+Circle(a+Tau*.25f,w*v);
                        return p+V(0,0,-1+2.5f*Mathf.Sin(Mathf.PI*t)*(1-v*v));
                    }
                    Cloth(Petal,6,10,gilt,(u,t)=>.88f+.27f*Mathf.Sin(Mathf.PI*u),Metal);
                    foreach(float u in new[]{0f,1f})
                        Wire(brass,.85f,t=>Petal(u,t),12);
                }
                Vector3[] Rim(float r)=>new[]{V(0,r),V(r,0),V(0,-r),V(-r,0)};
                Badge(V(0,0,2.1f),Rim(16),7,brass,Metal);
                Badge(V(0,0,3.2f),Rim(14.3f),2,Honey,Metal);
                Bead(V(0,0,4),12f,12f,5.5f,lapis,Glass,4);
                Bead(V(-3,4,6.9f),1.15f,1.6f,.54f,0xd7f5ff,Glass);
            }

            void DragonLacing(){
                // The dark welt separates white-on-white details under the
                // desk lamp. Only the centre of the band catches a highlight.
                const int ink=0x4b4856,edge=0x696571,steel=0x9996ae,ice=0xf1efff;
                // Use the neutral satin response on grey thread so the
                // normal blue sheen does not tint it purple at night.
                const int binding=BlackSilk;
                Frame(V(1,0,0),0);
                float[] depths={39,40,43,46,52,62,74,88,101,112,121,129,132,132,130,125,119,121};
                Vector3 P(float x,float y,float lift=0){
                    float dip=Ramp(1100-y,0,67)*(1-Ramp(990-y,0,20));
                    float z=Profile((1145-y)/10,depths)+Mathf.Abs(x)*(.49f*dip+.07f);
                    return V(x,y,z+lift+5.5f*Ramp(1018-y,0,16)*(1-Ramp(981-y,0,10)));
                }
                // The neckline crosses the clavicle; it needs its own,
                // shallower profile than the laces on the front panel.
                float[] rim={48,52,58.7f,63.5f,68.2f,73.4f,78.7f,84.7f,90.4f,94.2f,92};
                for(int s=-1;s<=1;s+=2){
                    Vector3 Border(float t){
                        float y=1111-58*t;
                        return V(s*(3+74*t),y,Profile(t*10,rim)-6*Ramp(t,.94f,1));
                    }
                    Vector3 Lapel(float u,float t){
                        var p=Border(t);
                        float h=8*u*Mathf.Sin(t*Mathf.PI);
                        return p+V(0,h,-h*1.03f+.45f+1.18f*Mathf.Sin(u*Mathf.PI));
                    }
                    Cloth(Lapel,8,28,0xe4e4fb,(u,t)=>.76f+.23f*Mathf.Sin(u*2.1f));
                    Wire(edge,1.71f,Border,32,binding);
                    Wire(ice,.86f,t=>Border(t)+V(0,.36f,1.5f),32);
                    for(int j=0;j<7;j++){
                        var p=Border((j+.5f)/7)+V(0,0,1.4f);
                        Bead(p,2.57f,2.94f,1.36f,edge,binding,4);
                        Bead(p+V(0,.22f,.8f),1.6f,1.96f,1.06f,0xb5b0d3,Metal,4);
                    }
                    // Two folded silver leaves meet just above the throat clasp.
                    Vector3 Leaf(float u,float t){
                        float v=u*2-1;
                        float wing=Mathf.Pow(Mathf.Max(.001f,Mathf.Sin(Mathf.PI*t)),.83f);
                        float x=1.8f+13.8f*t+v*5.51f*wing;
                        float y=1129+19*t-v*3.9f*wing;
                        return V(s*x,y,44-.29f*x+wing*(3.6f-3*v*v));
                    }
                    Cloth(Leaf,8,13,0xc4c3e3,(u,t)=>.65f+.39f*u,Metal);
                    foreach(float u in new[]{0f,1f})
                        Wire(edge,.9f,t=>Leaf(u,t),15,binding);
                    Wire(ice,.87f,t=>Leaf(.54f,t)+V(0,0,.61f),14);
                }
                void Shield(Vector3 p,float w,float h){
                    Bead(p,w,h,3.4f,ink,binding,4);
                    Bead(p+V(0,.3f,1.16f),w*.81f,h*.83f,3.4f,steel,Metal,4);
                    Bead(p+V(0,.6f,2.4f),w*.57f,h*.58f,3.1f,0xb6b7ea,Glass,4);
                    Bead(p+V(-.16f*w,.22f*h,4.74f),.99f,1.37f,.56f,ice,Metal,6);
                }
                Shield(P(0,1122,2),8.8f,11.7f);
                Shield(P(0,1100,2),6,8.25f);
                // The six paired eyelets are also the origins of the short
                // diagonal folds on DragonSilk. Fit each edge to the bodice.
                float[] holes={1091,1069,1046,1022,997,975};
                float X(int i)=>10.5f+3*Mathf.Sin(i*.65f);
                for(int i=0;i<holes.Length;i++){
                    float x=X(i),y=holes[i];
                    foreach(int s in new[]{-1,1}){
                        Vector3 Ring(float t,float r,float h){
                            float a=t*Tau;
                            return P(s*x+r*Mathf.Cos(a),y+r*Mathf.Sin(a),h);
                        }
                        Wire(ink,1.18f,t=>Ring(t,2.81f,3.31f),16,binding);
                        Wire(0xb3afc9,.69f,t=>Ring(t,2.72f,4.21f),16,Metal);
                        if(i+1==holes.Length)continue;
                        bool over=s==(i%2==0?1:-1);
                        float next=X(i+1);
                        var across=new Vector2(y-holes[i+1],-s*(x+next)).normalized;
                        Vector3 Tape(float u,float t){
                            float v=u*2-1;
                            float arc=Mathf.Sin(Mathf.PI*t);
                            float width=1.13f+.94f*Mathf.Sqrt(Mathf.Max(0,arc));
                            float side=Mathf.Lerp(x,-next,t)*s+across.x*v*width;
                            float height=Mathf.Lerp(y,holes[i+1],t)+across.y*v*width-.67f*arc;
                            float lift=3.7f+(over?3.38f:.42f)*arc+.53f*(1-v*v)-1.76f*(1-Ramp(arc,0,.27f));
                            return P(side,height,lift);
                        }
                        Cloth(Tape,6,15,over?0xd7d5e3:0xa7a5b7,
                            (u,t)=>.78f+.22f*Mathf.Sin(Mathf.PI*u)+.04f*t);
                        foreach(float u in new[]{0f,1f})
                            Wire(ink,.78f,t=>Tape(u,t),16,binding);
                        Wire(ice,.51f,t=>Tape(.34f,t)+V(0,0,.47f),16,Metal,t=>Ramp(Mathf.Min(t,1-t),0,.17f));
                    }
                }
                // Joined drop links sit behind the facets, in front of the cloth.
                Wire(edge,1.15f,t=>V(0,983-13*t,128-5.6f*Mathf.Sin(Mathf.PI*t)),12,binding);
                Wire(edge,1.15f,t=>V(0,942-11*t,130),8,binding);
                foreach(float y in new[]{956,920}){
                    float size=y==956?1:.78f;
                    for(int s=-1;s<=1;s+=2){
                        Vector3 Rail(float t)=>V(s*(1-Mathf.Abs(2*t-1))*11*size,y+size*(14-28*t),130);
                        Wire(ink,2.05f,Rail,12,binding);
                        Wire(0xd7d6ef,1.04f,t=>Rail(t)+V(0,0,1.66f),12,Metal);
                    }
                    Shield(V(0,y,130),7*size,10*size);
                    Bead(V(0,y+14*size,130),2.4f,2.7f,2.1f,steel);
                    Bead(V(0,y-14*size,130),2.2f,2.5f,2.12f,steel);
                }
            }

            void Sunburst(){
                const int dye=0x302623,shadow=0x1a1211,trim=0xe5af6e;
                // The entire cravat and its braid are parametrised by the
                // same fold, including the shallow curved point at the hem.
                Frame(V(1,1146,0),0);
                Vector3 Fall(float u,float t){
                    float v=2*u-1;
                    float notch=Mathf.Abs(v);
                    float drop=12+118*t-t*t*t*(23*notch-8*notch*notch);
                    float side=(10+33*t)*v;
                    float pleat=2.2f*Mathf.Cos(v*6.9f+.31f*t)+3.2f*notch*notch;
                    float z=84+.545f*drop+pleat+7*Mathf.Sin(Mathf.PI*t)+11*Ramp(t,.58f,.9f);
                    return V(side,-drop,z);
                }
                Cloth(Fall,32,30,dye,(u,t)=>.84f+.28f*Mathf.Cos(u*13.8f-6.9f+.31f*t),BlackSilk);
                foreach(float u in new[]{0f,1f}){
                    Wire(shadow,1.22f,t=>Fall(u,t),32,BlackSilk);
                    Wire(trim,.62f,t=>Fall(u,t)+V(0,0,1.11f),32);
                }
                foreach(float t in new[]{.92f,.954f})
                    Wire(trim,.68f,u=>Fall(u,t)+V(0,0,.94f),32);
                var seed=Fall(.5f,.89f)+V(0,0,2);
                Bead(seed,2.5f,4.9f,1.4f,trim,Metal,4);
                for(int s=-1;s<=1;s+=2){
                    var p=Fall(.5f+s*.29f,.88f)+V(0,0,1.7f);
                    Bead(p,1.6f,2.9f,1.05f,trim,Metal,4);
                    Wire(trim,.68f,t=>Curve(seed+V(0,-1),seed+V(s*2,6),seed+V(s*6,8),t),10);
                }
                // Twelve individually cupped petals with a rolled darker edge.
                Frame(V(1,1147,98),0,26);
                for(int j=0;j<12;j++){
                    float a=j*Tau/12;
                    float r=j==3?37:j%2==0?32:31;
                    Vector3 Petal(float u,float t){
                        float v=2*u-1;
                        float width=4.54f*Mathf.Pow(Mathf.Max(.0001f,Mathf.Sin(Mathf.PI*t)),.77f);
                        float rise=5*Mathf.Sin(Mathf.PI*t)-1.85f*v*v+1.55f*(j%2);
                        return Circle(a,Mathf.Lerp(4,r,t),rise)+Circle(a+Tau*.25f,v*width);
                    }
                    Cloth(Petal,10,14,j%2==0?0xc55b2d:0xff8842,
                        (u,t)=>.86f+.23f*Mathf.Sin(u*Mathf.PI)+.13f*t);
                    foreach(float u in new[]{0f,1f})Wire(0x873620,.79f,t=>Petal(u,t),15,Satin);
                    Wire(0xffc58f,.75f,t=>Petal(.47f,.1f+.79f*t)+V(0,0,.52f),12,Metal,t=>Mathf.Sin(t*Mathf.PI));
                }
                Bead(V(0,0,5),9.2f,9.9f,5.6f,0x9a4a24);
                Bead(V(0,0,8),7.45f,8,4.5f,0xdf6726,Glass);
                Bead(V(-2,3,12.4f),1.35f,1.88f,.48f,Honey);
            }

            void MoonTab(){
                // The portrait has a navy collar stud above the K and a
                // short spectrum ribbon below it. Keep the existing seal.
                Frame(V(-11,1150,43),0);
                Bead(V(0,0,0),4.45f,5.2f,2.4f,0x777589);
                Bead(V(0,0,1.4f),3.76f,4.31f,2.5f,Midnight,Enamel);
                Frame(V(-11,1125,0),0);
                int[] thread={0x644fc2,0x2e93e5,0x3fd3bd,0xf1ce4a,0xe76651};
                Vector3 Tab(float u,float t){
                    float v=2*u-1;
                    return V(v*(4.1f+1.1f*t)-t*1.5f,-15-18*t,71.4f+9*t+6*t*t+.74f*(1-v*v));
                }
                Cloth(Tab,8,12,Midnight);
                for(int i=0;i<thread.Length;i++){
                    Cloth((u,t)=>Tab(.08f+.84f*(i+u)/5,t)+V(0,0,.4f),3,10,thread[i]);
                }
                Wire(0xdec293,.57f,u=>Tab(u,1)+V(0,0,.47f),10);
            }

            void IvoryFrill(){
                // Follow the V seam below the two black tails, with separate
                // scallops and a narrow piping on the dark bodice.
                Frame(V(0,0,0),0);
                for(int s=-1;s<=1;s+=2){
                    Vector3 Edge(float t,float u){
                        float x=96*t;
                        float y=954+1.135f*x-.0077f*x*x-8*Ramp(x,76,96)+2*Ramp(x,55,80);
                        float z=124-14*(1-Ramp(x,0,14))-14*Ramp(x,35,70)-42*Ramp(x,69,96);
                        float pleat=Mathf.Sin(7*Mathf.PI*t);
                        float rise=(6.7f+5.5f*pleat*pleat)*(1-Ramp(x,79,96));
                        return V(s*x,y+u*rise,z+1.2f+pleat*pleat*1.8f-u*(3+5*u));
                    }
                    Cloth(Edge,70,8,0xfff4e7,(t,u)=>.91f+.085f*Mathf.Sin(14*Mathf.PI*t-.2f*u));
                    Wire(0xf5dcd2,.86f,t=>Edge(t,1),70,Satin);
                    Vector3 Binding(float t,float u){
                        var p=Edge(t,0);
                        float x=Mathf.Abs(p.x);
                        float z=130+2.35f*Mathf.Sin(x*.04f)-14*Ramp(x,52,86)-37*Ramp(x,80,96);
                        float v=Mathf.Sqrt(u);
                        return V(p.x,p.y-u*(18+2*Mathf.Sin(Mathf.PI*t)),Mathf.Lerp(p.z,z,v)+1.8f*Mathf.Sin(Mathf.PI*u));
                    }
                    Cloth(Binding,54,14,0xfff4e7,(t,u)=>.91f+.085f*Mathf.Sin(u*Mathf.PI));
                    Wire(0x4c2d34,1.22f,t=>Binding(t,1)+V(0,0,1.1f),54,Satin);
                    Wire(0xe7b87e,.72f,t=>Binding(t,1)+V(0,0,2.1f),54);
                    Wire(0x39222c,1.25f,t=>Edge(t,0)+V(0,0,.9f),46,Satin);
                    Wire(0xe7b87e,.81f,t=>Edge(t,0)+V(0,0,2),46);
                }
                // The central fastening is a pierced gold bow and one hanging
                // lozenge. Its top follows the folded hem, its tip hangs free.
                Frame(V(0,926,129),0,21);
                for(int s=-1;s<=1;s+=2){
                    Vector3 Loop(float t){
                        float a=t*Tau;
                        float x=12+9.5f*Mathf.Cos(a);
                        return V(s*x,1.5f+4.5f*Mathf.Sin(a)+.18f*(x-12),-2+.11f*x);
                    }
                    Wire(Bronze,1.35f,Loop,25);
                    Wire(0xfbc787,.91f,t=>Loop(t)+V(0,0,1),25);
                }
                Bead(V(0,0),6.6f,7.8f,3.2f,Bronze);
                Bead(V(0,0,1.3f),5.8f,7.1f,3.2f,Gold);
                Bead(V(0,0,3.2f),4.3f,5.8f,2.6f,0x39202f,Enamel);
                Bead(V(-1,2.4f,5.4f),.91f,1.1f,.45f,Honey);
                Frame(V(0,898,125),0);
                Wire(Gold,1.04f,t=>V(0,23-12*t,3-3*t),8);
                Bead(V(0,0),9.6f,14.8f,3.4f,Bronze,Metal,4);
                Bead(V(0,0,1.2f),8.9f,13.6f,3.6f,Gold,Metal,4);
                Bead(V(0,0,2.7f),6.5f,10.7f,3.2f,0xf2a669,Glass,4);
            }
        }
    }
}
