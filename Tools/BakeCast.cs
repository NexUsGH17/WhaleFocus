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

class BakeCast {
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
    static bool Skin(Vector2 uv){
        int p=nc*(Math.Clamp((int)(uv.Y*height),0,height-1)*width+Math.Clamp((int)(uv.X*width),0,width-1));
        int r=pixels[p],g=pixels[p+1],b=pixels[p+2];
        return r>166&&g>102&&b>90&&r-g>=9&&r-g<82&&r>b+6&&b<=g+15&&g-b<43;
    }
    static V[] v,norm;static Vector2[] uv;static int[] tri;static bool[] skin;
    static byte[] tex;
    static void Load(string file){
        using var f=new BinaryReader(File.OpenRead(file));
        if(f.ReadInt32()!=0x46546c67||f.ReadInt32()!=2)throw new InvalidDataException();
        f.ReadInt32();int count=f.ReadInt32();f.ReadInt32();
        using var doc=JsonDocument.Parse(f.ReadBytes(count));var g=doc.RootElement;
        f.ReadInt64();long start=f.BaseStream.Position;
        void Seek(int view){f.BaseStream.Position=start+g.GetProperty("bufferViews")[view].GetProperty("byteOffset").GetInt32();}
        int At(int acc,int type){var a=g.GetProperty("accessors")[acc];if(a.GetProperty("componentType").GetInt32()!=type)throw new InvalidDataException();Seek(a.GetProperty("bufferView").GetInt32());return a.GetProperty("count").GetInt32();}
        V Read()=>new V(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
        v=new V[At(0,5126)];for(int i=0;i<v.Length;i++)v[i]=Read();
        norm=new V[At(1,5126)];for(int i=0;i<v.Length;i++)norm[i]=Read();
        uv=new Vector2[At(3,5126)];for(int i=0;i<v.Length;i++)uv[i]=new Vector2(f.ReadSingle(),f.ReadSingle());
        tri=new int[At(4,5125)];for(int i=0;i<tri.Length;i++)tri[i]=f.ReadInt32();
        int im=g.GetProperty("textures")[0].GetProperty("source").GetInt32();
        int t=g.GetProperty("images")[im].GetProperty("bufferView").GetInt32();
        Seek(t);tex=f.ReadBytes(g.GetProperty("bufferViews")[t].GetProperty("byteLength").GetInt32());
        Colors(tex);skin=uv.Select(Skin).ToArray();
    }
    record Profile(float Shoulder,float Y,float Z,float Elbow,float ElbowY,float ElbowZ,float Wrist,float WristY,float WristZ,float Chin,float Hip,float HipZ,float Size=.96f);
    // Values relative to Meshy's normalized export, in centimetres.
    static Profile Fit(string id)=>id switch {
        "ds"=>new(16,52,0,24,28,0,33,13,3,61,-4,0,.95f),
        "gpt"=>new(16,52,10,23,29,12,31,12,16,60,-1,12),
        "Claude"=>new(16,53,0,23,28,1,31,8,6,62,-1,3),
        "glm"=>new(16,51,6,23,28,6,32,9,10,60,-2,8),
        "kimi"=>new(15.3f,54.5f,6,21.2f,30,8.5f,25.1f,11,9.9f,65,-2,6),
        "qwen"=>new(16,47,3,25,27,10,36,15,18,56,-4,4),
        "gemini"=>new(16,50,10,23,27,11,34,9,11,58,-4,12),
        // Blonde vampire, 2026-12-16 remesh. The long curls sit behind the cuffs.
        "grok"=>new(15.7f,51,4.6f,23.6f,27,4,36.1f,11.6f,9,60,-3,5),
        _=>throw new InvalidDataException()
    };
    static float Ramp(float x,float a,float b){float k=Math.Clamp((x-a)/(b-a),0,1);return k*k*(3-2*k);}
    static void Bake(string id,string root){
        var p=Fit(id);float size=p.Size;
        var bones=new List<(string name,int parent,V pos)>();
        int Bone(string name,int parent,V pos){bones.Add((name,parent,pos));return bones.Count-1;}
        V Local(V q)=>new V(-q.X*size,.534f+(q.Y-p.Hip*.01f)*size,(q.Z-p.HipZ*.01f)*size);
        V Point(float x,float y,float z)=>Local(new V(x,y,z)*.01f);
        int hip=Bone("Hips",-1,Point(0,p.Hip,p.HipZ));
        int spine=Bone("Spine",hip,Point(0,p.Hip+12,p.HipZ)),mid=Bone("Spine1",spine,Point(0,p.Y-20,p.Z));
        int chest=Bone("Spine2",mid,Point(0,p.Y-6,p.Z)),neck=Bone("Neck",chest,Point(0,p.Y+4,p.Z));
        int head=Bone("Head",neck,Point(0,p.Chin,p.Z));
        int[] arms=new int[2],legs=new int[2];
        for(int h=0;h<2;h++){
            string side=h==0?"Left":"Right";float sign=h==0?1:-1;
            V S(float x,float y,float z)=>Point(sign*x,y,z);
            Bone(side+"Eye",head,S(4,p.Chin+9,p.Z+10));
            int thigh=legs[h]=Bone(side+"UpLeg",hip,S(9,p.Hip,p.HipZ));
            int calf=Bone(side+"Leg",thigh,S(9,p.Hip-42,p.HipZ+1));
            Bone(side+"Foot",calf,S(9,p.Hip-81,p.HipZ));
            int clav=Bone(side+"Shoulder",chest,S(7,p.Y-1,p.Z));
            int arm=arms[h]=Bone(side+"Arm",clav,S(p.Shoulder,p.Y,p.Z));
            int fore=Bone(side+"ForeArm",arm,S(p.Elbow,p.ElbowY,p.ElbowZ));
            var handPos=S(p.Wrist,p.WristY,p.WristZ);
            int hand=Bone(side+"Hand",fore,handPos);
            V along=V.Normalize(handPos-bones[fore].pos);
            V radial=V.Normalize(V.Cross(along,V.UnitZ))*sign;
            int finger=0;
            foreach(string name in new[]{"Index","Middle","Ring","Pinky"}){
                int parent=hand;
                for(int j=1;j<=4;j++)
                    parent=Bone(side+"Hand"+name+j,parent,handPos+along*(.044f+j*.020f)+radial*((1.5f-finger)*.017f));
                finger++;
            }
        }
        float center=id switch{"ds"=>-.124f,"gpt"=>-.048f,"glm"=>-.041f,_=>0};
        var xyz=v.Select(a=>Local(a-new V(center,0,0))).ToArray();int count=v.Length;
        // Celestial maid. The scanned eyelids differ in height by about 1.1 mm.
        // Taper into the cheeks and avoid moving the bangs or the back of the head.
        if(id=="kimi")for(int i=0;i<count;i++){
            var a=xyz[i];
            float dx=a.X-(a.X>0?.035f:-.045f);
            float area=Ramp(Abs(dx),.016f,.037f)*Ramp(Abs(a.Y-1.259f),.014f,.036f)
                       *Ramp(a.Z,.048f,.062f)*Ramp(a.Z,.093f,.081f);
            xyz[i].Y+=(a.X>0?.00054f:-.00054f)*area;
        }
        var weights=new float[count,bones.Count];
        for(int i=0;i<count;i++){
            var q=xyz[i];int side=q.X<0?0:1;int arm=arms[side],leg=legs[side];
            var shoulder=bones[arm].pos;var elbow=bones[arm+1].pos;var hand=bones[arm+2].pos;
            V Segment(V a,V b)=>V.Lerp(a,b,Math.Clamp(V.Dot(q-a,b-a)/V.DistanceSquared(a,b),0,1));
            float d=Min(V.Distance(q,Segment(shoulder,elbow)),V.Distance(q,Segment(elbow,hand)));
            var u=V.Normalize(hand-elbow);
            float end=V.Dot(q-hand,u);
            if(end>0)d=Min(d,V.Distance(q,hand+Math.Clamp(end,0,.17f)*u));
            float x=Abs(q.X),y=q.Y;
            float upper=Ramp(x,.095f,.166f)*Ramp(y,shoulder.Y+.105f,shoulder.Y+.018f);
            float radius=skin[i]?.105f:.084f;
            if(id=="Claude"||id=="qwen"||id=="grok")radius+=.015f;
            float mask=upper*Ramp(d,radius+.018f,radius-.006f);
            if(y<.67f && !skin[i])mask*=Ramp(x,.215f,.31f);
            if(id=="grok"){
                float behind=Ramp(-q.Z,.034f,.077f);
                float locks=Ramp(x,.18f,.255f)*Ramp(y,.48f,.58f);
                mask*=1-behind*locks;
            }
            if(id=="ds" && q.Z<-.036f)mask*=Ramp(q.Z,-.086f,-.036f);
            float fore=Ramp(V.Dot(q-elbow,V.Normalize(hand-shoulder)),-.056f,.056f);
            float palm=Ramp(end,-.036f,.031f)*fore;
            weights[i,arm]=mask*(1-fore);
            weights[i,arm+1]=mask*(fore-palm);
            weights[i,arm+2]=mask*palm;
            float body=1-mask;
            float seat=Ramp(y,.635f,.416f)*Ramp(q.Z,-.20f,-.04f);
            if(id=="grok")seat*=1-Ramp(x,.233f,.296f)*Ramp(-q.Z,.026f,.088f);
            float knee=Ramp(y,bones[leg+1].pos.Y+.095f,bones[leg+1].pos.Y-.095f);
            float foot=Ramp(y,bones[leg+2].pos.Y+.04f,bones[leg+2].pos.Y-.02f);
            weights[i,leg]=body*seat*(1-knee);
            weights[i,leg+1]=body*seat*(knee-foot);
            weights[i,leg+2]=body*seat*foot;
            float torso=body*(1-seat);
            float backHair=Ramp(-q.Z,.07f,.19f);
            float a=Ramp(y,.53f,.73f),b=Ramp(y,.72f,.91f);
            float c=Ramp(y,bones[head].pos.Y-.075f,bones[head].pos.Y+.024f);
            float hair=c+(1-c)*backHair*Ramp(y,.65f,1.08f)*.46f;
            weights[i,head]=torso*hair;
            torso*=1-hair;
            weights[i,hip]=torso*(1-a);
            weights[i,spine]=torso*a*(1-b);
            weights[i,chest]=torso*a*b;
        }
        // Smooth across shared positions (including duplicate UV seams).
        var group=new Dictionary<V,int>();var ids=new int[count];
        for(int i=0;i<count;i++){if(!group.TryGetValue(v[i],out int j))group[v[i]]=j=group.Count;ids[i]=j;}
        var src=new float[group.Count,bones.Count];var dup=new int[group.Count];
        for(int i=0;i<count;i++){dup[ids[i]]++;for(int j=0;j<bones.Count;j++)src[ids[i],j]+=weights[i,j];}
        var edges=Enumerable.Range(0,group.Count).Select(_=>new HashSet<int>()).ToArray();
        for(int i=0;i<tri.Length;i++){int a=ids[tri[i]],b=ids[tri[i%3==2?i-2:i+1]];edges[a].Add(b);edges[b].Add(a);}
        for(int i=0;i<group.Count;i++)for(int j=0;j<bones.Count;j++)src[i,j]/=dup[i];
        var dst=new float[group.Count,bones.Count];
        for(int pass=0;pass<10;pass++){
            for(int i=0;i<group.Count;i++)for(int j=0;j<bones.Count;j++){
                float sum=0;foreach(int k in edges[i])sum+=src[k,j];
                dst[i,j]=edges[i].Count==0?src[i,j]:.58f*src[i,j]+.42f*sum/edges[i].Count;
            }
            (src,dst)=(dst,src);
        }
        Directory.CreateDirectory(root);
        using var file=new BinaryWriter(File.Create(Path.Combine(root,id.ToLowerInvariant()+".bytes")));
        void Write(V a){file.Write(a.X);file.Write(a.Y);file.Write(a.Z);}
        file.Write(0x57464331);file.Write(bones.Count);
        foreach(var bone in bones){file.Write(bone.name);file.Write(bone.parent);Write(bone.pos);}
        file.Write(count);int[] top=new int[4];var mass=new float[bones.Count];
        for(int i=0;i<count;i++){
            int k=ids[i];Array.Fill(top,-1);
            for(int j=0;j<bones.Count;j++){
                if(src[k,j]<=0)continue;
                for(int l=0;l<4;l++)if(top[l]<0||src[k,j]>src[k,top[l]]){
                    for(int m=3;m>l;m--)top[m]=top[m-1];top[l]=j;break;
                }
            }
            float sum=0;foreach(var j in top)if(j>=0)sum+=src[k,j];
            if(!(sum>.5f))throw new InvalidDataException("weights");
            Write(xyz[i]);Write(new V(-norm[i].X,norm[i].Y,norm[i].Z));file.Write(uv[i].X);file.Write(1-uv[i].Y);
            foreach(int j in top){float val=j<0?0:src[k,j]/sum;file.Write((byte)Max(0,j));file.Write(val);if(j>=0)mass[j]+=val;}
        }
        file.Write(tri.Length);
        for(int i=0;i<tri.Length;i+=3){file.Write(tri[i]);file.Write(tri[i+2]);file.Write(tri[i+1]);}
        file.Write(tex.Length);file.Write(tex);
        Console.WriteLine($"{id}: {count} vertices, {tri.Length/3} triangles, {width}px, head {mass[head]:F0}, L/R "+string.Join(" ",arms.SelectMany(x=>mass.Skip(x).Take(3)).Select(x=>x.ToString("F0"))));
    }
    static void Main(string[] args){
        if(args.Length<2 || args.Length>3)throw new ArgumentException("BakeCast inputDir outputDir [character]");
        var ids="ds gpt Claude glm kimi qwen gemini grok".Split(' ');
        if(args.Length==3)ids=new[]{ids.Single(id=>id.Equals(args[2],StringComparison.OrdinalIgnoreCase))};
        foreach(var id in ids){
            Load(Path.Combine(args[0],id+".glb"));Bake(id,args[1]);
        }
    }
}
