using System.IO;
using UnityEngine;
using WhaleFocus;

/// <summary>临时：复用 Layout 出图路径，只把带气泡的 L_chat 落到 L_speech.png，再跑验收。</summary>
public static class SpeechAdjustShot
{
    public static void Run()
    {
        string tmp = "D:/AI/DSHWS/WhaleFocus/docs/preview/_speech_tmp";
        Layout.Render(new SceneFactory.Config(), tmp);
        string src = Path.Combine(tmp, "L_chat.png");
        string dst = "D:/AI/DSHWS/WhaleFocus/docs/preview/L_speech.png";
        if (!File.Exists(src))
        {
            Debug.LogError("SPEECH SHOT MISSING " + src);
            Pipeline.VerifyAll();
            return;
        }
        File.Copy(src, dst, true);
        Debug.Log("SPEECH SHOT " + dst + " bytes=" + new FileInfo(dst).Length);
        try { Directory.Delete(tmp, true); } catch (System.Exception e) { Debug.LogWarning(e.Message); }
        Pipeline.VerifyAll();
    }
}
