using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// WO-044：角色外观可调项（皮肤 / 头发 / 白布 / 眼睛高光 / 描边）。全部静态字段，方便 A/B。
    /// SceneFactory.BuildCharacter 调 Apply；描边宽度/颜色由 SceneFactory.AddOutline 按 Outline() 取。
    /// </summary>
    public static class CharacterLook
    {
        // ---------- 皮肤（Custom/ToonVC）----------
        public static Color SkinTint = new Color(1.08f, 0.93f, 0.84f);          // 贴图 × tint → 亮部 ≈ #F1D8C8
        public static Color SkinShade = new Color(0.467f, 0.381f, 0.428f);       // 暖灰紫，略降饱和度
        public static float SkinShadeStrength = 0.33f;
        public static float SkinSoft = 0.32f;                                     // 明暗交界更柔
        public static float SkinLightGain = 1.6f, SkinAmbientGain = 1.25f;
        // 腮红：写进脸部顶点色（ToonVC 乘顶点色）——跟着脸走、不怕侧脸穿帮
        public static Color BlushColor = new Color(1.00f, 0.70f, 0.72f);
        public static float BlushStrength = 0.32f;
        public static float BlushDown = 0.32f, BlushOut = 0.12f, BlushSigma = 0.24f;   // 单位：瞳距

        // ---------- 头发（MToon）----------
        public static Color HairShade = new Color(0.56f, 0.61f, 0.84f);           // × 发色贴图（不再是一块平涂灰紫）
        public static float HairToony = 0.61f;
        public static Color HairFlatColor = new Color(0.22f, 0.44f, 0.92f);      // 无贴图的发件（呆毛）用发色，不再是白色

        public static float HairRim = 0.34f, HairRimPower = 3.1f;                 // 宽而淡的柔光带，代替硬边高光

        // ---------- 布料 / 其它 MToon ----------
        public static Color ClothTint = new Color(0.910f, 0.894f, 0.863f);        // 纯白 → #E8E4DC
        public static Color ClothShade = new Color(0.68f, 0.72f, 0.86f);       // #8A8FA8 冷灰
        public static float ClothToony = 0.54f;
        public static float ClothRim = 0.23f, ClothRimPower = 3.4f;

        // ---------- 描边 ----------
        public static bool DoubleSided = true;                                    // 单面布片/发片背面不再被描边外壳填成深色块
        public static bool HideMmdEdges = true;                                   // 模型自带 MMD 外壳（白/黑双层）关掉，统一用 ToonOutline
        public static float HairOutlinePx = 0.92f;
        public static float ClothOutlinePx = 1.1f;
        public static float SkinOutlinePx = 1.4f;
        public static Color HairOutline = new Color(0.043f, 0.055f, 0.094f);      // #0B0E18
        public static Color ClothOutline = new Color(0.105f, 0.120f, 0.215f);     // #1B1F37 比头发淡
        public static Color SkinOutline = new Color(0.290f, 0.200f, 0.230f);      // #4A333B 暖褐
        public static float HairZBias = 0.02f, ClothZBias = 0.010f, SkinZBias = 0.012f;

        // ---------- 眼睛高光 ----------
        public static bool EyeHighlight = true;
        public static float HighlightSize = 0.30f;                                // × 虹膜半径
        public static Vector2 HighlightOffset = new Vector2(-0.30f, 0.38f);      // 虹膜半径单位（右, 上），从角色视角
        public static float HighlightSmallSize = 0.13f;
        public static Vector2 HighlightSmallOffset = new Vector2(0.34f, -0.30f);
        public static float IrisRimAlpha = 0.45f;                                 // 虹膜外圈加深
        public static Color IrisRimColor = new Color(0.04f, 0.06f, 0.20f);

        // WO-066：Built-in 赛璐璐试用。true 时皮肤/头发/布料换成 WhaleFocus/ToonLitBuiltin；
        // 眼睛、睫毛、眉毛、嘴、透明件保持现有 MToon。描边仍由 SceneFactory 的 ToonOutline 画（壳宽置 0，避免双线）。
        public static bool UseToonLit = false;   // 试用不如 ToonVC：脸部脏阴影、发/布硬切。开：皮肤/发/布换 ToonLit
        public const string ToonLitName = "WhaleFocus/ToonLitBuiltin";

        public enum Kind { Skin, Hair, Cloth, Eye, Edge }

        public static bool IsMmdEdge(Material m) => m != null && m.name.StartsWith("mmd_edge");

        public static Kind Classify(Renderer r, Material m)
        {
            if (m == null) return Kind.Cloth;
            if (IsMmdEdge(m) || r.name.Contains("MMD outline")) return Kind.Edge;
            if (m.shader != null && m.shader.name == "Custom/ToonVC") return Kind.Skin;
            var n = (m.name + "|" + r.name).ToLowerInvariant();
            if (n.Contains("iris") || n.Contains("eyewhite") || n.Contains("pupil")) return Kind.Eye;
            if (n.Contains("hair") || n.Contains("ahoge")) return Kind.Hair;
            if (n.Contains("skin") || n.Contains("face")) return Kind.Skin;   // WO-066：换成 ToonLit 后仍认皮肤，描边颜色不错位
            return Kind.Cloth;
        }

        public static void Outline(Kind k, out float px, out Color col, out float zbias)
        {
            switch (k)
            {
                case Kind.Hair: px = HairOutlinePx; col = HairOutline; zbias = HairZBias; break;
                case Kind.Skin: px = SkinOutlinePx; col = SkinOutline; zbias = SkinZBias; break;
                default: px = ClothOutlinePx; col = ClothOutline; zbias = ClothZBias; break;
            }
        }

        // 眼睛 / 睫毛 / 眉毛 / 嘴 / 透明件不换。Head_Skin 名字里带 mouth，不能按 mouth 一刀切。
        static bool CanToon(Kind k, Renderer r, Material m)
        {
            if (k != Kind.Skin && k != Kind.Hair && k != Kind.Cloth) return false;
            if (m.renderQueue >= 3000) return false;
            if (m.HasProperty("_BlendMode") && m.GetFloat("_BlendMode") >= 2f) return false;
            var n = (m.name + "|" + r.name).ToLowerInvariant();
            if (n.Contains("lash") || n.Contains("eyelash") || n.Contains("iris") || n.Contains("eyewhite")
                || n.Contains("pupil") || n.Contains("brow")) return false;
            if (n.Contains("mouth") && !n.Contains("skin")) return false;
            return true;
        }

        static Material MakeToon(Material src, Kind k)
        {
            var sh = Shader.Find(ToonLitName);
            if (sh == null) { Debug.LogWarning("TOONLIT: shader missing"); return null; }
            var m = new Material(sh) { name = src.name };
            if (src.HasProperty("_MainTex") && src.mainTexture != null)
            {
                m.SetTexture("_MainTex", src.mainTexture);
                m.SetTextureScale("_MainTex", src.mainTextureScale);
                m.SetTextureOffset("_MainTex", src.mainTextureOffset);
            }
            bool hair = k == Kind.Hair, skin = k == Kind.Skin;
            Color baseCol = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            if (skin) baseCol = SkinTint;
            else if (hair && src.mainTexture == null) baseCol = HairFlatColor;
            else if (!hair && baseCol.maxColorComponent > 0.99f) baseCol = ClothTint;
            m.SetColor("_Color", baseCol);
            m.SetFloat("_OutlineWidth", 0f);   // SceneFactory 已按 1.25/1.5/1.4px 加外壳
            m.SetFloat("_CullMode", 2f);
            m.SetFloat("_AmbientStrength", 0.35f);
            m.SetFloat("_AddGain", 1f);
            if (skin)
            {
                m.SetColor("_ShadowColor", Color.Lerp(Color.white, SkinShade, SkinShadeStrength * 2f));
                m.SetFloat("_ShadowThreshold", 0f);
                m.SetFloat("_BandSoftness", 0.05f);
                m.SetColor("_SpecularColor", new Color(0.22f, 0.16f, 0.14f, 1f));
                m.SetFloat("_Glossiness", 72f);
                m.SetColor("_RimColor", new Color(1f, 0.82f, 0.74f, 1f) * 0.12f);
                m.SetFloat("_RimPower", 2.4f);
                m.SetFloat("_RimAmount", 0.8f);
                m.SetFloat("_LightGain", 1.6f);
            }
            else if (hair)
            {
                m.SetColor("_ShadowColor", HairShade);
                m.SetFloat("_ShadowThreshold", 0.02f);
                m.SetFloat("_BandSoftness", 0.03f);
                m.SetColor("_SpecularColor", new Color(0.72f, 0.86f, 1f, 1f));
                m.SetFloat("_Glossiness", 52f);
                m.SetColor("_RimColor", Color.white * HairRim);
                m.SetFloat("_RimPower", HairRimPower);
                m.SetFloat("_RimAmount", 0.55f);
                m.SetFloat("_LightGain", 1.15f);
            }
            else
            {
                m.SetColor("_ShadowColor", ClothShade);
                m.SetFloat("_ShadowThreshold", 0f);
                m.SetFloat("_BandSoftness", 0.035f);
                m.SetColor("_SpecularColor", new Color(0.42f, 0.46f, 0.55f, 1f));
                m.SetFloat("_Glossiness", 40f);
                m.SetColor("_RimColor", Color.white * ClothRim);
                m.SetFloat("_RimPower", ClothRimPower);
                m.SetFloat("_RimAmount", 0.62f);
                m.SetFloat("_LightGain", 1.05f);
            }
            return m;
        }

        /// <summary>按子材质逐个写 MPB（Body 一个渲染器里 13 个子材质：皮肤/布料/嘴混在一起）。</summary>
        public static void Apply(GameObject inst, Material hidden)
        {
            var mpb = new MaterialPropertyBlock();
            var twoSided = new Dictionary<Material, Material>();
            var toonOf = new Dictionary<Material, Material>();
            int toonCount = 0;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.EndsWith("_Outline")) continue;
                if (HideMmdEdges && r.name.Contains("MMD outline")) { r.enabled = false; continue; }
                // 烘焙包围盒是站姿的（比坐姿高 ~0.29m）：挂机机位下头饰/呆毛/发结被视锥剔除，只剩描边外壳 → 看起来是"黑色蕾丝"
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                var mats = r.sharedMaterials;
                bool swapped = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    var k = Classify(r, m);
                    if (k == Kind.Edge) { if (HideMmdEdges && hidden != null) { mats[i] = hidden; swapped = true; } continue; }
                    if (k == Kind.Eye) continue;
                    if (UseToonLit && CanToon(k, r, m))
                    {
                        if (!toonOf.TryGetValue(m, out var tm)) toonOf[m] = tm = MakeToon(m, k);
                        if (tm != null) { mats[i] = m = tm; swapped = true; toonCount++; }
                    }
                    if (DoubleSided && k != Kind.Skin && m.HasProperty("_CullMode") && m.GetFloat("_CullMode") != 0f)
                    {
                        if (!twoSided.TryGetValue(m, out var m2))
                        {
                            m2 = new Material(m) { name = m.name };
                            m2.SetFloat("_CullMode", 0f);
                            twoSided[m] = m2;
                        }
                        mats[i] = m = m2; swapped = true;
                    }
                    mpb.Clear();
                    r.GetPropertyBlock(mpb, i);
                    if (k == Kind.Skin)
                    {
                        mpb.SetColor("_ShadeColor", SkinShade);
                        mpb.SetFloat("_ShadeStrength", SkinShadeStrength);
                        mpb.SetFloat("_Soft", SkinSoft);
                        mpb.SetFloat("_LightGain", SkinLightGain);
                        // Reduce the abrupt split across the nose from the side lights.
                        bool face = m.name.ToLowerInvariant().Contains("head");
                        mpb.SetFloat("_AmbientGain", face ? SkinAmbientGain * 1.50f : SkinAmbientGain);
                        mpb.SetFloat("_AddGain", face ? 0.96f : 1f);
                        mpb.SetColor("_Color", SkinTint);
                    }
                    else if (m.HasProperty("_RimColor"))
                    {
                        bool hair = k == Kind.Hair;
                        var tex = m.HasProperty("_MainTex") ? m.mainTexture : null;
                        if (tex != null) mpb.SetTexture("_ShadeTexture", tex);   // 暗部保留贴图细节
                        mpb.SetColor("_ShadeColor", hair ? HairShade : ClothShade);
                        mpb.SetFloat("_ShadeToony", hair ? HairToony : ClothToony);
                        if (!hair && m.GetColor("_Color").maxColorComponent > 0.99f) mpb.SetColor("_Color", ClothTint);
                        if (hair && tex == null) mpb.SetColor("_Color", HairFlatColor);
                        mpb.SetColor("_RimColor", hair ? new Color(0.34f, 0.72f, 1f) * HairRim : Color.white * ClothRim);
                        mpb.SetFloat("_RimFresnelPower", hair ? HairRimPower : ClothRimPower);
                        mpb.SetFloat("_RimLightingMix", hair ? 0.78f : 1f);
                        FinishMaterial(r.name, m.name, mpb, tex, hair);
                    }
                    r.SetPropertyBlock(mpb, i);
                }
                if (swapped) r.sharedMaterials = mats;
            }
            if (UseToonLit) Debug.Log("TOONLIT on count=" + toonCount + " found=" + (Shader.Find(ToonLitName) != null));
            FinishFace(inst);
            if (EyeHighlight) AddEyeHighlights(inst);
        }

        static Texture2D brass, silk;
        // MToon samples the sphere map with the view-space normal. A narrow
        // highlight suits the metal, a wide broken band follows the hair.
        static Texture2D Reflection(bool metal)
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int j = 0; j < size; ++j)
                for (int i = 0; i < size; ++i)
                {
                    float x = (i + 0.5f) * (2f / size) - 1f;
                    float y = (j + 0.5f) * (2f / size) - 1f;
                    float r2 = x * x + y * y;
                    if (metal)
                    {
                        float d = y + .29f*x - .25f;
                        float band = Mathf.Exp(-32f*d*d);
                        float glint = Mathf.Exp(-52f * ((x + 0.30f) * (x + 0.30f) + (y - 0.34f) * (y - 0.34f)));
                        pixels[j * size + i] = new Color(1f, 0.78f, 0.42f) *
                            (band * 0.52f + glint * 0.63f + Mathf.SmoothStep(0f, 0.24f, r2));
                    }
                    else
                    {
                        var silkLight = StudyLight.Hair(x,y);
                        pixels[j * size + i] = new Color(silkLight.r,silkLight.g,silkLight.b);
                    }
                }
            var map = new Texture2D(size, size, TextureFormat.RGB24, true)
                { name = metal ? "Brass reflection" : "Hair sheen", wrapMode = TextureWrapMode.Clamp };
            map.SetPixels32(pixels);
            map.Apply(true, true);
            return map;
        }

        // The baked MToon materials share a white base tint. Preserve the
        // original albedo on the bounce term, particularly on navy panels.
        static void FinishMaterial(string part, string name, MaterialPropertyBlock block, Texture tex, bool hair)
        {
            bool gold = name.StartsWith("Solid_Gold");
            bool cotton = name.StartsWith("CuffHand") || part == "Teacher_Headdress" ||
                          part == "Teacher_EarFins" || part == "Teacher_HeadBows";
            bool fabric = name.StartsWith("Tripo_torso") || name.StartsWith("Tripo_sleeves") ||
                          part == "Skirt_Vellum" || part.StartsWith("SkirtBow");
            if (gold)
            {
                if (!brass) brass = Reflection(true);
                block.SetTexture("_SphereAdd", brass);
                block.SetColor("_Color", new Color(1f, 0.74f, 0.36f));
                block.SetColor("_ShadeColor", new Color(0.68f, 0.36f, 0.12f));
                block.SetColor("_EmissionColor", new Color(0.18f, 0.084f, 0.018f));
                block.SetColor("_RimColor", new Color(1f, 0.83f, 0.44f));
                block.SetFloat("_RimLightingMix", 0.28f);
                block.SetFloat("_RimFresnelPower", 2.1f);
                return;
            }
            if (!hair && !fabric && !cotton && !name.StartsWith("Solid_NavyButton")) return;

            Color tint = hair ? new Color(1.07f, .88f, .91f) : new Color(1.04f, 1.025f, 1.02f);
            if (name.StartsWith("Solid_NavyButton")) tint = new Color(0.15f, 0.22f, 0.42f);
            if (hair)
            {
                if (!silk) silk = Reflection(false);
                block.SetTexture("_SphereAdd", silk);
                if (tex == null) tint = HairFlatColor;
            }
            block.SetColor("_Color", tint);
            block.SetTexture("_EmissionMap", tex != null ? tex : Texture2D.whiteTexture);
            Color fill = hair ? new Color(0.066f, 0.061f, 0.126f) : new Color(0.105f, 0.108f, 0.14f);
            block.SetColor("_EmissionColor", tint * fill);
            if (fabric || cotton)
            {
                block.SetColor("_RimColor", new Color(0.54f, 0.59f, 0.80f));
                block.SetFloat("_RimLightingMix", 0.53f);
            }
        }

        /// <summary>脸部坐标系（世界）：从眼骨/头骨推，不用根节点朝向（绑定姿势和根朝向差 90°，坐姿动画才转正）。</summary>
        static bool FaceFrame(GameObject inst, out Transform eyeL, out Transform eyeR, out Vector3 right, out Vector3 up, out Vector3 fwd, out float ipd)
        {
            var bones = inst.GetComponentsInChildren<Transform>(true);
            eyeL = bones.FirstOrDefault(t => t.name.EndsWith("LeftEye"));
            eyeR = bones.FirstOrDefault(t => t.name.EndsWith("RightEye"));
            var head = bones.FirstOrDefault(t => t.name.EndsWith("Head"));
            right = up = fwd = Vector3.zero; ipd = 0f;
            if (eyeL == null || eyeR == null || head == null) return false;
            right = eyeR.position - eyeL.position; ipd = right.magnitude;
            if (ipd < 1e-5f) return false;
            right /= ipd;
            up = Vector3.ProjectOnPlane(Vector3.up, right).normalized;
            fwd = Vector3.Cross(right, up);
            if (Vector3.Dot((eyeL.position + eyeR.position) * 0.5f - head.position, fwd) < 0f) fwd = -fwd;
            return true;
        }

        // ---------------- 腮红 ----------------

        static float CheekBoneBlend(Vector3 d, Vector3 right, Vector3 up, float ipd)
        {
            float x = Vector3.Dot(d, right) / (BlushSigma * ipd);
            float y = Vector3.Dot(d, up) / (BlushSigma * ipd * 0.55f);
            float radius = Mathf.Sqrt(x * x + y * y);
            // 柔和的椭圆羽化，仅覆盖颧骨，不让高斯尾部延伸到鼻子/下颊。
            return Mathf.Exp(-0.5f * radius * radius)
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 2f, radius)));
        }

        static void FinishFace(GameObject inst)
        {
            if (!FaceFrame(inst, out var eyeL, out var eyeR, out var right, out var up, out var fwd, out var ipd)) return;
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null || !smr.sharedMesh.isReadable || smr.name.EndsWith("_Outline")) continue;
                var mats = smr.sharedMaterials;
                var skinSubs = new List<int>();
                for (int i = 0; i < mats.Length && i < smr.sharedMesh.subMeshCount; i++)
                    if (mats[i] != null && mats[i].shader != null && mats[i].name.ToLowerInvariant().Contains("head")
                        && (mats[i].shader.name == "Custom/ToonVC" || mats[i].shader.name == ToonLitName)) skinSubs.Add(i);
                if (skinSubs.Count == 0) continue;

                var mesh = Object.Instantiate(smr.sharedMesh);
                mesh.name = smr.sharedMesh.name + "_blush";
                var baked = new Mesh();
                smr.BakeMesh(baked, false); // localToWorldMatrix supplies the scale once.
                var pos = baked.vertices;
                Kill(baked);
                var cols = mesh.colors32;
                if (cols.Length != pos.Length) { cols = new Color32[pos.Length]; for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(255, 255, 255, 255); }

                // 脸部坐标系（世界）：right = 左眼→右眼，up = 世界上方正交化，fwd = 角色朝向
                var l2w = smr.transform.localToWorldMatrix;
                Vector3 pl = eyeL.position, pr = eyeR.position;
                Vector3 c = (pl + pr) * 0.5f;
                Vector3 cheekL = pl - up * (BlushDown * ipd) - right * (BlushOut * ipd);
                Vector3 cheekR = pr - up * (BlushDown * ipd) + right * (BlushOut * ipd);

                // Blend the central nose/cheek normals toward a smooth oval. The
                // original nose seam otherwise splits the face under side lighting.
                // Work on the instance only, in the head bone's bind space.
                var normals = mesh.normals;
                var weights = mesh.boneWeights;
                var joints = smr.bones;
                int head = System.Array.FindIndex(joints, b => b && b.name.EndsWith("Head"));
                bool smooth = head >= 0 && normals.Length == pos.Length && weights.Length == pos.Length;
                var toBind = smooth ? (joints[head].localToWorldMatrix * mesh.bindposes[head]).transpose
                                    : Matrix4x4.identity;
                var seen = new HashSet<int>();
                foreach (var sub in skinSubs)
                    foreach (var vi in mesh.GetTriangles(sub))
                    {
                        if (!seen.Add(vi)) continue;
                        var w = l2w.MultiplyPoint3x4(pos[vi]);
                        if (Vector3.Dot(w - c, fwd) < -0.6f * ipd) continue;   // 只要脸前面
                        if (smooth && weights[vi].boneIndex0 == head && weights[vi].weight0 > 0.95f)
                        {
                            float x = Vector3.Dot(w - c, right) / ipd;
                            float y = Vector3.Dot(w - c, up) / ipd;
                            float edge = Mathf.Sqrt(x * x + 0.42f * (y + 0.32f) * (y + 0.32f));
                            float mask = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.44f, 1.08f, edge));
                            var oval = toBind.MultiplyVector(fwd + right * (x * 0.53f) + up * (y * 0.37f)).normalized;
                            if (mask > 0f)
                                normals[vi] = Vector3.Lerp(normals[vi], oval, mask).normalized;
                        }
                        if (smooth && weights[vi].boneIndex0 != head) continue;
                        float wt = Mathf.Max(CheekBoneBlend(w - cheekL, right, up, ipd),
                                             CheekBoneBlend(w - cheekR, right, up, ipd));
                        float lateral = Mathf.Abs(Vector3.Dot(w - c, right)) / ipd;
                        wt *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.42f, lateral));
                        var shade = StudyLight.Face(lateral, Vector3.Dot(w-c,up)/ipd,
                                                    Vector3.Dot(w-c,fwd)/ipd);
                        var tint = Color.Lerp(Color.white, BlushColor, wt * BlushStrength)
                            * new Color(shade.r,shade.g,shade.b);
                        Color cc = cols[vi];
                        cols[vi] = new Color(cc.r * tint.r, cc.g * tint.g, cc.b * tint.b, cc.a);
                    }
                if (smooth) mesh.normals = normals;
                mesh.colors32 = cols;
                smr.sharedMesh = mesh;
            }
        }

        // ---------------- 眼睛高光 ----------------

        static void Kill(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        static Material highlightMat;

        static void AddEyeHighlights(GameObject inst)
        {
            if (!FaceFrame(inst, out var eyeL, out var eyeR, out var right, out var up, out var fwd, out _)) return;
            var eyes = new[] { eyeL, eyeR };
            if (highlightMat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh == null) return;
                highlightMat = new Material(sh) { name = "EyeHighlight", renderQueue = 2480 };
            }
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var n = smr.name.ToLowerInvariant();
                if (!n.Contains("iris") || smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, false); // localToWorldMatrix supplies the scale once.
                var l2w = smr.transform.localToWorldMatrix;
                var pts = baked.vertices.Select(v => l2w.MultiplyPoint3x4(v)).ToArray();
                Kill(baked);
                if (pts.Length == 0) continue;

                // 只取朝前的那层（虹膜可能是半球壳）
                float maxF = pts.Max(p => Vector3.Dot(p, fwd));
                float minR = pts.Min(p => Vector3.Dot(p, right)), maxR = pts.Max(p => Vector3.Dot(p, right));
                float minU = pts.Min(p => Vector3.Dot(p, up)), maxU = pts.Max(p => Vector3.Dot(p, up));
                float radius = 0.25f * ((maxR - minR) + (maxU - minU));
                var front = pts.Where(p => Vector3.Dot(p, fwd) > maxF - radius * 0.6f).ToArray();
                var center = front.Aggregate(Vector3.zero, (a, p) => a + p) / front.Length;
                center += fwd * (maxF - Vector3.Dot(center, fwd));   // 推到最前表面

                var parent = eyes.Where(e => e != null).OrderBy(e => (e.position - center).sqrMagnitude).First();
                var go = new GameObject(smr.name + "_Highlight") { layer = smr.gameObject.layer };
                go.transform.SetParent(parent, true);
                go.transform.position = center + fwd * (radius * 0.04f);
                go.transform.rotation = Quaternion.LookRotation(-fwd, up);   // 网格 +z 朝后 → 正面朝外
                var mesh = BuildHighlightMesh(radius);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = highlightMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        /// <summary>局部 xy 平面（x = 画面右，y = 上，从外面看）：虹膜外圈加深环 + 一大一小两颗白高光（边缘羽化）。</summary>
        static Mesh BuildHighlightMesh(float r)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            void Disc(Vector2 o, float rad, Color col, float feather)
            {
                const int seg = 24;
                int c0 = v.Count;
                v.Add(new Vector3(o.x, o.y, 0f)); c.Add(col);
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    v.Add(new Vector3(o.x, o.y, 0f) + d * rad * (1f - feather)); c.Add(col);
                    v.Add(new Vector3(o.x, o.y, 0f) + d * rad); c.Add(new Color(col.r, col.g, col.b, 0f));
                }
                for (int i = 0; i < seg; i++)
                {
                    int a0 = c0 + 1 + i * 2, a1 = c0 + 1 + ((i + 1) % seg) * 2;
                    t.AddRange(new[] { c0, a0, a1 });
                    t.AddRange(new[] { a0, a0 + 1, a1 + 1 }); t.AddRange(new[] { a0, a1 + 1, a1 });
                }
            }
            void Ring(float r0, float r1, Color col)
            {
                const int seg = 32;
                int c0 = v.Count;
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    v.Add(d * r0); c.Add(new Color(col.r, col.g, col.b, 0f));
                    v.Add(d * r1); c.Add(col);
                }
                for (int i = 0; i < seg; i++)
                {
                    int a0 = c0 + i * 2, a1 = c0 + ((i + 1) % seg) * 2;
                    t.AddRange(new[] { a0, a0 + 1, a1 + 1 }); t.AddRange(new[] { a0, a1 + 1, a1 });
                }
            }
            if (IrisRimAlpha > 0f) Ring(r * 0.62f, r * 0.98f, new Color(IrisRimColor.r, IrisRimColor.g, IrisRimColor.b, IrisRimAlpha));
            Disc(HighlightOffset * r, HighlightSize * r, Color.white, 0.35f);
            Disc(HighlightSmallOffset * r, HighlightSmallSize * r, new Color(1f, 1f, 1f, 0.85f), 0.4f);
            var m = new Mesh { name = "EyeHighlight" };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
