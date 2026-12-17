using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 一次性设置：把 SeatedIdle.fbx 按 Humanoid 导入，生成循环用的 AnimatorController。
/// batchmode: -executeMethod SetupSeatedAnimation.Run
/// </summary>
public static class SetupSeatedAnimation
{
    const string FbxPath = "Assets/Animations/SeatedIdle.fbx";
    const string ControllerPath = "Assets/Resources/SeatedController.controller";

    public static void Run()
    {
        var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (importer == null) { Debug.LogError("SEAT FAIL: 找不到 " + FbxPath); return; }

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.SaveAndReimport();

        var clip = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        if (clip == null) { Debug.LogError("SEAT FAIL: 没有动画片段"); return; }

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");

        AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddMotion(clip);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
        Debug.Log($"SEAT OK clip={clip.name} len={clip.length:F2} human={avatar != null && avatar.isHuman} controller={ControllerPath}");
    }
}
