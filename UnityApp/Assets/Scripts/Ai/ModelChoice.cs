using System;
using System.Collections.Generic;

namespace WhaleFocus.Ai
{
    // Persist only identifiers. Endpoints, protocols and credentials never come from this file.
    [Serializable]
    public sealed class ModelChoice
    {
        public string providerId, chatModel, chatEffort, agentModel, agentEffort;

        public static ModelChoice Read(List<ModelChoice> list, ProviderConfig pc)
        {
            var saved = list?.Find(x => x != null && x.providerId == pc.id);
            var models = ModelCatalog.Models(pc.id);
            var result = new ModelChoice { providerId = pc.id };
            result.chatModel = ModelCatalog.Valid(models, saved?.chatModel, pc.model);
            result.agentModel = ModelCatalog.Valid(models, saved?.agentModel, pc.model);
            result.chatEffort = ModelCatalog.Normalize(result.chatModel, saved?.chatEffort);
            result.agentEffort = ModelCatalog.Normalize(result.agentModel, saved?.agentEffort);
            return result;
        }

        public void Put(List<ModelChoice> list)
        {
            string id = providerId;
            list.RemoveAll(x => x == null || x.providerId == id);
            list.Add((ModelChoice)MemberwiseClone());
        }

        public void Apply(ChatConfig cfg)
        {
            cfg.providerId = providerId;
            cfg.model = chatModel;
            cfg.effort = chatEffort;
            cfg.agentModel = agentModel;
            cfg.agentEffort = agentEffort;
        }
    }

    public static class ModelCatalog
    {
        public static string[] Models(string id)
        {
            switch (id)
            {
                case "deepseek": return new[] { "deepseek-flash", "deepseek-v4-pro" };
                case "openai": return new[] { "gpt-4o-mini", "gpt-4.1-mini", "gpt-5-mini", "gpt-5" };
                case "kimi": return new[] { "kimi-k3", "kimi-k3.1-pro", "kimi-k3.1-pro-highspeed" };
                case "qwen": return new[] { "qwen3.7-plus", "qwen3.6-plus", "qwen3.8-flash", "qwen4-max" };
                case "glm": return new[] { "glm-5.3-flash", "glm-5.3-flashx", "glm-5.4" };
                case "xai": return new[] { "grok-4.7", "grok-4.6", "grok-4.5" };
                case "claude": return new[] { "claude-opus-5-5", "claude-sonnet-4-6", "claude-opus-4-6" };
                case "gemini": return new[] { "gemini-3.1-flash-lite", "gemini-3.5-flash", "gemini-4-neon" };
                default: return Array.Empty<string>();
            }
        }

        public static string[] Efforts(string model)
        {
            if (string.IsNullOrEmpty(model) || model.StartsWith("gpt-4")) return new[] { "" };
            if (model == "qwen4-max") return new[] { "off", "low", "high", "max", "" };
            if (model.StartsWith("qwen")) return new[] { "off", "on", "" };
            if (model.StartsWith("deepseek-")) return new[] { "off", "low", "high", "max", "" };
            if (model.StartsWith("kimi-") || model.StartsWith("glm-")) return new[] { "low", "high", "max", "" };
            return new[] { "low", "medium", "high", "" };
        }

        public static string Label(string value)
        {
            switch (value)
            {
                case "off": return "关闭";
                case "on": return "开启";
                case "low": return "低";
                case "medium": return "中";
                case "high": return "高";
                case "max": return "最高";
                default: return "默认";
            }
        }

        public static string Valid(string[] options, string value, string fallback) =>
            Array.IndexOf(options, value) >= 0 ? value : fallback;

        public static string Normalize(string model, string effort)
        {
            var levels = Efforts(model);
            return Valid(levels, effort, levels[0]);
        }

        // Only reject unambiguous vendor-specific formats. A generic key cannot identify a provider.
        public static bool Matches(string id, string value)
        {
            if (string.IsNullOrEmpty(value)) return true;
            if (value.StartsWith("xai-", StringComparison.Ordinal)) return id == "xai";
            if (value.StartsWith("sk-ms-", StringComparison.Ordinal)) return id == "kimi";
            if (value.StartsWith("sk-sp-", StringComparison.Ordinal)) return id == "qwen";
            if (value.StartsWith("sk-ant-", StringComparison.Ordinal)) return id == "claude";
            if (value.StartsWith("sk-proj-", StringComparison.Ordinal)) return id == "openai";
            if (value.StartsWith("AQ.", StringComparison.Ordinal) || value.StartsWith("AIza", StringComparison.Ordinal)) return id == "gemini";
            if (System.Text.RegularExpressions.Regex.IsMatch(value, @"^[a-fA-F0-9]{32}\.[a-zA-Z0-9_-]+$")) return id == "glm";
            return true;
        }
    }
}
