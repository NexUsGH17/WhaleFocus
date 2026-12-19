using UnityEngine;

namespace WhaleFocus
{
    public static partial class SceneFactory
    {
        static Texture2D plankMap;

        static void FinishSurfaces(Transform room)
        {
            if (!plankMap)
            {
                const int w=768,h=640;
                var pixels=new Color32[w*h];
                for(int j=0;j<h;j++) for(int i=0;i<w;i++)
                {
                    var c=EveningSurfaces.Floor(7*(i+.5f)/w-3.5f,6*(j+.5f)/h-2.8f);
                    pixels[j*w+i]=new Color(c.r,c.g,c.b);
                }
                plankMap=Map("Floorboards",w,h,pixels);
            }
            var surface=Group("Floorboards",room,new Vector3(0,.0008f,.2f),0);
            surface.localRotation=Quaternion.Euler(90,0,0);
            var mesh=WindowSky.QuadMesh(new Vector2(7,6),Color.white);
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=surface.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=true;
            var m=Mat(Color.white);
            m.SetFloat("_Glossiness",.085f);
            m.mainTexture=plankMap;
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap",plankMap);
            m.SetColor("_EmissionColor",Color.white*.24f);
            r.sharedMaterial=m;

            Texture2D Map(string name,int w,int h,Color32[] pixels)
            {
                var tex=new Texture2D(w,h,TextureFormat.RGB24,true)
                    {name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4};
                tex.SetPixels32(pixels);
                tex.Apply(true,true);
                return tex;
            }
        }

        static void ListeningCorner(Transform room)
        {
            FinishSurfaces(room);
            var oak=Mat(new Color(.32f,.18f,.145f),.14f);
            var stain=Mat(new Color(.145f,.106f,.152f),.12f);
            var fabric=Mat(new Color(.165f,.187f,.31f),.16f);
            var gold=Mat(new Color(.84f,.52f,.27f),.21f);
            var ink=Mat(new Color(.044f,.049f,.096f),.14f);
            var wood=new Sections();
            var dark=new Sections();
            var metal=new Sections();
            var unit=Group("Listening corner",room,new Vector3(1.93f,0,2.67f),0);
            // Open walnut case, raised on short feet. Leave the centre bay in shadow.
            for(int i=-1;i<=1;i+=2)
            {
                wood.Solid(new Vector3(0,.307f+i*.194f,0),1.60f,.031f,.49f,.017f,.005f);
                for(int j=-1;j<=1;j+=2)
                    dark.Solid(new Vector3(i*.70f,.05f,j*.18f),.057f,.1f,.058f,.012f,.004f);
                wood.Solid(new Vector3(i*.78f,.307f,0),.032f,.36f,.475f,.01f,.004f);
                wood.Solid(new Vector3(i*.276f,.307f,0),.022f,.36f,.47f,.006f,.003f);
                for(int j=-1;j<=1;j+=2)
                {
                    dark.Solid(new Vector3(i*.523f,.307f+j*.089f,-.22f),.466f,.17f,.035f,.009f,.004f);
                    metal.Solid(new Vector3(i*.523f,.307f+j*.089f,-.251f),.116f,.013f,.03f,.005f,.002f);
                }
            }
            dark.Solid(new Vector3(0,.307f,.225f),1.54f,.37f,.026f,.006f,.003f);
            // The LP jackets vary in width and height, with paper labels on the spines.
            wood.Draw(unit,"Walnut",oak);
            dark.Draw(unit,"Cabinet",stain);
            wood=new Sections();dark=new Sections();
            var albums=new Sections();
            var paper=new Sections();
            for(int i=0;i<23;i++)
            {
                float x=-.244f+.021f*i;
                float h=.303f+.005f*(i*11%6);
                var batch=i%5==0 ? wood : i%4==1 ? dark : albums;
                batch.Solid(new Vector3(x,.129f+h*.5f,-.045f),.019f,h,.326f,.002f,.001f);
                if(i%3!=0) paper.Solid(new Vector3(x,.186f+(i%3)*.021f,-.209f),.011f,.026f,.003f,.001f,.0005f);
            }
            albums.Draw(unit,"Jackets",fabric);
            paper.Draw(unit,"Labels",Mat(new Color(.84f,.72f,.58f),.13f));
            // Two-way speaker, fabric grille and a low-profile turntable.
            wood.Draw(unit,"Red sleeves",oak);
            dark.Draw(unit,"Dark sleeves",stain);
            wood=new Sections();dark=new Sections();
            wood.Solid(new Vector3(-.615f,.661f,0),.204f,.289f,.222f,.018f,.008f);
            dark.Solid(new Vector3(-.615f,.661f,-.112f),.183f,.264f,.012f,.005f,.003f);
            GameObject Disc(string name,Vector3 p,float diameter,float length,Material mat,bool front=false)
                => Cyl(name,unit,unit.TransformPoint(p),front?Vector3.back:Vector3.up,diameter,length,mat);
            foreach(float y in new[]{.606f,.741f})
            {
                float size=y>.7f?.066f:.132f;
                Disc("Driver rim",new Vector3(-.615f,y,-.119f),size,.009f,stain,true);
                Disc("Driver",new Vector3(-.615f,y,-.125f),size*.85f,.01f,ink,true);
                Disc("Dust cap",new Vector3(-.615f,y,-.132f),size*.36f,.009f,fabric,true);
            }
            wood.Draw(unit,"Speaker shell",oak);
            dark.Draw(unit,"Grille",stain);
            wood=new Sections();dark=new Sections();
            wood.Solid(new Vector3(-.208f,.551f,0),.51f,.069f,.389f,.023f,.007f);
            dark.Solid(new Vector3(-.208f,.587f,0),.49f,.009f,.374f,.014f,.002f);
            Disc("Platter",new Vector3(-.26f,.598f,0),.337f,.015f,stain);
            var record=Group("Record",unit,new Vector3(-.26f,.607f,0),0);
            Disc("Vinyl",record.localPosition,.317f,.004f,ink).transform.SetParent(record,true);
            Disc("Centre label",new Vector3(-.26f,.61f,0),.104f,.003f,gold).transform.SetParent(record,true);
            Box("Label mark",record,new Vector3(.028f,.005f,0),new Vector3(.018f,.002f,.031f),ink);
            Disc("Spindle",new Vector3(-.26f,.612f,0),.009f,.013f,stain);
            Disc("Bearing",new Vector3(-.014f,.61f,.121f),.054f,.043f,stain);
            Vector3 a=unit.TransformPoint(new Vector3(-.014f,.636f,.121f));
            Vector3 b=unit.TransformPoint(new Vector3(-.137f,.623f,-.044f));
            Cyl("Tonearm",unit,(a+b)*.5f,b-a,.009f,(b-a).magnitude,gold);
            dark.Solid(new Vector3(-.137f,.618f,-.044f),.027f,.018f,.038f,.003f,.001f);
            var pot=new Vector3(.664f,.517f,-.070f);
            Disc("Stoneware",pot+Vector3.up*.091f,.206f,.182f,fabric);
            Disc("Lip",pot+Vector3.up*.169f,.216f,.012f,gold);
            Disc("Soil",pot+Vector3.up*.183f,.195f,.003f,ink);
            LeafSpray(room,unit.TransformPoint(pot+Vector3.up*.182f));
            wood.Draw(unit,"Plinth",oak);
            dark.Draw(unit,"Baseplate",stain);
            metal.Draw(unit,"Brass pulls",gold);
            Contact(room,unit.position,2.32f,.86f);
            var center=unit.TransformPoint(new Vector3(.300f,.696f,-.031f));
            Cyl("Lamp base",unit,center-Vector3.up*.159f,Vector3.up,.169f,.041f,oak);
            Cyl("Lamp stem",unit,center-Vector3.up*.10f,Vector3.up,.023f,.127f,gold);
            var shade=Prim(PrimitiveType.Sphere,"Paper lamp",unit,unit.InverseTransformPoint(center),
                Vector3.zero,new Vector3(.285f,.261f,.285f),Glow(new Color(1f,.53f,.18f),1f));
            var light=shade.GetComponent<Renderer>();
            light.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var silk=new Texture2D(2,128,TextureFormat.RGB24,true);
            for(int y=0;y<128;y++)
            {
                float v=(y+.5f)/128;
                Color c=Color.Lerp(new Color(.61f,.32f,.16f),new Color(1f,.94f,.81f),Mathf.Sin(Mathf.PI*v));
                if(y%9==2)c*=.72f;
                silk.SetPixel(0,y,c);silk.SetPixel(1,y,c);
            }
            silk.Apply(true,true);
            light.sharedMaterial.mainTexture=silk;
            light.sharedMaterial.SetTexture("_EmissionMap",silk);
            var halo=Group("Paper halo",room,Vector3.MoveTowards(center,IdleCamPos,.155f),0);
            halo.rotation=Quaternion.LookRotation(center-IdleCamPos);
            halo.gameObject.AddComponent<MeshFilter>().sharedMesh=WindowSky.QuadMesh(Vector2.one*.82f,new Color(1,.44f,.16f,.28f));
            halo.gameObject.AddComponent<MeshRenderer>().sharedMaterial=AirMaterial();
            PointLight("Paper bounce",room,center+Vector3.back*.19f,new Color(1,.52f,.25f),.86f,1.33f);
            PointLight("Sill bounce",room,new Vector3(1.42f,.96f,2.21f),new Color(.38f,.52f,1),.45f,2.55f);
        }
    }
}
