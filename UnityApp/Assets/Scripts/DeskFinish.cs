using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // Project textures onto the actual tabletop triangles. Keep the original
    // legs, trim, riser supports and their atlas. Never edit the imported mesh.
    public sealed class DeskFinish : MonoBehaviour
    {
        Mesh copy;
        Texture2D reflection;
        Material finish, frameFinish;
        static Texture2D grain, weave;
        Texture originalFrame;
        Color originalColor;
        internal static Color Coating(int style)=>style==1 ? new Color(.84f,.865f,.91f) : new Color(.078f,.088f,.114f);

        internal void SetStyle(int style)
        {
            if(!frameFinish)return; // mouse mat
            finish.mainTexture=style==0?grain:null;
            finish.color=style==0?Color.white:Coating(style);
            finish.SetFloat("_Glossiness",style==0?.17f:.25f);
            finish.SetColor("_EmissionColor",Color.white*(style==2?.068f:.12f));
            frameFinish.mainTexture=style==0?originalFrame:null;
            frameFinish.color=style==0?originalColor:Coating(style)*.86f;
        }

        public static void Apply(GameObject desk, GameObject pad)
        {
            if (desk) Cover(desk, false);
            if (pad) Cover(pad, true);
        }

        static void Cover(GameObject obj, bool fabric)
        {
            var filter = obj.GetComponentInChildren<MeshFilter>();
            if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable) return;
            var src = filter.sharedMesh;
            var renderer = filter.GetComponent<MeshRenderer>();
            if (!renderer || src.subMeshCount != 1 || !renderer.sharedMaterial) return;

            var verts = src.vertices;
            var uv = src.uv;
            if (uv.Length != verts.Length) return;
            var plane = Quaternion.Inverse(Quaternion.Euler(0f, fabric ? SceneFactory.KeyboardDeskYaw : 0f, 0f));
            var origin = obj.transform.position;
            var box = new Bounds();
            for (int i = 0; i < verts.Length; i++)
            {
                var p = filter.transform.TransformPoint(verts[i]);
                var d = plane * (p - origin);
                verts[i] = new Vector3(d.x, p.y, d.z);
                if (i == 0) box = new Bounds(verts[i], Vector3.zero);
                else box.Encapsulate(verts[i]);
            }

            var surface = new List<int>();
            var frame = new List<int>();
            var tris = src.triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                float y = verts[tris[i]].y;
                bool slab = Mathf.Abs(y - SceneFactory.DeskTop) < 0.0005f ||
                            Mathf.Abs(y - SceneFactory.RiserTop) < 0.0005f;
                bool flat = Mathf.Abs(verts[tris[i+1]].y - y) < 0.0005f &&
                            Mathf.Abs(verts[tris[i+2]].y - y) < 0.0005f;
                var group = fabric || (slab && flat) ? surface : frame;
                for (int k = 0; k < 3; ++k) group.Add(tris[i+k]);
            }
            if (surface.Count == 0) return;
            foreach (int i in surface)
                uv[i] = new Vector2(Mathf.InverseLerp(box.min.x, box.max.x, verts[i].x),
                                    Mathf.InverseLerp(box.min.z, box.max.z, verts[i].z));

            var owner = filter.gameObject.AddComponent<DeskFinish>();
            var mesh = owner.copy = Instantiate(src);
            mesh.uv = uv;
            var mat = owner.finish = new Material(Shader.Find("Standard"));
            mat.name = fabric ? "Indigo cloth" : "Walnut";
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Glossiness", fabric ? 0.04f : 0.17f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            if (fabric)
            {
                if (!weave)
                {
                    var keys = plane * (SceneFactory.KeyboardCaseCenter - origin);
                    var mouse = plane * (SceneFactory.MouseDeskPos - origin);
                    weave = Cloth(box, keys, mouse);
                }
                mat.mainTexture = weave;
                renderer.sharedMaterial = mat;
            }
            else
            {
                if (!grain) grain = Walnut();
                mat.mainTexture = grain;
                mesh.subMeshCount = 2;
                mesh.SetTriangles(frame, 0);
                mesh.SetTriangles(surface, 1);
                // Keep the frame albedo but mute the baked magenta LED under the desk.
                var frameMaterial = owner.frameFinish = new Material(renderer.sharedMaterial);
                owner.originalFrame=frameMaterial.mainTexture;
                owner.originalColor=frameMaterial.color;
                if (frameMaterial.HasProperty("_EmissionColor"))
                    frameMaterial.SetColor("_EmissionColor",new Color(.12f,.16f,.28f));
                renderer.sharedMaterials = new[] { frameMaterial, mat };
            }
            mat.EnableKeyword("_EMISSION");
            if (!fabric)
                owner.reflection = Reflections(box,origin);
            mat.SetTexture("_EmissionMap", fabric ? mat.mainTexture : owner.reflection);
            mat.SetColor("_EmissionColor", Color.white * (fabric ? 0.09f : 0.12f));
            filter.sharedMesh = mesh;
        }

        static Texture2D Texture(int w, int h, Color32[] px, string label)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGB24, true)
            {
                name = label, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        // Separate from the repeating grain: the return and main desk have
        // different UV bounds but the reflection must meet at their common edge.
        static Texture2D Reflections(Bounds box, Vector3 origin)
        {
            const int w=192,h=256;
            var pixels=new Color32[w*h];
            var amber=new Color(.46f,.185f,.065f);
            var sky=new Color(.035f,.086f,.215f);
            var dark=new Color(.27f,.17f,.17f);
            for(int j=0;j<h;j++)
                for(int i=0;i<w;i++)
                {
                    float x=origin.x+box.min.x+box.size.x*(i+.5f)/w;
                    float z=origin.z+box.min.z+box.size.z*(j+.5f)/h;
                    var light=StudyLight.Bounce(x,z);
                    pixels[j*w+i]=dark+amber*light.amber+sky*light.blue;
                }
            return Texture(w,h,pixels,"Lamp and window reflection");
        }

        static Texture2D Walnut()
        {
            const int w = 768, h = 1024;
            var px = new Color32[w * h];
            var random = new System.Random(237);
            for (int j = 0; j < h; ++j)
            {
                float v = j / (float)h;
                float wave = 0.017f * Mathf.Sin(7f * v) + 0.008f * Mathf.Sin(13.9f * v);
                for (int i = 0; i < w; ++i)
                {
                    float u = i / (float)w;
                    float flow = u + wave * Mathf.Sin(u * 22f) + 0.015f * Mathf.PerlinNoise(u * 21f, v * 6f);
                    float tone = Mathf.PerlinNoise(32f * flow, 2.3f * v) - 0.5f;
                    float fibre = Mathf.PerlinNoise(265f * flow, 9f * v) - 0.5f;
                    float vein = Mathf.Sin(863f * flow + 14f * tone);
                    float value = 1f + tone * 0.38f + fibre * 0.21f - 0.12f * Mathf.Pow(Mathf.Max(0f, vein), 6f)
                                + 0.04f * ((float)random.NextDouble() - 0.5f);
                    px[j*w+i] = new Color(0.44f * value, 0.277f * value, 0.258f * value);
                }
            }
            return Texture(w, h, px, "Smoked walnut grain");
        }

        static Texture2D Cloth(Bounds box, Vector3 keys, Vector3 mouse)
        {
            const int w = 1024, h = 448;
            var px = new Color32[w * h];
            for (int j = 0; j < h; ++j)
                for (int i = 0; i < w; ++i)
                {
                    int x = Mathf.Min(i, w - 1 - i), y = Mathf.Min(j, h - 1 - j);
                    int edge = Mathf.Min(x, y);
                    float thread = ((i + j * 3) & 3) * 0.008f;
                    Color col = new Color(0.136f + thread, 0.193f + thread, 0.267f + thread);
                    if (edge < 3) col = new Color(0.065f, 0.086f, 0.118f);
                    else if (edge <= 7) col = new Color(0.27f, 0.52f, 0.62f) * (0.65f + 0.07f * ((x + y) % 6));
                    else if (edge == 12 || edge == 13) col = new Color(0.22f, 0.35f, 0.44f);
                    // Static contact shade for the keyboard and mouse. Positions
                    // are in the same pad frame as the texture coordinates.
                    float u = box.min.x + i * box.size.x / w;
                    float v = box.min.z + j * box.size.z / h;
                    float dx = Mathf.Max(0f, Mathf.Abs(u - keys.x) - 0.210f);
                    float dz = Mathf.Max(0f, Mathf.Abs(v - keys.z) - 0.075f);
                    float kb = Mathf.Clamp01(1f - (dx * dx + dz * dz) / 0.0025f);
                    float mx = (u - mouse.x) / 0.063f, mz = (v - mouse.z) / 0.090f;
                    float ms = Mathf.Clamp01(1f - mx * mx - mz * mz);
                    px[j*w+i] = col * (1f - 0.62f * Mathf.Max(kb * kb, ms));
                }
            return Texture(w, h, px, "Woven desk mat");
        }

        void OnDestroy()
        {
            if (Application.isPlaying) { Destroy(copy); Destroy(finish); Destroy(frameFinish); Destroy(reflection); }
            else { DestroyImmediate(copy); DestroyImmediate(finish); DestroyImmediate(frameFinish); DestroyImmediate(reflection); }
        }
    }
}
