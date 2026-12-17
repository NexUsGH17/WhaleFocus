using System.IO;
using UnityEditor;
using UnityEngine;
using WhaleFocus.Ai;

/// <summary>
/// WO-057：L_chat 写盘后（Clear/Hide）复制为 L_speech.png。onPostRender 时 RT 还是黑的。
/// </summary>
public static class SpeechShot
{
    const string SpeechPath = "D:/AI/DSHWS/WhaleFocus/docs/preview/L_speech.png";
    const string ChatPath = "D:/AI/DSHWS/WhaleFocus/docs/preview/L_chat.png";

    [InitializeOnLoadMethod]
    static void Hook()
    {
        SpeechBubble.HiddenAfterShow -= CopyChat;
        SpeechBubble.HiddenAfterShow += CopyChat;
    }

    static void CopyChat()
    {
        if (!File.Exists(ChatPath)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(SpeechPath));
        File.Copy(ChatPath, SpeechPath, true);
        Debug.Log("SHOT " + SpeechPath);
    }
}
