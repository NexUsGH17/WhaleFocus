using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        Transform gallery,moons,ledgeLights,dial,shortHand,longHand;
        readonly Transform[] prints=new Transform[2],faces=new Transform[2];
        readonly Material[] artPaper=new Material[2];
        int dialMinute=-1;

        Transform Mount(Transform parent,float scale)
        {
            var m=New();
            m.Box(V.zero,P(.411f,.519f,.025f),walnut);
            m.Box(P(0,0,-.011f),P(.401f,.509f,.017f),oak);
            m.Box(P(0,0,-.019f),P(.373f,.481f,.004f),gold);
            m.Box(P(0,0,-.022f),P(.368f,.476f,.003f),ivory);
            m.Box(P(0,.006f,-.024f),P(.319f,.424f,.001f),walnut);
            for(int s=-1;s<=1;s+=2)
                m.Box(P(s*.195f,0,-.021f),P(.008f,.497f,.004f),0xb2704d);
            m.Box(P(0,-.223f,-.024f),P(.069f,.003f,.002f),0x9c7351);
            var frame=m.Draw(parent,"Maple frame");
            frame.localScale=V.one*scale;
            var print=Node(frame,"Silkscreen",P(0,.006f,-.025f));
            print.gameObject.AddComponent<MeshFilter>().sharedMesh=paint.Own(WindowSky.QuadMesh(new Vector2(.316f,.421f),Color.white));
            print.gameObject.AddComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return print;
        }

        void HangPrints()
        {
            gallery=Node(transform,"Wall gallery");
            for(int i=0;i<2;i++){
                var tex=paint.Own(new WallPrint().Draw(i==0));
                var mat=artPaper[i]=paint.Own(new Material(Shader.Find("Standard")){name=tex.name,mainTexture=tex});
                mat.SetFloat("_Glossiness",.05f);
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap",tex);
                mat.SetColor("_EmissionColor",Color.white*.52f);
            }
            prints[0]=Mount(Node(gallery,"Above monitor",P(-2.067f,1.548f,3.055f)),1);
            prints[1]=Mount(Node(gallery,"Above nook",P(3.45f,1.713f,1.49f),90),1.37f);
        }

        void MakeDial()
        {
            dial=Node(transform,"Wall clock",P(3.457f,1.811f,2.582f),90);
            var body=New();
            V front=V.back;
            body.Rod(V.zero,front*.046f,.212f,walnut,68);
            body.Hoop(front*.044f,.201f,.013f,oak,P(90,0,0),64);
            body.Hoop(front*.048f,.188f,.004f,gold,P(90,0,0),64);
            body.Draw(dial,"Turned walnut");
            for(int k=0;k<2;k++){
                var m=New();
                int hour=k==0?night:ivory;
                m.Rod(front*.045f,front*.048f,.187f,k==0?0xffdea5:0x243452,68);
                for(int i=0;i<60;i++){
                    float a=i*Tau/60;
                    var d=P(Sin(a),Cos(a),0);
                    bool thick=i%5==0;
                    m.Box(d*(thick?.154f:.166f)+front*.05f,
                        P(thick?.012f:.0034f,thick?.036f:.013f,.003f),hour,P(0,0,-i*6));
                }
                m.Hoop(P(0,-.085f,-.051f),.017f,.002f,0xb1804a,P(90,0,0),20);
                m.Puff(P(0,-.085f,-.053f),P(.012f,.012f,.003f),0xc4844a,seg:10);
                faces[k]=m.Draw(dial,"Enamel "+k,mat:paint.Bright());
            }
            Transform Hand(string id,float length,float width,int color,float depth)
            {
                var m=New();
                m.Box(Up(length*.405f),P(width,length*1.19f,.006f),color);
                m.Box(Up(length*.814f)+front*.004f,P(width*.42f,length*.32f,.002f),gold);
                m.Rod(V.zero,front*.011f,width,gold,16);
                return m.Draw(dial,id,front*depth);
            }
            shortHand=Hand("Hour",.104f,.022f,0x693128,.058f);
            longHand=Hand("Minute",.147f,.015f,0xac4236,.074f);
        }

        void HangMoons()
        {
            var m=New();
            V Chain(float t)=>P((t-.5f)*.487f,-.077f*Sin(t*PI),-.025f);
            m.Pipe(Chain,.0024f,0xc68e57,34);
            for(int i=0;i<5;i++){
                float t=i*.25f;
                V p=Chain(t),center=p-Up(i==2?.157f:.09f);
                if(i==0||i==4)m.Rod(p,p+V.forward*.025f,.009f,gold);
                m.Rod(p,center,.0021f,gold);
                m.Puff(p-Up(.039f),V.one*.015f,ivory,seg:10);
                if(i==2){
                    m.Rod(center+V.forward*.003f,center-V.forward*.003f,.048f,gold,36);
                    m.Hoop(center,.057f,.0026f,ivory,P(90,0,0));
                    m.Rod(center-Up(.053f),center-Up(.105f),.002f,gold);
                    Star(m,center-Up(.13f),.021f,ivory);
                }else{
                    float s=i<2?1:-1, width=i==0||i==4?.48f:-.23f;
                    m.Surface(24,3,(u,v)=>{
                        float a=(s>0?1-u:u)*PI;
                        return center+P(-s*.043f*Sin(a)*Lerp(width,1,v),.043f*Cos(a),-.004f);
                    },gold,false);
                    m.Pipe(u=>center+P(-s*.043f*Sin(u*PI),.043f*Cos(u*PI),0),.002f,ivory,19);
                }
            }
            moons=m.Draw(transform,"Lunar phases",P(3.461f,1.511f,2.605f),90,paint.Bright());
        }

        void UnderShelf()
        {
            ledgeLights=Node(transform,"Shelf lighting");
            var m=New();
            for(int i=0;i<2;i++){
                float x=-1.57f+.52f*i;
                m.Box(P(x,1.804f,2.828f),P(.45f,.011f,.018f),0xffaf61);
            }
            m.Draw(ledgeLights,"Reading strips",mat:paint.Bright());
            // Two local pools on the backboard avoid adding real-time lights to the character.
            var pool=paint.Own(new Texture2D(64,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp});
            for(int y=0;y<32;y++)for(int x=0;x<64;x++){
                float k=Sin(PI*x/63f)*Pow(y/31f,1.6f);
                pool.SetPixel(x,y,new Color(1,.536f,.21f,.31f*k));
            }
            pool.Apply(false,true);
            var material=Glass(Color.white);material.mainTexture=pool;
            var quad=paint.Own(WindowSky.QuadMesh(new Vector2(.492f,.349f),Color.white));
            for(int j=0;j<2;j++){
                var board=Node(ledgeLights,"Reflected warmth",P(-1.57f+.52f*j,1.634f,3.061f));
                board.gameObject.AddComponent<MeshFilter>().sharedMesh=quad;
                board.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            }
        }
        void WallStyle(RoomOutfit o)
        {
            if(!gallery){HangPrints();MakeDial();HangMoons();UnderShelf();}
            Visible(gallery,o.wallArt!=2);
            Visible(dial,o.wallClock!=2);
            for(int k=0;k<2;k++){
                Visible(faces[k],o.wallClock==k);
                if(o.wallArt!=2)prints[k].GetComponent<MeshRenderer>().sharedMaterial=artPaper[o.wallArt==0?k:1-k];
            }
            Visible(moons,!o.noMoons);
            Visible(ledgeLights,!o.noShelfLight);
        }
        void UpdateHands(System.DateTime time)
        {
            if(!dial.gameObject.activeSelf)return;
            int minutes=time.Hour*60+time.Minute;
            if(minutes==dialMinute)return;
            dialMinute=minutes;
            shortHand.localRotation=Quaternion.Euler(0,0,-minutes*.5f);
            longHand.localRotation=Quaternion.Euler(0,0,-time.Minute*6);
        }
    }
}
