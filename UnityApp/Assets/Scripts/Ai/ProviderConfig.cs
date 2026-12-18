namespace WhaleFocus.Ai
{
    public enum Protocol { OpenAiCompat, Anthropic, Gemini }

    // 服务商的默认配置，不包含密钥。
    public class ProviderConfig
    {
        public string id;          // 服务商标识
        public Protocol protocol;
        public string baseUrl;     // 不带结尾斜杠
        public string model;       // 默认模型名
        public string displayName; // 界面上显示的名字
        // The original default is part of the existing encrypted thread filename.
        // Do not rotate the storage identity on a catalog or model change.
        public string memoryModel;
        public string personaId;   // 指向 PersonaTable
    }
}
