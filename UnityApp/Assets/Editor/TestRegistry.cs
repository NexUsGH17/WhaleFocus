using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus.Ai
{
    // 纯数据检查，不发起网络请求。
    public static class TestRegistry
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new Exception(detail);
        }

        public static void Run()
        {
            int pass = 0, fail = 0;
            void Test(string name, Action run)
            {
                try { run(); pass++; Debug.Log("PASS " + name); }
                catch (Exception ex)
                {
                    fail++;
                    Debug.LogError("FAIL " + name + " " + ex.Message.Replace('\r', ' ').Replace('\n', ' '));
                }
            }

            Test("provider-count", () =>
                Check(ProviderRegistry.All.Count == 8, "服务商数量应为 8"));

            Test("provider-ids", () =>
            {
                var ids = new HashSet<string>();
                foreach (var provider in ProviderRegistry.All)
                {
                    Check(!string.IsNullOrWhiteSpace(provider.id), "服务商标识为空");
                    Check(ids.Add(provider.id), "重复标识 " + provider.id);
                    Check(ProviderRegistry.Find(provider.id) == provider, "查找不符 " + provider.id);
                }
            });

            Test("protocols", () =>
            {
                string[] ids = { "deepseek", "openai", "kimi", "qwen", "glm", "xai", "claude", "gemini" };
                var protocols = new HashSet<Protocol>();
                for (int i = 0; i < ids.Length; i++)
                {
                    var provider = ProviderRegistry.Find(ids[i]);
                    Check(provider != null, "缺少服务商 " + ids[i]);
                    var expected = i < 6 ? Protocol.OpenAiCompat :
                        i == 6 ? Protocol.Anthropic : Protocol.Gemini;
                    Check(provider.protocol == expected, "协议不符 " + ids[i]);
                    Check(ProviderRegistry.All[i].id == ids[i], "顺序不符 " + ids[i]);
                    protocols.Add(provider.protocol);
                }
                Check(protocols.Count == 3, "三种协议未全部出现");
            });

            Test("base-urls", () =>
            {
                foreach (var provider in ProviderRegistry.All)
                    Check(provider.baseUrl != null &&
                        provider.baseUrl.StartsWith("https://", StringComparison.Ordinal) &&
                        !provider.baseUrl.EndsWith("/", StringComparison.Ordinal),
                        "地址格式不符 " + provider.id);
            });

            Test("models", () =>
            {
                var models = new HashSet<string>();
                foreach (var provider in ProviderRegistry.All)
                {
                    Check(!string.IsNullOrWhiteSpace(provider.model), "模型为空 " + provider.id);
                    Check(models.Add(provider.model), "模型重复 " + provider.model);
                }
            });

            Test("persona-links", () =>
            {
                foreach (var provider in ProviderRegistry.All)
                {
                    Check(!string.IsNullOrWhiteSpace(provider.personaId), "人格标识为空 " + provider.id);
                    var persona = PersonaTable.Find(provider.personaId);
                    Check(persona != null && persona.id == provider.personaId,
                        "人格关联不符 " + provider.id);
                }
            });

            Test("persona-data", () =>
            {
                Check(PersonaTable.All.Count == 8, "人格数量应为 8");
                var ids = new HashSet<string>();
                foreach (var persona in PersonaTable.All)
                {
                    Check(!string.IsNullOrWhiteSpace(persona.id) && ids.Add(persona.id), "人格标识为空或重复");
                    Check(!string.IsNullOrWhiteSpace(persona.name), "角色名为空 " + persona.id);
                    Check(!string.IsNullOrWhiteSpace(persona.appellation), "称呼为空 " + persona.id);
                    Check(!string.IsNullOrWhiteSpace(persona.tone), "语气为空 " + persona.id);
                    Check(!string.IsNullOrWhiteSpace(persona.opening), "开场白为空 " + persona.id);
                    Check(persona.avoid != null && persona.avoid.Length >= 1 && persona.avoid.Length <= 3,
                        "禁则数量不符 " + persona.id);
                    foreach (var rule in persona.avoid)
                        Check(!string.IsNullOrWhiteSpace(rule), "禁则为空 " + persona.id);
                }
            });

            Test("lookup-filter", () =>
            {
                Check(ProviderRegistry.Find("nope") == null, "未知服务商应返回 null");
                Check(PersonaTable.Find("nope") == null, "未知人格应返回 null");
                var providers = ProviderRegistry.ByProtocol(Protocol.Anthropic);
                Check(providers.Count == 1 && providers[0].id == "claude", "Anthropic 筛选不符");
                foreach (Protocol protocol in Enum.GetValues(typeof(Protocol)))
                {
                    var filtered = ProviderRegistry.ByProtocol(protocol);
                    int index = 0;
                    foreach (var provider in ProviderRegistry.All)
                    {
                        if (provider.protocol != protocol) continue;
                        Check(index < filtered.Count && filtered[index] == provider, "筛选顺序不符 " + protocol);
                        index++;
                    }
                    Check(index == filtered.Count, "筛选数量不符 " + protocol);
                }
            });

            Debug.Log("REG TEST pass=" + pass + " fail=" + fail);
        }
    }
}
