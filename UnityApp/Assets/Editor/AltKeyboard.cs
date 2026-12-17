using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>鎶?room2.fbx 閲岀殑閿洏缃戞牸鐑樻垚 prefab锛欰ssets/Models/StreamerAlt2/Resources/AltKeyboard.prefab</summary>
public static class AltKeyboard
{
    const string Fbx = "Assets/Models/StreamerAlt2/room2.fbx";
    const string OutDir = "Assets/Models/StreamerAlt2/Resources";
    const string OutPrefab = OutDir + "/AltKeyboard.prefab";
    const string MeshName = "Cube.012";

    public static void MakePrefab()
    {
        var src = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<GameObject>()
            .FirstOrDefault(o => o.name == MeshName && o.GetComponent<Renderer>() != null);
        if (src == null) { Debug.LogError("ALTKB missing mesh " + MeshName); return; }

        var inst = Object.Instantiate(src);
        inst.name = "AltKeyboard";
        // 鍙繚鐣欒繖涓€涓覆鏌撳櫒
        foreach (var t in inst.GetComponentsInChildren<Transform>().ToArray())
            if (t != inst.transform) Object.DestroyImmediate(t.gameObject);

        var r = inst.GetComponent<Renderer>();
        var mat = new Material(Shader.Find("Standard")) { name = "AltKeyboardMat" };
        var tex = r.sharedMaterial != null ? r.sharedMaterial.mainTexture : null;
        if (tex != null) { mat.mainTexture = tex; mat.color = Color.white; }
        else mat.color = new Color(0.12f, 0.12f, 0.14f);
        mat.SetFloat("_Glossiness", 0.35f);
        r.sharedMaterial = mat;

        // 缁熶竴涓?0.44 x 0.16 鐨勯敭鐩樺昂搴︼紙娌?x 涓洪暱杈癸級
        var b = r.bounds;
        float s = 0.44f / Mathf.Max(0.0001f, b.size.x);
        inst.transform.localScale = Vector3.one * s;

        System.IO.Directory.CreateDirectory(OutDir);
        PrefabUtility.SaveAsPrefabAsset(inst, OutPrefab);
        Object.DestroyImmediate(inst);
        AssetDatabase.Refresh();
        Debug.Log($"ALTKB saved {OutPrefab} srcSize={b.size.x:F3}x{b.size.y:F3}x{b.size.z:F3}");
    }
}

