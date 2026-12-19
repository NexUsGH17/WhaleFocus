using UnityEngine;

namespace WhaleFocus
{
    public static partial class SceneFactory
    {
        static readonly Material[] pages = new Material[2];
        static Material Stationery(int side)
        {
            int index = side < 0 ? 0 : 1;
            if (pages[index]) return pages[index];
            const int w = 384, h = 512;
            var pixels = new Color32[w*h];
            var rnd = new System.Random(194 + side);
            for (int y = 0; y < h; ++y)
                for (int x = 0; x < w; ++x)
                {
                    float margin = side < 0 ? w-x : x;
                    float v = .99f - .31f * Mathf.Exp(-margin/22f) - .04f*(float)rnd.NextDouble();
                    pixels[y*w+x] = new Color(1f,.94f,.84f) * v;
                }
            void Mark(int x, int y, int width, int height, Color c)
            {
                for (int j=y; j<Mathf.Min(h,y+height); j++)
                    for (int i=x; i<Mathf.Min(w,x+width); i++) pixels[j*w+i]=c;
            }
            Color navy = new Color(.08f,.10f,.19f), amber = new Color(.83f,.45f,.28f);
            Mark(28,40,127,9,navy);
            Mark(28,57,63,4,amber);
            for(int line=0; line<15; line++)
            {
                int y=92+line*26;
                Mark(25,y+2,330,2,new Color(.70f,.72f,.77f));
                if(line==6 || line==12) continue;
                int end=rnd.Next(202,346);
                if(line==2 || line==9) Mark(30,y-12,124,13,new Color(1f,.81f,.51f));
                for(int x=30;x<end;)
                {
                    int count=rnd.Next(3,10);
                    for(int j=0;j<count;j++,x+=5)
                    {
                        int tall=rnd.Next(4,15);
                        Mark(x,y-tall,3,tall,navy);
                        Mark(x,y-rnd.Next(3,7),5,2,navy);
                    }
                    x+=11;
                }
            }
            var tex = new Texture2D(w,h,TextureFormat.RGB24,true) {name="Reading journal", anisoLevel=8};
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            var m = Mat(Color.black,.54f);
            m.color = new Color(.54f,.49f,.46f);
            m.SetColor("_EmissionColor", new Color(.27f,.22f,.18f));
            m.mainTexture=tex;
            m.SetTexture("_EmissionMap",tex);
            m.SetFloat("_Glossiness",.05f);
            return pages[index]=m;
        }

        static Material shade;
        internal static void Contact(Transform parent, Vector3 pos, float width, float depth, float yaw=0, string name="Contact")
        {
            if (!shade)
            {
                var shader=Shader.Find("Sprites/Default");
                if (!shader) return;
                var tex=new Texture2D(96,96,TextureFormat.RGBA32,true);
                for(int j=0;j<96;j++) for(int i=0;i<96;i++)
                {
                    float d = new Vector2(i-47.5f,j-47.5f).magnitude/47.5f;
                    tex.SetPixel(i,j,new Color(.05f,.03f,.12f,.87f*(1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,1f,d)))));
                }
                tex.Apply(true,true);
                shade=new Material(shader){mainTexture=tex};
            }
            var go=Group(name,parent,pos+Vector3.up*.001f,yaw);
            go.localRotation*=Quaternion.Euler(90,0,0);
            go.gameObject.AddComponent<MeshFilter>().sharedMesh=WindowSky.QuadMesh(new Vector2(width,depth),Color.white);
            var r=go.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=shade;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
        }

        static void FitDesktop(Transform desk)
        {
            // Preserve each object's contact with the desk, including the loose details.
            Transform Bundle(string name,Vector3 origin,params string[] parts){
                var group=Group(name,desk,origin,0);
                foreach(var part in parts){
                    var t=desk.Find(part);
                    if(t)t.SetParent(group,true);
                }
                return group;
            }
            Bundle("Macro pad",Vector3.zero,"stream_deck_pad","Deck shadow");
            Bundle("Extras",Vector3.zero,"energy_can","Macro pad","Can shadow");
            Bundle("Pens",Vector3.zero,"PenHolder","Ink","Lip","Pen shadow");
            Bundle("Cactus",Vector3.zero,"plant_cactus_desk","Cactus shadow");
            Bundle("Reading stack",new Vector3(-1.162f,DeskTop,.955f),"ForeBooks","WhaleCharm","Bookmark").localScale=Vector3.one*.89f;
            var cup=new Vector3(-1.609f,DeskTop,1.128f);
            Bundle("Tea service",cup,"Mug","CupBadge","Tea","Steam").localScale=Vector3.one*.90f;
            Bundle("Saucer",cup,"Coaster").localScale=Vector3.one*.90f;
            Contact(desk,new Vector3(-1.385f,DeskTop+.005f,1.905f),.15f,.18f,-46);
            Contact(desk,new Vector3(-1.64f,DeskTop+.005f,1.82f),.54f,.23f,KeyboardDeskYaw);
        }

        static void DressStudy(Transform desk, Transform room)
        {
            Contact(desk,new Vector3(-1.61f,DeskTop,1.128f),.23f,.18f);
            Contact(desk,new Vector3(-1.79f,DeskTop,1.365f),.16f,.135f,name:"Pen shadow");
            Contact(desk,new Vector3(-1.16f,DeskTop,.949f),.31f,.23f,-6,"Books shadow");
            Contact(desk,new Vector3(-1.16f,DeskTop+.074f*.89f,.95f),.155f,.107f,name:"Charm shadow");
            Contact(desk,NotebookPos,.48f,.29f,NotebookYaw);
            var brass=Mat(new Color(.92f,.60f,.27f),.15f);
            var night=Mat(new Color(.09f,.11f,.24f),.12f);
            var cup=new Vector3(-1.609f,DeskTop,1.128f);
            var badge=Group("CupBadge",desk,cup+Vector3.up*.056f,13f);
            Prim(PrimitiveType.Sphere,"Whale",badge,new Vector3(0,0,-.044f),Vector3.zero,new Vector3(.034f,.021f,.006f),night);
            for(int i=-1;i<=1;i+=2)
                Prim(PrimitiveType.Sphere,"Tail",badge,new Vector3(.016f+i*.004f,.011f,-.042f),new Vector3(0,0,45*i),new Vector3(.012f,.006f,.005f),night);
            Sphere("WhaleEye",badge,badge.TransformPoint(new Vector3(-.008f,.002f,-.047f)),.0035f,brass);
            var slate=Mat(new Color(.15f,.17f,.28f));
            var shelf=Shelf(.415f,.699f)+Vector3.back*.14f;
            Box("ShelfBottom",room,shelf,new Vector3(1.06f,.032f,.28f),slate);
            for(int j=0;j<2;j++)
            {
                Vector3 pos=shelf+new Vector3(j*.52f-.255f,.161f,0);
                Box("Archive",room,pos,new Vector3(.456f,.284f,.268f),night);
                Box("Label",room,pos+Vector3.back*.136f,new Vector3(.128f,.046f,.006f),brass);
                Box("Pull",room,pos+Vector3.back*.142f,new Vector3(.084f,.018f,.008f),slate);
            }
            var edge=Mat(new Color(.28f,.21f,.19f));
            Box("Sill",room,new Vector3(WinX,WinY-WinH/2-.035f,WindowWallZ-.11f),new Vector3(WinW+.12f,.049f,.24f),edge);
            var planter=Group("Desk fern",desk,Vector3.zero,0);
            var pot=new Vector3(-1.177f,DeskTop,2.316f);
            Cyl("Pot",planter,pot+Vector3.up*.061f,Vector3.up,.134f,.122f,slate);
            Cyl("PotLip",planter,pot+Vector3.up*.114f,Vector3.up,.141f,.012f,brass);
            Contact(planter,pot,.24f,.19f);
            LeafSpray(planter,pot+Vector3.up*.11f);
            // A small enclosed warm light at the back of the desk.
            var lantern = new Vector3(-1.52f,DeskTop,2.29f);
            Contact(desk,lantern,.18f,.14f);
            Cyl("Base",desk,lantern+Vector3.up*.009f,Vector3.up,.098f,.018f,brass);
            Cyl("Lantern",desk,lantern+Vector3.up*.073f,Vector3.up,.074f,.11f,Glow(new Color(1f,.52f,.24f),1.1f));
            Cyl("Cap",desk,lantern+Vector3.up*.134f,Vector3.up,.093f,.012f,brass);
            for(int i=0;i<5;i++)
            {
                var off = Quaternion.Euler(0,i*72f,0)*Vector3.right*.041f;
                Cyl("Guard",desk,lantern+Vector3.up*.073f+off,Vector3.up,.003f,.11f,night);
            }
            var lightPatch = Group("Lamplight",desk,lantern+new Vector3(.017f,.0016f,-.035f),0);
            lightPatch.localRotation=Quaternion.Euler(90,0,0);
            lightPatch.gameObject.AddComponent<MeshFilter>().sharedMesh=WindowSky.QuadMesh(
                new Vector2(.67f,.51f),new Color(1f,.44f,.17f,.27f));
            var lightMesh=lightPatch.gameObject.AddComponent<MeshRenderer>();
            lightMesh.sharedMaterial=AirMaterial();
            lightMesh.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var penCup = desk.Find("PenHolder");
            Cyl("Ink",desk,penCup.position+Vector3.up*.101f,Vector3.up,.068f,.002f,night);
            Cyl("Lip",desk,penCup.position+Vector3.up*.097f,Vector3.up,.076f,.004f,brass);
            var bookmark=Group("Bookmark",desk,new Vector3(-1.125f,DeskTop+.052f,.897f),1f);
            Box("Ribbon",bookmark,Vector3.zero,new Vector3(.015f,.001f,.06f),Mat(new Color(.74f,.24f,.17f)));
            var book = desk.Find("ForeBooks");
            for (int i=0;i<3;i++)
            {
                var rotation=Quaternion.Euler(0,i*7-6,0);
                var center=new Vector3(i*.004f,.011f+i*.026f,-.003f*i);
                var spine=Group("Spine",book,center+rotation*Vector3.left*.0907f,i*7-6);
                for(int j=-1;j<=1;j+=2)
                    Box("Foil",spine,new Vector3(0,0,j*.049f),new Vector3(.002f,.018f,.003f),brass);
                for(int line=-1;line<=1;line++)
                    Box("Imprint",spine,new Vector3(0,line*.0036f,0),
                        new Vector3(.002f,.0014f,line==0?.036f:.023f),brass);
            }
            // A soft halo follows the lamp glass, without affecting face exposure.
            var lanternGlow = Group("GlassGlow",desk,Vector3.MoveTowards(lantern+Vector3.up*.074f,IdleCamPos,.055f),0);
            lanternGlow.rotation=Quaternion.LookRotation(lanternGlow.position-IdleCamPos);
            lanternGlow.gameObject.AddComponent<MeshFilter>().sharedMesh=WindowSky.QuadMesh(Vector2.one*.34f,new Color(1f,.44f,.18f,.37f));
            var glow=lanternGlow.gameObject.AddComponent<MeshRenderer>();
            glow.sharedMaterial=AirMaterial();
            glow.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static void LeafSpray(Transform root, Vector3 origin)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var tri = new System.Collections.Generic.List<int>();
            var colors = new System.Collections.Generic.List<Color>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var rnd = new System.Random(213);
            float R() => (float)rnd.NextDouble();
            var stem = Mat(new Color(.26f,.32f,.18f));
            for (int j = 0; j < 9; j++)
            {
                var q = Quaternion.Euler(0, j*137.5f, 0);
                var dir = q * Vector3.right;
                float h = .13f + R()*.18f, spread = .06f + R()*.10f;
                var tip = origin + dir*spread + Vector3.up*h;
                Cyl("Stem",root,(origin+tip)/2,tip-origin,.0036f,(tip-origin).magnitude,stem);
                for (int k=0;k<7;k++)
                {
                    Vector3 start = Vector3.Lerp(origin,tip,.17f+k*.135f);
                    var turn = q * Quaternion.Euler(0, k%2==0 ? 60 : -60, 0);
                    var axis = turn * Vector3.right;
                    var side = turn * Vector3.forward;
                    float reach = .053f + .046f*R();
                    float lift = .015f + .055f*R();
                    var baseColor = Color.Lerp(new Color(.035f,.105f,.14f),new Color(.30f,.51f,.27f),R());
                    int n = v.Count;
                    for (int l=0;l<=6;l++)
                    {
                        float t=l/6f;
                        float width=Mathf.Sin(t*Mathf.PI)*.018f;
                        var mid=start + axis*(reach*t) + Vector3.up*(lift*t-.048f*t*t);
                        for (int b=-1;b<=1;b++)
                        {
                            v.Add(mid + side*(width*b) + Vector3.up*(b==0 ? .36f*width : -b*width*.51f));
                            colors.Add(baseColor*((b==0 ? 1.22f : .77f)+.4f*t));
                            uv.Add(Vector2.zero);
                        }
                        if(l==0)continue;
                        for(int r=0;r<2;r++)
                        {
                            int a=n+(l-1)*3+r;
                            tri.AddRange(new[]{a,a+1,a+3,a+3,a+1,a+4});
                        }
                    }
                }
            }
            var leafShader = Shader.Find("Sprites/Default");
            if (!leafShader) leafShader = Shader.Find("WhaleFocus/Air");
            var mat = new Material(leafShader);
            AirMesh("Leaves",root,v.ToArray(),tri.ToArray(),uv.ToArray(),colors.ToArray(),mat)
                .AddComponent<RoomBreeze>().Setup(false, origin.x + origin.z);
        }

    }
}
