using UnityEngine;

namespace WhaleFocus
{
    public static partial class SceneFactory
    {
        // Device coordinates are relative to the existing wrist targets.
        internal static Transform GearKeyboard(Transform desk,int model,GearPaint p)
        {
            bool low=model==1, tkl=model==2, macro=model==3, wired=model>=3;
            var root=Group("Keyboard "+model,desk,KeyboardCaseCenter+Vector3.up*.004f,KeyboardDeskYaw);
            float pitch=tkl?.0195f:.0184f;
            float width=tkl?.372f:.434f,depth=macro?.158f:.136f;
            float deck=low?.014f:.021f,height=low?.029f:.043f;
            var shell=new Sections();
            var edge=new Sections();
            var lights=new Sections();
            var keys=new[]{new Sections(),new Sections()};
            var ink=new Sections();
            shell.Solid(Vector3.up*(deck*.5f),width,deck,depth,.009f,.0024f);
            edge.Solid(Vector3.up*(deck-.002f),width+.001f,.003f,depth+.001f,.008f,.0007f);
            ink.Solid(Vector3.up*deck,width-.009f,.002f,depth-.010f,.006f,.0007f);
            lights.Solid(Vector3.up*(deck+.001f),width-.013f,.0016f,depth-.014f,.006f,.0004f);
            float x=0,z=0;
            void Row(int row,float start=0)
            {
                x=start-(tkl?9.15f:11.3f);
                z=(2.5f-row)*pitch+(row==0?.006f:0)-(macro?.009f:0);
            }
            void Key(float units=1,int tone=1,char label=' ',float tall=1)
            {
                float h=height-deck-.002f;
                var center=new Vector3((x+units*.5f)*pitch,height-h*.5f,z-(tall-1)*pitch*.5f);
                keys[tone].Solid(center,units*pitch-.0014f,h,tall*pitch-.0014f,
                    low?.002f:.0028f,.0011f,low?.0004f:.0014f,Mathf.Max(0,Glyphs.IndexOf(label)));
                x+=units;
            }
            void Run(string text,int tone=0){foreach(var c in text)Key(1,tone,c);}
            Row(0); Key(); x+=1; for(int i=0;i<3;i++){ Run("    ",i==1?0:1);x+=.5f;}
            Row(1);Key();Run("1234567890  ");Key(2,1,'<');
            Row(2);Key(1.5f);Run("QWERTYUIOP  ");Key(1.5f);
            Row(3);Key(1.75f);Run("ASDFGHJKL  ");Key(2.25f);
            Row(4);Key(2.25f);Run("ZXCVBNM   ");Key(2.75f);
            Row(5);for(int i=0;i<3;i++)Key(1.25f);
            Key(6.25f,0);for(int i=0;i<4;i++)Key(1.25f);
            Row(1,15.3f);Run("   ",1);Row(2,15.3f);Run("   ",1);
            Row(4,16.3f);Key(1,1,'^'); Row(5,15.3f);Run("<v>",1);
            if(!tkl){
                Row(0,15.3f);Run("   ",1);
                Row(1,18.6f);Run("    ",1);
                Row(2,18.6f);Run("789");Key(1,1,' ',2);
                Row(3,18.6f);Run("456");
                Row(4,18.6f);Run("123");Key(1,1,' ',2);
                Row(5,18.6f);Key(2,0,'0');Key();
            }
            if(macro){
                // Fifteen separate macro buttons above the function row.
                for(int i=0;i<15;i++){
                    float xx=(i-7)*.020f-.062f;
                    keys[1].Solid(new Vector3(xx,deck+.007f,.064f),.017f,.010f,.012f,.002f,.001f);
                    lights.Solid(new Vector3(xx,deck+.0123f,.064f),.008f,.001f,.0014f,.0005f,.0002f);
                }
            }
            if(tkl || macro){
                float px=width*.5f-.020f, pz=tkl?.054f:.051f;
                ink.Solid(new Vector3(px-.032f,height-.005f,pz),.032f,.007f,.016f,.002f,.001f);
                for(int k=0;k<6;k++)
                    lights.Solid(new Vector3(px-.043f+k*.004f,height-.001f,pz),.002f,.001f,.004f+.001f*(k%4),.0005f,.0002f);
                var knob=new Vector3(px,height-.005f,pz);
                Prim(PrimitiveType.Cylinder,"Rotary dial",root,knob,Vector3.zero,new Vector3(.021f,.009f,.021f),p.trim);
                lights.Solid(knob+new Vector3(0,.009f,.006f),.0018f,.001f,.005f,.0006f,.0002f);
            }else{
                Row(0,18.6f);Run("    ",1);
            }
            if(model==4){
                // Magnetic wrist pad. Keep the front edge low enough for the forearms.
                edge.Solid(new Vector3(0,.005f,-.101f),width,.010f,.069f,.011f,.003f);
                var pad=new Sections();
                pad.Solid(new Vector3(0,.011f,-.101f),width-.009f,.012f,.061f,.009f,.004f);
                pad.Draw(root,"Gear/Palm rest",p.soft);
            }
            lights.Solid(new Vector3(0,.005f,-depth*.5f-.0004f),width-.032f,.002f,.001f,.0004f,.0002f);
            shell.Draw(root,"Gear/Case",p.body);
            edge.Draw(root,"Gear/Chamfer",p.trim);
            ink.Draw(root,"Gear/Plate",p.dark);
            lights.Draw(root,"Gear/Backlight",p.led);
            keys[0].Draw(root,"Gear/Keys",p.cap);keys[1].Draw(root,"Gear/Mods",p.alt);
            if(wired){
                // Lead goes under the curved panel, then down the rear edge.
                var start=root.TransformPoint(new Vector3(.038f,deck*.56f,depth*.5f));
                var bend=desk.TransformPoint(new Vector3(-1.827f,DeskTop+.008f,2.077f));
                var end=desk.TransformPoint(new Vector3(-1.793f,DeskTop+.003f,2.561f));
                var prev=start;
                for(int i=1;i<=14;i++){
                    float t=i/14f;
                    var next=Vector3.Lerp(Vector3.Lerp(start,bend,t),Vector3.Lerp(bend,end,t),t);
                    Cyl("Braid",root,(prev+next)*.5f,next-prev,.0044f,(next-prev).magnitude+.001f,p.soft);
                    prev=next;
                }
                Cyl("Rear lead",root,end-Vector3.up*.145f,Vector3.up,.0044f,.292f,p.soft);
            }
            return root;
        }

        // Separate left/right shells, an inset wheel and thumb buttons. Each
        // profile has its own waist, button rake, palm arch and rear taper.
        internal static Transform GearMouse(Transform mount,int model,GearPaint p)
        {
            bool viper=model==1;
            var root=Group(viper?"Viper V3 Pro":"Pro X Superlight 2",mount,Vector3.zero,314f);
            float size=viper?.1271f:.125f;
            float[] widths=viper? new[]{.21f,.73f,.93f,1,.97f,.90f,.86f,.87f,.915f,.94f,.92f,.77f,.34f}
                :new[]{.20f,.70f,.91f,.98f,1,.98f,.94f,.93f,.935f,.94f,.89f,.72f,.32f};
            float[] profile=viper? new[]{.010f,.023f,.032f,.038f,.040f,.039f,.037f,.033f,.029f,.025f,.021f,.018f,.014f}
                :new[]{.011f,.022f,.031f,.037f,.040f,.041f,.040f,.037f,.033f,.028f,.023f,.019f,.014f};
            float At(float[] values,float k){
                int i=Mathf.Min(11,(int)k);
                float a=values[Mathf.Max(0,i-1)],b=values[i],c=values[i+1],d=values[Mathf.Min(12,i+2)],t=k-i;
                return b+.5f*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
            }
            Vector3 Point(float step,float angle){
                float z=(step/12f-.5f)*size;
                float h=At(profile,step);
                float x=Mathf.Sin(angle)*At(widths,step)*(viper?.03195f:.03175f);
                float y=Mathf.Cos(angle);
                float crown=y<0?.17f*(1+y):.17f+.83f*Mathf.Pow(y,viper?.58f:.64f);
                return new Vector3(x,h*crown,z);
            }
            const int n=64, rings=60;
            var v=new Vector3[n*(rings+1)+2];
            var tris=new System.Collections.Generic.List<int>();
            for(int i=0;i<=rings;i++)for(int j=0;j<n;j++){
                int a=i*n+j, b=i*n+(j+1)%n;
                v[a]=Point(i*.2f,j*2*Mathf.PI/n);
                if(i>0)tris.AddRange(new[]{a-n,a,b,b,b-n,a-n});
                if(i==0)tris.AddRange(new[]{v.Length-2,a,b});
                if(i==rings)tris.AddRange(new[]{v.Length-1,b,a});
            }
            v[v.Length-2]=new Vector3(0,.004f,-size*.5f);
            v[v.Length-1]=new Vector3(0,.005f,size*.5f);
            MeshPart(root,"Gear/Mouse",v,tris.ToArray(),p.body);

            // The click plates split at the centre and wrap around the wheel.
            // Sweep their perimeter down into the shell to leave a dark seam.
            for(int side=-1;side<=1;side+=2)
            {
                const int rows=35,cols=16;
                var plate=new Vector3[rows*cols];
                var faces=new System.Collections.Generic.List<int>();
                var rim=new System.Collections.Generic.List<Vector3>();
                var edges=new System.Collections.Generic.List<int>();
                for(int i=0;i<rows;i++)for(int j=0;j<cols;j++){
                    float t=(float)j/(cols-1);
                    float bottom=viper?5.1f+t*.84f:5.62f-t*.38f;
                    float step=Mathf.Lerp(bottom,12,i/(float)(rows-1));
                    float gap=Mathf.SmoothStep(.0006f,.0052f,Mathf.InverseLerp(1.53f,1.01f,Mathf.Abs(step-8.85f)));
                    float inner=Mathf.Asin(gap/(At(widths,step)*.032f));
                    float angle=Mathf.Lerp(inner,viper?1.06f:.93f,t)*side;
                    var pt=Point(step,angle);
                    pt.y+=.00064f;
                    int k=i*cols+j;
                    plate[k]=pt;
                    if(i==0 || j==0)continue;
                    if(side==1)faces.AddRange(new[]{k-cols-1,k-1,k,k-cols-1,k,k-cols});
                    else faces.AddRange(new[]{k-cols-1,k,k-1,k-cols-1,k-cols,k});
                }
                void Edge(int i,int j,bool invert){
                    int k=rim.Count;
                    var a=plate[i];var b=plate[j];
                    rim.Add(a);rim.Add(b);rim.Add(b-Vector3.up*.00145f);rim.Add(a-Vector3.up*.00145f);
                    if(invert)edges.AddRange(new[]{k+2,k+1,k,k+3,k+2,k});
                    else edges.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
                }
                for(int i=0;i<rows-1;i++){Edge(i*cols,(i+1)*cols,side>0);Edge(i*cols+cols-1,(i+2)*cols-1,side<0);}
                for(int i=0;i<cols-1;i++){Edge(i,i+1,side<0);int k=(rows-1)*cols+i;Edge(k,k+1,side>0);}
                MeshPart(root,"Gear/Click plate",plate,faces.ToArray(),p.body);
                MeshPart(root,"Gear/Click seam",rim.ToArray(),edges.ToArray(),p.trim);
            }
            var detail=new Sections();
            for(int i=0;i<2;i++)
                detail.Solid(new Vector3(-.028f,.018f,.002f+i*.014f),.006f,.005f,.012f,.0015f,.00065f);
            detail.Solid(new Vector3(0,.009f,size*.5f),.009f,.004f,.001f,.0004f,.0002f);
            detail.Draw(root,"Gear/Thumb controls",p.dark);
            var axle=new Vector3(0,viper?.028f:.031f,.030f);
            Prim(PrimitiveType.Cylinder,"Wheel",root,axle,new Vector3(0,0,90),new Vector3(.022f,.0042f,.022f),p.dark);
            Prim(PrimitiveType.Cylinder,"Wheel ring",root,axle,new Vector3(0,0,90),new Vector3(.0225f,.0009f,.0225f),p.led);
            for(int i=-5;i<=5;i++){
                float t=i*.232f;
                Prim(PrimitiveType.Cube,"Wheel tread",root,axle+new Vector3(0,.011f*Mathf.Cos(t),.011f*Mathf.Sin(t)),
                    new Vector3(t*Mathf.Rad2Deg,0,0),new Vector3(.0085f,.00055f,.00076f),p.trim);
            }
            // Conform the illuminated inlay to the curved palm rest.
            var mark=new System.Collections.Generic.List<Vector3>();
            var ix=new System.Collections.Generic.List<int>();
            Vector3 Surface(Vector2 q){
                float k=3.4f+q.y*12/size;
                return Point(k,Mathf.Asin(q.x/(At(widths,k)*(viper?.03195f:.03175f))))+Vector3.up*.00032f;
            }
            void Stroke(Vector2 a,Vector2 b,float width){
                int i=mark.Count;
                var offset=Vector2.Perpendicular((b-a).normalized)*width*.5f;
                mark.Add(Surface(a+offset));mark.Add(Surface(b+offset));
                mark.Add(Surface(b-offset));mark.Add(Surface(a-offset));
                ix.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
            if(viper){
                for(int i=0;i<3;i++){
                    float t=i*2*Mathf.PI/3;
                    var d=new Vector2(Mathf.Cos(t),Mathf.Sin(t));
                    var e=Vector2.Perpendicular(d);
                    Stroke(d*.0018f,d*.008f+e*.003f,.00165f);
                    Stroke(d*.008f+e*.003f,d*.010f-e*.001f,.00165f);
                    Stroke(d*.010f-e*.001f,d*.0074f-e*.003f,.0014f);
                }
            }else{
                Vector2 Arc(float a)=>new Vector2(Mathf.Cos(a),Mathf.Sin(a))*.008f;
                for(int i=0;i<24;i++)Stroke(Arc(.64f+.227f*i),Arc(.64f+.227f*(i+1)),.0023f);
                Stroke(Arc(6.08f),Vector2.right*.001f-Vector2.up*.0016f,.0023f);
            }
            MeshPart(root,"Gear/Palm inlay",mark.ToArray(),ix.ToArray(),p.led);
            return root;
        }

        static void MeshPart(Transform parent,string label,Vector3[] v,int[] triangles,Material mat)
        {
            var mesh=new Mesh{name=label,vertices=v,triangles=triangles};
            mesh.RecalculateNormals();
            var go=Group(label,parent,Vector3.zero,0).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }

        internal static Transform GearPhones(Transform desk,int model,GearPaint p)
        {
            bool gaming=model==1, studio=model==2;
            var root=Group("Headphones "+model,desk,new Vector3(-1.11f,DeskTop,.669f),gaming?26:32);
            var stand=new Sections();
            stand.Solid(Vector3.up*.005f,.135f,.01f,.096f,.033f,.003f);
            stand.Solid(new Vector3(0,.108f,.014f),.014f,.201f,.015f,.005f,.001f);
            stand.Solid(new Vector3(0,.206f,0),.057f,.008f,.045f,.004f,.002f);
            stand.Draw(root,"Gear/Stand",p.dark);
            void Band(string label,float rx,float ry,float radius,float width,Material material){
                const int count=48,sides=12;
                var vertices=new Vector3[(count+1)*sides];
                var indices=new System.Collections.Generic.List<int>();
                for(int i=0;i<=count;i++){
                    float t=(i/(float)count*1.08f-.04f)*Mathf.PI;
                    var center=new Vector3(rx*Mathf.Cos(t),.109f+ry*Mathf.Sin(t),0);
                    var normal=new Vector3(Mathf.Cos(t)/rx,Mathf.Sin(t)/ry,0).normalized;
                    for(int j=0;j<sides;j++){
                        float a=j*2*Mathf.PI/sides;
                        int k=i*sides+j,l=i*sides+(j+1)%sides;
                        vertices[k]=center+normal*(radius*Mathf.Cos(a))+Vector3.forward*(width*Mathf.Sin(a));
                        if(i>0)indices.AddRange(new[]{k-sides,k,l,k-sides,l,l-sides});
                    }
                }
                MeshPart(root,"Gear/"+label,vertices,indices.ToArray(),material);
            }
            Band("Padded band",.076f,.109f,.008f,studio?.018f:.015f,p.soft);
            Band("Outer band",.084f,gaming?.126f:.117f,gaming?.003f:.005f,.016f,p.body);
            if(gaming)Band("Halo",.087f,.129f,.0015f,.0018f,p.led);
            for(int side=-1;side<=1;side+=2){
                var cup=Group("Ear cup",root,new Vector3(side*.070f,.079f,0),side*(studio?0:9));
                cup.localRotation*=Quaternion.Euler(0,0,-side*11);
                void Disc(string name,float outward,float thickness,float height,float depth,Material mat){
                    Prim(PrimitiveType.Cylinder,name,cup,Vector3.right*(side*outward),new Vector3(0,0,90),
                        new Vector3(height,thickness*.5f,depth),mat);
                }
                Disc("Inner fabric",-.016f,.012f,.079f,.066f,p.dark);
                // Padded elliptical annulus, with an open centre.
                var pad=Group("Velour",cup,Vector3.left*side*.026f,0);
                const int n=48,m=12;
                var verts=new Vector3[n*m];
                var tris=new int[n*m*6];
                for(int i=0;i<n;i++)for(int j=0;j<m;j++){
                    float a=i*2*Mathf.PI/n,t=j*2*Mathf.PI/m;
                    float tube=studio?.0125f:.0115f;
                    float radius=.037f+tube*Mathf.Cos(t);
                    int k=i*m+j,l=i*m+(j+1)%m,h=(i+1)%n*m+j,g=(i+1)%n*m+(j+1)%m;
                    verts[k]=new Vector3(.014f*Mathf.Sin(t),radius*Mathf.Cos(a),
                        (studio?1:.81f)*radius*Mathf.Sin(a));
                    tris[k*6]=k;tris[k*6+1]=h;tris[k*6+2]=g;tris[k*6+3]=k;tris[k*6+4]=g;tris[k*6+5]=l;
                }
                MeshPart(pad,"Gear/Ear cushion",verts,tris,p.soft);
                if(gaming){
                    var shield=new Sections();
                    shield.Solid(Vector3.zero,.092f,.032f,.077f,.019f,.006f);
                    var housing=Group("Angular housing",cup,Vector3.zero,0);
                    housing.localRotation=Quaternion.Euler(0,0,90);
                    shield.Draw(housing,"Gear/Shield",p.body);
                    Disc("Inset",.016f,.003f,.064f,.059f,p.trim);
                    Disc("RGB",.018f,.002f,.054f,.051f,p.led);
                    Disc("Cap",.020f,.004f,.049f,.046f,p.dark);
                    for(int i=0;i<3;i++)
                        Prim(PrimitiveType.Cube,"Slash",cup,new Vector3(side*.022f,.006f-i*.006f,.001f),
                            new Vector3(-19,0,0),new Vector3(.0015f,.002f,.022f-i*.005f),p.led);
                    if(side<0){
                        var tip=new Vector3(-.002f,-.027f,-.104f);
                        var a=new Vector3(-.02f,-.019f,-.021f);
                        var mic=Box("Boom",cup,(tip+a)*.5f,new Vector3(.004f,.004f,(tip-a).magnitude),p.dark);
                        mic.transform.localRotation=Quaternion.LookRotation(tip-a);
                        Prim(PrimitiveType.Sphere,"Mic",cup,tip,Vector3.zero,new Vector3(.014f,.015f,.024f),p.soft);
                    }
                }else if(studio){
                    Disc("Open cup",.001f,.032f,.096f,.096f,p.body);
                    Disc("Silver rim",.017f,.004f,.082f,.082f,p.trim);
                    Disc("Grille",.020f,.003f,.076f,.076f,p.dark);
                    for(int i=-7;i<=7;i++){
                        float y=i*.0047f;
                        float length=2*Mathf.Sqrt(.036f*.036f-y*y);
                        Box("Slat",cup,new Vector3(side*.022f,y,0),new Vector3(.001f,.002f,length),p.trim);
                    }
                    Box("Badge",cup,new Vector3(side*.024f,0,0),new Vector3(.003f,.014f,.048f),p.body);
                }else{
                    Disc("Oval base",-.005f,.023f,.095f,.077f,p.trim);
                    Prim(PrimitiveType.Sphere,"Smooth oval",cup,Vector3.right*side*.006f,Vector3.zero,
                        new Vector3(.052f,.099f,.078f),p.body);
                    Disc("Touch panel",.029f,.003f,.047f,.034f,p.body);
                    Disc("Indicator",.031f,.002f,.003f,.009f,p.led);
                }
                Prim(PrimitiveType.Cube,"Slider",cup,new Vector3(side*.01f,.045f,0),
                    new Vector3(0,0,side*8),new Vector3(.009f,.038f,.013f),p.trim);
            }
            return root;
        }
    }
}
