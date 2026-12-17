using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhaleFocus;

/// <summary>
/// WO-058 animation probe. Drives the real Animator (like Play mode) instead of SampleAnimation,
/// then renders the main camera plus a close-up per mode into band/tmp058/&lt;name&gt;/.
/// batchmode: -executeMethod AnimProbe.Run
/// </summary>
public static class AnimProbe
{
    static string Root => Path.GetFullPath("../band/tmp058/");

    public static void Current() { Layout.Render(new SceneFactory.Config(), Root + "current"); }

    public static void Run()
    {
        EnsureUal("SeatedControllerUal", "Armature|Sitting_Idle_Loop");
        EnsureUal("SeatedControllerUalTalking", "Armature|Sitting_Talking_Loop");
        foreach (var c in new[] { "SeatedController", "SeatedControllerUal", "SeatedControllerUalTalking" })
            Sim(c, true);
        Sim("SeatedControllerUal", false);
    }

    /// <summary>Arms check: Mixamo SeatedIdle vs UAL1 idle vs UAL1 talking, raw clips (no arm IK).</summary>
    public static void CompareArms()
    {
        EnsureClip("SeatedControllerMixamo", "Assets/Animations/SeatedIdle.fbx", "mixamo.com");
        EnsureUal("SeatedControllerUal", "Armature|Sitting_Idle_Loop");
        EnsureUal("SeatedControllerUalTalking", "Armature|Sitting_Talking_Loop");
        foreach (var c in new[] { "SeatedControllerMixamo", "SeatedControllerUal", "SeatedControllerUalTalking" })
            Sim(c, false, "arms-" + c);
    }

    static void EnsureClip(string name, string fbx, string clipName)
    {
        string path = "Assets/Resources/" + name + ".controller";
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) return;
        var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
            .First(c => !c.name.StartsWith("__preview__"));
        Debug.Log($"ENSURECLIP {name} <- {clip.name} (wanted {clipName})");
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddMotion(clip);
        AssetDatabase.SaveAssets();
    }

    public static void Final() { Sim(new SceneFactory.Config().seatedController, new SceneFactory.Config().seatedArmIk, "final"); }

    internal static void EnsureUal(string name, string clipName)
    {
        string path = "Assets/Resources/" + name + ".controller";
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) return;
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/UAL1.fbx")
            .OfType<AnimationClip>().Single(c => c.name == clipName);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddMotion(clip);
        AssetDatabase.SaveAssets();
    }

    static void Sim(string controller, bool ik, string tag = null)
    {
        tag = tag ?? controller + (ik ? "" : "-noik");
        string dir = Root + tag;
        Directory.CreateDirectory(dir);
        var prefab = Layout.EnsurePrefab();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cfg = new SceneFactory.Config
        {
            characterPrefab = prefab, width = 1600, height = 900, seatedController = controller, seatedArmIk = ik,
            store = new PomodoroStore(Path.Combine(dir, "_state")),
        };
        var b = SceneFactory.Build(cfg);
        double now = 0;
        b.app.Core.Clock = () => now;
        b.app.Core.phase = Phase.Idle;
        var an = b.character.GetComponentInChildren<Animator>(true);
        an.Rebind();

        Step(b, an, 1.2f);
        Shoot(b, dir, "idle");
        b.app.Core.StartFocus();
        now = 60;
        Step(b, an, 1.5f);
        Shoot(b, dir, "focus");
        b.app.Core.Pause();
        Step(b, an, 1.5f);
        Shoot(b, dir, "paused");
        Debug.Log("ANIMPROBE DONE " + tag);
    }

    static void Step(SceneFactory.Built b, Animator an, float seconds)
    {
        var pose = b.character.GetComponent<SitPose>();
        var ik = b.character.GetComponent<ArmIk>();
        const float dt = 1f / 30f;
        for (float t = 0; t < seconds; t += dt)
        {
            pose.Restore(); ik.Restore();
            typeof(WhaleFocusApp).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.app, null);
            b.app.StepVisual(dt);   // edit-mode unscaledDeltaTime is ~0
            an.Update(dt);
            pose.Apply(); ik.Apply();
        }
        foreach (var skin in b.character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            skin.forceMatrixRecalculationPerRender = true;
    }

    static void Shoot(SceneFactory.Built b, string dir, string name)
    {
        b.hud?.Refresh(true);
        Debug.Log($"ANIMPROBE {name} mode={b.app.Core.PresentationMode} yaw={b.character.transform.eulerAngles.y:F1} faceOff={YawProbe.FaceOffset(b):F1} hips={Bone(b, "Hips").eulerAngles:F0} chest={Bone(b, "Spine2").eulerAngles:F0}");
        ShotUtil.Render(b.camera, 1600, 900, Path.Combine(dir, name + ".png"));
        // Close-up from her front-left, independent of the main camera.
        var cam = b.camera.transform;
        var p = cam.position; var r = cam.rotation; var f = b.camera.fieldOfView;
        var hips = Bone(b, "Hips").position;
        var eyes = (Bone(b, "LeftEye").position + Bone(b, "RightEye").position) * 0.5f;
        var fwd = Vector3.ProjectOnPlane(eyes - Bone(b, "Head").position, Vector3.up).normalized;
        var side = Vector3.Cross(Vector3.up, fwd);
        cam.position = hips + fwd * 1.2f + Vector3.up * 0.5f + side * 0.45f;
        cam.LookAt(hips + Vector3.up * 0.3f);
        b.camera.fieldOfView = 45f;
        ShotUtil.Render(b.camera, 1600, 900, Path.Combine(dir, name + "_close.png"));
        cam.position = p; cam.rotation = r; b.camera.fieldOfView = f;
    }

    /// <summary>Layout-path (SampleAnimation + Apply) bone dump and 3 close-ups per mode.</summary>
    public static void Dump()
    {
        string dir = Root + "dump";
        Directory.CreateDirectory(dir);
        var prefab = Layout.EnsurePrefab();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cfg = new SceneFactory.Config { characterPrefab = prefab, width = 1600, height = 900, store = new PomodoroStore(Path.Combine(dir, "_state")) };
        var b = SceneFactory.Build(cfg);
        double now = 0;
        b.app.Core.Clock = () => now;
        Debug.Log($"DUMP cam={b.camera.transform.position:F3}");
        foreach (var mode in new[] { "idle", "focus" })
        {
            if (mode == "focus") { b.app.Core.StartFocus(); now = 60; b.app.StepVisual(2f); Layout.SetYaw(b, cfg.focusYaw); }
            else Layout.SetYaw(b, cfg.idleYaw);
            // raw clip pose
            b.character.GetComponent<ArmIk>().Enable(false);
            b.character.GetComponent<SitPose>().Enable(false);
            Layout.ApplySeated(b);
            Log(b, mode + "-raw");
            b.character.GetComponent<ArmIk>().Enable(true);
            b.character.GetComponent<SitPose>().Enable(true);
            Layout.ApplySeated(b);
            Log(b, mode);
            Debug.Log($"DUMP {mode} faceOff={YawProbe.FaceOffset(b):F1}");
            ShotUtil.Render(b.camera, 1600, 900, Path.Combine(dir, mode + ".png"));
            Views(b, dir, mode);
        }
    }

    static void Log(SceneFactory.Built b, string tag)
    {
        foreach (var n in new[] { "Hips", "Spine2", "Neck", "Head", "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "LeftHandMiddle1", "RightShoulder", "RightArm", "RightForeArm", "RightHand", "RightHandMiddle1" })
        {
            var t = Bone(b, n);
            Debug.Log($"DUMP {tag} {n} pos={t.position:F3} rot={t.rotation.eulerAngles:F0}");
        }
    }

    static void Views(SceneFactory.Built b, string dir, string mode)
    {
        var cam = b.camera.transform;
        var p = cam.position; var r = cam.rotation; var f = b.camera.fieldOfView;
        var chest = Bone(b, "Spine2").position;
        var right = Bone(b, "RightArm").position - Bone(b, "LeftArm").position;
        var fwd = Vector3.Cross(Vector3.ProjectOnPlane(right, Vector3.up).normalized, Vector3.up);
        var left = -Vector3.ProjectOnPlane(right, Vector3.up).normalized;
        var views = new (string, Vector3)[] { ("front", fwd), ("left", left * 0.9f + fwd * 0.4f), ("right", -left * 0.9f + fwd * 0.4f), ("top", Vector3.up * 1.2f + fwd * 0.5f - left * 0.2f) };
        foreach (var (name, d) in views)
        {
            cam.position = chest + d.normalized * 1.1f + Vector3.up * 0.15f;
            cam.LookAt(chest + Vector3.down * 0.12f);
            b.camera.fieldOfView = 50f;
            ShotUtil.Render(b.camera, 900, 900, Path.Combine(dir, mode + "_" + name + ".png"));
        }
        cam.position = p; cam.rotation = r; b.camera.fieldOfView = f;
    }

    static Transform Bone(SceneFactory.Built b, string n) =>
        b.character.GetComponentsInChildren<Transform>(true).First(t => t.name == "mixamorig:" + n || t.name.EndsWith(":" + n) || t.name == n);
}
