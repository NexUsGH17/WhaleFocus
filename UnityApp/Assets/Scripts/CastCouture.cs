using UnityEngine;

namespace WhaleFocus
{
    internal sealed partial class CastTrim
    {
        const int Satin=5,Fringe=6;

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
            case "openai":
                // The small diamonds on the front widen over the lower seam.
                foreach(int s in new[]{-1,1}){
                    var lace=new Vector2[11];
                    for(int i=0;i<lace.Length;i++)lace[i]=new(1+(i%2==0?0:s*(12+i*.56f)),1085-i*11.5f);
                    Piping(0xb2bad7,1.06f,lace);
                    Piping(Silver,1.34f,new(1,970),new(1+s*12,957),new(1,936),new(1+s*9,921),new(1,905));
                }
                Set(1,956,8,Silver,0xb7b4ef,Cut.Square);
                Set(1,920,6.5f,Silver,0xa5b9e6,Cut.Square);
                break;
            case "claude":
                // Copper veins in the flower, with a pair of rolled gold hems.
                for(int i=0;i<12;i++){
                    float a=i*Mathf.PI/6;
                    Vector2 Petal(float r,float offset)=>new(1+Mathf.Cos(a+offset)*r,1146+Mathf.Sin(a+offset)*r);
                    Piping(0xf59b4f,1.24f,Petal(8,0),Petal(17,.09f),Petal(i%2==0?29:25,.04f));
                }
                foreach(int s in new[]{-1,1}){
                    Piping(0xcf8958,1.18f,new(1+s*15,1118),new(1+s*29,1070),new(1+s*43,1035),
                        new(1+s*25,1032),new(1+s*12,1026),new(1,1016));
                    Set(2+43*s,878,6,Brass,0xffcd88,Cut.Round,Metal);
                }
                break;
            case "glm":
                Set(5,1147,4.5f,Silver,0x7789c5);
                foreach(int s in new[]{-1,1}){
                    Piping(Silver,1.12f,new(6+s*17,1101),new(6+s*39,1073),new(6+s*61,1036),
                        new(6+s*42,1030),new(6+s*21,1022),new(6+s*13,1061));
                    foreach(int y in new[]{907,863}){
                        Set(6+s*37,y,6.7f,Silver,0,Cut.Round,Metal);
                        Piping(Silver,1.74f,new(6+s*40,y),new(6+s*52,y));
                    }
                }
                break;
            case "kimi":
                Piping(Silver,1.25f,new(-11,1110),new(-11,1094));
                Set(-11,1093,5.7f,Silver,0x56cbdc,Cut.Square);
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
                foreach(int s in new[]{-1,1})
                    Piping(Brass,1.25f,new(1.6f,1128),new(1+s*10,1109),new(1+s*21,1093),new(1+s*33,1087));
                break;
            case "gemini":
                Set(-3,1122,6,Brass,0xffbdba,Cut.Star);
                Set(-1,949,17.4f,Brass,0xf9b3ca,Cut.Star);
                Set(-1,905,27,Brass,0xb486f8,Cut.Star);
                break;
            case "xai":
                foreach(int s in new[]{-1,1}){
                    Piping(0xcda67f,1.3f,new(s*10,1078),new(s*26,1084),new(s*46,1086));
                    Piping(0xcda67f,1.15f,new(s*11,1049),new(s*19,1020),new(s*29,994));
                    Piping(Brass,1.23f,new(0,926),new(s*10,933),new(s*20,932),new(s*14,926),new(0,926));
                }
                Set(0,926,5.9f,Brass,0xb43c56,Cut.Square);
                Set(0,897,9.4f,Brass,0xffaa7d,Cut.Square);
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
            case "openai":
                Curl(root,0xede4e3,new(-8,1340,80,5),new(-4,1312,94,14),
                    new(-5,1284,101,15),new(-4,1262,97,10),new(-12,1240,90,.12f));
                Curl(root,0xfcefe8,new(17,1338,83,7),new(21,1301,96,12),
                    new(15,1273,99,10),new(2,1248,96,.16f));
                return;
            case "kimi":
                Curl(root,0xe1d7e2,new(9,1366,85,7),new(2,1330,99,16),
                    new(-4,1303,101,16),new(-9,1280,95,12),new(-18,1261,86,.12f));
                Curl(root,0xf0e6e8,new(23,1367,82,4),new(18,1321,98,13),
                    new(14,1292,98,12),new(5,1274,95,8),new(-7,1259,88,.12f));
                return;
            case "claude":
                Curl(root,0xe77440,new(16,1406,95,3),new(10,1370,112,13),
                    new(10,1333,119,14),new(9,1307,118,10),new(-4,1283,106,.12f));
                Curl(root,0xde6336,new(-8,1384,102,4),new(-10,1350,115,10),
                    new(-8,1318,115,9),new(1,1293,113,.12f));
                return;
            case "glm":
                Curl(root,0x171521,new(8,1353,100,6),new(5,1316,106,14),
                    new(1,1281,106,12),new(-9,1261,93,.15f));
                Curl(root,0x16141e,new(22,1351,100,6),new(21,1312,103,13),
                    new(16,1289,102,11),new(4,1263,94,.12f));
                return;
            case "xai":
                Curl(root,0xeed4c0,new(12,1315,85,4),new(18,1270,100,14),
                    new(15,1237,103,16),new(10,1215,100,11),new(-4,1198,96,.14f));
                Curl(root,0xe1c4af,new(-10,1305,89,5),new(-5,1260,102,11),
                    new(-4,1227,103,12),new(-9,1200,92,.15f));
                return;
            case "gemini":
                Curl(root,0x7966cb,new(-12,1345,121,4),new(-15,1316,134,15),
                    new(-14,1285,132,13),new(-10,1258,122,10),new(2,1241,114,.12f));
                Curl(root,0x806acf,new(19,1320,132,6),new(17,1296,134,13),
                    new(10,1273,129,12),new(7,1256,124,9),new(-2,1242,113,.14f));
                return;
            case "qwen":
                Curl(root,0x7593e6,new(-1,1367,115,7),new(7,1338,132,14),
                    new(13,1306,132,15),new(11,1283,128,10),new(1,1266,118,.12f));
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
