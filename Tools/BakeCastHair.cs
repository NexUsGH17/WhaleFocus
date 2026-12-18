// BakeCastHair <cast input folder> <empty output folder> <ffmpeg.exe> [model ...]
// Roslyn /optimize+ against .NET Framework 4.8, System.Drawing and System.Numerics.
// Input: UnityApp/Assets/StreamingAssets/Cast from commit e5edcb2. The packed
// WFC1 header, mesh, UVs, joints and skin weights are copied byte-for-byte.
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using V = System.Numerics.Vector3;
using U = System.Numerics.Vector2;

class BakeCastHair
{
    const int W=4096;
    static readonly Dictionary<string,string> Input=new Dictionary<string,string> {
        {"claude","8573E3B32B7A603EFDE4751D5C9ACEE54DCA83A4C380EAC04547B70E3B9D32E4"},
        {"ds","6B2F5C57C4C4C0D78B9A4B6D66D5F16D11FFF41739A4A5D68AA4BBDAF07D1792"},
        {"gemini","3C584AD28B50FC2639FA893ABD0CCD65CE8195DE2F29ADA36620177F04FA95CE"},
        {"glm","3C0DE79E0E0944B52EF8270BB0E19FAB259E1CAD04994DC1CA1BCDDB21863F8B"},
        {"gpt","973588BC76CA80445E7F13B3956F6CB18613406B99E47305ADDF096DB711A4B9"},
        {"grok","506B327BDAB0D46105A81544D6D44970ADF525D62BA039C7C7EEE55E86991D2F"},
        {"kimi","73452D4EB6D87A08D3FAF4452E4E868900EFA339FDEED30DF0EBA18F4EF7BF4B"},
        {"qwen","9EA857A7DA0A99C6FA797953371DB80F4C36732D235BD1AB6C906EE3B078E9DC"}
    };
    enum Style { claude,ds,gemini,glm,gpt,grok,kimi,qwen }
    readonly Style style;
    BakeCastHair(string id){style=(Style)Enum.Parse(typeof(Style),id);}
    static float Sat(float x)=>Math.Max(0,Math.Min(1,x));
    static float Ramp(float x,float a,float b){x=Sat((x-a)/(b-a));return x*x*(3-2*x);}
    static V Unit(V a,V fallback)=>a.LengthSquared()>.00001f?V.Normalize(a):fallback;
    static V Face(V a,V b)=>V.Dot(a,b)<0?-a:a;
    static V Plane(V a,V n)=>a-n*V.Dot(n,a);
    static float Y(V c)=>c.X*.27f+c.Y*.62f+c.Z*.11f;

    // A scan is one single sheet of colour shared with clothing and skin.
    // Outline the hair in bind-space millimetres, before the character sits.
    // Zone 1: tone-gated, including bangs; zone 2: unambiguous trailing locks
    // where even a foreign pigment can be replaced from its neighbours.
    int Zone(V p)
    {
        float a=Math.Abs(p.X),y=p.Y,z=p.Z;
        if(y<440 || a>491)return 0;
        bool rear=z<-84 || (z<-34 && a>108);
        bool front=z>40 && a>55 && a<139;
        bool fringe=y>1245 && (a>59 || y>1280 || z<0);
        switch(style){
            case Style.claude:
                if(p.X< -84 && z>0 && y>1165 && y<1381 && a>131)return 0; // flower and tassels
                if(y<1180 && a<56 && z>0)return 0;
                if(z< -120 && y>738 || y>892 && y<1168 && a>167 && z< -68)return 2;
                if(y>912 && y<1160 && a>73 && a<123 && z>56)return 1;
                return rear || fringe || (y>895 && a>64) || y>1264?1:0;
            case Style.ds:
                if(y>1378 && y<1441 && z<77)return 0;
                if(y>1200 && y<1360 && a>115 && z>5)return 0; // fins
                if(y<720 || a>372)return 0;
                if(y<1194 && rear && y>782 && (z<-109 || a>197) || z<-100 && y>1170 && y<1366)return 2;
                return fringe || rear || a>110 && z<0 || y>1030 && front || y>1264?1:0;
            case Style.gemini:
                if(y<521 || a<49 && y<1090)return 0;
                if(y>1358 && a>78 && z>1 || p.X< -94 && z>25 && y>1170)return 0;
                if(y>840 && y<1160 && a>172 && z<-72 || y>1115 && y<1270 && z<-116)return 2;
                return rear || fringe || y>1237 || a>56 && y>950 || a>154 && z<65?1:0;
            case Style.glm:
                if(y<478 || y>1380 && z>0)return 0;
                if(y>1290 && a>114 || p.X< -100 && z>8 && y>1118)return 0;
                if(p.X>104 && y>1141 && y<1287 && z<39 ||
                   y>1139 && y<1269 && a>104 && z< -6 ||
                   y>720 && y<=1139 && a>126 && z< -28 ||
                   y>772 && y<1280 && z<-115)return 2;
                return rear || fringe || a>100 && z<9 || front && y>904 || y>1274 && a<94?1:0;
            case Style.gpt:
                if(y<786 || a>242 || a>98 && y>1294 || a>114 && y>1160 && z>0)return 0;
                if(p.X< -67 && y>1240 && y<1334 && z>30)return 0; // temple rose
                if(z<-121 && y>974 && a<152)return 2;
                return y>1270 || y>1134 && a>77 || rear && (y>981 || a<154) ||
                       front && y>1046 && a<100?1:0;
            case Style.grok:
                if(y<542 || y>1357 && a<112 || y>1207 && a>90 && a<153 && z>20)return 0;
                // The wing tips pass just in front of the ponytails. Follow
                // their depth rather than projecting a band across both.
                if(a>169 && z< -46 && y>788 && y<1224 ||
                   a>252 && y>757 && y<1148 && z<28 ||
                   a>305 && y>624 && y<820 && z<37)return 2;
                return a>121 && z<32 || y>1180 || y>945 && front?1:0;
            case Style.kimi:
                // A small rainbow-coloured transfer on the outer white frill.
                if(p.X< -111 && p.X> -158 && y>1369 && y<1401 && z> -16 && z<13)return 3;
                if(y<633 || y>1379 || p.X< -87 && y>1170 && z>-18)return 0;
                if(y>854 && y<1191 && a>189 && z<-80 || y>955 && z<-128 && y<1325)return 2;
                return y>1283 || y>1151 && a>72 || rear || a>145 && z<6 ||
                        a>74 && a<105 && z>45 && y>1010?1:0;
            case Style.qwen:
                if(y>1363 && p.X>15 || y<630 || y<942 && a<143 && z>0)return 0;
                if(y>960 && a>179 && z<-62 || y>966 && y<1284 && z<-122)return 2;
                return rear || y>1237 || y>1070 && a>72 || p.X< -46 && a<121 && z>64 && y>932 ||
                       y<1200 && a>145 && z<45?1:0;
            default:throw new InvalidDataException();
        }
    }

    // Keep the two white hairstyles separate from pink skin, gold embroidery
    // and midnight cloth. A violet-pink gradient is intentional on Gemini.
    float Match(V c)
    {
        float r=c.X,g=c.Y,b=c.Z;
        switch(style){
            case Style.claude:return Ramp(r-b,73,117)*Ramp(r-g,48,84)*Ramp(r,90,155);
            case Style.ds:return Ramp(b-r,42,79)*Ramp(b,94,141);
            case Style.gemini:return Ramp(b-g,52,88)*Ramp(b,125,189);
            case Style.glm:return Ramp(r,113,49)*Ramp(g,127,73);
            case Style.gpt:return Ramp(b,155,222)*Ramp(b-r,-12,0)*Ramp(g,136,195);
            case Style.grok:return Ramp(r,166,220)*Ramp(g,120,170)*Ramp(r-b,32,52)*Ramp(g-b,9,24);
            case Style.kimi:return Ramp(b,148,227)*Ramp(b-r,-9,4)*Ramp(g,123,182);
            case Style.qwen:return Ramp(b-r,34,65)*Ramp(b,155,198)*Ramp(g,79,123);
            default:throw new InvalidDataException();
        }
    }
    static float Frill(V c){
        float chroma=Math.Max(c.X,Math.Max(c.Y,c.Z))-Math.Min(c.X,Math.Min(c.Y,c.Z));
        return Ramp(chroma,53,21)*Ramp(Y(c),119,183);
    }

    sealed class Vertex {
        public V pos,norm,pigment,flow;
        public U uv;
        public bool free;
        public int joint;
        public float weight;
        public List<int> edges=new List<int>();
    }
    Vertex[] mesh;
    int[] index;
    byte[] pixels;
    V Read(int i)=>new V(pixels[i*4+2],pixels[i*4+1],pixels[i*4]);
    static byte Channel(float value)=>(byte)Math.Min(255,Math.Max(0,value+.5f));
    void Write(int i,V c,float amount){
        pixels[i*4+2]=Channel(c.X);pixels[i*4+1]=Channel(c.Y);pixels[i*4]=Channel(c.Z);
        pixels[i*4+3]=Channel(255-127*amount);
    }

    void Analyse()
    {
        int count=mesh.Length;
        var welded=new Dictionary<V,int>();
        var sample=new float[count];
        for(int i=0;i<count;i++){
            var v=mesh[i];
            if(!v.free || Zone(v.pos)==0){v.joint=i;continue;}
            if(!welded.TryGetValue(v.pos,out int h))welded[v.pos]=h=i;
            v.joint=h;
            int q=(int)(v.uv.X+.5f)+(int)(v.uv.Y+.5f)*W;
            V color=Read(q);
            float w=Match(color);
            if(Zone(v.pos)==3)w=Frill(color);
            if(w<.42f)continue;
            mesh[h].pigment+=w*color;
            sample[h]+=w;
        }
        for(int j=0;j<index.Length;j++){
            int a=mesh[index[j]].joint,b=mesh[index[j%3==2?j-2:j+1]].joint;
            if(a==b || !mesh[a].free || !mesh[b].free)continue;
            mesh[a].edges.Add(b);mesh[b].edges.Add(a);
        }
        foreach(int i in welded.Values){
            if(sample[i]>0){mesh[i].pigment/=sample[i];mesh[i].weight=1;}
        }

        // Propagate material through contacts on the same strand only. Welding
        // by position above avoids stopping at cuts between texture islands.
        var colors=new V[count];var weights=new float[count];
        for(int step=0;step<12;step++){
            foreach(int i in welded.Values){
                var v=mesh[i];
                V c=V.Zero;float w=0,total=0;
                foreach(int j in v.edges){
                    var u=mesh[j];
                    float d=1/(2+V.Distance(u.pos,v.pos));
                    total+=d;c+=d*u.weight*u.pigment;w+=d*u.weight;
                }
                if(w<=0)continue;
                colors[i]=v.weight==0?c/w:V.Lerp(v.pigment,c/w,step<10?.09f:.46f);
                weights[i]=v.weight>0?v.weight:Zone(v.pos)>=2?.97f*w/total+.03f:0;
            }
            foreach(int i in welded.Values){
                if(weights[i]<=0)continue;
                mesh[i].pigment=colors[i];mesh[i].weight=weights[i];
            }
        }
        Orient(welded.Values);
        foreach(var v in mesh){
            var h=mesh[v.joint];v.weight=h.weight;v.pigment=h.pigment;v.flow=h.flow;
        }
    }
    // Estimate the line of least curvature on the local tangent plane. The
    // sign of that line is arbitrary. Align it before interpolation, including
    // where a curl turns horizontal and doubles back upon itself.
    void Orient(IEnumerable<int> roots)
    {
        V[] directions=new V[mesh.Length];
        foreach(int i in roots){
            var v=mesh[i];var p=v.pos;
            V guide=-V.UnitY;
            if(p.Y>1260){
                V crown=p-new V(0,1260,-23);
                guide+=Ramp(p.Y,1260,1390)*new V(crown.X,0,crown.Z)*.017f;
            }
            if(style==Style.grok && Math.Abs(p.X)>132)guide.X=Math.Sign(p.X)*.32f;
            V down=Unit(Plane(guide,v.norm),V.UnitX);
            V across=Unit(V.Cross(v.norm,down),V.UnitZ);
            float xx=0,xy=0,yy=0;
            foreach(int j in v.edges){
                var u=mesh[j];
                V d=u.pos-p;
                float size=d.Length();
                if(size<.1f || u.weight<=0)continue;
                var change=Plane(u.norm-v.norm,v.norm);
                float x=V.Dot(change,across),y=V.Dot(change,down);
                float scale=10/(size+5);
                xx+=scale*x*x;xy+=scale*x*y;yy+=scale*y*y;
            }
            // Weak curvature falls back to gravity or the local parting.
            float angle=.5f*(float)Math.Atan2(-2*xy,.036f+xx-yy);
            v.flow=down*(float)Math.Cos(angle)+across*(float)Math.Sin(angle);
        }
        for(int step=0;step<4;step++){
            foreach(int i in roots){
                var v=mesh[i];V sum=V.Zero;float w=0;
                foreach(int j in v.edges){
                    var u=mesh[j];
                    float f=u.weight*Ramp(V.Dot(v.norm,u.norm),.18f,.93f);
                    sum+=f*Face(u.flow,v.flow);w+=f;
                }
                directions[i]=Unit(Plane(sum+v.flow*(1+.52f*w),v.norm),v.flow);
            }
            foreach(int i in roots)mesh[i].flow=directions[i];
        }
    }

    // Aperiodic surface marks in millimetres. Filter along the local comb
    // direction, not the UV axes. Opposing sides of a UV cut use the same
    // field, and the regular mip chain handles small projected strand widths.
    static readonly float[] noise=NoiseTable();
    static float[] NoiseTable(){
        float[] grid=new float[64*64*64];uint x=147017;
        for(int i=0;i<grid.Length;i++){
            x^=x<<13;x^=x>>17;x^=x<<5;
            grid[i]=x/2147483648f-1;
        }
        return grid;
    }
    static float Noise(V p)
    {
        float x=p.X+1024,y=p.Y+1024,z=p.Z+1024;
        int a=(int)x,b=(int)y,c=(int)z;
        x-=a;y-=b;z-=c;
        int u=a&63,U=(a+1)&63,v=(b&63)<<6,Vv=((b+1)&63)<<6,w=(c&63)<<12,Ww=((c+1)&63)<<12;
        float f=1-x,g=1-y;
        return (1-z)*(g*(noise[u+v+w]*f+noise[U+v+w]*x)+y*(noise[u+Vv+w]*f+noise[U+Vv+w]*x))+
                   z*(g*(noise[u+v+Ww]*f+noise[U+v+Ww]*x)+y*(noise[u+Vv+Ww]*f+noise[U+Vv+Ww]*x));
    }
    static float Comb(V p,V d)
    {
        float s=Noise(p);
        for(int t=1;t<=14;t++){
            V offset=d*(t*.88f);
            s+=(Noise(p-offset)+Noise(p+offset))*(1-.066f*t);
        }
        return s*.585f;
    }

    V Finish(V c,V p,V flow,float mask)
    {
        V d=Unit(flow,-V.UnitY);
        float lockTone=Comb(p*.19f,d);
        float silk=Comb(p*.535f,d);
        float stroke=lockTone*.39f+silk*.78f;
        float lum=Y(c);
        float detail=stroke*(.52f+.48f*Ramp(lum,6,90));
        V result=c;
        switch(style){
            case Style.glm: // retain the very dark roots, lift the indigo midtones
                result+=new V(4,5,9)*Ramp(lum,9,42)+new V(6,6.8f,9)*detail;
                break;
            case Style.kimi:
                result+=new V(1,.94f,.71f)*(detail*12-6)-new V(4,3,0);
                break;
            case Style.gpt:
                result+=new V(1,.92f,.75f)*(detail*13-9)-new V(3,1,0);
                break;
            case Style.grok:
                result+=new V(.64f,.91f,1)*(detail*13-3);
                break;
            case Style.claude:
                result+=new V(.96f,.79f,.67f)*(detail*14+1);
                break;
            case Style.gemini:
                result+=new V(.88f,1,.6f)*(detail*12-1);
                break;
            case Style.ds:
                result+=new V(.67f,.91f,1)*(detail*13+1);
                break;
            case Style.qwen:
                result+=new V(1,.95f,.71f)*(detail*13-3);
                break;
        }
        return V.Lerp(c,result,mask);
    }

    static float Cross(U a,U b)=>a.X*b.Y-a.Y*b.X;
    void Draw()
    {
        int[] owner=new int[W*W];
        var tasks=new List<int>();
        for(int k=0;k<index.Length;k+=3){
            var a=mesh[index[k]];var b=mesh[index[k+1]];var c=mesh[index[k+2]];
            var min=U.Min(a.uv,U.Min(b.uv,c.uv));var max=U.Max(a.uv,U.Max(b.uv,c.uv));
            var v=b.uv-a.uv;var w=c.uv-a.uv;float det=Cross(v,w);
            if(Math.Abs(det)<.00001f)continue;
            bool ok=a.weight+b.weight+c.weight>1.15f && a.free && b.free && c.free;
            if(ok)tasks.Add(k);
            for(int y=(int)Math.Ceiling(min.Y);y<=max.Y;y++)
            for(int x=(int)Math.Ceiling(min.X);x<=max.X;x++){
                var d=new U(x,y)-a.uv;
                float j=Cross(d,w)/det,h=Cross(v,d)/det;
                if(j<0||h<0||j+h>1)continue;
                int i=y*W+x;
                owner[i]=ok && owner[i]==0?k+1:-1; // do not paint overlaps
            }
        }
        int covered=0,fixedCount=0;
        Parallel.ForEach(tasks,new ParallelOptions{MaxDegreeOfParallelism=6},k=>{
            var a=mesh[index[k]];var b=mesh[index[k+1]];var c=mesh[index[k+2]];
            var min=U.Min(a.uv,U.Min(b.uv,c.uv));var max=U.Max(a.uv,U.Max(b.uv,c.uv));
            var v=b.uv-a.uv;var w=c.uv-a.uv;float det=Cross(v,w);
            var db=Face(b.flow,a.flow);var dc=Face(c.flow,a.flow);
            int n=0,f=0;
            for(int y=(int)Math.Ceiling(min.Y);y<=max.Y;y++)
            for(int x=(int)Math.Ceiling(min.X);x<=max.X;x++){
                int i=y*W+x;
                if(owner[i]!=k+1)continue;
                var d=new U(x,y)-a.uv;
                float s=Cross(d,w)/det,t=Cross(v,d)/det,r=1-s-t;
                V p=a.pos*r+b.pos*s+c.pos*t;
                int zone=Zone(p);
                if(zone==0)continue;
                float u=a.weight*r,m=b.weight*s,l=c.weight*t,confidence=u+m+l;
                if(confidence<.08f)continue;
                V pigment=(a.pigment*u+b.pigment*m+c.pigment*l)/confidence;
                V src=Read(i);
                float tone=Match(src);
                float mask=Ramp(confidence,.12f,.92f)*tone;
                V color=src;
                if(zone==3){
                    float fix=(1-Frill(src))*Ramp(V.Distance(src,pigment),16,51);
                    if(fix>.38f)f++;
                    if(fix>0){
                        Write(i,V.Lerp(src,pigment,fix),0);
                        owner[i]=-2; // carry the frill colour into its gutter too
                    }
                    continue;
                }
                if(zone==2){
                    float strength=Ramp(confidence,.035f,.52f);
                    float error=V.Distance(src,pigment);
                    float fix=strength*(1-tone)*Ramp(error,21,62);
                    // Deep amber creases in copper hair and the blue inner
                    // layer of black hair are deliberate gradients.
                    if(style==Style.claude)fix*=Ramp(src.Z,98,164);
                    if(style==Style.glm){
                        float cover=Ramp(confidence,.10f,.36f);
                        fix=cover*Ramp(src.X,69,114)*Ramp(error,21,58);
                    }
                    if(style==Style.qwen)fix*=Ramp(src.X-src.Z,-58,-8)*Ramp(src.X,125,183);
                    if(style==Style.ds)fix*=Ramp(src.X,126,184);
                    if(style==Style.gemini)fix*=Ramp(src.Y-src.Z,-76,-29);
                    if(fix>.38f)f++;
                    color=V.Lerp(src,pigment,fix);
                    mask=Math.Max(mask,strength*Match(color));
                }
                if(style==Style.glm)mask*=Ramp(p.Y,480,574);
                if(mask<.01f && color==src)continue;
                Write(i,Finish(color,p,a.flow*u+db*m+dc*l,mask),mask);
                if(mask>.5f)n++;
            }
            System.Threading.Interlocked.Add(ref covered,n);
            System.Threading.Interlocked.Add(ref fixedCount,f);
        });
        Console.WriteLine($"{style}: hair={covered}, corrected={fixedCount}");
        if(covered<320000||covered>10500000)throw new InvalidDataException("Strand coverage");
        // Extend only modified edges into unused gutters. Adjacent UV islands
        // keep ownership even if two islands are less than one texel apart.
        var border=new List<int>();
        for(int i=0;i<owner.Length;i++){
            if(owner[i]!=-2 && (owner[i]<=0 || pixels[4*i+3]==255))continue;
            if(i%W>0 && owner[i-1]==0 || i%W<W-1 && owner[i+1]==0 ||
               i>=W && owner[i-W]==0 || i+W<owner.Length && owner[i+W]==0)border.Add(i);
        }
        for(int step=0;step<6;step++){
            var next=new List<int>();
            foreach(int i in border){
                void Pad(int j){
                    if(j<0||j>=owner.Length||owner[j]!=0)return;
                    owner[j]=-1;Buffer.BlockCopy(pixels,i*4,pixels,j*4,4);next.Add(j);
                }
                if(i%W>0)Pad(i-1);
                if(i%W<W-1)Pad(i+1);
                Pad(i-W);Pad(i+W);
            }
            border=next;
        }
    }

    static byte[] Decode(Stream s)
    {
        s.Position=0;
        using var bmp=new Bitmap(s);
        if(bmp.Width!=W||bmp.Height!=W)throw new InvalidDataException("Unexpected atlas size");
        var buffer=bmp.LockBits(new Rectangle(0,0,W,W),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        if(buffer.Stride!=W*4)throw new InvalidDataException("Unexpected pixel stride");
        byte[] bytes=new byte[W*W*4];
        Marshal.Copy(buffer.Scan0,bytes,0,bytes.Length);
        bmp.UnlockBits(buffer);
        return bytes;
    }

    void Run(string src,string dest,string encoder)
    {
        var data=File.ReadAllBytes(src);
        using(var sha=SHA256.Create())
            if(BitConverter.ToString(sha.ComputeHash(data)).Replace("-","")!=Input[style.ToString()])
                throw new InvalidDataException("Wrong source or already baked: "+src);
        using var input=new BinaryReader(new MemoryStream(data));
        if(input.ReadInt32()!=0x57464331)throw new InvalidDataException();
        int bones=input.ReadInt32();
        for(int i=0;i<bones;i++){input.ReadString();input.ReadBytes(16);}
        V Vec()=>new V(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
        mesh=new Vertex[input.ReadInt32()];
        for(int i=0;i<mesh.Length;i++)mesh[i]=new Vertex {
            pos=Vec()*1000,norm=Vec(),uv=new U(input.ReadSingle(),1-input.ReadSingle())*W-new U(.5f),
            free=input.ReadBytes(20)[0]<=5
        };
        index=new int[input.ReadInt32()];
        for(int i=0;i<index.Length;i++)index[i]=input.ReadInt32();
        int prefix=(int)input.BaseStream.Position;
        using(var png=new MemoryStream(input.ReadBytes(input.ReadInt32())))pixels=Decode(png);
        for(int i=3;i<pixels.Length;i+=4)if(pixels[i]!=255)throw new InvalidDataException("Non-opaque input");
        Analyse();
        Draw();
        using var packed=new MemoryStream();
        var option=new ProcessStartInfo {
            FileName=encoder,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,
            Arguments=$"-v error -f rawvideo -pixel_format bgra -video_size {W}x{W} -i pipe:0 "+
                "-frames:v 1 -c:v png -pix_fmt rgba -compression_level 6 -pred mixed -f image2pipe pipe:1"
        };
        using var proc=Process.Start(option);
        var read=proc.StandardOutput.BaseStream.CopyToAsync(packed);
        using(var stream=proc.StandardInput.BaseStream)stream.Write(pixels,0,pixels.Length);
        read.GetAwaiter().GetResult();proc.WaitForExit();
        if(proc.ExitCode!=0 || !pixels.SequenceEqual(Decode(packed)))throw new InvalidDataException("PNG roundtrip");
        using var file=new BinaryWriter(new FileStream(dest,FileMode.CreateNew));
        file.Write(data,0,prefix);file.Write((int)packed.Length);file.Write(packed.ToArray());
    }

    public static void Main(string[] args)
    {
        if(args.Length<3)throw new ArgumentException("Expected input folder, new output folder and FFmpeg");
        Directory.CreateDirectory(args[1]);
        foreach(string key in args.Length>3?args.Skip(3):Input.Keys){
            var name=key+".bytes";
            new BakeCastHair(key).Run(Path.Combine(args[0],name),Path.Combine(args[1],name),args[2]);
        }
    }
}
