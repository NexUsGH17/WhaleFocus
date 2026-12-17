using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 摸清 Mixamo FBX 与角色预制体的骨架：人类骨骼映射、动画名、Avatar 情况。
/// batchmode: -executeMethod InspectRig.Run
/// </summary>
public static class InspectRig
{
    const string FbxPath = "Assets/Animations/SeatedIdle.fbx";
    const string CharPath = "Assets/Prefabs/DSCharacter.prefab";

    public static void Run()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbx == null) { Debug.LogError("RIG FAIL: 没有 " + FbxPath); return; }

        var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>().ToArray();
        Debug.Log($"RIG fbx clips={clips.Length} names={string.Join(",", clips.Select(c => c.name))}");
        foreach (var c in clips)
            Debug.Log($"RIG clip {c.name} length={c.length:F2} legacy={c.legacy} humanMotion={c.isHumanMotion}");

        var model = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        Debug.Log($"RIG importer animationType={model.animationType} avatarSetup={model.avatarSetup} hasAvatar={(model.sourceAvatar != null)}");

        var fbxAvatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
        Debug.Log($"RIG avatar={(fbxAvatar != null ? fbxAvatar.name + " valid=" + fbxAvatar.isValid + " human=" + fbxAvatar.isHuman : "none")}");

        if (fbxAvatar != null && fbxAvatar.isHuman)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var bone = (HumanBodyBones)i;
                var t = fbxAvatar.humanDescription.human.FirstOrDefault(h => h.humanName == bone.ToString());
                if (!string.IsNullOrEmpty(t.boneName)) sb.Append(bone).Append("=").Append(t.boneName).Append(";");
            }
            Debug.Log("RIG humanmap " + sb);
        }

        var charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPath);
        if (charPrefab != null)
        {
            var animator = charPrefab.GetComponentInChildren<Animator>(true);
            Debug.Log($"RIG char animator={(animator != null)} avatar={(animator != null && animator.avatar != null ? animator.avatar.name + " human=" + animator.avatar.isHuman : "none")}");
            var bones = charPrefab.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.IndexOf("hip", System.StringComparison.OrdinalIgnoreCase) >= 0
                         || t.name.IndexOf("spine", System.StringComparison.OrdinalIgnoreCase) >= 0
                         || t.name.IndexOf("leg", System.StringComparison.OrdinalIgnoreCase) >= 0
                         || t.name.IndexOf("foot", System.StringComparison.OrdinalIgnoreCase) >= 0
                         || t.name.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) >= 0
                         || t.name.IndexOf("head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(t => t.name).Distinct().Take(40);
            Debug.Log("RIG char bones " + string.Join(",", bones));
        }
        else Debug.LogError("RIG FAIL: 没有角色预制体");
    }
}
