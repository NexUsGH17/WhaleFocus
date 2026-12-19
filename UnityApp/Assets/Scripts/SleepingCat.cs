using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        sealed class Sleeper
        {
            internal Transform root, body, shoulders, head, tail, tip, ears, pawA, pawB;
        }
        readonly Sleeper[] breeds=new Sleeper[3];
        Sleeper cat;
        float napTime,stretch=-1,roll=-1;
        internal void Stretch()
        {
            if(cat==null)return;
            stretch=0;roll=-1;
        }
        void PomodoroEnded(int _) => Stretch();

        // Facing -Z. The head, paws and tail keep their own pivots during a breath.
        Sleeper Kitten(int style)
        {
            int fur=style==0?0xe4894c:style==1?0x464058:0xf7e5c9;
            int stripe=style==0?0x98442e:style==1?0x29223b:0x968283;
            int bib=style==1?0xe7cfba:0xffe4c5;
            int black=0x30212e;
            var c=new Sleeper{root=Node(perch,"Sleeping cat "+style,V.zero,0)};
            Shadow(c.root,P(.024f,.0249f,.001f),.62f,.36f);
            var body=New();
            body.Puff(P(.04f,.096f,.015f),P(.382f,.215f,.251f),fur,.91f,P(0,-11,1),36);
            body.Puff(P(.043f,.068f,-.045f),P(.296f,.14f,.174f),bib,.95f);
            body.Puff(P(.149f,.069f,.039f),P(.193f,.165f,.214f),fur);
            for(int j=0;j<4;j++){
                float x=.003f+j*.046f;
                float r=Sqrt(1-Sq((x-.04f)/.193f));
                body.Pipe(t=>P(x+.007f*Sin(t*PI),.097f+.101f*r*Sin(1.3f+t*1.65f),.014f+x*.15f+.121f*r*Cos(1.3f+t*1.65f)),.009f,stripe,11);
            }
            c.body=body.Draw(c.root,"Tabby");
            var neck=New();
            neck.Puff(V.zero,P(.177f,.153f,.169f),bib);
            c.shoulders=neck.Draw(c.root,"Ruff",P(-.096f,.091f,-.027f));
            var head=New();
            head.Puff(V.zero,P(.206f,.177f,.165f),fur,.89f,V.zero,32);
            head.Puff(P(0,-.036f,-.041f),P(.185f,.109f,.094f),bib);
            for(int j=-1;j<=1;j++){
                float a=j*.029f;
                head.Puff(P(a,.062f,-.054f),P(.014f,.049f,.012f),stripe,1,P(39,0,-j*10),12);
            }
            var ears=New();
            for(int s=-1;s<2;s+=2){
                foreach(bool inner in new[]{false,true}){
                    float R=inner?.028f:.044f;
                    ears.Surface(16,8,(u,t)=>P(s*(.06f+t*.03f)+R*(1-t)*Cos(Tau*u),
                        (inner?.065f:.041f)+(inner?.055f:.095f)*t,
                        (inner?-.034f+.011f*t:-.002f)+R*.61f*(1-t)*Sin(Tau*u)),inner?0xf48b87:fur);
                }
                head.Pipe(t=>P(s*(.022f+.046f*t),-.002f-.011f*Sin(PI*t),-.084f+.015f*t),.0033f,black,10);
                head.Puff(P(.067f*s,-.026f,-.073f),P(.032f,.013f,.008f),0xf9ab92);
                head.Pipe(t=>P(s*.018f*t,-.038f-.005f*Sin(PI*t),-.089f+.001f*t),.0016f,black,8);
                for(int k=0;k<2;k++)
                    head.Rod(P(.067f*s,-.031f-.011f*k,-.072f),P(.118f*s,-.017f-.032f*k,-.079f),.0015f,ivory,5,.0005f);
            }
            head.Puff(P(0,-.026f,-.089f),P(.021f,.013f,.009f),0xbc5f5f);
            head.Rod(P(0,-.03f,-.089f),P(0,-.038f,-.089f),.0017f,black);
            c.head=head.Draw(c.root,"Sleepy face");
            c.ears=ears.Draw(c.head,"Ears");
            for(int k=0;k<2;k++){
                var paw=New();
                paw.Puff(P(0,0,-.035f),P(.073f,.063f,.143f),fur);
                paw.Puff(P(0,0,-.091f),P(.076f,.056f,.074f),bib);
                for(int i=-1;i<=1;i+=2)paw.Rod(P(.011f*i,.008f,-.124f),P(.011f*i,.02f,-.116f),.0013f,0xe7b995,5);
                var bone=paw.Draw(c.root,"Mittens");
                if(k==0)c.pawA=bone;else c.pawB=bone;
            }
            var tail=New();
            V Path(float u)=>P(.067f*Sin(PI*u)-.07f*u*u,.033f-.01f*u,-.190f*u);
            tail.Pipe(Path,.029f,fur,20,12);
            for(int k=1;k<5;k++)
                tail.Rod(Path(.199f*k),Path(.199f*k+.077f),.03f,stripe,14);
            c.tail=tail.Draw(c.root,"Curl",P(.173f,.026f,.043f));
            var tip=New();tip.Puff(P(-.074f,0,-.012f),P(.192f,.056f,.057f),fur);
            tip.Puff(P(-.147f,0,-.014f),P(.086f,.054f,.05f),bib);
            tip.Rod(P(-.077f,0,-.013f),P(-.10f,0,-.013f),.029f,stripe,14);
            c.tip=tip.Draw(c.tail,"Tail tip",Path(1));
            return c;
        }
        Transform perch;
        internal static readonly V CatSpot=P(3.22f,1.005f,1.974f);
        void SetCat(int style)
        {
            if(!perch){
                perch=Node(transform,"Wall bed",CatSpot,90);
                var bed=New();
                bed.Box(P(0,-.069f,.006f),P(.64f,.026f,.491f),oak);
                for(int s=-1;s<=1;s+=2){
                    bed.Box(P(s*.242f,-.145f,.237f),P(.031f,.162f,.024f),walnut);
                    bed.Rod(P(s*.242f,-.218f,.235f),P(s*.242f,-.079f,-.116f),.009f,gold);
                }
                bed.Puff(P(0,-.025f,-.01f),P(.624f,.091f,.383f),0x81545b,.56f);
                bed.Pipe(t=>P(.312f*Soft(Cos(Tau*t),.56f),-.023f,-.01f+.192f*Soft(Sin(Tau*t),.56f)),.005f,gold,60);
                bed.Draw(perch,"Velvet cushion");
            }
            Visible(perch,style!=3);
            if(cat!=null)Visible(cat.root,false);
            cat=null;
            if(style==3)return;
            cat=breeds[style]??=Kitten(style);
            cat.root.localPosition=P(-.044f,-.004f,.036f);
            Visible(cat.root,true);
            AnimateCat(0);
        }
        static float Ease(float a,float b,float f)=>SmoothStep(0,1,InverseLerp(a,b,f));
        void AnimateCat(float dt)
        {
            if(cat==null)return;
            napTime+=dt;
            if(napTime>=42){napTime-=42;if(stretch<0)roll=0;}
            if(roll>=0){roll+=dt;if(roll>=5.6f)roll=-1;}
            if(stretch>=0){stretch+=dt;if(stretch>=4.3f)stretch=-1;}
            float breath=Sin(napTime*2.19f)*.5f+.5f;
            float lean=Ease(.02f,1.6f,roll)-Ease(3.8f,5.5f,roll);
            float reach=Ease(0,1.55f,stretch)-Ease(2.16f,4.17f,stretch);
            float lift=Ease(0,.67f,stretch)-Ease(.8f,1.54f,stretch)+
                .6f*(Ease(2.01f,2.85f,stretch)-Ease(2.92f,4.27f,stretch));
            float flick=Pow(Max(0,Cos(napTime*.81f)),12)*Sin(napTime*6.8f);
            var c=cat;
            c.body.localScale=P(1+.01f*breath,1+.044f*breath+.17f*reach,1+.026f*breath);
            c.body.localRotation=Quaternion.Euler(-75*lean,0,12*reach);
            c.body.localPosition=P(0,.103f,0)-c.body.localRotation*Up(.103f)+P(.01f*reach,.018f*lean,.029f*reach);
            c.head.localPosition=P(-.128f-.01f*reach,.133f+.003f*breath+.06f*lift+.015f*lean,-.096f+.046f*lean-.022f*reach);
            c.head.localRotation=Quaternion.Euler(18+10*lift+22*lean,-13+10*reach,7-14*lift-44*lean+2*breath);
            c.ears.localRotation=Quaternion.Euler(5*flick,0,-6*flick);
            c.pawA.localPosition=P(-.187f-.013f*reach,.037f+.114f*lean,-.063f-.062f*reach+.04f*lean);
            c.pawB.localPosition=P(-.09f,.036f+.075f*lean,-.073f-.063f*reach+.054f*lean);
            c.pawA.localRotation=Quaternion.Euler(33*lean,11+reach*6,0);
            c.pawB.localRotation=Quaternion.Euler(55*lean,-6,0);
            c.tail.localRotation=Quaternion.Euler(5*reach+6*lean,-6-2*Sin(napTime*1.35f)-8*flick,0);
            c.tip.localRotation=Quaternion.Euler(0,5*Sin(1.24f*napTime)+19*flick,-5-7*flick-11*reach);
        }
    }
}
