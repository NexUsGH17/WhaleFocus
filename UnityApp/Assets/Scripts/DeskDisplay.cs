using System.IO;
using UnityEngine;

namespace WhaleFocus
{
    // Both curved panels share the FBX box unwrap. U runs from bottom to top
    // over [3/8,5/8], V spans 1/4 of the atlas across the panel.
    internal static class DeskDisplay
    {
        static Material landscape, editor;

        // The imported stand spans two supporting surfaces. The post axes
        // run along local Z. Keep the screen sizes and crossbar joints intact.
        public static void FitStand(Transform root, float desk, float shelf)
        {
            var parts = root.GetComponentsInChildren<Renderer>();
            float bottom = float.PositiveInfinity;
            foreach (var part in parts)
                if (part.sharedMaterial && part.sharedMaterial.name.StartsWith("screen"))
                    bottom = Mathf.Min(bottom, part.bounds.min.y);
            if (float.IsInfinity(bottom)) return;

            const float clearance = .045f;
            root.position += Vector3.up * (shelf + clearance - bottom);
            foreach (var post in parts)
            {
                bool left = post.name == "ніжка";
                if (!left && post.name != "ніжка.001") continue;
                float foot = left ? shelf : desk;
                var bounds = post.bounds;
                var t = post.transform;
                var scale = t.localScale;
                scale.z *= (bounds.max.y - foot) / bounds.size.y;
                t.localScale = scale;
                t.position += Vector3.up * (foot - post.bounds.min.y);
                var contact = post.bounds.center;
                contact.y = foot;
                SceneFactory.Contact(root.parent, root.parent.InverseTransformPoint(contact), .088f, .088f);
            }
        }

        public static void Apply(Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                var old = renderer.sharedMaterial;
                if (old == null || !old.name.StartsWith("screen")) continue;
                // From the chair and the room camera, .001 is the RIGHT monitor.
                bool code = renderer.name.EndsWith(".001");
                if (code && !editor) editor = Panel(old, true);
                if (!code && !landscape) landscape = Panel(old, false);
                // The baked stand clips through each panel at the centre.
                renderer.transform.position -= renderer.transform.right * 0.012f;
                renderer.sharedMaterial = code ? editor : landscape;
            }
        }

        static Material Panel(Material original, bool code)
        {
            var screenshot = Screenshot(code ? "Codex.png" : "Secondary.png");
            // Keep dark UI text/background contrast independent of the desk lamp.
            var unlit = screenshot ? Shader.Find("Unlit/Texture") : null;
            bool useUnlit = unlit && unlit.isSupported;
            var panel = useUnlit ? new Material(unlit) : new Material(original);
            panel.name = "screen_desktop";
            panel.mainTexture = screenshot ? screenshot : Paint(code);
            panel.mainTextureScale = new Vector2(4, -4);
            panel.mainTextureOffset = new Vector2(-1.5f, 3f);
            if (useUnlit) return panel;

            panel.color = new Color(0.012f, 0.016f, 0.024f);
            panel.SetFloat("_Glossiness", 0.12f);
            panel.SetFloat("_Metallic", 0f);
            panel.SetFloat("_SpecularHighlights", 0f);
            panel.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            panel.EnableKeyword("_EMISSION");
            panel.SetTexture("_EmissionMap", panel.mainTexture);
            panel.SetColor("_EmissionColor", Color.white * (screenshot ? 1f : 1.13f));
            panel.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return panel;
        }

        // Static local images only. Read once when the room is built. Do not
        // capture the user's desktop or depend on a running Codex session.
        static Texture2D Screenshot(string filename)
        {
            var file = Path.Combine(Application.streamingAssetsPath, "Displays", filename);
            if (!File.Exists(file)) return null;
            Texture2D image = null;
            try
            {
                if (new FileInfo(file).Length > 24 * 1024 * 1024) return null;
                var bytes = File.ReadAllBytes(file);
                // Reject oversized PNGs before asking the image decoder to allocate.
                if (bytes.Length < 33 || bytes[0] != 137 || bytes[1] != 80 || bytes[2] != 78 || bytes[3] != 71 ||
                    bytes[4] != 13 || bytes[5] != 10 || bytes[6] != 26 || bytes[7] != 10) return null;
                uint Size(int i) => (uint)(bytes[i] << 24 | bytes[i+1] << 16 | bytes[i+2] << 8 | bytes[i+3]);
                uint w = Size(16), h = Size(20);
                if (w < 16 || h < 16 || w > 8192 || h > 8192 || w * h > 16777216) return null;
                image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!image.LoadImage(bytes, false)) return null;
                return PanelTexture(image, filename);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Cannot load desk image {filename} ({e.GetType().Name}). Using built-in display.");
                return null;
            }
            finally
            {
                if (image) WindowSky.Release(image);
            }
        }

        static Texture2D PanelTexture(Texture2D image, string name)
        {
            // Each curved display is about twice as wide as it is high. Fit
            // the full screenshot and transpose it for the FBX's vertical U.
            int w = image.width, h = image.height;
            int height = Mathf.Min(1280, Mathf.Max((w + 1) / 2, h));
            int width = height * 2;
            float scale = Mathf.Min((float)width / w, (float)height / h);
            int contentW = Mathf.RoundToInt(w * scale), contentH = Mathf.RoundToInt(h * scale);
            int left = (width - contentW) / 2, bottom = (height - contentH) / 2;
            var source = image.GetPixels32();
            var pixels = new Color32[width * height];
            var margin = new Color32(11, 16, 29, 255);

            // Keep the original glyphs pixel-aligned. Only downsample large
            // replacements. Let GPU mipmaps handle distance and camera angles.
            var rows = new int[height];
            for (int y = 0; y < height; y++)
                rows[y] = Mathf.Clamp((int)((y - bottom + .5f) / scale), 0, h - 1) * w;
            for (int x = 0; x < width; x++)
            {
                int col = Mathf.Clamp((int)((x - left + .5f) / scale), 0, w - 1);
                int dx = Mathf.Max(left - x, x - left - contentW + 1);
                for (int y = 0; y < height; y++)
                {
                    var c = source[rows[y] + col];
                    int outside = Mathf.Max(dx, Mathf.Max(bottom - y, y - bottom - contentH + 1));
                    if (outside > 0)
                        c = Color32.Lerp(c, margin, Mathf.SmoothStep(0, 1, outside / (height * .16f)));
                    pixels[x * height + y] = c;
                }
            }
            var tex = new Texture2D(height, width, TextureFormat.RGBA32, true)
            {
                name = "Desk image " + name,
                wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }

        // Built-in wallpaper and editor remain available when the PNG is absent.
        static Texture2D Paint(bool code)
        {
            const int W = 768, H = 384;
            var pixels = new Color32[W * H];
            var ink = new Color32(11, 19, 35, 255);
            var mint = new Color32(108, 211, 204, 255);
            var peach = new Color32(255, 190, 145, 255);
            var blue = new Color32(122, 167, 223, 255);
            var violet = new Color32(178, 143, 221, 255);
            var random = new System.Random(42);
            void Rect(int x, int y, int w, int h, Color32 color)
            {
                for (int a = x; a < x + w; a++)
                    for (int b = y; b < y + h; b++) pixels[a * H + b] = color;
            }
            Rect(0, 0, W, H, ink);
            if (code)
            {
                Rect(13, 13, W - 26, H - 26, new Color32(27, 37, 59, 255));
                Rect(16, 18, 148, 324, new Color32(19, 29, 48, 255));
                var tones = new[] { mint, peach, blue, violet };
                for (int line = 0; line < 21; line++)
                {
                    int y = 327 - line * 14;
                    Rect(29, y, 6, 6, tones[line % 4]);
                    Rect(43, y, random.Next(40, 109), 4, blue);
                    if (line % 6 == 5) continue;
                    int x = 195 + line % 3 * 26;
                    int end = random.Next(340, 629);
                    while (x < end)
                    {
                        int len = random.Next(14, 74);
                        Rect(x, y, len, 5, tones[random.Next(4)]);
                        x += len + 8;
                    }
                }
                Rect(15, 13, W - 30, 7, blue);
                Rect(165, 344, 125, 3, mint);
            }
            else
            {
                Color sky = new Color32(27, 52, 126, 255);
                Color haze = new Color32(128, 123, 209, 255);
                Color dusk = new Color32(253, 143, 121, 255);
                for (int x = 12; x < W - 12; x++)
                {
                    float u = (float)x / W;
                    float far = 155 + 23 * Mathf.Sin(15*u) + 16 * Mathf.Sin(29*u) + 3 * Mathf.Sin(98*u);
                    float near = 108 + 30 * Mathf.Sin(10*u + 1) + 9 * Mathf.Sin(27*u) + 3 * Mathf.Sin(67*u);
                    for (int y = 12; y < H - 12; y++)
                    {
                        float d = (x - 472)*(x - 472) + (y - 189)*(y - 189);
                        float t = Mathf.InverseLerp(115, 368, y);
                        Color c = Color.Lerp(Color.Lerp(dusk, haze, Mathf.Clamp01(t * 2)), sky, t);
                        c = Color.Lerp(c, peach, 0.55f * Mathf.Exp(-d / 18000f));
                        if (d < 38 * 38) c = new Color32(255, 227, 180, 255);
                    else if (y>far) c = Color.Lerp(c,haze,.26f*Mathf.PerlinNoise(x*.013f,y*.07f));
                        if (y < far) c = new Color32(98, 92, 147, 255);
                        if (y < near) c = new Color32(49, 58, 101, 255);
                        if (y < 76)
                        {
                            c = Color.Lerp(ink, haze, y / 126f);
                            if (Mathf.Abs(x - 472) < random.Next(9, 54) && y % 7 < 2) c = peach;
                        }
                        pixels[x * H + y] = c;
                    }
                }
                // Warm house lights and their broken reflections along the shore.
                for (int i=0;i<88;i++)
                {
                    int x=random.Next(20,736);
                    int y=76+random.Next(0,7);
                    Rect(x,y,random.Next(1,5),2,peach);
                    for (int j=0;j<3;j++) Rect(x-1,random.Next(49,73),random.Next(1,6),1,violet);
                }
                for (int i = 0; i < 100; i++)
                    Rect(random.Next(22, 742), random.Next(247, 355), 2, 2, Color.white);
            }
            var tex = new Texture2D(H, W, TextureFormat.RGBA32, true)
            {
                name = code ? "DesktopCode" : "DesktopDusk",
                wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }
    }
}
