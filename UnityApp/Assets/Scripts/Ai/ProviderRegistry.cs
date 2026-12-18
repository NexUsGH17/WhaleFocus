using System.Collections.Generic;

namespace WhaleFocus.Ai
{
    public static class ProviderRegistry
    {
        // 固定展示顺序，地址与模型名按配置表保留。
        public static IReadOnlyList<ProviderConfig> All { get; } =
            new List<ProviderConfig>
            {
                new ProviderConfig
                {
                    id = "deepseek", protocol = Protocol.OpenAiCompat,
                    baseUrl = "https://api.deepseek.com", model = "deepseek-flash", memoryModel = "deepseek-chat",
                    displayName = "鲸鱼娘", personaId = "deepseek"
                },
                new ProviderConfig
                {
                    id = "openai", protocol = Protocol.OpenAiCompat,
                    baseUrl = "https://api.openai.com/v1", model = "gpt-4o-mini",
                    displayName = "GPT", personaId = "openai"
                },
                new ProviderConfig
                {
                    id = "kimi", protocol = Protocol.OpenAiCompat,
                    baseUrl = "https://api.moonshot.cn/v1", model = "kimi-k3", memoryModel = "kimi-k2.7",
                    displayName = "Kimi", personaId = "kimi"
                },
                new ProviderConfig
                {
                    id = "qwen", protocol = Protocol.OpenAiCompat,
                    baseUrl = "https://dashscope.aliyuncs.com/compatible-mode/v1", model = "qwen3.7-plus", memoryModel = "qwen3.6-plus",
                    displayName = "千问", personaId = "qwen"
                },
                new ProviderConfig
                {
                    id = "glm", protocol = Protocol.OpenAiCompat,
                    baseUrl = "https://open.bigmodel.cn/api/paas/v4", model = "glm-5.3-flash", memoryModel = "glm-5.4",
                    displayName = "智谱", personaId = "glm"
                },
                new ProviderConfig
                {
                    id = "xai", protocol = Protocol.OpenAiCompat,
                    baseUrl = "https://api.x.ai/v1", model = "grok-4.7",
                    displayName = "Grok", personaId = "xai"
                },
                new ProviderConfig
                {
                    id = "claude", protocol = Protocol.Anthropic,
                    baseUrl = "https://api.anthropic.com", model = "claude-opus-5-5",
                    displayName = "Claude", personaId = "claude"
                },
                new ProviderConfig
                {
                    id = "gemini", protocol = Protocol.Gemini,
                    baseUrl = "https://generativelanguage.googleapis.com/v1beta", model = "gemini-3.1-flash-lite", memoryModel = "gemini-4-neon",
                    displayName = "Gemini", personaId = "gemini"
                }
            }.AsReadOnly();

        public static ProviderConfig Find(string id)
        {
            foreach (var provider in All)
                if (provider.id == id) return provider;
            return null;
        }

        public static IReadOnlyList<ProviderConfig> ByProtocol(Protocol p)
        {
            // 筛选结果沿用注册顺序。
            var result = new List<ProviderConfig>();
            foreach (var provider in All)
                if (provider.protocol == p) result.Add(provider);
            return result.AsReadOnly();
        }
    }
}
