using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        internal static readonly string[][] Themes={
            new[]{"鲸鱼抱枕","水母灯","水族箱"},
            new[]{"银翼抱枕","水晶簇","白羽银饰"},
            new[]{"花朵抱枕","向日葵","油画和旧书"},
            new[]{"黑猫玩偶","机械时钟","齿轮摆件"},
            new[]{"兔子玩偶","月球灯","星星小夜灯"},
            new[]{"青花抱枕","青花瓷瓶","竹制摆件"},
            new[]{"星轨抱枕","星球仪","星空投影灯"},
            new[]{"酒红抱枕","哥特烛台","蔷薇尖塔"}
        };
        static readonly int[] hues={0x4b8ed0,0xc5d8ef,0xc96237,0x383048,0xe9dbc5,0x297778,0x504785,0x912047};
        static readonly V Side=P(.39f,0,2.47f);
        sealed class Ornaments
        {
            internal Transform toy,large,small,charm,fish,orbit;
        }
        readonly Ornaments[] sets=new Ornaments[8];
        Transform stand,oldToy,displayBase,figureShadow;
        Ornaments current;
        float drift;

        void CharacterStyle(int n)
        {
            if(!stand){
                var m=New();
                m.Disk(Up(.715f),.313f,.035f,walnut,48);
                m.Disk(Up(.737f),.308f,.013f,oak,48);
                m.Hoop(Up(.717f),.313f,.0026f,gold,seg:48);
                m.Disk(Up(.21f),.244f,.018f,walnut);
                for(int i=0;i<3;i++){
                    var d=P(Sin(i*Tau/3),0,Cos(i*Tau/3));
                    m.Rod(d*.277f,d*.19f+Up(.714f),.019f,oak,10,.026f);
                    m.Rod(d*.277f,d*.27f+Up(.052f),.020f,gold);
                }
                stand=m.Draw(transform,"Accent table",Side,46);
                Shadow(stand,V.zero,.91f,.74f);
                oldToy=desk.Find("Reading stack/WhaleCharm");
                figureShadow=desk.Find("Charm shadow");
                displayBase=Node(transform,"Collection");
            }
            if(current!=null){
                Visible(current.toy,false);Visible(current.large,false);Visible(current.small,false);
                Visible(current.charm,false);current=null;
            }
            bool table=style.sideTable;
            Visible(stand,table && n<8 && !(style.hideSecond && style.hideThird));
            displayBase.localScale=V.one*(table?1:.833f);
            displayBase.localPosition=table?Side+Up(.744f):P(-1.57f,1.45f,2.918f);
            displayBase.localRotation=Quaternion.Euler(0,table?46:0,0);
            float top=style.deskSet==0?SceneFactory.DeskTop:.816f;
            figureShadow.localPosition=P(-1.16f,top+.001f,.95f);
            Visible(figureShadow,n<8 && !style.noFigure);
            oldToy.position=desk.TransformPoint(P(-1.16f,top,.955f));
            Visible(oldToy,n==0 && !style.noFigure);
            if(n>=8)return;
            var o=current=sets[n]??=MakeOrnaments(n);
            Visible(o.toy,!style.hideFirst);Visible(o.large,!style.hideSecond);Visible(o.small,!style.hideThird);
            Visible(o.charm,!style.noFigure);
            if(o.charm)o.charm.localPosition=P(-1.16f,top,.955f);
            o.toy.localPosition=P(-.039f,(style.rug==2?.003f:.023f)+(style.seat==3?0:.353f),.053f);
            o.large.localPosition=P(style.hideThird?0:-.157f,0,.016f);
            o.small.localPosition=P(style.hideSecond?0:.117f,0,0);
        }
        Ornaments MakeOrnaments(int n)
        {
            var o=new Ornaments{toy=Node(nook,Themes[n][0],V.zero,-9),large=Node(displayBase,Themes[n][1]),
                small=Node(displayBase,Themes[n][2])};
            Plush(n,o.toy);
            if(n!=0){
                o.charm=Instantiate(o.toy,desk,false);
                o.charm.name=Names[n]+" miniature";
                o.charm.localRotation=Quaternion.Euler(0,38,0);
                o.charm.localScale=V.one*(n==3||n==4?.307f:.335f);
            }
            Shadow(o.large,V.zero,.28f,.275f);Shadow(o.small,V.zero,.39f,.274f);
            switch(n){
                case 0: Aquarium(o);break;
                case 1: Feather(o);break;
                case 2: Atelier(o);break;
                case 3: Clockwork(o);break;
                case 4: case 6: Planet(o,n==4);break;
                case 5: Porcelain(o);break;
                case 7: RoseWindow(o);break;
            }
            return o;
        }
        static void Eyes(Shape a,float y,float z,float gap,int ink)
        {
            for(int s=-1;s<=1;s+=2){
                a.Puff(P(gap*s,y,z),P(.019f,.025f,.012f),ink,seg:12);
                a.Puff(P(gap*s-.003f,y+.006f,z-.005f),V.one*.007f,ivory,seg:10);
                a.Puff(P(gap*1.34f*s,y-.022f,z+.008f),P(.028f,.012f,.009f),rose,seg:12);
            }
            a.Pipe(t=>P((t-.5f)*.034f,y-.017f-.005f*Sin(PI*t),z-.009f),.002f,ink,9);
        }
        static void Star(Shape m,V p,float r,int ink)
        {
            m.Puff(p,P(2*r,.47f*r,.29f*r),ink,.89f,seg:10);
            m.Puff(p,P(.38f*r,2.36f*r,.31f*r),ink,.95f,seg:10);
        }
        void Plush(int n,Transform root)
        {
            var m=New();
            int c=hues[n];
            if(n==0){
                m.Puff(P(-.035f,.14f,0),P(.416f,.281f,.275f),c,.88f,seg:32);
                m.Puff(P(-.03f,.086f,-.01f),P(.395f,.175f,.281f),0xbce7f4,.91f,seg:32);
                m.Puff(P(-.02f,.064f,-.022f),P(.358f,.131f,.273f),ivory);
                m.Puff(P(.148f,.131f,0),P(.192f,.115f,.132f),c,.96f,P(0,0,32));
                for(int s=-1;s<=1;s+=2){
                    m.Puff(P(.21f+.032f*s,.216f,0),P(.074f,.126f,.078f),c,.96f,P(0,0,-47*s+14));
                    m.Puff(P(-.042f+s*.155f,.088f,-.101f),P(.125f,.064f,.081f),c,.86f,P(0,0,-29*s));
                }
                Eyes(m,.148f,-.132f,.062f,night);
                Star(m,P(.057f,.213f,-.106f),.026f,gold);
            }else if(n==3||n==4){
                int light=n==3?gold:0xffb4ac;
                m.Puff(Up(.095f),P(.20f,.186f,.173f),c);
                m.Puff(Up(.222f),P(.273f,.216f,.199f),c,.86f);
                for(int s=-1;s<=1;s+=2){
                    var angle=P(0,0,-s*14);
                    if(n==3){
                        m.Rod(P(s*.081f,.291f,0),P(s*.114f,.374f,0),.047f,c,14,.005f);
                        m.Rod(P(s*.081f,.304f,-.023f),P(s*.11f,.36f,-.009f),.026f,rose,12,.003f);
                    }else{
                        m.Puff(P(s*.068f,.362f,.004f),P(.079f,.212f,.071f),c,1,angle);
                        m.Puff(P(s*.068f,.372f,-.022f),P(.045f,.164f,.026f),light,1,angle);
                    }
                    m.Puff(P(s*.069f,.045f,-.053f),P(.093f,.089f,.134f),c);
                    m.Puff(P(s*.105f,.115f,-.056f),P(.066f,.124f,.083f),c,.9f,angle);
                }
                Eyes(m,.219f,-.096f,.043f,n==3?gold:night);
                m.Hoop(Up(.136f),.079f,.017f,rose);
                m.Puff(P(0,.121f,-.098f),V.one*.036f,gold);
            }else{
                m.Puff(Up(.161f),P(.359f,.332f,.175f),c,.56f,P(0,0,5),30);
                m.Pipe(t=>P(.178f*Soft(Cos(t*Tau),.56f),.161f+.164f*Soft(Sin(t*Tau),.56f),-.018f),.004f,gold,52);
                var center=P(0,.161f,-.09f);
                int trim=n==1?0x5b7aaf:gold;
                m.Hoop(center,.092f,.003f,trim,P(90,0,0));
                if(n==2 || n==5)Flower(m,center,.068f,n==2?gold:ivory,n==2?walnut:mint);
                if(n==7){
                    m.Hoop(center,.061f,.003f,rose,P(90,0,0));
                    for(int i=0;i<4;i++)m.Hoop(center+P(.031f*Cos(i*PI/2),.031f*Sin(i*PI/2),0),.032f,.003f,gold,P(90,0,0));
                }
                if(n==1 || n==6){
                    Star(m,center,.053f,trim);
                    for(int i=0;i<5;i++)Star(m,center+P(.073f*Sin(i*1.256f),.073f*Cos(i*1.256f),0),.012f,trim);
                }
            }
            m.Draw(root,"Embroidery");
        }
        static void Flower(Shape m,V p,float r,int c,int core)
        {
            for(int i=0;i<14;i++){
                float a=i*Tau/14;
                m.Puff(p+P(r*.7f*Cos(a),r*.7f*Sin(a),0),P(r*.88f,r*.38f,r*.22f),c,.88f,P(0,0,a*Rad2Deg),12);
            }
            m.Puff(p+P(0,0,-r*.09f),P(r,r,r*.47f),core);
        }
        void CharacterMotion(float dt)
        {
            if(current==null)return;
            drift+=dt;
            if(current.fish)current.fish.localPosition=P(.058f*Sin(drift*.87f),.11f+.018f*Sin(drift*1.3f),.006f);
            if(current.orbit)current.orbit.localRotation=Quaternion.Euler(0,drift*13,0);
        }
    }
}
