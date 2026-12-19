using UnityEngine;

namespace WhaleFocus
{
    public static partial class SceneFactory
    {
        // In the chair frame +X points through the back and Z runs across the seat.
        // Use metres for the seams so the pattern stays fixed when the chair swivels.
        static void Upholster(Transform chair, Transform seat, Material linen)
        {
            var cloth = new Texture2D(512, 768, TextureFormat.RGB24, true)
                { name = "Midnight quilt", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var pixels = new Color32[cloth.width * cloth.height];
            var baseTone = new Color(.154f,.186f,.312f);
            var wing = new Color(.282f,.348f,.515f);
            var trim = new Color(.69f,.76f,.92f);
            for (int j=0;j<cloth.height;j++)
            {
                float y = (j+.5f)/cloth.height*1.26f;
                float shoulder = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.99f,1.102f,y));
                float edge = .274f - .105f*shoulder - .018f*Mathf.Clamp01((y-1.171f)/.034f);
                float join = edge*.744f;
                for (int i=0;i<cloth.width;i++)
                {
                    float x = Mathf.Abs((i+.5f)/cloth.width-.5f)*.8f;
                    float u = edge-x-.027f, v = 1.205f-y-.027f;
                    // Signed distance to the rounded outer seam.
                    float d = .027f + Mathf.Max(0,Mathf.Min(u,v))
                        - new Vector2(Mathf.Min(0,u),Mathf.Min(0,v)).magnitude;
                    Color c = baseTone;
                    if(y>.665f)
                    {
                        float a = Mathf.Abs(Mathf.Repeat((x+y*.72f)/.066f,1)-.5f);
                        float b = Mathf.Abs(Mathf.Repeat((x-y*.72f)/.066f,1)-.5f);
                        float seam = Mathf.Min(a,b);
                        c *= .72f + .32f*Mathf.SmoothStep(0,1,seam*9) + .14f*(a+b);
                        if (x>join) c = Color.Lerp(wing,baseTone,Mathf.Clamp01((x-join)*11));
                        if (d<0) c=baseTone*.74f;
                        if (Mathf.Abs(x-join)<.004f) c=baseTone*.57f;
                        if (Mathf.Abs(x-join-.009f)<.0016f && j%6<4) c=trim*.82f;
                        if (d>=0 && d<.009f) c=trim;
                        if (d>.014f && d<.016f) c=wing;
                    }
                    float weave = ((i+j*3)%5-2)*.022f;
                    pixels[j*cloth.width+i]=c*(1f+weave);
                }
            }
            cloth.SetPixels32(pixels);
            cloth.Apply(true,true);
            var quilt = Mat(Color.white,.115f);
            quilt.mainTexture=cloth;
            quilt.SetTexture("_EmissionMap",cloth);
            quilt.SetFloat("_Glossiness",.26f);
            var frame = Quaternion.Euler(0,8,0);
            foreach(var f in seat.GetComponentsInChildren<MeshFilter>())
            {
                var r = f.GetComponent<MeshRenderer>();
                if(!r) continue;
                r.sharedMaterial=linen;
                if(!f.sharedMesh || !f.sharedMesh.isReadable) continue;
                var local = chair.worldToLocalMatrix*f.transform.localToWorldMatrix;
                var mesh = f.mesh;
                var v = mesh.vertices;
                var uv = new Vector2[v.Length];
                for(int i=0;i<v.Length;i++)
                {
                    Vector3 q=frame*local.MultiplyPoint3x4(v[i]);
                    uv[i]=new Vector2(.5f+q.z/.8f,q.y/1.26f);
                }
                // Straighten the reclined back above the seat hinge, leaving the wheels fixed.
                var inverse=local.inverse;
                for(int i=0;i<v.Length;i++){
                    var p=local.MultiplyPoint3x4(v[i]);
                    float bend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.65f,p.y));
                    var hinge=new Vector3(.31f,.45f,0);
                    p=hinge+Quaternion.AngleAxis(13f*bend,Vector3.forward)*(p-hinge);
                    v[i]=inverse.MultiplyPoint3x4(p);
                }
                mesh.vertices=v;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.uv=uv;
                r.sharedMaterial=quilt;
            }
            // Low side bolsters sit below the forearms and clear the desk on approach.
            var pad=new Sections();
            var piping=new Sections();
            var supports=new Sections();
            foreach(float z in new[]{-.246f,.246f}){
                pad.Solid(new Vector3(.012f,.613f,z),.284f,.044f,.067f,.031f,.010f);
                piping.Solid(new Vector3(.012f,.598f,z),.283f,.005f,.068f,.031f,.002f);
                supports.Solid(new Vector3(.051f,.482f,z),.070f,.224f,.037f,.013f,.006f);
                supports.Solid(new Vector3(.051f,.378f,z*.81f),.076f,.038f,.134f,.016f,.006f);
            }
            pad.Draw(chair,"Arm pads",Mat(new Color(.132f,.164f,.265f),.095f));
            piping.Draw(chair,"Welt",Mat(new Color(.514f,.595f,.758f),.13f));
            supports.Draw(chair,"Arm supports",Mat(new Color(.083f,.104f,.169f),.069f));
        }
        // Rounded horizontal sections. Each batch shares a material and a draw call.
        sealed class Sections
        {
            readonly System.Collections.Generic.List<Vector3> vertices = new();
            readonly System.Collections.Generic.List<Vector2> uv = new();
            readonly System.Collections.Generic.List<int> indices = new();

            public void Solid(Vector3 center, float width, float height, float depth, float radius,
                              float bevel, float taper=0f, int glyph=-1)
            {
                const int count=16;
                float bottom=-height*.5f, top=height*.5f;
                void Ring(float y, float inset, bool connect, bool face=false)
                {
                    int start=vertices.Count;
                    float r=Mathf.Max(.0002f,radius-inset*.4f);
                    for(int i=0;i<count;i++)
                    {
                        int quadrant=i/4;
                        float angle=(quadrant+(i%4)/3f)*Mathf.PI*.5f;
                        float x=(quadrant==0 || quadrant==3 ? 1 : -1)*(width*.5f-inset-r)+r*Mathf.Cos(angle);
                        float z=(quadrant<2 ? 1 : -1)*(depth*.5f-inset-r)+r*Mathf.Sin(angle);
                        vertices.Add(center+new Vector3(x,y,z));
                        Vector2 coord = new Vector2(x/width+.5f,z/depth+.5f);
                        if(glyph>=0)
                        {
                            coord=face ? new Vector2((glyph%8+coord.x)/8,(glyph/8+coord.y)/8) : Vector2.one*.002f;
                        }
                        uv.Add(coord);
                        if (!connect) continue;
                        int a=start+i, b=start+(i+1)%count;
                        indices.Add(a-count);indices.Add(a);indices.Add(b);
                        indices.Add(a-count);indices.Add(b);indices.Add(b-count);
                    }
                }
                void Lid(bool up)
                {
                    int a=vertices.Count-count;
                    for(int i=1;i<count-1;i++)
                    {
                        indices.Add(a);indices.Add(a+i+(up?1:0));indices.Add(a+i+(up?0:1));
                    }
                }
                Ring(bottom,bevel,false);
                Lid(false);
                Ring(bottom+bevel,0,true);
                Ring(top-bevel,taper,true);
                Ring(top,taper+bevel,true);
                Ring(top,taper+bevel,false,true);
                Lid(true);
            }

            public void Draw(Transform parent, string name, Material mat)
            {
                var mesh=new Mesh {name=name};
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                var go=Group(name,parent,Vector3.zero,0).gameObject;
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial=mat;
            }
        }

        // Small bitmap legends, UV-up points away from the typist.
        static Texture2D legends;
        const string Glyphs=" ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789<>^v";
        static Texture2D darkLegends;
        internal static Texture2D KeyLetters(bool white) => Letters(!white);
        static Texture2D Letters(bool inverse=false)
        {
            if(inverse ? darkLegends : legends) return inverse?darkLegends:legends;
            string[] rows={"00000","25755","65656","34443","65556","74647","74644","34553",
                "55755","72227","11152","55655","44447","57755","57555","25552","65644",
                "25573","65655","34216","72222","55552","55552","55775","55255","55222","71247",
                "75557","26227","71247","71217","55711","74617","64757","71222","75757","75716",
                "12421","42124","25722","22752"};
            var pixels=new Color32[256*256];
            for(int i=0;i<pixels.Length;i++) pixels[i]=inverse?new Color(.48f,.50f,.53f):Color.white;
            for(int k=1;k<rows.Length;k++)
                for(int j=0;j<5;j++) for(int i=0;i<3;i++)
                    if(((rows[k][j]-'0') & (4>>i))!=0)
                        for(int v=0;v<2;v++) for(int u=0;u<2;u++)
                            pixels[(k/8*32+19-j*2+v)*256+k%8*32+13+i*2+u]=inverse?Color.white:new Color(.19f,.23f,.39f);
            var atlas=new Texture2D(256,256,TextureFormat.RGB24,true){anisoLevel=4,name="Key legends"};
            if(inverse)darkLegends=atlas;else legends=atlas;
            atlas.SetPixels32(pixels);
            atlas.Apply(true,true);
            return atlas;
        }

        static void StudyKeyboard(Transform parent)
        {
            var root=Group("keyboard_rgb",parent,KeyboardCaseCenter+Vector3.up*.004f,KeyboardDeskYaw);
            var shell=new Sections();
            var light=new Sections();
            var keys=new[]{new Sections(),new Sections(),new Sections()};
            var ink=Mat(new Color(.087f,.112f,.20f));
            shell.Solid(Vector3.up*.011f,.422f,.022f,.144f,.011f,.003f);
            light.Solid(Vector3.up*.022f,.411f,.003f,.133f,.008f,.001f);
            shell.Draw(root,"Navy chassis",ink);
            light.Draw(root,"Ice backlight",Mat(new Color(.29f,.64f,1f),1.55f));
            const float pitch=.021f;
            float x=0,z=0;
            void Row(int row,float start=0)
            {
                x=start-9.625f;
                z=(2.5f-row)*pitch+(row==0?.003f:0);
            }
            void Key(float units=1,int tone=1,char label=' ',float tall=1)
            {
                Vector3 pos=new Vector3((x+units*.5f)*pitch,.03325f,z-(tall-1)*pitch*.5f);
                keys[tone].Solid(pos,units*pitch-.0015f,.0195f,tall*pitch-.0015f,.0028f,
                                 .00125f,.0014f,Mathf.Max(0,Glyphs.IndexOf(label)));
                x+=units;
            }
            void Run(string labels,int tone=0)
            {
                foreach(char c in labels) Key(1,tone,c);
            }
            Row(0);Key(1,2);for(int i=0;i<3;i++){x+=.25f;Run("    ",i==1?0:1);}
            x+=.25f;Key();
            Row(1);Key();Run("1234567890  ");Key(2,1,'<');
            Row(2);Key(1.5f);Run("QWERTYUIOP  ");Key(1.5f);
            Row(3);Key(1.75f);Run("ASDFGHJKL  ");Key(2.25f,2);
            Row(4);Key(2.25f);Run("ZXCVBNM   ");Key(1.75f);Key(1,0,'^');
            Row(5);for(int i=0;i<3;i++) Key(1.25f);
            Key(6.25f,0);Key();Key();Run("<v>");
            Row(0,15.25f);Run("    ",1);
            Row(1,15.25f);Run("    ",1);
            Row(2,15.25f);Run("789");Key(1,1,' ',2);
            Row(3,15.25f);Run("456");
            Row(4,15.25f);Run("123");Key(1,2,' ',2);
            Row(5,15.25f);Key(2,0,'0');Key(1,0);
            var colors=new[]{new Color(.84f,.81f,.79f),new Color(.38f,.47f,.73f),new Color(.23f,.58f,.91f)};
            for(int i=0;i<keys.Length;i++)
            {
                var cap=Mat(colors[i],.29f);
                cap.mainTexture=Letters();
                cap.SetTexture("_EmissionMap",legends);
                cap.SetFloat("_Glossiness",.17f);
                cap.SetFloat("_SpecularHighlights",0f);
                cap.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                keys[i].Draw(root,"Keycaps "+i,cap);
            }
            Vector3 a=root.TransformPoint(new Vector3(0,.012f,.07f));
            for(int i=1;i<=8;i++)
            {
                float t=i/8f;
                var b=root.TransformPoint(new Vector3(.055f*t*t,.012f-.012f*t,.07f+.102f*t));
                Cyl("Cord",root,(a+b)*.5f,b-a,.005f,(a-b).magnitude+.0004f,ink);
                a=b;
            }
        }
        // A continuous turned ceramic wall and a swept handle, in metres.
        static void Porcelain(Transform parent,Vector3 cup)
        {
            var vertices=new System.Collections.Generic.List<Vector3>();
            var indices=new System.Collections.Generic.List<int>();
            const int sides=64;
            void Ring(Vector3 center, Vector3 radial, Vector3 other, float radius,bool connect)
            {
                int start=vertices.Count;
                for(int i=0;i<sides;i++)
                {
                    float a=i*2*Mathf.PI/sides;
                    vertices.Add(center+radius*(radial*Mathf.Cos(a)+other*Mathf.Sin(a)));
                    if(!connect) continue;
                    int p=start+i, q=start+(i+1)%sides;
                    indices.Add(p-sides); indices.Add(p); indices.Add(q);
                    indices.Add(p-sides); indices.Add(q); indices.Add(q-sides);
                }
            }
            Vector2[] profile={new(.035f,.006f),new(.038f,.007f),new(.041f,.010f),
                new(.043f,.016f),new(.044f,.027f),new(.045f,.094f),new(.045f,.099f),
                new(.044f,.101f),new(.042f,.1014f),new(.040f,.100f),new(.0395f,.098f),
                new(.0395f,.072f)};
            for(int i=0;i<profile.Length;i++)
                Ring(Vector3.up*profile[i].y,Vector3.right,Vector3.forward,profile[i].x,i>0);
            for(int i=0;i<=28;i++)
            {
                float a=i*Mathf.PI/28;
                var radial=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                var center=new Vector3(.04f+.034f*radial.x,.055f+.029f*radial.y,0);
                Ring(center,radial,Vector3.back,.0052f+.0025f*Mathf.Pow(radial.y,8),i>0);
            }
            var mesh=new Mesh{name="Glazed porcelain"};
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            var mug=Group("Mug",parent,cup,0).gameObject;
            mug.AddComponent<MeshFilter>().sharedMesh=mesh;
            var glaze=Mat(new Color(.82f,.83f,.94f),.14f);
            glaze.SetFloat("_Glossiness",.45f);
            mug.AddComponent<MeshRenderer>().sharedMaterial=glaze;
            var coffee=Mat(new Color(.125f,.046f,.022f),.18f);
            coffee.SetFloat("_Glossiness",.32f);
            Cyl("Tea",parent,cup+Vector3.up*.085f,Vector3.up,.0795f,.002f,coffee);

            // Open rings leave the inside of the mug visible from the camera.
            vertices.Clear();
            indices.Clear();
            foreach (float y in new[]{.022f,.097f})
            {
                float radius=y>.05f?.04545f:.04435f;
                Ring(Vector3.up*(y-.0012f),Vector3.right,Vector3.forward,radius,false);
                Ring(Vector3.up*(y+.0012f),Vector3.right,Vector3.forward,radius,true);
            }
            var rim=new Mesh{name="Gold bands"};
            rim.SetVertices(vertices);
            rim.SetTriangles(indices,0);
            rim.RecalculateNormals();
            var bands=Group("Gold bands",mug.transform,Vector3.zero,0).gameObject;
            bands.AddComponent<MeshFilter>().sharedMesh=rim;
            bands.AddComponent<MeshRenderer>().sharedMaterial=Mat(new Color(.95f,.65f,.31f),.19f);
        }

        static void BoundVolume(Transform parent,int i,float y,float h,float w,float d,Material cover)
        {
            var volume=Group("Volume",parent,new Vector3(.004f*i,y+h*.5f,-.003f*i),i*7-6);
            var boards=new Sections();
            foreach(int sign in new[]{-1,1})
                boards.Solid(Vector3.up*sign*(h*.5f-.0015f),w,.003f,d,.005f,.00065f);
            boards.Solid(Vector3.left*(w*.5f-.004f),.009f,h,d,.004f,.0014f);
            boards.Draw(volume,"Book",cover);
            var leaves=new Sections();
            for(int j=0;j<4;j++)
            {
                float step=(h-.006f)/4;
                leaves.Solid(new Vector3(.002f,(j-1.5f)*step,0),w-.010f,step,d-.005f-(j%2)*.0006f,.002f,.00048f);
            }
            leaves.Draw(volume,"Pages",Mat(new Color(.92f,.78f,.62f),.18f));
        }

    }
}
