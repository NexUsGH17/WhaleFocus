using UnityEditor;
using UnityEngine;
using WhaleFocus.Ai;

/// <summary>
/// 开发用：从环境变量 WF_KEY 读取 DeepSeek key 写入 KeyStore（不打印 key）。
/// batchmode: 设置 $env:WF_KEY 后 -executeMethod SetDevKey.Run
/// </summary>
public static class SetDevKey
{
    public static void Run()
    {
        var key = System.Environment.GetEnvironmentVariable("WF_KEY");
        if (string.IsNullOrWhiteSpace(key)) { Debug.LogError("KEY FAIL: 没有 WF_KEY 环境变量"); return; }

        var store = new KeyStore();
        store.Load();
        store.Set("deepseek", key);
        store.Save();
        Debug.Log($"KEY SAVED provider=deepseek len={key.Length} path={store.FilePath}");
    }
}
