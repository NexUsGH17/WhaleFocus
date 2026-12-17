using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace WhaleFocus.Ai
{
    public static class TestChatSession
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new Exception(detail);
        }

        static ChatSession ThreeRounds()
        {
            var session = new ChatSession("规则");
            for (int i = 1; i <= 3; i++)
            {
                session.AddUser("问" + i);
                session.AddAssistant("答" + i);
            }
            return session;
        }

        static void Expect(IReadOnlyList<ChatMessage> messages, params string[] texts)
        {
            Check(messages.Count == texts.Length, "消息数 " + messages.Count);
            for (int i = 0; i < texts.Length; i++)
            {
                Role role = i == 0 ? Role.System : i % 2 == 1 ? Role.User : Role.Assistant;
                Check(messages[i].role == role && messages[i].text == texts[i], "消息不符，位置 " + i);
            }
        }

        static void WithStore(Action<string, KeyStore> run)
        {
            // 每项测试独占临时目录，避免接触真实密钥。
            string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try { run(dir, new KeyStore(dir)); }
            finally { Directory.Delete(dir, true); }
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

            Test("system-first", () =>
            {
                var session = ThreeRounds();
                Check(session.BuildContext()[0].role == Role.System, "规则未置顶");
                Check(session.History.All(m => m.role != Role.System), "历史含规则");
                session.Clear();
                Expect(session.BuildContext(), "规则");
                Check(session.History.Count == 0, "历史未清空");
            });

            Test("three-rounds", () =>
                Expect(ThreeRounds().BuildContext(), "规则", "问1", "答1", "问2", "答2", "问3", "答3"));

            Test("message-limit", () =>
            {
                var session = ThreeRounds();
                session.MaxMessages = 5;
                Expect(session.BuildContext(), "规则", "问2", "答2", "问3", "答3");
                session.MaxMessages = 1;
                Expect(session.BuildContext(), "规则", "问3", "答3");
                session.AddUser("追问");
                Expect(session.BuildContext(), "规则", "问3", "答3", "追问");
            });

            Test("character-limit", () =>
            {
                var session = new ChatSession("规则") { MaxChars = 60 };
                for (int i = 0; i < 2; i++)
                {
                    session.AddUser(new string('旧', 16));
                    session.AddAssistant(new string('答', 16));
                }
                string question = new string('问', 36);
                session.AddUser(question);
                session.AddAssistant(new string('长', 50));
                const string suffix = "…（已截断）";
                Expect(session.BuildContext(), "规则", question, new string('长', 20 - suffix.Length) + suffix);
            });

            Test("stable-history", () =>
            {
                var session = ThreeRounds();
                session.MaxChars = 30;
                session.AddUser("再问");
                session.AddAssistant(new string('答', 40));
                var original = session.History.Select(m => new ChatMessage(m.role, m.text)).ToList();
                var first = session.BuildContext();
                var second = session.BuildContext();
                bool Same(IReadOnlyList<ChatMessage> a, IReadOnlyList<ChatMessage> b) =>
                    a.Count == b.Count && a.Zip(b, (x, y) => x.role == y.role && x.text == y.text).All(ok => ok);
                Check(Same(first, second), "连续调用结果不同");
                Check(Same(original, session.History), "历史内容发生变化");
            });

            Test("key-roundtrip", () => WithStore((dir, store) =>
            {
                const string key = "sk-测试密钥";
                store.Set("deepseek", key);
                store.Save();
                Check(!File.ReadAllText(store.FilePath).Contains(key), "文件含明文密钥");
                var loaded = new KeyStore(dir);
                loaded.Load();
                Check(loaded.Get("deepseek") == key, "密钥往返不一致");
            }));

            Test("corrupt-file", () => WithStore((dir, store) =>
            {
                store.Set("deepseek", "旧值");
                File.WriteAllText(store.FilePath, "{bad");
                int warnings = 0;
                void OnLog(string message, string stack, LogType type)
                {
                    if (type == LogType.Warning && message.Contains("KeyStore")) warnings++;
                }
                Application.logMessageReceived += OnLog;
                try { store.Load(); }
                finally { Application.logMessageReceived -= OnLog; }
                Check(warnings == 1 && !store.Has("deepseek") && store.Get("deepseek") == "",
                    "损坏后未清空或警告次数错误：" + warnings);
            }));

            Test("provider-remove", () => WithStore((dir, store) =>
            {
                store.Set("a", "一");
                store.Set("b", "二");
                store.Save();
                store.Load();
                Check(store.Get("a") == "一" && store.Get("b") == "二", "供应商密钥混淆");
                store.Remove("a");
                store.Save();
                var loaded = new KeyStore(dir);
                loaded.Load();
                Check(!loaded.Has("a") && loaded.Get("a") == "" && loaded.Has("b") &&
                    loaded.Get("b") == "二", "删除结果错误");
            }));

            Debug.Log($"CHAT TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("会话测试失败");
        }
    }
}
