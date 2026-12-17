using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using WhaleFocus;

/// <summary>WO-037: reproducible seated animation comparison, with identical camera and sample time.</summary>
public static class CompareSeatedUal
{
    public static void Run()
    {
        CreateController("SeatedControllerUal", "Armature|Sitting_Idle_Loop");
        CreateController("SeatedControllerUalTalking", "Armature|Sitting_Talking_Loop");
        Render("mixamo", "SeatedController", true);
        Render("ual-idle-ik", "SeatedControllerUal", true);
        Render("ual-idle", "SeatedControllerUal", false);
        Render("ual-talking-ik", "SeatedControllerUalTalking", true);
        Render("ual-talking", "SeatedControllerUalTalking", false);
    }

    static void CreateController(string name, string clipName)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/UAL1.fbx")
            .OfType<AnimationClip>().Single(c => c.name == clipName);
        if (!clip.humanMotion) throw new InvalidOperationException(clipName + " is not Humanoid");
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        string path = "Assets/Resources/" + name + ".controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = controller.layers[0].stateMachine;
        foreach (var state in machine.states) machine.RemoveState(state.state);
        controller.AddMotion(clip);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log($"UAL controller={name} clip={clip.name} length={clip.length}");
    }

    public static void Aligned()
    {
        Render("ual-idle-aligned-ik", "SeatedControllerUal", true, 180f);
        Render("ual-idle-aligned", "SeatedControllerUal", false, 180f);
        Render("ual-talking-aligned", "SeatedControllerUalTalking", false, 180f);
    }

    static void Render(string name, string controller, bool ik, float yawOffset = 0f)
    {
        Layout.Render(new SceneFactory.Config {
            seatedController = controller, seatedArmIk = ik,
            idleYaw = 275f + yawOffset, focusYaw = 330f + yawOffset },
            Path.GetFullPath("../band/tmp037/" + name));
        Debug.Log("UAL COMPARE DONE " + name);
    }
}
