using System;
using UnityEngine;
using UnityEngine.UI;

namespace WhaleFocus.Ai
{
    /// <summary>
    /// 跟随当前角色头骨，在聊天画布上定位。独立预览保留世界空间显示。
    /// Show 替换内容并重计时；8s 无更新后 0.4s 淡出。
    /// </summary>
    [DefaultExecutionOrder(10020)]
    public class SpeechBubble : MonoBehaviour
    {
        public const float HeadOffset = 0.16f;
        public const float FadeAfter = 8f;
        public const float FadeTime = 0.4f;
        const float BubbleScale = 0.85f;
        const float WorldScale = 0.00145f * BubbleScale;
        const float MaxTextW = 220f;
        const int FontSize = 16;
        const int MaxLines = 3;
        // 参考画布 1600×900（屏幕 y 自下而上）。右列 HUD 卡栈 x>1180 不许压住；顶边留 40px；左右不出画布。
        const float RefW = 1600f, RefH = 900f;
        const float SafeLeft = 8f, SafeRight = 1180f, SafeTop = 40f, SafeBottom = 8f;

        Transform head;
        RectTransform hud;
        Camera roomCamera;
        public static Transform HeadOf(Transform actor)
        {
            if(!actor)return null;
            foreach(var bone in actor.GetComponentsInChildren<Transform>(true))
                if(bone.name=="mixamorig:Head" || bone.name=="Head")return bone;
            return null;
        }
        CanvasGroup group;
        Text label;
        Image panel;
        Image tail;
        RectTransform panelRt;
        Vector3 jitter;
        float lastShow = -999f;
        bool showing;
        static Sprite s_round;
        static Font s_font;
        static Material s_mat;

        public bool IsShowing { get { return showing && group != null && group.alpha > 0.5f; } }
        public static event Action HiddenAfterShow;

        public static SpeechBubble Create(RectTransform hud=null,Camera roomCamera=null)
        {
            var go = new GameObject("SpeechBubble", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(8f, 8f);
            rt.localScale = Vector3.one * WorldScale;

            if(hud){
                rt.SetParent(hud,false);
                rt.anchorMin=rt.anchorMax=Vector2.zero;
                rt.localScale=Vector3.one;
            }else{
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 80;
            }
            go.AddComponent<CanvasGroup>();

            var sb = go.AddComponent<SpeechBubble>();
            sb.hud=hud;sb.roomCamera=roomCamera;
            sb.Build(rt);
            go.SetActive(false);
            return sb;
        }

        public void AttachTo(Transform h) { head = h; }

        public void Show(string text)
        {
            if (!head || !head.gameObject.activeInHierarchy) head = FindHead();
            int hash = (text ?? "").GetHashCode();
            jitter = new Vector3(((hash & 7) - 3) * 0.012f, 0.02f, (((hash >> 3) & 7) - 3) * 0.010f);

            label.text = SpeechPlacement.Recent(WrapCjk(text ?? "", MaxTextW, FontSize), MaxLines);
            LayoutSize();
            lastShow = Time.unscaledTime;
            showing = true;
            group.alpha = 1f;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            Follow(hud?roomCamera:Cam());
        }

        public void Hide()
        {
            bool was = showing;
            showing = false;
            if (group != null) group.alpha = 0f;
            if (gameObject.activeSelf) gameObject.SetActive(false);
            if (was) HiddenAfterShow?.Invoke();
        }

        public static Transform FindHead()
        {
            var app=UnityEngine.Object.FindAnyObjectByType<WhaleFocusApp>();
            if(app && app.characterRoot)return HeadOf(app.characterRoot);
            var cast=UnityEngine.Object.FindAnyObjectByType<CastModel>();
            if(cast)return HeadOf(cast.transform);
            var animators = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < animators.Length; i++)
            {
                var bones = animators[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < bones.Length; j++)
                    if (bones[j].name.EndsWith("Head")) return bones[j];
            }
            return null;
        }

        void OnEnable() { if(!hud)Camera.onPreRender += OnCamPre; }
        void OnDisable() { Camera.onPreRender -= OnCamPre; }

        void OnCamPre(Camera cam) { Follow(cam); }

        void LateUpdate()
        {
            Follow(hud?roomCamera:Cam());
            TickFade();
        }

        void TickFade()
        {
            if (!showing || group == null) return;
            float idle = Time.unscaledTime - lastShow;
            float target = idle > FadeAfter ? 0f : 1f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / FadeTime);
            if (target == 0f && group.alpha <= 0.001f)
            {
                showing = false;
                gameObject.SetActive(false);
            }
        }

        void Follow(Camera cam)
        {
            if (!showing || cam == null) return;
            if(!head || !head.gameObject.activeInHierarchy){group.alpha=0;return;}
            if(hud){
                // Project the live bone into the same canvas as the chat input.
                // Hair, room geometry and auxiliary cameras cannot cover it.
                Vector3 v=cam.WorldToViewportPoint(head.position+Vector3.up*HeadOffset);
                var size=hud.rect.size;
                if(v.z<=0 || size.x<2 || size.y<2){group.alpha=0;return;}
                var anchor=SpeechPlacement.Place(size.x,size.y,v.x,v.y,
                    panelRt.sizeDelta.x,panelRt.sizeDelta.y+10);
                ((RectTransform)transform).anchoredPosition=new Vector2(anchor.x,anchor.y);
                tail.rectTransform.anchoredPosition=new Vector2(anchor.tail,8);
                return;
            }
            transform.rotation = cam.transform.rotation;
            transform.localScale = Vector3.one * WorldScale;

            Vector3 desired = head.position + Vector3.up * HeadOffset + jitter;
            Vector3 sp = cam.WorldToScreenPoint(desired);
            if (sp.z < 0.05f || !ScreenOf(cam, out float ox, out float oy, out float rw, out float rh))
            {
                transform.position = desired;
                return;
            }

            float ax = (sp.x - ox) / rw * RefW;
            float ay = (sp.y - oy) / rh * RefH;

            float worldH = 2f * sp.z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float px = WorldScale * RefH / Mathf.Max(0.02f, worldH);
            float bw = panelRt != null ? panelRt.sizeDelta.x : 160f;
            float bh = panelRt != null ? panelRt.anchoredPosition.y + panelRt.sizeDelta.y : 46f;
            float half = bw * px * 0.5f;
            float top = bh * px;

            // 先保左边，再让右列 HUD（x>1180）优先；竖直方向顶边 40px 优先。
            if (ax - half < SafeLeft) ax = SafeLeft + half;
            if (ax + half > SafeRight) ax = SafeRight - half;
            if (ay < SafeBottom) ay = SafeBottom;
            if (ay + top > RefH - SafeTop) ay = RefH - SafeTop - top;

            var back = new Vector3(ox + ax / RefW * rw, oy + ay / RefH * rh, sp.z);
            transform.position = cam.ScreenToWorldPoint(back);
            AimTail(cam, ox, rw, ax, px, bw);
        }

        /// <summary>出图时坐标在 RenderTexture 里，不能用屏幕 pixelRect。</summary>
        static bool ScreenOf(Camera cam, out float ox, out float oy, out float rw, out float rh)
        {
            if (cam.targetTexture != null)
            {
                ox = oy = 0f;
                rw = cam.targetTexture.width;
                rh = cam.targetTexture.height;
            }
            else
            {
                ox = cam.pixelRect.x;
                oy = cam.pixelRect.y;
                rw = cam.pixelWidth;
                rh = cam.pixelHeight;
            }
            return rw >= 2f && rh >= 2f;
        }

        /// <summary>尾巴仍指向 Head 的屏幕位置，但不出面板、也不伸进 HUD。</summary>
        void AimTail(Camera cam, float ox, float rw, float ax, float px, float bw)
        {
            if (tail == null || px < 0.01f) return;
            float want = 0f;
            Vector3 hp = cam.WorldToScreenPoint(head.position);
            if (hp.z >= 0.05f)
            {
                float hx = (hp.x - ox) / rw * RefW;
                want = (hx - ax) / px;
                float half = Mathf.Max(0f, bw * 0.5f - 10f);
                float limL = (SafeLeft - ax) / px;
                float limR = (SafeRight - ax) / px;
                want = Mathf.Clamp(want, Mathf.Max(-half, limL), Mathf.Min(half, limR));
            }
            var tr = tail.rectTransform;
            tr.anchoredPosition = new Vector2(want, 8f);
            float tilt = Mathf.Clamp(Mathf.Atan2(want, 24f) * Mathf.Rad2Deg, -32f, 32f);
            tr.localRotation = Quaternion.Euler(0f, 0f, 45f - tilt);
        }

        static Camera Cam()
        {
            if (Camera.current != null) return Camera.current;
            return UnityEngine.Object.FindFirstObjectByType<Camera>();
        }

        void Build(RectTransform root)
        {
            group = GetComponent<CanvasGroup>();
            var mat = hud?null:NoZ();

            panelRt = MakeRect("Panel", root);
            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0f);
            panelRt.pivot = new Vector2(0.5f, 0f);
            panelRt.anchoredPosition = new Vector2(0f, 10f);
            panel = panelRt.gameObject.AddComponent<Image>();
            panel.sprite = RoundSprite();
            panel.type = Image.Type.Sliced;
            panel.color = new Color(UiTheme.Panel.r * 0.55f, UiTheme.Panel.g * 0.55f, UiTheme.Panel.b * 0.55f, 0.92f);
            panel.raycastTarget = false;
            if (mat != null) panel.material = mat;
            var outline = panelRt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.28f);
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;

            var tailRt = MakeRect("Tail", root);
            tailRt.anchorMin = tailRt.anchorMax = new Vector2(0.5f, 0f);
            tailRt.pivot = new Vector2(0.5f, 0.5f);
            tailRt.anchoredPosition = new Vector2(0f, 8f);
            tailRt.sizeDelta = new Vector2(12f, 12f);
            tailRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail = tailRt.gameObject.AddComponent<Image>();
            tail.color = panel.color;
            tail.raycastTarget = false;
            if (mat != null) tail.material = mat;

            label = MakeRect("Text", panelRt).gameObject.AddComponent<Text>();
            label.supportRichText=false;
            label.font = UiFont();
            label.fontSize = FontSize;
            label.color = UiTheme.Ink;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.lineSpacing = 1.12f;
            if (mat != null && label.font != null && label.font.material != null)
            {
                var fm = new Material(mat) { name = "UiNoZFont" };
                fm.mainTexture = label.font.material.mainTexture;
                label.material = fm;
            }
            var lr = label.rectTransform;
            lr.anchorMin = lr.anchorMax = new Vector2(0f, 1f);
            lr.pivot = new Vector2(0f, 1f);
        }

        void LayoutSize()
        {
            const float padL = 14f, padR = 14f, padT = 10f, padB = 10f;
            var lr = label.rectTransform;
            lr.sizeDelta = new Vector2(MaxTextW, 20f);
            float tw = Mathf.Min(label.preferredWidth + 1f, MaxTextW);
            float th = Mathf.Ceil(label.preferredHeight);
            float w = Mathf.Clamp(tw + padL + padR, 80f, MaxTextW + padL + padR);
            float h = Mathf.Max(th + padT + padB, 36f);
            panelRt.sizeDelta = new Vector2(w, h);
            lr.sizeDelta = new Vector2(w - padL - padR, h - padT - padB);
            lr.anchoredPosition = new Vector2(padL, -padT);
        }

        static string WrapCjk(string text, float maxWidth, int fontSize)
        {
            if (string.IsNullOrEmpty(text)) return "";
            float perChar = Mathf.Max(1f, fontSize);
            int maxChars = Mathf.Max(4, Mathf.FloorToInt(maxWidth / perChar));
            var sb = new System.Text.StringBuilder(text.Length + 8);
            foreach (var para in text.Split('\n'))
            {
                int start = 0;
                int remain = para.Length;
                while (remain > maxChars)
                {
                    int from = Mathf.FloorToInt(maxChars * 0.6f);
                    int cut = -1;
                    for (int i = maxChars - 1; i >= from; i--)
                    {
                        char c = para[start + i];
                        if ("，。？！；：、,.?!".IndexOf(c) >= 0) { cut = i + 1; break; }
                    }
                    if (cut < 0) cut = maxChars;
                    if (remain - cut == 1 && cut > 1) cut -= 1;
                    if(cut>1 && char.IsHighSurrogate(para[start+cut-1]))cut--;
                    sb.Append(para, start, cut).Append('\n');
                    start += cut;
                    remain -= cut;
                }
                sb.Append(para, start, remain).Append('\n');
            }
            if (sb.Length > 0) sb.Length--;
            return sb.ToString();
        }

        static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        static Font UiFont()
        {
            if (s_font != null) return s_font;
            s_font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 48);
            if (s_font == null) s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return s_font;
        }

        static Material NoZ()
        {
            if (s_mat != null) return s_mat;
            var sh = Shader.Find("WhaleFocus/UiNoZ");
            if (sh == null) return null;
            s_mat = new Material(sh) { name = "UiNoZ" };
            return s_mat;
        }

        static Sprite RoundSprite()
        {
            if (s_round != null) return s_round;
            const int S = 40, R = 10;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            float half = S * 0.5f - R;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - S * 0.5f) - half;
                    float qy = Mathf.Abs(y + 0.5f - S * 0.5f) - half;
                    float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - R;
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            s_round = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                    new Vector4(12, 12, 12, 12));
            return s_round;
        }
    }
}
