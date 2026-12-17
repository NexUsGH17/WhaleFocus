// .NET 8 offline converter. Takes input GLB directory and a new output directory.
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Numerics;
using System.Linq;
using System.Collections.Generic;
using static System.MathF;
using V=System.Numerics.Vector3;

class CheckCast {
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
    const int W=1200,H=850;
    static byte[] rgb=new byte[W*H*3];
    static float[] zbuf=new float[W*H];
    static void Check(string path,int k){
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
        }V[] P=new V[count];Vector2[] U=new Vector2[count];float[] shade=new float[count];
        for(int i=0;i<count;i++){
            var v0=Read();var n=Read();U[i]=new Vector2(f.ReadSingle(),1-f.ReadSingle());float sum=0;V q=V.Zero;
            for(int j=0;j<4;j++){int ix=f.ReadByte();float w=f.ReadSingle();q+=V.Transform(v0,mats[ix])*w;sum+=w;}
            if(Abs(sum-1)>.00001f||!float.IsFinite(q.X+q.Y+q.Z))throw new Exception("weight");
            q=V.Transform(q,Matrix4x4.CreateRotationY(-.58f));
            P[i]=new V(150-267*q.X,394-267*q.Y,q.Z);shade[i]=.80f+.2f*Max(0,n.Z*.8f+n.Y*.4f);
        }
        int nn=f.ReadInt32();if(nn!=240000)throw new Exception();
        int[] t=new int[nn];for(int i=0;i<nn;i++)t[i]=f.ReadInt32();
        Colors(f.ReadBytes(f.ReadInt32()));if(f.BaseStream.Position!=f.BaseStream.Length)throw new Exception();
        int dx=k%4*300,dy=k/4*425;
        for(int i=0;i<nn;i+=3){
            int a=t[i],b=t[i+1],c=t[i+2];V s=P[a],r=P[b],q=P[c],e=r-s,h=q-s;
            float det=e.X*h.Y-e.Y*h.X;if(Abs(det)<.0001f)continue;
            int x0=(int)Max(0,Floor(Min(s.X,Min(r.X,q.X)))),y0=(int)Max(0,Floor(Min(s.Y,Min(r.Y,q.Y))));
            float x1=Min(299,Max(s.X,Max(r.X,q.X))),y1=Min(424,Max(s.Y,Max(r.Y,q.Y)));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                float u=((x-s.X)*h.Y-(y-s.Y)*h.X)/det,vv=((y-s.Y)*e.X-(x-s.X)*e.Y)/det;
                if(u<0||vv<0||u+vv>1)continue;
                int p=(y+dy)*W+x+dx;float z=s.Z+u*e.Z+vv*h.Z;
                if(z<zbuf[p])continue;zbuf[p]=z;
                var coord=U[a]*(1-u-vv)+U[b]*u+U[c]*vv;
                int src=nc*(Math.Clamp((int)(width*coord.X),0,width-1)+width*Math.Clamp((int)(height*coord.Y),0,height-1));
                for(int m=0;m<3;m++)rgb[3*p+m]=(byte)(pixels[src+m]*shade[a]);
            }
        }
        for(int j=0;j<joints;j++){
            V q=V.Transform(V.Transform(pos[j],mats[j]),Matrix4x4.CreateRotationY(-.58f));int x=(int)(150-267*q.X)+dx,y=(int)(394-267*q.Y)+dy;
            for(int yy=y-1;yy<=y+1;yy++)for(int xx=x-1;xx<=x+1;xx++){
                int p=3*(yy*W+xx);rgb[p]=255;rgb[p+1]=75;rgb[p+2]=20;
            }
        }
    }
    static void Save(string file){
        using var b=new BinaryWriter(File.Create(file));
        b.Write(new byte[]{137,80,78,71,13,10,26,10});
        void Uint(uint i)=>b.Write(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(i));
        void Chunk(string tag,byte[] buf){
            Uint((uint)buf.Length);uint crc=uint.MaxValue;
            foreach(byte v in Encoding.ASCII.GetBytes(tag).Concat(buf)){b.Write(v);crc^=v;for(int j=0;j<8;j++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);}
            Uint(~crc);
        }
        Chunk("IHDR",new byte[]{0,0,W/256,W%256,0,0,H/256,H%256,8,2,0,0,0});
        using var m=new MemoryStream();using(var z=new ZLibStream(m,CompressionLevel.Fastest,true)){
            for(int y=0;y<H;y++){z.WriteByte(0);z.Write(rgb,y*W*3,W*3);}
        }
        Chunk("IDAT",m.ToArray());Chunk("IEND",Array.Empty<byte>());
    }
    static void Main(string[] args){
        Array.Fill(rgb,(byte)125);Array.Fill(zbuf,-2f);int k=0;
        foreach(var id in "ds gpt claude glm kimi qwen gemini grok".Split(' ')){
            Check(Path.Combine(args[1],id+".bytes"),k++);
        }
        Save("work/weights.png");Console.WriteLine("8 meshes validated");
    }
}