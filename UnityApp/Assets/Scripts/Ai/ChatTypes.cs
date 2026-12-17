namespace WhaleFocus.Ai
{
    public enum Role { System, User, Assistant }

    public class ChatMessage
    {
        public Role role;
        public string text;
        public ChatMessage() { }
        public ChatMessage(Role r, string t) { role = r; text = t; }
    }

    public class ChatConfig
    {
        public string baseUrl = "https://api.deepseek.com";
        public string apiKey = "";
        public string model = "deepseek-chat";
        public int maxTokens = 512;
        public float temperature = 0.8f;
        public int timeoutSeconds = 30;
    }
}
