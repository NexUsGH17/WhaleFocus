using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhaleFocus;

/// <summary>
/// 主出图脚本：挂机 / 专注两张图，HUD 数字全部来自真实状态机。
/// batchmode: -executeMethod Layout.Run
/// </summary>
public static class Layout
{
    public const string PreviewDir = "D:/AI/DSHWS/WhaleFocus/docs/preview";
    const int W = 1600, H = 900;

    public static void Run()
    {
        Render(new SceneFactory.Config(), PreviewDir);
    }

    public static void Render(SceneFactory.Config cfg, string outputDirectory)
    {
        string PreviewDir = outputDirectory;
        Directory.CreateDirectory(PreviewDir);
        var prefab = EnsurePrefab();
        if (prefab == null) return;
        GenerateWindowNight.Run();   // WO-025：窗外夜景贴图（确定性，每次重写保证与代码一致）

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        cfg.characterPrefab = prefab;
        cfg.width = W;
        cfg.height = H;
        cfg.store = new PomodoroStore(Path.Combine(PreviewDir, "_state"));
        var b = SceneFactory.Build(cfg);
        var core = b.app.Core;
        var time = b.app.moodLight.TimeProfile;
        Debug.Log($"TIME OF DAY hour={b.app.moodLight.CurrentHour:F2} sun={ColorUtility.ToHtmlStringRGB(time.sunColor)} intensity={time.sunIntensity:F2} euler={time.sunEuler:F1} lamp={time.lampIntensity:F2} screen={time.screenIntensity:F2} fog={time.fogDensity:F3}");

        // 假时钟，让两张图的数字可控
        double now = 0;
        core.Clock = () => now;

        // 1) 挂机：准备开始
        core.phase = Phase.Idle;
        core.completedFocus = 0;
        core.roundIndex = 0;
        SetYaw(b, cfg.idleYaw);
        b.hud.Refresh(true);
        ApplySeated(b);
        var head = b.character.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("Head"));
        if (head != null) Debug.Log($"LAYOUT head={head.position:F3} vp={b.camera.WorldToViewportPoint(head.position):F3}");
        LogFrame(b, "idle");
        LogWindowArea(b);
        CheckDesk(b);
        ShotUtil.Render(b.camera, W, H, Path.Combine(PreviewDir, "L_idle.png"));

        // 2) 专注中 18:42（已跑 6:18）
        core.StartFocus();
        now = 6 * 60 + 18;
        b.app.StepVisual(2f);
        core.completedFocus = 3;
        core.roundIndex = 3;
        b.hud.Refresh(true);
        b.chat.ApplyState();
        ApplySeated(b);
        var camT = b.camera.transform;
        var camPos = camT.position;
        var camRot = camT.rotation;
        var camFov = b.camera.fieldOfView;
        // WO-029：专注机位——她转向桌面左端的显示器；从她左前方拍侧脸，显示器在画面左、她在右
        camT.position = FocusCamPos;
        camT.LookAt(FocusCamAim);
        b.camera.fieldOfView = 42f;
        LogFrame(b, "focus");
        ShotUtil.Render(b.camera, W, H, Path.Combine(PreviewDir, "L_focus.png"));
        camT.position = camPos;
        camT.rotation = camRot;
        b.camera.fieldOfView = camFov;

        // 3) 短休息（顺手验证换色与转回相机）
        core.Skip();
        b.app.StepVisual(2f);
        b.hud.Refresh(true);
        ApplySeated(b);
        ShotUtil.Render(b.camera, W, H, Path.Combine(PreviewDir, "L_break.png"));

        // 4) 气泡态：她 2 条 + 用户 1 条（最上面那条压在亮窗上）
        core.phase = Phase.Idle;
        core.Reset();
        SetYaw(b, cfg.idleYaw);
        b.hud.Refresh(true);
        var chat = b.chat;
        chat.Clear();
        chat.BeginAssistant(); chat.AppendDelta("今天想把第四章收尾吗？还是先整理十分钟笔记再说？"); chat.EndAssistant();
        chat.AppendUser("先把笔记整理完");
        chat.BeginAssistant(); chat.AppendDelta("好，我在这儿陪着。"); chat.EndAssistant();
        chat.ApplyState();
        ApplySeated(b);
        ShotUtil.Render(b.camera, W, H, Path.Combine(PreviewDir, "L_chat.png"));

        // 5) 夜晚变体（附加图，不影响前四张）：挂机态 + 夜间灯光
        chat.Clear();
        chat.ApplyState();
        b.hud.Refresh(true);
        SceneFactory.ApplyNight(b);
        ApplySeated(b);
        ShotUtil.Render(b.camera, W, H, Path.Combine(PreviewDir, "L_night.png"));

        // 6) WO-064：天空三张——临时覆盖小时渲染，跑完还原，不改默认
        var sky = b.root.GetComponentInChildren<WindowSky>(true);
        if (sky == null) Debug.LogWarning("SKY: 没找到 WindowSky，跳过天空三张");
        else
        {
            RenderSky(b, sky, 22f, "L_sky_night.png");                    // 房间还是 ApplyNight 的 23h 灯光
            b.app.moodLight.SetTimeOfDay(TimeOfDay.CurrentHour, true);    // 灯光回到默认基底再出日落/白天
            RenderSky(b, sky, 17f, "L_sky_sunset.png");
            RenderSky(b, sky, 11f, "L_sky_day.png");
            WindowSky.PreviewHour = null;
            sky.ApplyNow();
        }

        Debug.Log($"LAYOUT DONE phase={core.phase} clock={core.ClockText()} yaw={b.character.transform.eulerAngles.y:F1}");
    }

    /// <summary>WO-064：覆盖小时 → 立即换天空贴图 → 出图。PreviewHour 由调用方最后清回 null。</summary>
    static void RenderSky(SceneFactory.Built b, WindowSky sky, float hour, string file)
    {
        WindowSky.PreviewHour = hour;
        sky.ApplyNow();
        Debug.Log($"SKY SHOT {file} hour={hour:F1} tex={sky.CurrentName} weather={(sky.weather != null && sky.weather.Current != null ? sky.weather.Current.WeatherCode.ToString() : "-")}");
        ApplySeated(b);
        ShotUtil.Render(b.camera, W, H, Path.Combine(PreviewDir, file));
    }

    static readonly Vector3 FocusCamPos = new Vector3(-0.62f, 1.20f, 0.30f);
    static readonly Vector3 FocusCamAim = new Vector3(-1.18f, 0.98f, 1.40f);

    /// <summary>构图测量——屏幕坐标（x 0..1 左→右，y 0..1 上→下）。</summary>
    static void LogFrame(SceneFactory.Built b, string tag)
    {
        var bones = b.character.GetComponentsInChildren<Transform>(true);
        string Fmt(string suffix, Vector3 off)
        {
            var t = bones.FirstOrDefault(x => x.name.EndsWith(suffix));
            if (t == null) return suffix + "=?";
            var v = b.camera.WorldToViewportPoint(t.position + off);
            return $"{suffix}=({v.x:F3},{1f - v.y:F3})";
        }
        Debug.Log($"FACE {tag} yaw={b.character.transform.eulerAngles.y:F1} offFromCamera={YawProbe.FaceOffset(b):F1}");
        Debug.Log($"FRAME {tag} {Fmt("Head", Vector3.up * 0.16f)} {Fmt("LeftEye", Vector3.zero)} {Fmt("RightEye", Vector3.zero)} {Fmt("Hips", Vector3.zero)} {Fmt("Spine", Vector3.zero)} {Fmt("LeftShoulder", Vector3.zero)} {Fmt("RightShoulder", Vector3.zero)} cam={b.camera.transform.position:F2} rot={b.camera.transform.eulerAngles:F1} fov={b.camera.fieldOfView:F0}");
    }

    /// <summary>WO-056：窗框四角投影 → 包围盒（裁到画面内）面积占比。</summary>
    static void LogWindowArea(SceneFactory.Built b)
    {
        float hw = SceneFactory.WinW * 0.5f + 0.05f, hh = SceneFactory.WinH * 0.5f + 0.06f, z = 2.53f;
        var corners = new[]
        {
            new Vector3(SceneFactory.WinX - hw, SceneFactory.WinY - hh, z), new Vector3(SceneFactory.WinX + hw, SceneFactory.WinY - hh, z),
            new Vector3(SceneFactory.WinX - hw, SceneFactory.WinY + hh, z), new Vector3(SceneFactory.WinX + hw, SceneFactory.WinY + hh, z),
        }.Select(c => b.camera.WorldToViewportPoint(b.root.transform.TransformPoint(c))).ToArray();
        float x0 = Mathf.Clamp01(corners.Min(v => v.x)), x1 = Mathf.Clamp01(corners.Max(v => v.x));
        float y0 = Mathf.Clamp01(corners.Min(v => v.y)), y1 = Mathf.Clamp01(corners.Max(v => v.y));
        float area = (x1 - x0) * (y1 - y0) * 100f;
        Debug.Log($"WINDOW viewport area={area:F1}% box x={x0:F3}..{x1:F3} y(top-down)={1f - y1:F3}..{1f - y0:F3} size={SceneFactory.WinW:F2}x{SceneFactory.WinH:F2}m");
        Debug.Log($"STREAMER fbx=gaming_desk_l_shape 2.20x1.60x0.875, gaming_chair seat=0.43, keyboard_rgb, mouse_gaming, monitor_ultrawide, monitor_vertical_chat, bookshelf_cube_unit, hex_led_panels, acoustic_foam_panel_set, coat_hooks_hoodies cam={b.camera.transform.position:F2} fov={b.camera.fieldOfView:F0}");
    }

    /// <summary>
    /// Grounding audit: desk on the floor, every desk prop's contact vertices resting on the surface
    /// under them (no float), and no prop vertex buried inside the desk slab (no intersection).
    /// </summary>
    static void CheckDesk(SceneFactory.Built b)
    {
        var group = b.root.transform.Find("OriginalDesk");
        var desk = group != null ? group.Find("gaming_desk_l_shape") : null;
        if (desk == null) { Debug.LogWarning("DESKCHECK no desk"); return; }
        var db = SceneFactory.RendererBounds(desk.gameObject);
        Debug.Log($"DESKCHECK desk min={db.min:F3} max={db.max:F3}");

        var cols = new List<Collider>();
        foreach (var mf in desk.GetComponentsInChildren<MeshFilter>())
        {
            var c = mf.gameObject.AddComponent<MeshCollider>();
            c.sharedMesh = mf.sharedMesh;
            cols.Add(c);
        }
        Physics.SyncTransforms();
        float Surf(float x, float z)
        {
            foreach (var h in Physics.RaycastAll(new Vector3(x, 3f, z), Vector3.down, 5f).OrderBy(h => h.distance))
                if (cols.Contains(h.collider)) return h.point.y;
            return float.NaN;
        }

        var map = new System.Text.StringBuilder("DESKMAP (world, 0.1m, x→ -2.3..0.0, rows z 2.6→0.2)\n");
        for (float z = 2.55f; z > 0.2f; z -= 0.1f)
        {
            map.Append($"{z,5:F2}|");
            for (float x = -2.25f; x < 0.3f; x += 0.1f)
            {
                float s = Surf(x, z);
                map.Append(float.IsNaN(s) ? "  ." : $"{Mathf.RoundToInt(s * 100f),3}");
            }
            map.Append('\n');
        }
        Debug.Log(map.ToString());

        int bad = 0;
        foreach (Transform prop in group)
        {
            if (prop == desk) continue;
            var pb = SceneFactory.RendererBounds(prop.gameObject);
            bool onFloor = pb.min.y < 0.3f;
            var verts = new List<Vector3>();
            foreach (var mf in prop.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null) continue;
                var v = mesh.vertices; var M = mf.transform.localToWorldMatrix;
                int step = Mathf.Max(1, v.Length / 3000);
                for (int i = 0; i < v.Length; i += step) verts.Add(M.MultiplyPoint3x4(v[i]));
            }
            // contacts: lowest vertices; each must have desk (or floor) right under it
            var contacts = verts.Where(p => p.y < pb.min.y + 0.01f).ToList();
            float maxGap = float.MaxValue; int miss = 0;
            foreach (var p in contacts)
            {
                float s = onFloor ? 0f : Surf(p.x, p.z);
                if (float.IsNaN(s)) { miss++; continue; }
                maxGap = Mathf.Min(maxGap, Mathf.Abs(p.y - s));   // lowest point vs the surface right under it
            }
            if (maxGap == float.MaxValue) maxGap = 1f;
            // intersection: any vertex below the desk top at its xz while still within the slab
            int buried = 0; float worst = 0f;
            foreach (var p in verts)
            {
                if (p.y > 1.0f) continue;
                float s = Surf(p.x, p.z);
                if (float.IsNaN(s)) continue;
                float d = s - p.y;
                if (d > 0.004f && d < 0.25f) { buried++; worst = Mathf.Max(worst, d); }
            }
            bool ok = miss == 0 && maxGap < 0.01f && buried == 0;
            if (!ok) bad++;
            Debug.Log($"DESKCHECK {(ok ? "OK " : "BAD")} {prop.name} bottom={pb.min.y:F3} top={pb.max.y:F3} xz=({pb.center.x:F2},{pb.center.z:F2}) size=({pb.size.x:F2},{pb.size.z:F2}) contacts={contacts.Count} offDesk={miss} gap={maxGap:F3} buried={buried} depth={worst:F3}");
            var vp0 = b.camera.WorldToViewportPoint(pb.min); var vp1 = b.camera.WorldToViewportPoint(pb.max);
            if (prop.name.StartsWith("monitor"))
            {
                var fwd = prop.GetChild(0).rotation * Quaternion.Euler(90f, 0f, 0f) * Vector3.forward;
                var toCam = b.camera.transform.position - pb.center;
                Debug.Log($"DESKCHECK {prop.name} screenFwd={fwd:F2} toCamDot={Vector3.Dot(fwd.normalized, toCam.normalized):F2} vpX={Mathf.Min(vp0.x, vp1.x):F2}..{Mathf.Max(vp0.x, vp1.x):F2}");
            }
        }
        foreach (var c in cols) UnityEngine.Object.DestroyImmediate(c);
        Debug.Log($"DESKCHECK DONE bad={bad}");
    }

    public static GameObject EnsurePrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BakeCharacter.Output);
        if (prefab != null) return prefab;

        Debug.Log("LAYOUT: 没有角色预制体，先烘焙");
        BakeCharacter.Run();
        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BakeCharacter.Output);
        if (prefab == null) Debug.LogError("LAYOUT FAIL: 角色预制体烘焙失败");
        return prefab;
    }

    internal static void SetYaw(SceneFactory.Built b, float yaw)
    {
        if (b.character != null) b.character.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>VRM 控制骨会在渲染之间把骨骼写回站姿，所以每张图前都重采样一次。</summary>
    internal static void ApplySeated(SceneFactory.Built b)
    {
        var animator = b.character != null ? b.character.GetComponentInChildren<Animator>(true) : null;
        var clip = animator != null && animator.runtimeAnimatorController != null
            ? animator.runtimeAnimatorController.animationClips.FirstOrDefault() : null;
        if (clip != null && b.character != null)
        {
            // 出图时关掉 Animator：它会在渲染时把骨骼写回绑定姿势（站姿）
            var an = b.character.GetComponentInChildren<Animator>(true);
            if (an != null) an.enabled = false;

            b.character.GetComponent<ArmIk>()?.Restore();
            b.character.GetComponent<SitPose>()?.Restore();
            clip.SampleAnimation(b.character, 0.4f);
            var hips = b.character.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.Contains("Hips"));
            var foot = b.character.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.Contains("LeftFoot"));
            if (hips != null)
                Debug.Log($"SEATED hipsY={hips.position.y:F3} footY={(foot != null ? foot.position.y : -1f):F3} rootYaw={b.character.transform.eulerAngles.y:F1}");

            // 椅子按她的骨盆→膝盖朝向对齐
            b.app.AlignChair();
            b.character.GetComponent<SitPose>()?.Apply();
            b.character.GetComponent<ArmIk>()?.Apply();
            LookAtCamera.ApplyOnce(b.app, b.character.transform, b.camera);
            // All five shots share one editor frame; refresh skinning after each pose.
            foreach (var skin in b.character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skin.forceMatrixRecalculationPerRender = true;
        }
    }

    /// <summary>WO-065：单件是 Z-up，转正后再量座面/L 形桌。-executeMethod Layout.ProbeStand</summary>
    public static void ProbeStand()
    {
        Stand("gaming_chair");
        Stand("gaming_desk_l_shape");
        Stand("monitor_ultrawide");
        Stand("monitor_vertical_chat");
        RayGrid("gaming_desk_l_shape");
        RayGrid("gaming_chair");
        Debug.Log("SPROBE2 DONE");
    }

    static void RayGrid(string name)
    {
        var path = "Assets/Models/StreamerRoom/" + name + ".fbx";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var go = (GameObject)UnityEngine.Object.Instantiate(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var col = mf.gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = mf.sharedMesh;
        }
        Physics.SyncTransforms();
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var sb = new System.Text.StringBuilder($"RAY {name} size={b.size:F2}\n");
        const int N = 8;
        for (int iz = N - 1; iz >= 0; iz--)
        {
            float z = Mathf.Lerp(b.min.z, b.max.z, (iz + 0.5f) / N);
            sb.Append($"{z,5:F2}|");
            for (int ix = 0; ix < N; ix++)
            {
                float x = Mathf.Lerp(b.min.x, b.max.x, (ix + 0.5f) / N);
                if (Physics.Raycast(new Vector3(x, 3f, z), Vector3.down, out var hit, 5f))
                    sb.Append($"{Mathf.RoundToInt(hit.point.y * 100f),4}");
                else sb.Append("   .");
            }
            sb.Append('\n');
        }
        if (name == "gaming_chair")
        {
            foreach (var p in new[] { Vector3.zero, new Vector3(0, 0, 0.15f), new Vector3(0, 0, -0.15f), new Vector3(0.1f, 0, 0), new Vector3(-0.1f, 0, 0) })
            {
                bool ok = Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 4f);
                sb.Append(ok ? $" seat@{p.x:F2},{p.z:F2}={hit.point.y:F3}" : $" seat@{p.x:F2},{p.z:F2}=miss");
            }
        }
        Debug.Log(sb.ToString());
        UnityEngine.Object.DestroyImmediate(go);
    }

    static void Stand(string name)
    {
        var path = "Assets/Models/StreamerRoom/" + name + ".fbx";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var go = (GameObject)UnityEngine.Object.Instantiate(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        Debug.Log($"STAND {name} size={b.size:F3} min={b.min:F3} max={b.max:F3}");
        var hist = new SortedDictionary<int, float>();
        var seat = Vector3.zero; float seatA = 0f;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = mf.sharedMesh; if (mesh == null) continue;
            var v = mesh.vertices; var tris = mesh.triangles; var M = mf.transform.localToWorldMatrix;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = M.MultiplyPoint3x4(v[tris[i]]), c = M.MultiplyPoint3x4(v[tris[i + 1]]), d = M.MultiplyPoint3x4(v[tris[i + 2]]);
                var n = Vector3.Cross(c - a, d - a);
                float area = n.magnitude * 0.5f;
                if (area < 1e-6f || n.y / n.magnitude < 0.75f) continue;
                float y = (a.y + c.y + d.y) / 3f;
                int bin = Mathf.RoundToInt(y * 100f);
                hist[bin] = (hist.TryGetValue(bin, out var p) ? p : 0f) + area;
                if (y > 0.25f && y < 0.70f) { seat += (a + c + d) / 3f * area; seatA += area; }
            }
        }
        var tops = hist.OrderByDescending(kv => kv.Value).Take(6).Select(kv => $"{kv.Key / 100f:F2}={kv.Value:F3}");
        Debug.Log($"STANDSURF {name} {string.Join(" ", tops)} seatCent={(seatA > 0 ? (seat / seatA).ToString("F3") : "-")}");
        var sb = new System.Text.StringBuilder();
        const int N = 12;
        for (int iz = N - 1; iz >= 0; iz--)
        {
            sb.Append($"{Mathf.Lerp(b.min.z, b.max.z, (iz + 0.5f) / N),5:F2}|");
            for (int ix = 0; ix < N; ix++)
            {
                float x = Mathf.Lerp(b.min.x, b.max.x, (ix + 0.5f) / N);
                float z = Mathf.Lerp(b.min.z, b.max.z, (iz + 0.5f) / N);
                float best = -1f;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = mf.sharedMesh; if (mesh == null) continue;
                    var v = mesh.vertices; var tris = mesh.triangles; var M = mf.transform.localToWorldMatrix;
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 a = M.MultiplyPoint3x4(v[tris[i]]), c = M.MultiplyPoint3x4(v[tris[i + 1]]), d2 = M.MultiplyPoint3x4(v[tris[i + 2]]);
                        if (!TriHit(a, c, d2, x, z, out var y)) continue;
                        if (y > best) best = y;
                    }
                }
                sb.Append(best < 0.02f ? " --" : $"{Mathf.RoundToInt(best * 100f),3}");
            }
            sb.Append('\n');
        }
        Debug.Log($"STANDMAP {name}\n{sb}");
        UnityEngine.Object.DestroyImmediate(go);
    }

    /// <summary>WO-065 临时探针：量 StreamerRoom FBX 包围盒、座面/桌面、整房子件位置。-executeMethod Layout.Probe</summary>
    public static void Probe()
    {
        const string dir = "Assets/Models/StreamerRoom";
        foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { dir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) continue;
            imp.isReadable = true;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.SaveAndReimport();
        }

        foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { dir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
            var name = Path.GetFileNameWithoutExtension(path);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.Log("SPROBE MISSING " + path); continue; }
            var go = (GameObject)UnityEngine.Object.Instantiate(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
            {
                Debug.Log($"SPROBE {name} NORENDER children={go.transform.childCount}");
                UnityEngine.Object.DestroyImmediate(go);
                continue;
            }
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var child = go.transform.childCount > 0 ? go.transform.GetChild(0) : null;
            var mats = string.Join("|", rs.SelectMany(r => r.sharedMaterials).Where(m => m != null)
                .Select(m => m.shader.name + "/" + m.name + "/" + (m.mainTexture != null ? m.mainTexture.name : "-")).Distinct());
            Debug.Log($"SPROBE {name} size={b.size:F3} min={b.min:F3} max={b.max:F3} center={b.center:F3} " +
                      $"childRot={(child != null ? child.localEulerAngles.ToString("F1") : "-")} childScale={(child != null ? child.localScale.ToString("F3") : "-")} " +
                      $"rend={rs.Length} mats={mats}");
            if (name == "streamer-gaming-room-01")
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (t == go.transform) continue;
                    var own = t.GetComponent<Renderer>();
                    if (own == null && t.childCount > 0 && t.parent != go.transform) continue;
                    var rr = t.GetComponentsInChildren<Renderer>();
                    if (rr.Length == 0) continue;
                    var bb = rr[0].bounds;
                    foreach (var r in rr) bb.Encapsulate(r.bounds);
                    Debug.Log($"SROOM {t.name} local={t.localPosition:F3} world={t.position:F3} euler={t.eulerAngles:F1} size={bb.size:F2} center={bb.center:F2}");
                }
            }
            if (name == "gaming_chair" || name == "gaming_desk_l_shape" || name == "monitor_ultrawide" || name == "keyboard_rgb")
                Surface(name, go, b);
            UnityEngine.Object.DestroyImmediate(go);
        }
        Debug.Log("SPROBE DONE");
    }

    static void Surface(string n, GameObject go, Bounds b)
    {
        var hist = new SortedDictionary<int, float>();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var m = mf.sharedMesh;
            if (m == null || !m.isReadable) { Debug.Log($"SPROBE {n} unreadable {mf.name}"); continue; }
            var v = m.vertices; var t = m.triangles; var M = mf.transform.localToWorldMatrix;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = M.MultiplyPoint3x4(v[t[i]]), c = M.MultiplyPoint3x4(v[t[i + 1]]), d = M.MultiplyPoint3x4(v[t[i + 2]]);
                var nrm = Vector3.Cross(c - a, d - a);
                float area = nrm.magnitude * 0.5f;
                if (area < 1e-6f || nrm.y / nrm.magnitude < 0.7f) continue;
                int bin = Mathf.RoundToInt(((a.y + c.y + d.y) / 3f) * 50f); // 2cm
                hist[bin] = (hist.TryGetValue(bin, out var p) ? p : 0f) + area;
            }
        }
        var tops = hist.OrderByDescending(kv => kv.Value).Take(8)
            .Select(kv => $"{kv.Key / 50f:F2}m={kv.Value:F3}m2");
        Debug.Log($"SSURF {n} upfaces {string.Join(" ", tops)}");

        var sb = new System.Text.StringBuilder($"SMAP {n} size={b.size:F2}\n");
        const int N = 10;
        for (int iz = N - 1; iz >= 0; iz--)
        {
            for (int ix = 0; ix < N; ix++)
            {
                float x = Mathf.Lerp(b.min.x, b.max.x, (ix + 0.5f) / N);
                float z = Mathf.Lerp(b.min.z, b.max.z, (iz + 0.5f) / N);
                float best = -1f;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = mf.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                    var v = mesh.vertices; var tris = mesh.triangles; var M = mf.transform.localToWorldMatrix;
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 a = M.MultiplyPoint3x4(v[tris[i]]), c = M.MultiplyPoint3x4(v[tris[i + 1]]), d2 = M.MultiplyPoint3x4(v[tris[i + 2]]);
                        if (!TriHit(a, c, d2, x, z, out var y)) continue;
                        if (y > best) best = y;
                    }
                }
                sb.Append(best < 0f ? "  -- " : $"{best,5:F2}");
            }
            sb.Append('\n');
        }
        Debug.Log(sb.ToString());
    }

    static bool TriHit(Vector3 a, Vector3 b, Vector3 c, float x, float z, out float y)
    {
        y = 0f;
        var n = Vector3.Cross(b - a, c - a);
        if (Mathf.Abs(n.y) < 1e-6f) return false;
        float t = (n.x * (a.x - x) + n.z * (a.z - z)) / n.y;
        y = a.y - t; // point = (x, ?, z) on plane: n·(p-a)=0 => n.y*(y-a.y) = -n.x*(x-a.x)-n.z*(z-a.z)
        y = a.y - (n.x * (x - a.x) + n.z * (z - a.z)) / n.y;
        var p = new Vector3(x, y, z);
        if (SameSide(p, a, b, c) && SameSide(p, b, a, c) && SameSide(p, c, a, b)) return true;
        return false;
    }

    static bool SameSide(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        var n = Vector3.Cross(b - a, c - a);
        var n2 = Vector3.Cross(b - a, p - a);
        return Vector3.Dot(n, n2) >= -1e-5f;
    }
}
