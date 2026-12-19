using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        Transform greenery,plants,clapper,bell,knot;
        Transform[] strings;
        readonly Transform[] bells=new Transform[2];
        float breezeTime,wind;
        static void Rosette(Shape a,V origin,float r,int hue)
        {
            a.Rod(origin,origin+Up(r*1.19f),r*.73f,hue,22,r);
            a.Disk(origin+Up(r*1.12f),r*1.06f,r*.18f,ivory);
            a.Disk(origin+Up(r*1.22f),r*.92f,r*.08f,walnut);
            for(int k=0;k<22;k++){
                float t=k/22f,b=k*2.39996f,reach=r*(.67f-t*.52f);
                a.Puff(origin+P(Cos(b)*reach,r*(1.41f+t*.57f),Sin(b)*reach),
                    P(r*.58f,r*1.19f,r*.38f),k%3==0?sage:k%3==1?mint:leaf,.93f,P(0,-b*Rad2Deg,-64+61*t),10);
            }
        }
        Material Glass(Color tint)
        {
            var m=paint.Own(new Material(Shader.Find("Sprites/Default")){color=tint});
            m.renderQueue=3030;
            return m;
        }
        void MakeWindow()
        {
            greenery=Node(transform,"Trailing pothos",P(.465f,2.108f,2.77f));
            var holder=New();
            holder.Rod(Up(.536f),Up(.274f),.004f,gold);
            for(int i=0;i<3;i++)
                holder.Rod(Up(.274f),P(.099f*Cos(i*Tau/3),.067f,.099f*Sin(i*Tau/3)),.003f,ivory);
            holder.Puff(V.zero,P(.194f,.141f,.194f),0xcb7958,.76f);
            holder.Disk(Up(.046f),.103f,.026f,ivory);
            holder.Disk(Up(.063f),.09f,.009f,walnut);
            holder.Draw(greenery,"Hanging planter");
            strings=new Transform[7];
            for(int i=0;i<strings.Length;i++){
                float theta=Tau*i/strings.Length;
                var vine=New();
                float length=.17f+.38f*Sq(Sin(theta*2.2f));
                V At(float t)=>P(.038f*Sin(t*8+theta)+t*.055f,-t*length,.03f*Sin(5*t+theta));
                vine.Pipe(At,.0035f,leaf,14);
                for(int j=0;j<10;j++){
                    float t=j*.104f,s=j%2==0?1:-1;
                    V p=At(t);
                    int col=(j+i)%3==0?leaf:(j+i)%3==1?0x65985b:0x98bf69;
                    vine.Puff(p+P(.026f*s,-.018f,-.008f),P(.059f,.083f,.019f),col,.96f,P(-17,26,43*s),10);
                    vine.Rod(p,p+P(.04f*s,-.036f,-.019f),.0016f,0xc4d575,5);
                }
                strings[i]=vine.Draw(greenery,"Pothos",P(.101f*Cos(theta),.053f,.101f*Sin(theta)),theta*Rad2Deg*-1);
            }
            var succ=New();
            Rosette(succ,V.zero,.065f,0x739da3);
            Rosette(succ,P(.186f,0,.019f),.086f,0xc97c5e);
            Rosette(succ,P(.351f,0,-.033f),.05f,0xb27a58);
            plants=succ.Draw(transform,"Succulents",P(.858f,.65f,2.979f));
            knot=Node(transform,"Chime",P(2.63f,2.644f,2.71f));
            var cord=New();
            cord.Rod(V.zero,Up(-.657f),.003f,gold);
            cord.Puff(Up(-.63f),V.one*.037f,gold);
            cord.Draw(knot,"Cord");
            bell=Node(knot,"Furin",Up(-.658f));
            for(int s=0;s<2;s++){
                int hue=s==0?0x65e2ef:0xffaf70;
                var edge=New();
                edge.Hoop(Up(-.125f),.087f,.005f,hue);
                edge.Hoop(Up(-.018f),.047f,.003f,gold);
                for(int i=0;i<9;i++){
                    float t=i*Tau/9;
                    edge.Puff(P(.085f*Cos(t),-.089f,.085f*Sin(t)),V.one*.016f,ivory);
                }
                bells[s]=edge.Draw(bell,"Painted glass",mat:paint.Bright());
                var glass=New();
                glass.Surface(26,12,(u,t)=>{
                    float a=.006f+1.77f*(1-t);
                    return P(.09f*Sin(a)*Cos(u*Tau),-.107f*(1-Cos(a)),.09f*Sin(a)*Sin(u*Tau));
                },ivory);
                var color=RoomPaletteMesh.ColorOf(hue);color.a=.44f;
                glass.Draw(bells[s],"Glass bell",mat:Glass(color));
            }
            var tag=New();
            tag.Rod(V.zero,Up(-.141f),.003f,gold);
            tag.Puff(Up(-.085f),V.one*.052f,rose);
            tag.Box(Up(-.216f),P(.042f,.163f,.003f),ivory);
            tag.Box(Up(-.27f),P(.043f,.028f,.004f),mint);
            tag.Puff(P(0,-.172f,-.003f),P(.026f,.026f,.005f),rose);
            clapper=tag.Draw(bell,"Wish",Up(-.049f),50);
        }
        int lastCurtain=-1;
        void WindowStyle(RoomOutfit o)
        {
            if(!greenery)MakeWindow();
            Visible(greenery,!o.noVines);Visible(plants,!o.noSucculents);
            Visible(knot,o.chime!=2);
            for(int i=0;i<2;i++)Visible(bells[i],o.chime==i);
            if(sky)sky.ShowDrops=!o.noRain;
            if(lastCurtain==o.curtain)return;
            lastCurtain=o.curtain;
            foreach(Transform item in room){
                if(item.name!="Curtain")continue;
                Visible(item,o.curtain!=2);
                var mesh=item.GetComponent<MeshFilter>().sharedMesh;
                var colors=mesh.colors;
                for(int i=0;i<colors.Length;i++){
                    float fold=Cos((i%25)/24f*PI*10),y=(i/25)/20f;
                    colors[i]=o.curtain==0 ? new Color(.8f+.08f*fold,.846f+.091f*fold,.94f+.056f*fold,.33f+.14f*fold+.085f*y):
                        new Color(.11f+.018f*fold,.16f+.022f*fold,.25f+.025f*fold,Lerp(.8f,.22f,y));
                }
                mesh.colors=colors;
            }
        }
        void WindowMotion(float dt)
        {
            breezeTime+=dt;
            wind=MoveTowards(wind,sky?sky.Breeze:0,dt*.5f);
            float a=1+wind*1.3f;
            if(greenery.gameObject.activeSelf)
                for(int i=0;i<strings.Length;i++)
                    strings[i].localRotation=Quaternion.Euler(3*a*Sin(.87f*breezeTime+i),-360f*i/strings.Length,5*a*Sin(1.22f*breezeTime+.65f*i));
            if(knot.gameObject.activeSelf){
                float u=breezeTime;
                bell.localRotation=Quaternion.Euler(2*a*Cos(1.9f*u),0,a*4*Sin(2.1f*u));
                clapper.localRotation=Quaternion.Euler(4*Sin(u*4),49+32*Cos(1.2f*u),a*(Sin(2.1f*u-.67f)*12+4*Sin(4.5f*u)));
            }
        }
    }
}
