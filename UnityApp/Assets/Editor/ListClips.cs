using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>列出 FBX 里的动画片段名。batchmode: -executeMethod ListClips.Run</summary>
public static class ListClips
{
    const string Path = "Assets/Animations/UAL1.fbx";

    public static void Run()
    {
        var mi = AssetImporter.GetAtPath(Path) as ModelImporter;
        if (mi == null) { Debug.LogError("CLIPS: 没有 " + Path); return; }
        mi.animationType = ModelImporterAnimationType.Human;
        mi.SaveAndReimport();

        var clips = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>().ToArray();
        Debug.Log($"CLIPS total={clips.Length}");
        foreach (var c in clips) Debug.Log("CLIP " + c.name + " len=" + c.length.ToString("F2"));
    }
}
