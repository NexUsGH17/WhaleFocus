using UnityEngine;

namespace WhaleFocus
{
    // Orthographic painting for the far bank. One seeded layout for both light
    // conditions. Coordinates are in texels, y=0 is the waterline.
    internal sealed class Waterfront
    {
        internal const int Width=3072, Height=640, Water=248;
        const int Top=Height-Water;
        readonly System.Random dice=new System.Random(2691);
        int Rand(int a,int b)=>dice.Next(a,b);
        float Unit()=>(float)dice.NextDouble();
        readonly Color32[] day=new Color32[Width*Height], night=new Color32[Width*Height];
        readonly Color32[] snow=new Color32[Width*Top];

        readonly struct Ink
        {
            internal readonly Color32 sun,moon;
            static Color32 Hex(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
            internal Ink(int d,int n){sun=Hex(d);moon=Hex(n);}
            internal Ink(Color32 d,Color32 n){sun=d;moon=n;}
            internal Ink Mix(Ink b,float t)=>new Ink(Color32.Lerp(sun,b.sun,t),Color32.Lerp(moon,b.moon,t));
        }

        static readonly Ink Horizon=new Ink(0xc5e3ef,0x5965a0), InkBlue=new Ink(0x436787,0x101c3c);
        static readonly Ink Sunlit=new Ink(0xffeccb,0xffbb69), Cool=new Ink(0xe5faff,0x8ed6ff);
        static readonly Ink Lamp=new Ink(0xb4bdac,0xffefc6);
        void Rect(int x,int y,int w,int h,Ink c,byte ice=0)
        {
            int l=Mathf.Max(0,x),r=Mathf.Min(x+w,Width),top=Mathf.Min(y+h,Top);
            var frost=new Color32(255,255,255,ice);
            for(int j=Mathf.Max(y,0);j<top;j++)
            {
                int i=(Water+j)*Width+l;
                for(int u=l;u<r;u++,i++)
                {
                    day[i]=c.sun;night[i]=c.moon;snow[i-Water*Width]=frost;
                }
            }
        }

        void Bloom(int x,int y,int radius,Ink color,float intensity)
        {
            for(int v=-radius;v<=radius;v++)
            for(int u=-radius;u<=radius;u++)
            {
                if(x+u<0||x+u>=Width||y+v<0||y+v>=Top)continue;
                float k=1-Mathf.Sqrt(u*u+v*v)/radius;
                if(k<=0)continue;
                int i=(Water+y+v)*Width+x+u;
                if(night[i].a!=0)night[i]=Color32.Lerp(night[i],color.moon,k*k*intensity);
            }
        }

        // Two headlands frame a low gap in the skyline.
        void Ridge(int layer,Ink color)
        {
            for(int x=0;x<Width;x++){
                float n=0;
                for(int k=1;k<=64;k*=2)
                    n+=(Mathf.PerlinNoise(x*k*.004f,layer*23.7f+5)-.5f)/k;
                int y=(int)(111-32*layer+42*Mathf.Cos(x*.006f+layer)+77*n);
                Rect(x,0,1,y,color.Mix(Horizon,.17f+.07f*n));
                Rect(x,y,1,2,color.Mix(Horizon,.45f));
            }
        }

        // Pale distant blocks, glass towers with a return wall and recessed
        // crown, then a lower row of apartments along the park.
        void Block(int x,int w,int height,int tier,int style)
        {
            bool far=tier==0, near=tier==2, tower=tier==1;
            float haze=far?.54f:near?.06f:.23f;
            int baseY=near?23:36, top=height+baseY;
            int face=w*7/10, pitch=far?4:near?10:7;
            Ink body=style==0?new Ink(0x789fbe,0x20305b):style==1?new Ink(0xb6cdda,0x2d3964):
                style==2?new Ink(0xc9b3a9,0x313555):new Ink(0x6789aa,0x152748);
            body=body.Mix(Horizon,haze+Unit()*.14f);
            Ink side=body.Mix(InkBlue,.48f);
            Ink rim=body.Mix(Cool,.25f);
            Ink glass=body.Mix(InkBlue,.60f);
            for(int i=0;i<w;i++)
            {
                float f=i<face?Unit()*.075f:(style==3?.25f:.41f);
                Rect(x+i,baseY,1,height,body.Mix(InkBlue,f));
            }
            if(tower && (style==0||style==3)){
                // Slant of the sky reflected in the curtain wall.
                for(int i=0;i<face;i++){
                    int d=(int)(height*.38f+i*.73f);
                    Rect(x+i,baseY+d,1,Mathf.Min(height-d,height/4),body.Mix(Cool,.16f));
                    Rect(x+i,top-6,1,6,rim);
                }
            }
            for(int y=baseY+3;y<top-pitch;y+=pitch)
            {
                bool bright=Rand(0,9)==1;
                int step=far?4:near?8:style==3?4:6;
                if(near||style==1)Rect(x,y-2,w,2,side);
                for(int u=2;u+step<=w;u+=step)
                {
                    bool lit=Rand(0,100)<(bright?69:near?37:far?17:24);
                    Ink c=glass.Mix(u<face?rim:side,Unit()*(style==3?.88f:.48f));
                    if(lit)
                    {
                        Ink bulb=Rand(0,10)<(near?8:5)?Sunlit:Cool;
                        c=new Ink(c.sun,Color32.Lerp(side.moon,bulb.moon,(.47f+Unit()*.53f)*(far?.53f:1)));
                    }
                    Rect(x+u,y,step-(near?3:1),pitch-(far?2:3),c);
                    if(near&&lit)Bloom(x+u+2,y+3,8,c,.29f);
                }
                if(near && style==1)Rect(x-1,y-1,w+2,1,rim,152);
            }
            if(!far){
                Rect(x+face,baseY,2,height,side);
                Rect(x,baseY,2,height,rim);
                if(tower&&style==3)
                    for(int i=3;i<face;i+=10)Rect(x+i,baseY,1,height,rim);
            }
            int cap=Rand(0,3);
            if(tower&&style==3){
                Rect(x+3,top,w-6,12,side);
                Rect(x+4,top+10,w-8,2,rim,245);
                Rect(x+w/4,top+12,w/2,8,body);
                Rect(x+w/4,top+20,w/2,2,rim,245);
                Rect(x+w/2-1,top+22,2,28,side);
                Rect(x+w/2,top+50,1,12,body);
                Rect(x+w/2-1,top+61,3,3,new Ink(0xcdb4b7,0xff726c));
            }
            else if(near&&style==2){
                for(int j=0;j<10;j++)Rect(x+j-2,top+j,w+4-j*2,1,new Ink(0xa26d68,0x383252),(byte)(190+j*6));
                Rect(x+w/3,top+7,4,7,side,64);
            }
            else if(cap!=0){
                int cx=x+w/5,cw=w/3,ch=far?3:Rand(4,12);
                Rect(cx,top,cw,ch,side);
                Rect(cx,top+ch,cw,2,rim,234);
                if(tower&&cap==1)Rect(cx+2,top+ch,1,15,side);
            }
            Rect(x-1,top-1,w+2,far?1:2,rim,235);
        }

        void City()
        {
            Ridge(0,new Ink(0x8caed0,0x374d7e));
            Ridge(1,new Ink(0x699abc,0x1f305a));
            for(int x=-5;x<Width;){
                int w=Rand(10,37);
                float group=.5f+.5f*Mathf.Sin(x*.017f);
                Block(x,w,Rand(29,80)+(int)(group*Rand(14,84)),0,Rand(0,4));
                x+=w+Rand(-4,9);
            }
            // Leave gaps between districts and a clear silhouette for each landmark.
            Block(102,45,165,1,0);
            Block(610,84,134,1,1);
            Block(753,48,158,1,2);
            Block(803,46,170,1,0);
            Block(759,33,135,1,1);
            Block(1243,76,129,1,2);
            Block(1445,55,152,1,0);
            Block(1370,64,215,1,3);
            Block(1323,57,168,1,0);
            Block(1412,41,112,1,1);
            Block(1820,54,149,1,1);
            Block(1980,38,134,1,0);
            GlassHouse(1894,80,199);
            Block(1867,42,106,1,2);
            Block(2235,72,136,1,1);
            Block(2415,47,169,1,0);
            Block(2516,52,201,1,3);
            Block(2550,60,142,1,1);
            for(int x=0;x<Width;){
                int w=Rand(31,70);
                Block(x,w,Rand(47,109),1,Rand(0,3));
                x+=w+Rand(2,64);
            }
            for(int x=-5;x<Width;){
                int w=Rand(34,83);
                Block(x,w,Rand(28,62),2,Rand(0,3));
                x+=w+Rand(-3,10);
            }
        }

        void GlassHouse(int x,int w,int h)
        {
            // A chamfered roof, curved glazing and a shaded south wall.
            var glass=new Ink(0x699cba,0x203661);
            var silver=new Ink(0xd0e4e9,0x659aca);
            for(int u=0;u<w;u++)
            {
                int y=h+Mathf.Min(39,u*2/3);
                float shine=Mathf.Clamp01(1-Mathf.Abs(u-w*.42f)/(w*.37f));
                var c=glass.Mix(silver,.61f*shine);
                if(u>w*.78f)c=c.Mix(InkBlue,.46f);
                Rect(x+u,55,1,y-55,c);
                Rect(x+u,y,1,3,silver,200);
                if(u%7==0)Rect(x+u,70,1,y-70,c.Mix(Cool,.21f));
                for(int level=143;level<y-5;level+=6)
                    Rect(x+u,level,1,2,c.Mix(InkBlue,.33f));
            }
            for(int u=1;u<w-5;u+=7)
                for(int y=146;y<h-3+Mathf.Min(39,u*2/3);y+=6)
                    if(Rand(0,4)==1)Rect(x+u,y,5,2,new Ink(0xa2c4d4,Rand(0,3)==1?0xffcc91:0x83ccff));
        }

        void Pavilion(int x,int count)
        {
            var roof=new Ink(0x965851,0x513145);
            var beam=new Ink(0x72473c,0x291f32);
            var stucco=new Ink(0xffd999,0xb56939);
            int w=count*18;
            Rect(x,22,w,30,stucco);
            for(int u=0;u<w;u+=18){
                Rect(x+u,22,2,28,beam);
                Rect(x+u+4,25,12,19,new Ink(0x506a78,0xffcf7a));
                Rect(x+u+9,25,2,19,beam);
                Rect(x+u+3,38,14,2,beam);
                Rect(x+u+3,23,14,2,roof,158);
            }
            for(int j=0;j<15;j++){
                int d=5-j;
                Rect(x-d,50+j,w+2*d,1,roof.Mix(stucco,j%4==0?.25f:.075f),(byte)(117+j*9));
            }
            Rect(x+8,65,w-16,2,beam,255);
            Rect(x-6,48,w+12,3,beam,170);
            for(int u=0;u<w;u+=18)Bloom(x+u+8,35,21,Sunlit,.37f);
        }

        void Tree(int x,int y,int size)
        {
            var dark=new Ink(0x234956,0x0d1a34);
            var leaf=dark.Mix(Rand(0,4)==0?new Ink(0xb6b85c,0x466173):new Ink(0x75ad75,0x29526a),.53f+Unit()*.47f);
            Rect(x-1,y,3,size+3,new Ink(0x554444,0x111832));
            for(int k=0;k<23;k++)
            {
                int r=Rand(3,size/2+3);
                int cx=x+Rand(-size*3/4,size*3/4),cy=y+size+Rand(-size/4,size*2/3);
                var green=dark.Mix(leaf,Unit()*.6f+.3f);
                for(int u=-r;u<=r;u++)
                {
                    int h=(int)Mathf.Sqrt(r*r-u*u)+Rand(0,3);
                    Rect(cx+u,cy-h,1,h+1,green.Mix(dark,.5f),32);
                    Rect(cx+u,cy,1,h,green,(byte)Rand(45,108));
                    // Snow catches on the exposed tufts.
                    Rect(cx+u,cy+h-2,1,3,green.Mix(new Ink(0xbfdc79,0x37638d),Unit()*.48f),(byte)Rand(168,256));
                }
            }
        }

        internal const int LampStep=112,FirstLamp=31;
        void Quay()
        {
            var stone=new Ink(0xb5aca0,0x524861);
            var shadow=new Ink(0x3e5360,0x151f37);
            Rect(0,0,Width,39,shadow);
            for(int x=0;x<Width;x+=Rand(5,14))Tree(x,30,Rand(8,18));
            Pavilion(643,5);Pavilion(1148,4);Pavilion(1563,7);Pavilion(2023,5);
            for(int x=6;x<Width;x+=Rand(29,69)){
                if((x>1150&&x<1228)||(x>1565&&x<1684)||(x>2025&&x<2108))continue;
                Tree(x,21,Rand(12,33));
            }
            // Path, rail, masonry, coping and a dark wet band at the foot.
            Rect(0,17,Width,5,stone,221);
            Rect(0,14,Width,3,shadow);
            for(int y=2;y<14;y+=4)
                for(int x=-y%7;x<Width;x+=12)
                    Rect(x,y,11,3,shadow.Mix(stone,.18f+Unit()*.40f));
            for(int x=0;x<Width;x+=7)Rect(x,16,1,7,shadow);
            Rect(0,22,Width,1,shadow,145);
            Rect(0,15,Width,1,stone,173);
            Rect(0,0,Width,2,InkBlue.Mix(shadow,.43f));
            for(int x=FirstLamp;x<Width;x+=LampStep)
            {
                Rect(x-1,16,2,22,shadow);
                Rect(x-2,37,4,4,Lamp,75);
                Rect(x-3,41,6,1,shadow,237);
                Bloom(x,39,23,Sunlit,.70f);
                Bloom(x,39,8,Lamp,.77f);
                Bloom(x,17,26,Sunlit,.49f);
            }
        }

        void River()
        {
            // Broken, foreshortened mirror of the actual bank. Shorter
            // wavelets at the far edge keep every reflection joined to its light.
            var deep=new Ink(0x2f6485,0x112143);
            var sky=new Ink(0x84c1d2,0x304682);
            EveningSurfaces.River((x,d,u,y,sparkle,glint)=>{
                int from=(Water+y)*Width+u;
                var bank=new Ink(day[from],night[from]);
                float v=(float)d/Water;
                var water=deep.Mix(sky,.80f-.68f*v+(sparkle-.5f)*.37f);
                if(bank.sun.a!=0)water=water.Mix(bank,.52f-.37f*v);
                if(sparkle>.92f)water=water.Mix(Cool,(sparkle-.92f)*1.7f);
                int i=(Water-1-d)*Width+x;
                day[i]=water.sun;
                night[i]=Color32.Lerp(water.moon,Sunlit.moon,glint);
            },Width,Water,Top,LampStep,FirstLamp);
        }

        // Bleed roof and mountain colours into transparent texels to avoid
        // black fringes in bilinear filtering and distant mip levels.
        void PadEdges()
        {
            for(int x=0;x<Width;x++){
                int i=(Height-1)*Width+x;
                while(i>=Width*Water&&day[i].a==0)i-=Width;
                Color32 a=day[i],b=night[i];
                a.a=0;b.a=0;
                for(int k=1;k<6 && i+k*Width<day.Length;k++){
                    day[i+k*Width]=a;night[i+k*Width]=b;
                }
            }
        }

        internal Waterfront(){City();Quay();River();PadEdges();}

        internal Texture2D Bake(bool evening,bool winter=false)
        {
            var texture=new Texture2D(Width,winter?Top:Height,TextureFormat.RGBA32,true){
                name=winter?"Snow on the bank":evening?"Quayside at night":"Quayside by day",
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=2
            };
            texture.SetPixels32(winter?snow:evening?night:day);
            texture.Apply(true,true);
            return texture;
        }
    }
}
