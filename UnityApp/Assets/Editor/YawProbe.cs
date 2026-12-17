using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhaleFocus;

/// <summary>临时探针（WO-055）：扫 yaw，量脸朝向与相机方向夹角。batchmode: -executeMethod YawProbe.Run</summary>
public static class YawProbe
{
    public static void Run()
    {
        var prefab = Layout.EnsurePrefab();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cfg = new SceneFactory.Config { characterPrefab = prefab, store = new PomodoroStore(Path.Combine(Path.GetTempPath(), "wf_yawprobe")) };
        var b = SceneFactory.Build(cfg);
        for (int yaw = 0; yaw < 360; yaw += 10)
        {
            Layout.SetYaw(b, yaw);
            Layout.ApplySeated(b);
            Debug.Log($"YAWPROBE yaw={yaw} off={FaceOffset(b):F1}");
        }
    }

    /// <summary>脸朝向（头→双眼中点，水平投影）与"眼→相机"的水平夹角（带符号）。</summary>
    public static float FaceOffset(SceneFactory.Built b)
    {
        var bones = b.character.GetComponentsInChildren<Transform>(true);
        var head = bones.First(t => t.name.EndsWith("Head"));
        var le = bones.First(t => t.name.EndsWith("LeftEye"));
        var re = bones.First(t => t.name.EndsWith("RightEye"));
        var mid = (le.position + re.position) * 0.5f;
        var face = Vector3.ProjectOnPlane(mid - head.position, Vector3.up);
        var toCam = Vector3.ProjectOnPlane(b.camera.transform.position - mid, Vector3.up);
        return Vector3.SignedAngle(toCam, face, Vector3.up);
    }
}
