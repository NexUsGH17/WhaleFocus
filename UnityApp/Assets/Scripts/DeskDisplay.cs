using System.IO;
using UnityEngine;

namespace WhaleFocus
{
    internal static class DeskDisplay
    {
        static Material desktop;
        internal static Renderer Screen { get; private set; }
        internal static void Bind(Renderer screen) => Screen = screen;

        internal static Material Surface()
        {
            if (desktop) return desktop;
            var shader = Resources.Load<Shader>("WideDisplay");
            var coded = Screenshot("Codex.png");
            desktop = new Material(shader) { name = "screen_desktop", mainTexture = coded ? coded : EditorFallback() };
            desktop.SetTexture("_Desktop", Panorama());
            var left = Screenshot("Secondary.png");
            if (left)
            {
                desktop.SetTexture("_Secondary", left);
                desktop.SetFloat("_ShowSecondary", 1);
            }
            return desktop;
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
            // Fit the full image inside one 16:9 window. Never stretch text.
            int w = image.width, h = image.height;
            int unit = Mathf.Clamp(Mathf.Max((w+15)/16, (h+8)/9), 1, 160);
            int width = unit*16, height = unit*9;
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
                    pixels[y * width + x] = c;
                }
            }
            return Texture(width, height, pixels, "Desk image " + name);
        }

        static Texture2D Texture(int width,int height,Color32[] pixels,string name)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }

        static Texture2D EditorFallback()
        {
            const int W = 688, H = 387;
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
                    for (int b = y; b < y + h; b++) pixels[b * W + a] = color;
            }
            Rect(0, 0, W, H, ink);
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
            return Texture(W,H,pixels,"DesktopCode");
        }

        // A continuous dusk horizon behind both windows, generated once at load.
        static Texture2D Panorama()
        {
            const int W = 1536, H = 432, water = 110;
            var pixels = new Color32[W*H];
            var random = new System.Random(42);
            Color sky = new Color32(25,44,112,255), haze = new Color32(128,123,209,255);
            Color dusk = new Color32(255,142,121,255), peach = new Color32(255,195,136,255);
            Color shade = new Color32(30,39,98,255);
            var gradient = new Color[H];
            for(int y=water;y<H;y++)
            {
                float t = Mathf.InverseLerp(water,H,y);
                gradient[y] = Color.Lerp(Color.Lerp(dusk,haze,t*2.5f),sky,t);
            }
            for(int x=0;x<W;x++)
            {
                float u = (float)x/W;
                int dx = x-461;
                float far = 177 + 34*Mathf.Sin(24*u)+15*Mathf.Sin(58*u)+6*Mathf.Sin(167*u);
                float near = 142 + 22*Mathf.Sin(31*u+1)+11*Mathf.Sin(49*u)+3*Mathf.Sin(181*u);
                float glow = Mathf.Exp(-dx*dx/32000f);
                for(int y=water;y<H;y++)
                {
                    int d = dx*dx + (y-218)*(y-218);
                    Color c = Color.Lerp(gradient[y],peach,.62f*glow*Mathf.Clamp01(1-Mathf.Abs(y-218)/163f));
                    if (d<41*41) c = new Color32(255,232,194,255);
                    if (y<far) c = Color.Lerp(new Color32(93,82,152,255),haze,.34f*Mathf.PerlinNoise(x*.014f,y*.09f));
                    if (y<near) c = Color.Lerp(shade,haze,.23f);
                    pixels[y*W+x] = c;
                }
            }
            for(int y=0;y<water;y++)
            {
                int ripple = random.Next(-16,17);
                for(int x=0;x<W;x++)
                {
                    int sx = Mathf.Clamp(x+ripple+random.Next(-3,4),0,W-1);
                    Color c = pixels[(water*2-y)*W+sx];
                    c = Color.Lerp(shade,c,.51f);
                    if (Mathf.Abs(sx-461)<random.Next(14,63) && y%8<2) c=peach;
                    pixels[y*W+x]=c;
                }
            }
            for(int i=0;i<200;i++)
            {
                int k = random.Next(295,H-1)*W+random.Next(0,W-1);
                pixels[k]=pixels[k+1]=Color.white;
            }
            return Texture(W,H,pixels,"Dusk 32:9");
        }
    }
}
