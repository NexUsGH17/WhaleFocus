// Offline WFC1 mesh repair for the 0.9.3 whale scan. No per-frame work.
// Compile with Roslyn against .NET Framework 4.8, System.Drawing and System.Numerics.
// Usage: RepairWhaleHair.exe <original ds.bytes> <new ds.bytes> [ffmpeg.exe]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using V = System.Numerics.Vector3;
using UV = System.Numerics.Vector2;

class RepairWhaleHair
{
    const int W = 4096;
    const string Source = "75400BF1B2606C83D15A6690E6B983E63166BD4E24718BE7C0732C80DF787A52";
    sealed class Vertex
    {
        public V p, normal;
        public UV uv;
        public byte[] skin;
        public UV Pixel => new UV(uv.X,1-uv.Y)*W-new UV(.5f);
    }

    static Vertex[] vertices;
    static int[] triangles;
    static byte[] paint;
    static int[] parent;
    static int Root(int i) => parent[i]==i ? i : parent[i]=Root(parent[i]);
    static void Link(int a,int b)
    {
        a=Root(a); b=Root(b);
        if (a!=b) parent[Math.Max(a,b)]=Math.Min(a,b);
    }

    // Restrict the search in bind space. Connected components split the white
    // cap, shoulder ruffles and collar from the curls even where they touch.
    // 1 rear and outer locks, 2 chest curls, 3 crown curl, 4 cheek tips, 5 temples.
    static int Region(Vertex v)
    {
        var p=v.p;
        float x=Math.Abs(p.X),y=p.Y,z=p.Z;
        if(v.skin[0]>5) return 0;
        if(y>.68f && (y<1.201f || (y<1.228f && z<.007f)) && x<.42f &&
            ((x>.137f && z<.04f) || (x>.086f && z<-.044f) ||
             (x>.10f && z<0 && y>1.121f) || z<-.09f)) return 1;
        if(y>1.015f && y<1.175f && z>.04f && x>.044f && x<.129f) return 2;
        if(y>1.44f || (p.X>.071f && y>1.388f && z>.05f && z<.082f)) return 3;
        if(y>1.197f && y<1.264f && x>.097f && x<.124f && z>.034f) return 5;
        if(y>=1.175f && y<1.216f && x>.047f && z>.066f && x+z>.151f) return 4;
        return 0;
    }

    static V Read(int i) => new V(paint[3*i+2],paint[3*i+1],paint[3*i]);
    static V Sample(UV q) => Read((int)(q.Y+.5f)*W+(int)(q.X+.5f));
    static bool Blue(V c) => c.Z-c.X>=62 && c.Z>110 && c.X<151;
    static float Clamp(float x)=>Math.Min(1,Math.Max(0,x));

    // Build a graph of physical positions. UV islands on opposite sides of a
    // seam may be far apart in the atlas but belong to the very same strand.
    static int[] Classify(out int[] weld)
    {
        var lookup=new Dictionary<V,int>();
        weld=new int[vertices.Length];
        var region=vertices.Select(Region).ToArray();
        parent=Enumerable.Range(0,vertices.Length).ToArray();
        for(int i=0;i<vertices.Length;i++){
            V p=vertices[i].p;
            if(!lookup.TryGetValue(p,out int j))lookup[p]=j=i;
            weld[i]=j;
            if(region[i]==region[j])Link(i,j);
        }
        for(int i=0;i<triangles.Length;i++){
            int a=triangles[i],b=triangles[i%3==2?i-2:i+1];
            if(region[a]!=0 && region[a]==region[b])Link(a,b);
        }
        int[] ids=new int[vertices.Length];
        foreach(var part in Enumerable.Range(0,vertices.Length).Where(i=>region[i]>0).GroupBy(Root)){
            var group=part.ToArray();
            int blue=group.Count(i=>Blue(Sample(vertices[i].Pixel)));
            // The small tips beside the jaw have less surviving blue than the long locks.
            if(group.Length>=20 && blue*(region[group[0]]==4?10:3)>group.Length)
                foreach(int i in group)ids[i]=region[i];

        }
        return ids;
    }

    // Extend reliable colours along the mesh, not across a gap between locks.
    // Average only nearby pigment, retaining the blue roots and aqua tips.
    static V[] Pigment(int[] ids,int[] weld)
    {
        int n=vertices.Length;
        var known=new Vector4[n];
        var sum=new Vector4[n];
        for(int i=0;i<n;i++){
            if(ids[i]==0)continue;
            var c=Sample(vertices[i].Pixel);
            if(Blue(c) && (ids[i]!=2 || c.Y>94))known[weld[i]]+=new Vector4(c,1);
        }
        var edges=new HashSet<(int,int)>();
        for(int i=0;i<triangles.Length;i++){
            int a=triangles[i],b=triangles[i%3==2?i-2:i+1];
            if(ids[a]==0||ids[a]!=ids[b])continue;
            a=weld[a]; b=weld[b];
            if(a!=b)edges.Add((Math.Min(a,b),Math.Max(a,b)));
        }
        for(int step=0;step<16;step++){
            Array.Clear(sum,0,n);
            foreach(var edge in edges){
                int a=edge.Item1,b=edge.Item2;
                float s=1/(.0015f+V.Distance(vertices[a].p,vertices[b].p));
                sum[a]+=s*known[b]; sum[b]+=s*known[a];
            }
            for(int i=0;i<n;i++)if(ids[i]>0 && weld[i]==i){
                var v=known[i];
                if(v.W==0 || step==15)v+=sum[i]*(step==15 && v.W>0 ? .001f : 1);
                if(v.W>0)known[i]=v/v.W;
            }
        }
        return weld.Select(i=>new V(known[i].X,known[i].Y,known[i].Z)).ToArray();
    }

    static float Cross(UV a,UV b)=>a.X*b.Y-a.Y*b.X;
    static void Write(int i,V c)
    {
        paint[3*i]=(byte)(c.Z+.5f);paint[3*i+1]=(byte)(c.Y+.5f);paint[3*i+2]=(byte)(c.X+.5f);
    }

    static void Repaint(int[] ids,V[] pigment)
    {
        var occupied=new bool[W*W];
        var touched=new List<int>();
        int[] replaced=new int[6];
        for(int k=0;k<triangles.Length;k+=3){
            int a=triangles[k],b=triangles[k+1],c=triangles[k+2];
            int zone=ids[a];
            bool repair=zone!=0 && ids[b]==zone && ids[c]==zone;
            var p=vertices[a].Pixel;var q=vertices[b].Pixel;var r=vertices[c].Pixel;
            var min=UV.Min(p,UV.Min(q,r));var max=UV.Max(p,UV.Max(q,r));
            var v=q-p;var w=r-p;
            float det=Cross(v,w);
            if(Math.Abs(det)<.00001f)continue;
            for(int y=(int)Math.Ceiling(min.Y);y<=max.Y;y++)
            for(int x=(int)Math.Ceiling(min.X);x<=max.X;x++){
                var d=new UV(x,y)-p;
                float j=Cross(d,w)/det,h=Cross(v,d)/det,i=1-j-h;
                if(j<0||h<0||i<0)continue;
                int index=y*W+x;
                if(occupied[index])continue;
                occupied[index]=true;
                if(!repair)continue;
                var col=Read(index);
                var expected=pigment[a]*i+pigment[b]*j+pigment[c]*h;
                if(expected.Z<100)continue;
                float blend=Clamp((col.X-expected.X-8)/36)*Clamp((col.X-col.Z+84)/28);
                if(zone==2){
                    float ink=Clamp((expected.Y-col.Y-32)/65)*Clamp((expected.Y-95)/40);
                    blend=Math.Max(blend,.94f*ink);
                }
                if(zone==5 && blend>0){
                    // A slim blue strand runs in front of each fin. Leave the
                    // actual fin lining, behind and outside this strand, white.
                    var point=vertices[a].p*i+vertices[b].p*j+vertices[c].p*h;
                    blend*=Clamp((.122f-Math.Abs(point.X))/.004f)*Clamp((point.Z-.037f)/.006f);
                }
                if(zone==4 && blend>0){
                    // Follow the tip below the cheek. The scan joins it to the
                    // skin a few millimetres above this sloping boundary.
                    var point=vertices[a].p*i+vertices[b].p*j+vertices[c].p*h;
                    float line=1.196f+.5f*(Math.Abs(point.X)-.07f);
                    blend*=Clamp((line-point.Y)/.004f);
                }
                if(blend<=0)continue;
                Write(index,V.Lerp(col,expected,blend));
                touched.Add(index);
                replaced[zone]++;
            }
        }
        if(replaced.Skip(1).Any(n=>n==0)||replaced.Sum()>W*W/100)
            throw new InvalidDataException("Unexpected strand coverage");
        Console.WriteLine("Repaired texels per hair region: "+string.Join(", ",replaced.Skip(1)));
        // Padding is sampled when the renderer builds the smaller mip levels.
        // Never write into a neighbouring island, even when the gap is tiny.
        for(int step=0;step<6;step++){
            var next=new List<int>();
            foreach(int i in touched){
                void Pad(int j){
                    if(j<0||j>=occupied.Length||occupied[j])return;
                    occupied[j]=true;Write(j,Read(i));next.Add(j);
                }
                if(i%W>0)Pad(i-1);
                if(i%W+1<W)Pad(i+1);
                Pad(i-W);Pad(i+W);
            }
            touched=next;
        }
    }

    static byte[] Blend(byte[] a,byte[] b)
    {
        var weights=new Dictionary<byte,float>();
        foreach(var skin in new[]{a,b})
            for(int k=0;k<20;k+=5){
                float w=BitConverter.ToSingle(skin,k+1);
                if(w<=0)continue;
                weights.TryGetValue(skin[k],out var previous);
                weights[skin[k]]=previous+w*.5f;
            }
        if(weights.Count>4)return null;
        var result=new byte[20];int offset=0;
        foreach(var pair in weights.OrderByDescending(x=>x.Value)){
            result[offset]=pair.Key;
            BitConverter.GetBytes(pair.Value).CopyTo(result,offset+1);
            offset+=5;
        }
        return result;
    }

    // Remove the isolated pale flake behind the sleeve. Keep the 80k triangle
    // contract by bisecting long, manifold hair edges in both adjacent faces.
    static void Refine(int[] weld,int[] ids)
    {
        parent=(int[])weld.Clone();
        for(int i=0;i<triangles.Length;i+=3){
            Link(triangles[i],triangles[i+1]);Link(triangles[i],triangles[i+2]);
        }
        var flake=Enumerable.Range(0,vertices.Length).GroupBy(Root).Single(part=>
            part.Count()==26 && part.All(i=>{
                var p=vertices[i].p;
                return p.X<-.30f && p.X>-.34f && p.Y>.81f && p.Y<.84f && p.Z<-.08f && p.Z>-.10f;
            }));
        var dest=new List<int>();
        var verts=vertices.ToList();
        var edges=new Dictionary<(int,int),List<int>>();
        for(int k=0;k<triangles.Length;k++){
            int a=triangles[k],b=triangles[k%3==2?k-2:k+1];
            if(Root(a)==flake.Key)continue;
            dest.Add(a);
            if(ids[a]!=1||ids[b]!=1)continue;
            var pair=(Math.Min(a,b),Math.Max(a,b));
            if(!edges.TryGetValue(pair,out var sides))edges[pair]=sides=new List<int>();
            sides.Add(dest.Count-1);
        }
        int initial=dest.Count;
        if(triangles.Length-initial!=66)throw new InvalidDataException("Unexpected flake topology");
        var split=new HashSet<int>();
        foreach(var e in edges.Where(t=>t.Value.Count==2)
            .OrderByDescending(t=>V.DistanceSquared(vertices[t.Key.Item1].p,vertices[t.Key.Item2].p))){
            if(e.Value.Any(k=>split.Contains(k/3)))continue;
            var a=vertices[e.Key.Item1];var b=vertices[e.Key.Item2];
            var skin=Blend(a.skin,b.skin);
            if(skin==null)continue;
            int mid=verts.Count;
            verts.Add(new Vertex{p=(a.p+b.p)*.5f,normal=V.Normalize(a.normal+b.normal),uv=(a.uv+b.uv)*.5f,skin=skin});
            foreach(int k in e.Value){
                int offset=k/3*3, next=offset+(k+1)%3, last=offset+(k+2)%3;
                dest.Add(mid);dest.Add(dest[next]);dest.Add(dest[last]);
                dest[next]=mid;
                split.Add(k/3);
            }
            if(dest.Count==triangles.Length)break;
        }
        if(dest.Count!=triangles.Length)throw new InvalidDataException("Triangle budget changed");
        var compact=new List<Vertex>();
        int[] remap=new int[verts.Count];
        for(int i=0;i<verts.Count;i++)if(i>=vertices.Length||Root(i)!=flake.Key){
            remap[i]=compact.Count;compact.Add(verts[i]);
        }
        triangles=dest.Select(i=>remap[i]).ToArray();
        vertices=compact.ToArray();
        Console.WriteLine($"Removed 22 detached faces; triangles={triangles.Length/3}, vertices={vertices.Length}");
    }

    // Optional offline compression. Use adaptive PNG predictors instead of
    // GDI+'s larger encoding without changing the texture or runtime decoder.
    static void Encode(string ffmpeg,Stream png)
    {
        var options=new ProcessStartInfo {
            FileName=ffmpeg,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,
            Arguments=$"-v error -f rawvideo -pixel_format bgr24 -video_size {W}x{W} -i pipe:0 " +
                "-frames:v 1 -c:v png -pix_fmt rgb24 -compression_level 9 -pred mixed -f image2pipe pipe:1"
        };
        using var proc=Process.Start(options);
        var read=proc.StandardOutput.BaseStream.CopyToAsync(png);
        using(var s=proc.StandardInput.BaseStream)s.Write(paint,0,paint.Length);
        read.GetAwaiter().GetResult();
        proc.WaitForExit();
        if(proc.ExitCode!=0)throw new InvalidDataException("Texture compression failed");
    }

    public static void Main(string[] args)
    {
        if(args.Length<2||args.Length>3)throw new ArgumentException("Expected input, new output path and optional FFmpeg path");
        var data=File.ReadAllBytes(args[0]);
        using(var sha=SHA256.Create())
            if(BitConverter.ToString(sha.ComputeHash(data)).Replace("-","")!=Source)
                throw new InvalidDataException("Use the unmodified v0.9.3 ds.bytes");
        using var input=new BinaryReader(new MemoryStream(data));
        if(input.ReadInt32()!=0x57464331)throw new InvalidDataException();
        int bones=input.ReadInt32();
        for(int i=0;i<bones;i++){input.ReadString();input.ReadBytes(16);}
        int header=(int)input.BaseStream.Position;
        V Point()=>new V(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
        vertices=new Vertex[input.ReadInt32()];
        for(int i=0;i<vertices.Length;i++)vertices[i]=new Vertex{
            p=Point(),normal=Point(),uv=new UV(input.ReadSingle(),input.ReadSingle()),skin=input.ReadBytes(20)};
        triangles=new int[input.ReadInt32()];
        for(int i=0;i<triangles.Length;i++)triangles[i]=input.ReadInt32();

        using var raw=new MemoryStream(input.ReadBytes(input.ReadInt32()));
        using var texture=new Bitmap(raw);
        if(texture.Width!=W||texture.Height!=W)throw new InvalidDataException();
        var buffer=texture.LockBits(new Rectangle(0,0,W,W),ImageLockMode.ReadWrite,PixelFormat.Format24bppRgb);
        if(buffer.Stride!=W*3)throw new InvalidDataException();
        paint=new byte[W*W*3];
        Marshal.Copy(buffer.Scan0,paint,0,paint.Length);
        int[] ids=Classify(out int[] weld);
        Repaint(ids,Pigment(ids,weld));
        // This region contains the pale streaks in the outer curls. Check
        // the original samples before repacking and compacting the vertices.
        int pale=0, samples=0;
        for(int i=0;i<vertices.Length;i++){
            var v=vertices[i];
            var p=v.p;
            if(ids[i]!=1 || Math.Abs(p.X)<.15f || p.Y<.76f || p.Y>1.195f || p.Z>-.02f)continue;
            var c=Sample(v.Pixel);
            if(c.X>155 && c.Z-c.X<39)pale++;
            samples++;
        }
        if(samples<11000 || pale>0)throw new InvalidDataException("Outer hair colour regression");
        Refine(weld,ids);
        Marshal.Copy(paint,0,buffer.Scan0,paint.Length);
        texture.UnlockBits(buffer);
        using var png=new MemoryStream();
        if(args.Length==3)Encode(args[2],png);
        else texture.Save(png,ImageFormat.Png);
        // Check the lossless round trip before creating the model file.
        png.Position=0;
        using(var verify=new Bitmap(png)){
            var check=verify.LockBits(new Rectangle(0,0,W,W),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
            byte[] compare=new byte[paint.Length];
            Marshal.Copy(check.Scan0,compare,0,compare.Length);
            verify.UnlockBits(check);
            if(!paint.SequenceEqual(compare))throw new InvalidDataException("Base colour mismatch");
        }
        using var output=new BinaryWriter(new FileStream(args[1],FileMode.CreateNew));
        output.Write(data,0,header);output.Write(vertices.Length);
        void Write3(V v){output.Write(v.X);output.Write(v.Y);output.Write(v.Z);}
        foreach(var v in vertices){
            Write3(v.p);Write3(v.normal);output.Write(v.uv.X);output.Write(v.uv.Y);output.Write(v.skin);
        }
        output.Write(triangles.Length);
        foreach(int index in triangles)output.Write(index);
        output.Write((int)png.Length);output.Write(png.ToArray());
    }
}
