using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        internal static readonly V Nook=P(1.5f,0,1.1222f);
        Transform nook,seat,rug,throwCloth,novels;
        readonly Transform[] seats=new Transform[3],rugs=new Transform[2],throws=new Transform[2];
        static float Rim(float a)=>.447f+.028f*Cos(2*a)-.013f*Cos(8*a);
        static float Rise(float a)=>.385f+.334f*Pow(.5f+.5f*Sin(a),1.68f);
        static V Bean(float a,float k)
        {
            float h=Rise(a),r=Rim(a),wrinkle=.009f*Cos(a*16)+.006f*Sin(a*25);
            float v,rho;
            if(k<.5f){
                float t=k*2;
                rho=r*(.77f+.27f*Pow(Max(0,Sin(PI*t)),.57f))+.016f*t;
                v=.02f+(h-.02f)*(.5f-.5f*Cos(t*PI));
            }else{
                float t=(k-.5f)*2;
                rho=(r*.77f+.016f)*(1-t);
                v=.288f+(h-.288f)*Pow(1-t,3.3f);
            }
            float fold=Pow(Max(0,Cos(8*a)),12);
            rho+=(-.012f*fold+wrinkle*.33f)*Sin(k*PI);
            v-=.012f*fold*Sin(k*PI);
            return P(rho*Cos(a),v,rho*.93f*Sin(a)+Max(0,v-.38f)*.23f);
        }
        Transform MakeSeat(int k)
        {
            var m=New();
            int c=k==0?0x315465:k==1?0xc77152:0x777691;
            int piping=k==0?0x648190:k==1?0xffb27f:0xb1aec9;
            m.Surface(112,34,(u,v)=>Bean(Tau*u,v),c);
            for(int i=0;i<8;i++){
                float a=i*PI/4;
                m.Pipe(t=>Bean(a,.056f+.589f*t)+P(.002f*Cos(a),.002f,.002f*Sin(a)),.0027f,piping,29);
            }
            m.Pipe(t=>Bean(t*Tau,.48f)+Up(.002f),.0045f,piping,95);
            m.Pipe(t=>Bean(t*Tau,.16f),.004f,piping,95);
            // Low front lip and individual cushion creases settle around the sleeper.
            m.Puff(P(0,.313f,-.016f),P(.646f,.098f,.467f),piping,.78f);
            m.Pipe(t=>P(.30f*Cos(Tau*t),.331f,-.015f+.211f*Sin(Tau*t)),.004f,ivory,56);


            var sofa=m.Draw(nook,"Beanbag "+k);
            Shadow(sofa,V.zero,1.34f,1.18f);
            return sofa;
        }
        static V Wool(float x,float t)
        {
            float a=-.89f+x*.94f+.04f*Sin(t*6+x);
            float k=Max(.263f,.724f-.673f*t);
            float fall=Max(0,.263f-(.724f-.673f*t));
            var p=Bean(a,k);
            float ripple=.022f+.012f*Sin(29*x+5*t)+.004f*Cos(51*x);
            var side=P(Cos(a),0,Sin(a));
            float bend=Clamp((.48f-k)*9,-.18f,1.48f);
            return p+side*(ripple*Sin(bend)+fall*.19f)+Up(ripple*Cos(bend)-fall*.61f);
        }
        Transform MakeBlanket(int k)
        {
            var m=New();
            int yarn=k==0?0xb56540:0x879ec1,trim=k==0?0xffcd84:0xc6ebeb;
            m.Surface(37,36,(x,t)=>Wool(1-x,t),yarn,false);
            for(int i=0;i<7;i++){
                float b=.16f+.12f*i;
                m.Surface(32,3,(x,t)=>Wool(1-x,b+t*.021f)+P(.004f,.004f,-.002f),i%3==1?trim:ivory,false);
            }
            for(int i=0;i<24;i++){
                float x=i/23f;var p=Wool(x,1);
                m.Rod(p,p+P(.009f*Sin(109*x),-.048f-.008f*Cos(60*x),-.014f),.0041f,ivory,6,.0027f);
            }
            return m.Draw(nook,"Tasselled throw "+k);
        }
        Transform MakeRug(int k)
        {
            var m=New();
            int warp=k==0?0xc48a6b:0x56678b, edge=k==0?0xffdfac:0xbbcfde, line=k==0?0x89474a:0x32395d;
            m.Disk(V.zero,.823f,.014f,warp,80);
            m.Disk(Up(.007f),.715f,.004f,line,80);
            m.Disk(Up(.010f),.636f,.003f,warp,80);
            foreach(float r in new[]{.633f,.705f,.757f,.805f})m.Hoop(Up(.009f),r,.0045f,edge,seg:92);
            for(int i=0;i<112;i++){
                float t=Tau*i/112f;
                var dir=P(Cos(t),0,Sin(t));var perp=V.Cross(dir,V.up);
                m.Rod(dir*.796f+Up(.005f),dir*(.847f+.01f*Sin(29*t))+Up(.002f),.009f,edge,5,.006f);
                if(i%2==0){
                    m.Box(dir*.668f+Up(.009f),P(.033f,.003f,.033f),edge,Up(45-t*Rad2Deg));
                    m.Rod(dir*.766f+Up(.009f)-perp*.008f,dir*.793f+Up(.009f)+perp*.008f,.004f,line,6);
                }
            }
            return m.Draw(nook,"Braided rug "+k,P(-.047f,.01f,-.029f));
        }
        Transform MakeBooks()
        {
            var group=Node(nook,"Bedside reading",P(-.58f,0,-.15f),-18);
            for(int j=0;j<3;j++){
                var m=New();int cover=j==0?0x474e70:j==1?0x944946:0x6b9583;
                m.Box(Up(.019f),P(.192f,.031f,.249f),ivory);
                for(int h=0;h<2;h++)m.Box(Up(.002f+h*.034f),P(.202f,.004f,.258f),cover);
                m.Box(P(-.098f,.019f,0),P(.007f,.036f,.258f),cover);
                for(int h=-1;h<2;h+=2)m.Box(P(-.103f,.019f,.097f*h),P(.003f,.032f,.007f),gold);
                m.Hoop(Up(.039f),.048f,.003f,gold);
                m.Box(P(.047f,.015f,-.14f),P(.019f,.002f,.056f),rose);
                m.Draw(group,"Journal",P(.003f*j,.038f*j,0),j==1?16:-3*j);
            }
            Shadow(group,V.zero,.37f,.38f);return group;
        }
        void Shadow(Transform parent,V p,float width,float depth)
        {
            SceneFactory.Contact(parent,p,width,depth);
            var contact=parent.GetChild(parent.childCount-1);
            if(contact.name=="Contact")paint.Own(contact.GetComponent<MeshFilter>().sharedMesh);
        }
        void NookStyle(RoomOutfit o)
        {
            if(!nook)nook=Node(transform,"Reading nook",Nook,62);
            if(!novels)novels=MakeBooks();
            float floor=o.rug==2?.003f:.023f;
            Visible(novels,!o.noNovels);
            novels.localPosition=P(.39f,floor,-.49f);
            Visible(seat,false);Visible(rug,false);Visible(throwCloth,false);
            seat=null;throwCloth=null;rug=null;
            if(o.rug!=2){
                rug=rugs[o.rug]??=MakeRug(o.rug);
                Visible(rug,true);
            }
            if(o.seat!=3){
                seat=seats[o.seat]??=MakeSeat(o.seat);Visible(seat,true);
                seat.localPosition=Up(floor);
                if(o.blanket!=2){
                    throwCloth=throws[o.blanket]??=MakeBlanket(o.blanket);
                    throwCloth.localPosition=Up(floor);Visible(throwCloth,true);
                }
            }
            SetCat(o.cat);
        }
    }
}
