namespace UnityEngine {
    static class Application { public static string persistentDataPath => throw new System.Exception("real store"); }
    static class Debug { public static void LogWarning(string message) {} }
}
