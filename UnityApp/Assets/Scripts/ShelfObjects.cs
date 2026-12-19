using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        static void Foot(Shape m,float radius,int c)
        {
            m.Disk(Up(.012f),radius,.024f,c);
            m.Hoop(Up(.022f),radius,.002f,gold);
        }
        void Aquarium(Ornaments o)
        {
            var m=New();Foot(m,.092f,slate);
            m.Rod(Up(.022f),Up(.207f),.004f,skyBlue,10);
            m.Draw(o.large,"Stand");
            var lamp=New();
            lamp.Puff(Up(.214f),P(.18f,.128f,.18f),0x429bc8,.82f);
            lamp.Hoop(Up(.18f),.083f,.006f,0x7de5fa);
            for(int i=0;i<11;i++){
                float a=i*Tau/11;
                float length=.088f+.021f*Sin(i*7);
                lamp.Pipe(t=>P(.058f*Cos(a)+.012f*Sin(a+7*t),.178f-t*length,.054f*Sin(a)+.012f*Cos(a+5*t)),
                    .0038f,i%2==0?0x6fc8ff:0x956cde,17);
                lamp.Puff(P(.079f*Cos(a),.224f+.014f*Sin(8*a),.079f*Sin(a)),V.one*.014f,0xb9faff,seg:10);
            }
            lamp.Draw(o.large,"Jellyfish",mat:paint.Bright());
            m=New();
            m.Box(P(0,.11f,.073f),P(.258f,.192f,.006f),0x215173);
            for(int s=-1;s<=1;s+=2){
                m.Box(Up(.11f+s*.098f),P(.27f,.021f,.16f),night);
                m.Box(P(.127f*s,.111f,-.074f),P(.006f,.18f,.006f),0x96d4eb);
                for(int i=0;i<7;i++)m.Puff(P(s*(.086f+.004f*i),.057f,.02f-.013f*i),
                    P(.023f,.06f+.064f*Abs(Sin(i*4)),.019f),i%2==0?leaf:mint,.89f,P(0,0,i*9-21),10);
            }
            for(int i=0;i<25;i++)m.Puff(P(i*.009f-.11f,.026f,Sin(i*1.64f)*.052f),P(.021f,.017f,.027f),i%2==0?ivory:gold,seg:10);
            m.Box(Up(.027f),P(.255f,.011f,.148f),gold);
            m.Draw(o.small,"Aquascape");
            var glass=New();
            glass.Box(Up(.11f),P(.254f,.176f,.146f),ivory);
            glass.Draw(o.small,"Water",mat:Glass(new Color(.28f,.81f,1,.16f)));
            var fish=New();
            fish.Puff(V.zero,P(.071f,.04f,.02f),0xf56c32);
            fish.Puff(P(.034f,0,0),P(.025f,.035f,.007f),rose);
            fish.Puff(P(-.018f,.004f,-.009f),V.one*.0055f,night,seg:10);
            fish.Puff(P(-.006f,0,0),P(.008f,.04f,.021f),ivory);
            o.fish=fish.Draw(o.small,"Clownfish");
            o.fish.localPosition=Up(.11f);
            var glow=New();
            glow.Box(P(0,.193f,-.073f),P(.24f,.005f,.006f),0x83fff9);
            for(int i=0;i<6;i++)glow.Hoop(P(.06f+.01f*Cos(i),.069f+.02f*i,-.047f),.004f,.00075f,skyBlue,P(90,0,0),12);
            glow.Draw(o.small,"Aquarium light",mat:paint.Bright());
        }
        void Feather(Ornaments o)
        {
            var m=New();Foot(m,.098f,night);
            for(int i=-2;i<=2;i++){
                var p=P(.025f*i,.027f,-.022f*Abs(i));
                var end=p+P(.023f*i,.191f-.047f*Abs(i),0);
                int ink=i%2==0?0x8ac6ea:0xc1bbff;
                m.Rod(p,end,.026f,ink,6,.031f);
                m.Rod(end,end+(end-p)*.28f,.031f,0xbcecf9,6,.001f);
                Star(m,end+P(0,-.02f,-.032f),.01f,ivory);
            }
            m.Draw(o.large,"Quartz");
            m=New();Foot(m,.103f,slate);
            const int silver=0xc0cfeb;
            m.Hoop(Up(.15f),.119f,.006f,silver,P(90,0,0),48);
            V Stem(float t)=>P(-.082f+.143f*t,.047f+.229f*t*t,0);
            m.Pipe(Stem,.004f,silver);
            for(int j=0;j<15;j++){
                float u=.21f+j*.049f;
                var p=Stem(u);
                for(int i=-1;i<=1;i+=2)
                    m.Rod(p,p+P(.012f+.038f*i*Sin(PI*u),.036f-.017f*i,0),.0085f,ivory,8,.001f);
            }
            Star(m,P(-.064f,.19f,0),.021f,gold);
            m.Draw(o.small,"Silver feather");
        }
        void Atelier(Ornaments o)
        {
            var m=New();
            m.Rod(V.zero,Up(.105f),.057f,mint,24,.076f);
            m.Hoop(Up(.103f),.075f,.006f,ivory);
            for(int j=-1;j<=1;j++){
                var p=P(.067f*j,.319f-.088f*Abs(j),.014f-.036f*Abs(j));
                m.Rod(Up(.085f),p,.005f,leaf);
                m.Puff(p*.65f+P(j*.033f,0,0),P(.087f,.036f,.036f),sage,.95f,P(0,0,34*j));
                Flower(m,p,j==0?.072f:.047f,0xffb121,walnut);
            }
            m.Draw(o.large,"Sunflowers");
            m=New();
            for(int i=0;i<3;i++){
                V p=P(i==1?.014f:0,.017f+i*.034f,0);
                m.Box(p,P(.21f,.032f,.149f),i==0?0x883d31:i==1?slate:leaf);
                m.Box(p+P(0,0,-.005f),P(.199f,.024f,.144f),ivory);
                m.Box(p+P(-.089f,0,-.078f),P(.011f,.033f,.006f),gold);
            }
            m.Box(Up(.201f),P(.245f,.20f,.028f),oak);
            m.Box(P(0,.2f,-.015f),P(.226f,.18f,.005f),gold);
            m.Box(P(0,.2f,-.019f),P(.213f,.167f,.004f),0xf69c65);
            m.Puff(P(.038f,.236f,-.021f),P(.051f,.051f,.004f),ivory);
            for(int i=0;i<24;i++){
                float h=.041f+.031f*Cos(i*.22f);
                m.Box(P(i*.0087f-.1f,.119f+h*.5f,-.024f),P(.009f,h,.005f),i%3==0?0x484973:0x4b597c);
            }
            m.Box(P(0,.138f,-.029f),P(.209f,.043f,.004f),0x437b98);
            for(int i=0;i<6;i++)m.Box(P(.038f+.005f*Sin(i),.123f+i*.006f,-.032f),P(.042f*Abs(Sin(i)),.002f,.002f),gold);
            m.Draw(o.small,"Sunset study",yaw:7);
        }
        void Clockwork(Ornaments o)
        {
            for(int k=0;k<2;k++){
                var m=New();Foot(m,.098f,walnut);
                m.Rod(Up(.018f),Up(.068f),.011f,gold);
                var p=Up(.153f);
                m.Hoop(p,.096f,.008f,gold,P(90,0,0));
                if(k==0){
                    m.Rod(p+P(0,0,.02f),p,.091f,night,32);
                    for(int i=0;i<12;i++){
                        var v=P(Sin(i*PI/6),Cos(i*PI/6),-.05f);
                        m.Rod(p+v*.07f,p+v*.085f,.0027f,ivory);
                    }
                    m.Rod(p,p+P(-.047f,.025f,-.005f),.004f,gold);
                    m.Rod(p,p+P(.036f,.056f,-.005f),.003f,ivory);
                }else{
                    for(int j=-1;j<=1;j++){
                        var c=p+P(.053f*j,.036f*j,0);
                        m.Hoop(c,.027f,.007f,oak,P(90,0,0));
                        for(int i=0;i<10;i++){
                            var v=P(Cos(i*Tau/10),Sin(i*Tau/10),0);
                            m.Rod(c+v*.014f,c+v*.037f,.004f,gold);
                        }
                    }
                }
                m.Draw(k==0?o.large:o.small,k==0?"Carriage clock":"Gears");
            }
        }
        void Planet(Ornaments o,bool moon)
        {
            var m=New();Foot(m,.091f,walnut);
            if(!moon){
                m.Rod(Up(.021f),Up(.146f),.01f,gold);
                m.Hoop(Up(.152f),.12f,.004f,gold,P(80,11,-18));
            }
            m.Draw(o.large,"Orrery");
            m=New();
            m.Puff(V.zero,V.one*.19f,moon?0xfbbb61:0x705bd8,seg:36);
            if(moon){
                for(int i=0;i<13;i++){
                    var axis=P(.749f*Cos(i*2.4f),.681f*Sin(i*1.7f),-.71f).normalized;
                    m.Puff(axis*.087f,V.one*(.025f+.008f*Sin(i)),0xc97e51,seg:10);
                }
            }else{
                m.Hoop(V.zero,.127f,.007f,gold,P(13,0,22));
                m.Hoop(V.zero,.14f,.002f,ivory,P(13,0,22));
                m.Puff(P(.102f,.077f,.034f),V.one*.046f,rose);
            }
            o.orbit=m.Draw(o.large,moon?"Moon":"Saturn",Up(moon?.119f:.152f),mat:paint.Bright());
            m=New();Foot(m,.098f,slate);
            if(!moon)m.Puff(Up(.032f),P(.185f,.133f,.185f),0x403d75);
            m.Draw(o.small,"Starlight");
            m=New();
            if(moon){
                m.Rod(Up(.021f),Up(.135f),.006f,gold);
                Star(m,Up(.139f),.09f,gold);
            }else{
                for(int j=0;j<21;j++){
                    float a=j*2.39996f,d=.064f+.0017f*j;
                    Star(m,P(d*Sin(a),.088f+.011f*j,d*Cos(a)),j%4==0?.022f:.009f,j%2==0?gold:skyBlue);
                }
            }
            m.Draw(o.small,"Starlight projection",mat:paint.Bright());
        }
        void Porcelain(Ornaments o)
        {
            var m=New();
            float Radius(float t)=>.043f+.047f*Sin(PI*Pow(t,.74f))-.031f*Sin(t*PI*1.14f)*t;
            m.Surface(44,28,(u,t)=>P(Radius(t)*Cos(u*Tau),.216f*t,Radius(t)*Sin(u*Tau)),ivory);
            for(int i=0;i<=6;i++){
                float t=i/6f;
                m.Hoop(Up(.216f*t),Radius(t),i%3==0?.006f:.002f,0x28559b);
            }
            for(int i=0;i<9;i++)
                m.Puff(P(.078f*Cos(i*Tau/9),.091f,.078f*Sin(i*Tau/9)),P(.026f,.042f,.026f),0x3375ba);
            m.Draw(o.large,"Blue and white");
            m=New();Foot(m,.095f,oak);
            for(int i=-1;i<=1;i++){
                float h=.249f-.058f*i;
                V p=P(i*.043f,0,i*.011f);
                m.Rod(p,p+Up(h),.018f,0x90a64d);
                for(int j=1;j<=4;j++)m.Hoop(p+Up(j*h/4),.019f,.0025f,gold);
                m.Puff(p+Up(h-.036f)+P(.038f,0,0),P(.111f,.026f,.022f),leaf,1,P(0,24,25));
                m.Puff(p+Up(h-.034f)-P(.039f,0,0),P(.089f,.025f,.018f),sage,1,P(0,8,-36));
            }
            m.Draw(o.small,"Bamboo");
        }
        void RoseWindow(Ornaments o)
        {
            var m=New();Foot(m,.082f,night);
            m.Rod(Up(.012f),Up(.14f),.018f,night);
            var glow=New();
            for(int i=-1;i<=1;i++){
                var p=P(i*.065f,.138f-.04f*Abs(i),0);
                m.Rod(Up(.086f),p,.007f,gold);
                m.Disk(p,.029f,.009f,gold);
                m.Rod(p,p+Up(.083f),.014f,ivory);
                glow.Puff(p+Up(.106f),P(.023f,.049f,.024f),0xff9738);
            }
            m.Draw(o.large,"Candelabrum");
            glow.Draw(o.large,"Candlelight",mat:paint.Bright());
            m=New();Foot(m,.121f,night);
            for(int i=-1;i<=1;i++){
                var p=P(i*.067f,.215f-.076f*Abs(i),0);
                m.Box(P(p.x,p.y/2,0),P(.064f,p.y,.067f),slate);
                m.Rod(p,p+Up(.115f),.055f,night,4,.0005f);
                m.Box(P(p.x,.077f,-.034f),P(.023f,.082f,.004f),0x9e284e);
                m.Hoop(p+P(0,-.019f,-.036f),.019f,.003f,gold,P(90,0,0));
            }
            m.Draw(o.small,"Rose spires");
        }
    }
}
