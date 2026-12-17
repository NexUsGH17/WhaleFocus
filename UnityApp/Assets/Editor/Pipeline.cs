using System;
using UnityEditor;
using UnityEngine;
using WhaleFocus.Ai;

/// <summary>
/// 一条命令跑完整条链。
/// batchmode: -executeMethod Pipeline.VerifyAll / Pipeline.Release
/// </summary>
public static class Pipeline
{
    /// <summary>烘焙角色 → 出图 → 存应用场景 → 全量验收。</summary>
    public static void RunAll()
    {
        BakeCharacter.Run();
        Layout.Run();
        BuildApp.Run();
        VerifyAll();
        Debug.Log("PIPELINE DONE");
    }

    /// <summary>出图 + 打包 + 全量验收。</summary>
    public static void Release()
    {
        BakeCharacter.Run();
        Layout.Run();
        BuildPlayer.Run();
        VerifyAll();
        Debug.Log("RELEASE DONE");
    }

    /// <summary>只跑验收：全部套件，失败也继续跑完，最后给一行汇总。</summary>
    public static void VerifyAll()
    {
        int suites = 0;
        int failed = 0;

        void Run(string name, Action body)
        {
            suites++;
            try
            {
                body();
                Debug.Log("SUITE OK " + name);
            }
            catch (Exception e)
            {
                failed++;
                Debug.LogError("SUITE FAIL " + name + " | " + e.Message);
            }
        }

        Run("AppFlow", TestAppFlow.Run);
        Run("AiProvider", TestAiProvider.Run);
        Run("ChatSession", TestChatSession.Run);
        Run("Registry", TestRegistry.Run);
        Run("ChatPanel", TestChatPanel.Run);
        Run("AiService", TestAiService.Run);
        Run("ChatSend", TestChatSend.Run);
        Run("Anthropic", TestAnthropic.Run);
        Run("Gemini", TestGemini.Run);
        Run("Settings", WhaleFocus.TestSettings.Run);
        Run("Todo", WhaleFocus.TestTodo.Run);
        Run("Stats", WhaleFocus.TestStats.Run);
        Run("Theme", WhaleFocus.TestTheme.Run);
        Run("Mood", WhaleFocus.TestMood.Run);
        Run("Ambient", WhaleFocus.TestAmbient.Run);
        Run("Beast", WhaleFocus.TestBeast.Run);
        Run("Weather", WhaleFocus.TestWeather.Run);
        Run("TimeOfDay", WhaleFocus.TestTimeOfDay.Run);

        Debug.Log($"VERIFY ALL suites={suites} failed={failed}");
    }
}
