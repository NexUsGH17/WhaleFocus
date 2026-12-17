// .NET 8 offline animation check. Build with CastFace.cs, SpeechPace.cs and CastRhythm.cs.
// Arguments: baked Cast directory, output directory.
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using WhaleFocus;
using System.Numerics;
using System.Linq;
using System.Collections.Generic;
using static System.MathF;
using V=System.Numerics.Vector3;

class CastPreview {
    static byte[] pixels;
    static int width,height,nc;
    static int Big(byte[] b,int i)=>System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(i,4));
    // Read only the diffuse colors needed to place facial and wrist landmarks.
    static void Colors(byte[] b) {
        width=Big(b,16);height=Big(b,20);nc=b[25]==6?4:3;
        if(width>8192||height>8192||width<1||height<1||b[24]!=8||b[28]!=0||(b[25]!=2&&b[25]!=6))throw new InvalidDataException();
        using var data=new MemoryStream();
        for(int p=8;p<b.Length;){int n=Big(b,p);if(Big(b,p+4)==0x49444154)data.Write(b,p+8,n);p+=12+n;}
        data.Position=0;
        using var z=new ZLibStream(data,CompressionMode.Decompress);
        int stride=width*nc;
        pixels=new byte[stride*height];
        for(int row=0;row<height;row++){
            int filter=z.ReadByte(),start=row*stride;z.ReadExactly(pixels,start,stride);
            for(int p=start;p<start+stride;p++){
                int l=p>=start+nc?pixels[p-nc]:0,u=row>0?pixels[p-stride]:0,c=row>0&&p>=start+nc?pixels[p-stride-nc]:0;
                int a=Math.Abs(u-c),d=Math.Abs(l-c),e=Math.Abs(l+u-2*c);
                int add=filter switch{0=>0,1=>l,2=>u,3=>(l+u)/2,4=>a<=d&&a<=e?l:d<=e?u:c,_=>throw new InvalidDataException()};
                pixels[p]=(byte)(pixels[p]+add);
            }
        }
    }
    // Independent CPU skinning check. No player, network, or native dependencies.
    static int W=1200,H=850;
    static byte[] rgb=new byte[W*H*3];
    static float[] zbuf=new float[W*H];
    static void Check(string path,int k,string output,bool movie=false){
        using var f=new BinaryReader(File.OpenRead(path));
        if(f.ReadInt32()!=0x57464331)throw new Exception();
        int joints=f.ReadInt32();string[] names=new string[joints];V[] pos=new V[joints];Matrix4x4[] mats=new Matrix4x4[joints];
        V Read()=>new V(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
        for(int j=0;j<joints;j++){
            string name=names[j]=f.ReadString();int parent=f.ReadInt32();pos[j]=Read();
            if(parent>=j)throw new Exception();
            var root=parent<0?Matrix4x4.Identity:mats[parent];
            float ang=name.EndsWith("UpLeg")?-1.55f:name.EndsWith("Leg")?1.55f:0;
            mats[j]=Matrix4x4.CreateRotationX(ang,pos[j])*root;
        }
        int count=f.ReadInt32();
        foreach(string side in new[]{"Left","Right"}){
            int a=Array.IndexOf(names,side+"Arm"),b=a+1,c=b+1;
            V dest=pos[a]+new V((side=="Left"?-1:1)*.046f,-.24f,.075f);
            V wrist=dest+new V((side=="Left"?1:-1)*.055f,-.012f,.22f);
            Matrix4x4 Aim(V x,V y,V z){
                V u=V.Normalize(y-x),v=V.Normalize(z-x);
                return Matrix4x4.CreateTranslation(-x)*Matrix4x4.CreateFromAxisAngle(V.Normalize(V.Cross(u,v)),Acos(Math.Clamp(V.Dot(u,v),-1,1)))*Matrix4x4.CreateTranslation(x);
            }
            mats[a]=Aim(pos[a],pos[b],dest);
            V mid=V.Transform(pos[b],mats[a]);mats[b]=mats[a]*Aim(mid,V.Transform(pos[c],mats[a]),wrist);
            for(int j=c;j<=c+16;j++)mats[j]=mats[b];
        }
        float[] head=new float[count+20000];
        V[] P=new V[count];Vector2[] U=new Vector2[count];float[] shade=new float[count];
        for(int i=0;i<count;i++){
            var v0=Read();var n=Read();U[i]=new Vector2(f.ReadSingle(),1-f.ReadSingle());float sum=0;V q=V.Zero;
            for(int j=0;j<4;j++){int ix=f.ReadByte();float w=f.ReadSingle();q+=V.Transform(v0,mats[ix])*w;sum+=w;if(ix==5||ix==4)head[i]+=w;}
            if(Abs(sum-1)>.00001f||!float.IsFinite(q.X+q.Y+q.Z))throw new Exception("weight");

            P[i]=new V(150-1120*q.X,1620-1120*q.Y,q.Z);shade[i]=.80f+.2f*Max(0,n.Z*.8f+n.Y*.4f);
        }
        int nn=f.ReadInt32();if(nn!=240000)throw new Exception();
        int[] t=new int[nn];for(int i=0;i<nn;i++)t[i]=f.ReadInt32();
        Colors(f.ReadBytes(f.ReadInt32()));if(f.BaseStream.Position!=f.BaseStream.Length)throw new Exception();
        string id=Path.GetFileNameWithoutExtension(path);
        id=id=="ds"?"deepseek":id=="gpt"?"openai":id=="grok"?"xai":id;
        var face=new WhaleFocus.CastFace(id);
        Array.Resize(ref P,count+20000);Array.Resize(ref U,count+20000);Array.Resize(ref shade,count+20000);
        WhaleFocus.CastFace.Sample Point(int i)=>new WhaleFocus.CastFace.Sample((150-P[i].X)/1120,(1620-P[i].Y)/1120,P[i].Z);
        int Mid(int a,int b){
            int i=count++;head[i]=(head[a]+head[b])*.5f;P[i]=(P[a]+P[b])*.5f;U[i]=(U[a]+U[b])*.5f;shade[i]=(shade[a]+shade[b])*.5f;return i;
        }
        var original=t;
        t=face.Refine(t,Point,Mid);int nBlink=0;
        var speech=new V[count];
        face.RestLips(original,count,Point,(i,x,y,z)=>{
            speech[i]=new V((150-P[i].X)/1120-x,(1620-P[i].Y)/1120-y,P[i].Z-z);
            P[i]=new V(150-1120*x,1620-1120*y,z);
        });
        for(int i=0;i<count;i++)P[i].Y-=1120*face.JawLift(Point(i));
        V[] rest=new V[count],d=new V[count];
        for(int i=0;i<count;i++){
            face.Evaluate(Point(i),out float blink,out float smile,out float gaze);
            if(Math.Abs(blink)>.0001)nBlink++;
            rest[i]=new V((150-P[i].X)/1120,(1620-P[i].Y)/1120,P[i].Z);
            speech[i].Y+=face.SpeechLift(Point(i));
            d[i]=new V(gaze,blink,smile);
            if(!movie)P[i]+=new V(-1120,-1120,1)*speech[i]*.83f;
        }
        if(!speech.Any(v=>v.Length()>.002f))throw new Exception("no lip movement");
        nn=t.Length;Console.WriteLine($"{id}: {nn/3} tris {nBlink} blink");
        if(nBlink<60||nn>285000)throw new Exception("coverage");
        if(!movie){Draw(k%4*300,k/4*425,300,425);return;}
        const int frames=112;
        W=448;H=424;rgb=new byte[W*H*3];zbuf=new float[W*H];
        var bg=new byte[rgb.Length];
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            float l=Max(0,1-Sqrt((x-115)*(x-115)+(y-155)*(y-155))/445);
            int p=(y*W+x)*3;
            bg[p]=(byte)(22+64*l);bg[p+1]=(byte)(24+59*l);bg[p+2]=(byte)(53+85*l);
        }
        var pace=new SpeechPace();
        Save(Path.Combine(output,"WhaleFocus-Talk.png"),frames,frame=>{
            Array.Copy(bg,rgb,bg.Length);Array.Fill(zbuf,-2f);
            float sec=frame/20f;
            if(frame==8)pace.Feed("好呀，那我们一起专注一会儿吧。");
            if(frame==70)pace.Feed("我就在这里陪你。");
            pace.Step(.05f);
            float breath=Sin(sec*2*PI/5.6f);
            var beat=CastRhythm.Sample(sec,0,9);
            float blink=CastRhythm.Blink(sec-2.1f);
            const float rad=PI/180;
            var turn=Matrix4x4.CreateRotationX(-rad*(beat.Pitch-.48f*blink),pos[5])
                *Matrix4x4.CreateRotationY(rad*(beat.Yaw+.55f*breath),pos[5])
                *Matrix4x4.CreateRotationZ(rad*(beat.Roll-breath),pos[5]);
            for(int i=0;i<count;i++){
                var q=rest[i]+speech[i]*pace.Open+new V(d[i].X*beat.Eyes*(1-blink)/6,d[i].Y*blink+d[i].Z*.34f*(1-pace.Open),0);
                q=V.Lerp(q,V.Transform(q,turn),head[i]);
                q.Y+=.0037f*breath;
                P[i]=new V(W*.5f-620*q.X,922-620*q.Y,q.Z);
            }
            Draw(0,0,W,H);
        });
        void Draw(int dx,int dy,int ww,int hh){

        for(int i=0;i<nn;i+=3){
            int a=t[i],b=t[i+1],c=t[i+2];V s=P[a],r=P[b],q=P[c],e=r-s,h=q-s;
            float det=e.X*h.Y-e.Y*h.X;if(Abs(det)<.0001f)continue;
            int x0=(int)Max(0,Floor(Min(s.X,Min(r.X,q.X)))),y0=(int)Max(0,Floor(Min(s.Y,Min(r.Y,q.Y))));
            float x1=Min(ww-1,Max(s.X,Max(r.X,q.X))),y1=Min(hh-1,Max(s.Y,Max(r.Y,q.Y)));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                float u=((x-s.X)*h.Y-(y-s.Y)*h.X)/det,vv=((y-s.Y)*e.X-(x-s.X)*e.Y)/det;
                if(u<0||vv<0||u+vv>1)continue;
                int p=(y+dy)*W+x+dx;float z=s.Z+u*e.Z+vv*h.Z;
                if(z<zbuf[p])continue;zbuf[p]=z;
                var coord=U[a]*(1-u-vv)+U[b]*u+U[c]*vv;
                int src=nc*(Math.Clamp((int)(width*coord.X),0,width-1)+width*Math.Clamp((int)(height*coord.Y),0,height-1));
                float light=shade[a]*(1-u-vv)+shade[b]*u+shade[c]*vv;
                for(int m=0;m<3;m++)rgb[3*p+m]=(byte)(pixels[src+m]*light);
            }
        }
        }
    }
    static void Save(string file,int frames,Action<int> render){
        using var b=new BinaryWriter(File.Create(file));
        b.Write(new byte[]{137,80,78,71,13,10,26,10});
        void Uint(uint i)=>b.Write(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(i));
        void Chunk(string tag,byte[] buf){
            Uint((uint)buf.Length);uint crc=uint.MaxValue;
            foreach(byte v in Encoding.ASCII.GetBytes(tag).Concat(buf)){b.Write(v);crc^=v;for(int j=0;j<8;j++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);}
            Uint(~crc);
        }
        byte[] BigEndian(int i)=>BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(i));
        byte[] Fields(params int[] fields)=>fields.SelectMany(BigEndian).ToArray();
        Chunk("IHDR",Fields(W,H).Concat(new byte[]{8,2,0,0,0}).ToArray());
        if(frames>1)Chunk("acTL",Fields(frames,0));
        int seq=0;
        for(int frame=0;frame<frames;frame++){
            render(frame);
            if(frames>1)Chunk("fcTL",Fields(seq++,W,H,0,0).Concat(new byte[]{0,1,0,20,0,0}).ToArray());
            using var m=new MemoryStream();
            if(frame>0)m.Write(BigEndian(seq++));
            using(var z=new ZLibStream(m,CompressionLevel.Fastest,true)){
                for(int y=0;y<H;y++){z.WriteByte(0);z.Write(rgb,y*W*3,W*3);}
            }
            Chunk(frame==0?"IDAT":"fdAT",m.ToArray());
        }
        Chunk("IEND",Array.Empty<byte>());
    }
    static void CheckSpeech(){
        var a=new SpeechPace();
        var b=new SpeechPace();
        a.Feed("好，开工。");
        b.Feed("好");b.Feed("，开");b.Feed("工。");
        float peak=0;
        for(int i=0;i<150;i++){
            a.Step(.01f);b.Step(.01f);
            if(a.Open!=b.Open||a.Open<0||a.Open>1)throw new Exception("stream");
            if(i==21 && a.Open!=0)throw new Exception("comma");
            peak=Max(peak,a.Open);
        }
        if(peak<.38f||a.Open!=0)throw new Exception("reply");
        a.Feed("你好");a.Step(.07f);a.Reset();a.Step(.05f);
        if(a.Open!=0)throw new Exception("interrupt");
        var samples=new float[1024];
        Array.Fill(samples,.05f);a.FromAudio(samples,.08f);
        if(a.Open<.6f)throw new Exception("audio");
        Array.Clear(samples);
        for(int i=0;i<30;i++)a.FromAudio(samples,.02f);
        if(a.Open>.001f)throw new Exception("silence");
        Console.WriteLine("Speech timing passed");
    }
    static void Main(string[] args){
        CheckSpeech();
        if(args.Length==0)return;
        Array.Fill(rgb,(byte)125);Array.Fill(zbuf,-2f);int k=0;
        foreach(var id in "ds gpt claude glm kimi qwen gemini grok".Split(' ')){
            for(int j=0;j<3000;j++){
                var beat=CastRhythm.Sample(j*.01f,k,5);
                if(!(Abs(beat.Yaw)<=13 && Abs(beat.Pitch)<=8 && Abs(beat.Roll)<=4))throw new Exception("pose");
            }
            Check(Path.Combine(args[0],id+".bytes"),k++,args[1]);
        }
        Save(Path.Combine(args[1],"WhaleFocus-Vowels.png"),1,_=>{});
        Check(Path.Combine(args[0],"ds.bytes"),0,args[1],true);
        Console.WriteLine("8 meshes validated");
    }
}
