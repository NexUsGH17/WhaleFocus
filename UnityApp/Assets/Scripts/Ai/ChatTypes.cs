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
        public string providerId, effort, agentModel, agentEffort;
        public bool IsPlan => providerId == "qwen" && apiKey != null &&
            apiKey.StartsWith("sk-sp-", System.StringComparison.Ordinal);
        public bool IsAgent { get; private set; }
        public int maxTokens = 512;
        // Reasoning tokens count against the completion limit on these models.
        public int OutputLimit => maxTokens + (string.IsNullOrEmpty(providerId) || effort == "off" ||
            (model ?? "").StartsWith("gpt-4") ? 0 :
            effort == "max" ? 8192 : effort == "high" ? 4096 : 2048);

        public ChatConfig ForAgent()
        {
            var copy = (ChatConfig)MemberwiseClone();
            copy.IsAgent = true;
            if (!string.IsNullOrEmpty(agentModel)) {
                copy.model = agentModel;
                copy.effort = agentEffort;
            }
            if (IsPlan) copy.baseUrl = "https://token-plan.cn-beijing.maas.aliyuncs.com/compatible-mode/v1";
            copy.maxTokens = 1500;
            copy.temperature = .2f;
            copy.timeoutSeconds = 90;
            return copy;
        }

        public ChatConfig ForCompanion(int tokens)
        {
            var copy = (ChatConfig)MemberwiseClone();
            copy.maxTokens = tokens;
            copy.timeoutSeconds = 40;
            return copy;
        }
        public float temperature = 0.8f;
        public int timeoutSeconds = 30;
    }
}
