using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        const int Satin=5,Fringe=6,BlackSilk=8; // 7 is HairLayer. See CastPortrait.Setting.

        // Continuous elliptical rings allow the back of the fold to be seen
        // from the desk view. Duplicate the seam only at the two end caps.
        void Band(int start,int steps,bool reverse)
        {
            for(int i=0;i<steps;i++){
                int a=start+i,b=start+(i+1)%steps;
                if(reverse)(a,b)=(b,a);
                indices.Add(a);indices.Add(a+steps);indices.Add(b);
                indices.Add(b);indices.Add(a+steps);indices.Add(b+steps);
            }
        }

        // Both loops are gathered under the cabochon. The upper and lower
        // catches of the piping are part of the fabric, not floating lines.
        void WhaleRibbon()
        {
            float z=1000*Front(.002f,1.104f,out int anchor);
            if(anchor<0)return;
            const int count=32,steps=24;
            foreach(int side in new[]{-1,1}){
                for(int j=0;j<=steps;j++){
                    int start=points.Count;
                    float t=(float)j/steps;
                    float hem=FocusMotion.Ease(t,.89f,1);
                    float along=t*40.5f;
                    for(int i=0;i<count;i++){
                        float theta=Mathf.PI*2*i/count;
                        float s=Mathf.Sin(theta),c=Mathf.Cos(theta);
                        float v=Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),.77f);
                        float u=Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),.71f);
                        float crease=Mathf.Cos(6.2f*v+.36f)*(.87f-.66f*t);
                        float x=2+side*(6.4f+.93f*along-4.1f*hem*v*v+3.3f*t*v);
                        float y=1103.5f+.87f*t+(6.8f+13.4f*t+3.3f*Mathf.Sin(t*2.81f))*v;
                        float depth=z+.20f+12.1f*t-7.2f*v*t+u*(2.8f+6.2f*Mathf.Sin(2.76f*t))+1.78f*crease;
                        points.Add(new Vector3(x,y,depth)*.001f);
                        float gain=.90f+.13f*v+.08f*u+.22f*crease;
                        bool edge=i==4||i==28||j==steps-1;
                        finish.Add(Surface(edge?0xd3b184:0x1b214c,edge?.85f:gain,Satin));
                        skin.Add(weights[anchor]);
                    }
                    if(j>0)Band(start-count,count,side<0);
                }
                int end=points.Count-count;
                for(int j=1;j<count-1;j++){
                    indices.Add(end);
                    indices.Add(end+(side<0?j:j+1));
                    indices.Add(end+(side<0?j+1:j));
                }
            }
        }

        // Tailoring follows the local depth of the bodice. A single set of
        // weights per cross section keeps the thread round as the spine bends.
        void Piping(int rgb,float radius,params Vector2[] line)
        {
            const int steps=8;
            int previous=-1;
            for(int i=1;i<line.Length;i++){
                var delta=line[i]-line[i-1];
                if(delta.sqrMagnitude<.001f)continue;
                var direction=delta.normalized;
                var across=new Vector3(-direction.y,direction.x,0);
                int samples=Mathf.CeilToInt(delta.magnitude/3.4f);
                for(int k=(i==1?0:1);k<=samples;k++){
                    var centre=Vector2.Lerp(line[i-1],line[i],k/(float)samples)*.001f;
                    float depth=Front(centre.x,centre.y,out int anchor);
                    if(anchor<0){previous=-1;continue;}
                    var p=new Vector3(centre.x,centre.y,depth+radius*.00037f);
                    int start=points.Count;
                    for(int j=0;j<steps;j++){
                        float angle=2*Mathf.PI*j/steps;
                        points.Add(p+radius*.001f*(across*Mathf.Sin(angle)+Vector3.forward*Mathf.Cos(angle)));
                        finish.Add(Surface(rgb,.83f+.17f*Mathf.Cos(angle),Metal));
                        skin.Add(weights[anchor]);
                    }
                    if(previous>=0)Band(previous,steps,false);
                    previous=start;
                }
            }
        }

        void Tailor(string id)
        {
            switch(id){
            case "claude":
                foreach(int s in new[]{-1,1})Set(2+43*s,878,6,Brass,0xffcd88,Cut.Round,Metal);
                break;
            case "glm":
                Set(5,1147,4.5f,Silver,0x7789c5);
                foreach(int s in new[]{-1,1}){
                    foreach(int y in new[]{907,863}){
                        Set(6+s*37,y,6.7f,Silver,0,Cut.Round,Metal);
                        Piping(Silver,1.74f,new(6+s*40,y),new(6+s*52,y));
                    }
                }
                break;
            case "kimi":
                foreach(int y in new[]{957,919,880}){
                    if(y!=957){
                        Set(30,y,7.7f,Silver,White);
                        Set(-47,y,7.7f,Silver,White);
                    }
                    var chain=new Vector2[15];
                    for(int k=0;k<chain.Length;k++){
                        float x=(k-7)/7f;
                        chain[k]=new(-8.5f+32*x,y-6*(1-x*x)+.78f*(k%2));
                    }
                    Piping(Silver,1.49f,chain);
                }
                break;
            case "qwen":
                foreach(int y in new[]{1037,996,956}){
                    foreach(int s in new[]{-1,1}){
                        Set(1+12*s,y,3.65f,0xac793c,Brass,Cut.Round,Metal);
                        Piping(Brass,1.58f,new(1,y),new(1+s*6,y+2),new(1+s*11,y));
                    }
                }
                break;
            case "gemini":
                Set(-3,1122,6,Brass,0xffbdba,Cut.Star);
                Piping(Brass,.95f,new(-3,1119),new(-1.7f,1098));
                Piping(Brass,1.04f,new(-1.4f,1062),new(-1.2f,1049));
                Set(-1,903,26.5f,Brass,0x79cbff,Cut.Star);
                Set(0,761,22,Brass,0x9fa6ff,Cut.Star,lift:.001f);
                foreach(int side in new[]{-1,1}){
                    Set(side*80,787,17.5f,Brass,0xba80fa,Cut.Star,lift:.007f);
                    Piping(Brass,1.15f,new(side*79,778),new(side*77,756));
                }
                break;
            }
        }

        // x,y,z and half-width in the undeformed portrait (mm). Combed
        // forelocks follow the head joint and use the same wind as the fringe.
        void FramingLocks(string id,Transform[] bones)
        {
            int head=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Head");
            if(head<0)return;
            var root=new BoneWeight{boneIndex0=head,weight0=1};
            // Each portrait has a different brow height and parting. Retain
            // the gaps above the eyes, hat silhouettes and asymmetric cowlicks.
            switch(id){
            // The five recut fringes are built in Parting. Their old
            // static curls break through the moving tips in three-quarter view.
            case "openai":
            case "qwen":
            case "xai":
                return;
            case "kimi":
                Sweep(root,0xe6e1ed,new(-86,1276,53,1),new(-81,1241,61,9),
                    new(-68,1222,69,7.2f),new(-58,1215,71,4.8f),new(-43,1211,76,.09f));
                return;
            case "claude":
                // The lower side locks turn in front of the silhouette.
                // Trace their actual tips, where the scan picked up cheek colour.
                Sweep(root,0xe26b38,new(-79,1294,62,1),new(-74,1265,77,10),
                    new(-60,1251,87,8),new(-48,1241,89,5.6f),new(-38,1237,91,3.3f),new(-28,1235,95,.08f));
                Sweep(root,0xcb552d,new(80,1282,61,1),new(79,1251,68,12),
                    new(66,1233,80,10),new(54,1228,84,6.6f),new(43,1226,85,3.6f),new(36,1226,86,.08f));
                return;
            case "glm":
                Curl(root,0x171521,new(8,1353,100,6),new(5,1316,106,14),
                    new(1,1281,106,12),new(-9,1261,93,.15f));
                Curl(root,0x16141e,new(22,1351,100,6),new(21,1312,103,13),
                    new(16,1289,102,11),new(4,1263,94,.12f));
                return;
            case "gemini":
                CatPin(root);
                return;
            case "deepseek":
                break;
            default:return;
            }
            // The scan's left and right layers end at different heights.
            // Continue each ridge along its own arc, measured in bind space.
            Sweep(root,0x4565a7,
                new(2,1382,88,3),new(8,1353,115,13),new(10,1315,136,18),
                new(8,1289,142,17),new(4,1269,142,15),new(-2,1256,140,11),
                new(-10,1248,137,5.4f),new(-22,1243,132,.04f));
            Sweep(root,0x3f63a6,
                new(-7,1362,106,7),new(-17,1326,125,14),new(-19,1292,133,13),
                new(-16,1269,137,12),new(-10,1256,134,7),new(-8,1252,129,.08f));
            Sweep(root,0x486db1,
                new(25,1348,112,6),new(27,1314,129,10),new(25,1281,133,10),
                new(22,1262,132,7),new(16,1251,129,4),new(6,1245,124,.06f));
            Sweep(root,0x476bb0,new(89,1312,80,5),new(84,1276,100,11),
                new(79,1247,106,11),new(72,1230,109,9),new(63,1221,113,5.1f),
                new(55,1216,116,2.5f),new(47,1213,118,.04f));
            Sweep(root,0x395fa5,new(92,1265,87,6),new(87,1234,94,11),new(77,1216,104,10),
                new(66,1207,113,6.3f),new(55,1202,118,3.6f),new(42,1200,120,.04f));
            Sweep(root,0x466bb1,new(-89,1312,80,5),new(-85,1276,99,10),
                new(-79,1245,108,10),new(-73,1226,111,9),new(-65,1216,116,5.4f),
                new(-56,1211,119,2.7f),new(-50,1210,120,.04f));
            Sweep(root,0x3c63a8,new(-92,1265,87,6),new(-87,1234,94,11),
                new(-79,1214,103,10),new(-68,1206,113,6.2f),new(-57,1200,117,3.3f),
                new(-43,1199,119,.04f));
            // Small secondary locks share the arc but finish earlier.
            Sweep(root,0x5279b8,new(78,1240,99,2),new(74,1226,108,2.2f),
                new(68,1219,114,1.7f),new(61,1213,116,1.1f),new(53,1209,117,.04f));
            Sweep(root,0x5376b2,new(-78,1233,99,2),new(-73,1214,110,3),
                new(-66,1205,117,2),new(-60,1200,121,1.2f),new(-51,1195,121,.04f));
        }

        // Turn the section with the sweep. A fixed horizontal section
        // collapses into a blade as the point turns toward the cheek.
        void Sweep(BoneWeight binding,int dye,params Vector4[] path)
        {
            const int sides=16,samples=8;
            int last=(path.Length-1)*samples;
            for(int i=0;i<=last;i++){
                int k=Mathf.Min(i/samples,path.Length-2);
                float t=(i-k*samples)/(float)samples;
                var a=path[Mathf.Max(0,k-1)];var b=path[k];
                var c=path[k+1];var d=path[Mathf.Min(path.Length-1,k+2)];
                var f=2*a-5*b+4*c-d;var g=3*(b-c)+d-a;
                Vector4 p=b+.5f*t*(c-a+t*(f+t*g));
                Vector3 along=((Vector3)(c-a+t*(2*f+t*3*g))).normalized;
                Vector3 across=Vector3.Cross(Vector3.forward,along).normalized;
                Vector3 front=Vector3.Cross(along,across);
                float width=Mathf.Max(.035f,p.w);
                int start=points.Count;
                for(int j=0;j<sides;j++){
                    float angle=2*Mathf.PI*j/sides;
                    float u=Mathf.Sin(angle),v=Mathf.Cos(angle);
                    points.Add(((Vector3)p+width*(u*across+.67f*v*front))*.001f);
                    float ridge=Mathf.Max(0,1-4.9f*Mathf.Abs(u+.36f-.15f*i/last));
                    float gain=.86f+.118f*v+.067f*Mathf.Sin(3*angle+.55f)+.09f*ridge;
                    finish.Add(Surface(dye,gain,Fringe));skin.Add(binding);
                }
                if(i>0)Band(start-sides,sides,false);
            }
        }

        // Merge each root into the actual local hair colour and tangent.
        // Project in bind coordinates. Sample each triangle's own UV island,
        // so crossing a seam can't pull colour from the face or the costume.
        Vector4 MergeRoot(Vector3 p,Vector4 colour,ref Vector3 n,Vector2[] uv,Vector3[] ns,Texture2D paint)
        {
            var dye=new Vector4(colour.x,colour.y,colour.z,0);
            float depth=0;
            Vector2 tex=default;
            Vector3 normal=default;
            for(int i=0;i<crown.Count;i+=3){
                int a=crown[i],b=crown[i+1],c=crown[i+2];
                var v=pos[a];var r=pos[b];var s=pos[c];
                if((v.y>p.y&&r.y>p.y&&s.y>p.y)||(v.y<p.y&&r.y<p.y&&s.y<p.y))continue;
                if((v.x>p.x&&r.x>p.x&&s.x>p.x)||(v.x<p.x&&r.x<p.x&&s.x<p.x))continue;
                var u=r-v;var w=s-v;
                float det=u.x*w.y-w.x*u.y;
                if(Mathf.Abs(det)<1e-10f)continue;
                float j=((p.x-v.x)*w.y-(p.y-v.y)*w.x)/det;
                float k=((p.y-v.y)*u.x-(p.x-v.x)*u.y)/det;
                if(j<0||k<0||j+k>1)continue;
                float z=v.z+j*u.z+k*w.z;
                if(z<=depth)continue;
                depth=z;
                tex=uv[a]*(1-j-k)+uv[b]*j+uv[c]*k;
                normal=ns[a]*(1-j-k)+ns[b]*j+ns[c]*k;
            }
            float gap=p.z-depth;
            if(gap>.013f||gap<-.013f||normal.z<.15f)return dye;
            Color local=paint.GetPixelBilinear(tex.x,tex.y,1);
            var baseDye=new Vector4(local.r,local.g,local.b,0);
            float match=1-FocusMotion.Ease(Vector4.Distance(baseDye,dye),.27f,.6f);
            float blend=1-FocusMotion.Ease(gap,.00035f,.010f);
            float mix=match*blend;
            n=Vector3.Lerp(n,normal,mix*.92f).normalized;
            return Vector4.Lerp(dye,baseDye,mix);
        }

        void Curl(BoneWeight binding,int dye,params Vector4[] path)
        {
            const int sides=18,samples=7;
            int length=(path.Length-1)*samples;
            for(int i=0;i<=length;i++){
                int k=Mathf.Min(i/samples,path.Length-2);
                float t=(i-k*samples)/(float)samples;
                var a=path[Mathf.Max(0,k-1)];var b=path[k];
                var c=path[k+1];var d=path[Mathf.Min(path.Length-1,k+2)];
                Vector4 p=b+.5f*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*(b-c)+d-a)));
                float width=Mathf.Max(.07f,p.w);
                Vector4 tangent=(c-a)+2*t*(2*a-5*b+4*c-d)+3*t*t*(3*(b-c)+d-a);
                float slope=Mathf.Clamp(tangent.x/Mathf.Max(4,-tangent.y),-.65f,.65f);
                float sweep=Mathf.Lerp(.04f,slope*.73f,FocusMotion.Ease(i/(float)length,.56f,.97f));
                int start=points.Count;
                for(int j=0;j<sides;j++){
                    float phase=2*Mathf.PI*j/sides;
                    float u=Mathf.Sin(phase),v=Mathf.Cos(phase);
                    float taper=width*(.74f-.12f*u);
                    var point=new Vector3(p.x+u*width,p.y+u*width*sweep,p.z+v*taper);
                    points.Add(point*.001f);
                    float bright=.885f+.105f*v+.056f*Mathf.Sin(phase*4+.4f);
                    bright*=Mathf.Lerp(.68f,1f,FocusMotion.Ease(v,-.04f,.49f));
                    finish.Add(Surface(dye,bright,Fringe));skin.Add(binding);
                }
                if(i>0)Band(start-sides,sides,false);
            }
        }
    }
}
