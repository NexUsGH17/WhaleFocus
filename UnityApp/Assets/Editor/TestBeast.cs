using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WhaleFocus.Ai;

namespace WhaleFocus
{
    public static class TestBeast
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new Exception(detail);
        }

        static void Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new Exception("Expected " + typeof(T).Name);
        }

        static BeastSession Session(params string[] providers) =>
            new BeastSession("deepseek", providers.Length == 0 ? new[] { "openai" } : providers, "Big task");

        public static void Run()
        {
            int pass = 0, fail = 0;
            void Test(string name, Action run)
            {
                try { run(); pass++; Debug.Log("PASS Beast " + name); }
                catch (Exception ex)
                {
                    fail++;
                    Debug.LogError("FAIL Beast " + name + " " + ex.Message);
                }
            }

            Test("rule-1-worker-count", () =>
            {
                Throws<ArgumentOutOfRangeException>(() => new BeastSession("deepseek", new string[0], ""));
                Throws<ArgumentOutOfRangeException>(() => Session(Enumerable.Repeat("openai", 8).ToArray()));
                Check(Session().workers.Count == 1, "One worker");
                var seven = Session(Enumerable.Repeat("openai", 7).ToArray());
                Check(seven.workers.Count == 7 &&
                    seven.workers.Select(w => w.id).SequenceEqual(Enumerable.Range(0, 7).Select(i => "w" + i)),
                    "Seven distinct station IDs");
            });
            Test("rule-2-provider-validation", () =>
            {
                foreach (string invalid in new[] { "unknown", "", null })
                {
                    Throws<ArgumentException>(() => new BeastSession(invalid, new[] { "openai" }, ""));
                    Throws<ArgumentException>(() => Session(new[] { invalid }));
                }
                foreach (var provider in ProviderRegistry.All)
                {
                    var session = new BeastSession(provider.id, new[] { provider.id }, "Task");
                    Check(session.supervisorProviderId == provider.id &&
                        session.workers[0].providerId == provider.id && session.bigTask == "Task", "Registered provider");
                }
            });
            Test("rule-3-start", () =>
            {
                var session = Session("openai", "gemini", "claude");
                Check(session.workers.All(w => w.state == WorkerState.Idle), "Initially idle");
                session.Start();
                Check(session.workers.All(w => w.state == WorkerState.Thinking && w.attempts == 1), "Thinking");
                session.Start();
                Check(session.workers.All(w => w.attempts == 1), "Start is idempotent");
            });
            Test("rule-4-completion-guards", () =>
            {
                foreach (WorkerState state in Enum.GetValues(typeof(WorkerState)))
                {
                    var session = Session();
                    var worker = session.workers[0];
                    worker.state = state;
                    worker.output = "old";
                    session.CompleteWorker("openai", "new");
                    bool valid = state == WorkerState.Thinking || state == WorkerState.Working;
                    Check(worker.state == (valid ? WorkerState.Done : state) &&
                        worker.output == (valid ? "new" : "old"), "Completion from " + state);
                }
            });
            Test("rule-5-completion-output", () =>
            {
                var session = Session("openai", "gemini");
                session.Start();
                session.CompleteWorker("openai", "Result\n第二行");
                Check(session.workers[0].state == WorkerState.Done &&
                    session.workers[0].output == "Result\n第二行" &&
                    session.workers[1].state == WorkerState.Thinking, "Output and isolation");
            });
            Test("rule-6-whip-guards-counts", () =>
            {
                foreach (WorkerState state in Enum.GetValues(typeof(WorkerState)))
                {
                    var session = Session();
                    var worker = session.workers[0];
                    worker.state = state;
                    worker.attempts = 3;
                    worker.whips = 2;
                    session.Whip("openai");
                    bool valid = state == WorkerState.Done || state == WorkerState.Rejected;
                    Check(worker.state == (valid ? WorkerState.Rejected : state) &&
                        worker.attempts == (valid ? 4 : 3) && worker.whips == (valid ? 3 : 2), "Whip from " + state);
                }
            });
            Test("rule-7-rejection-reason", () =>
            {
                var session = Session();
                session.Start();
                session.CompleteWorker("w0", "Draft");
                session.Approve("w0");
                session.Reject("openai", "Missing evidence");
                var worker = session.workers[0];
                Check(worker.state == WorkerState.Rejected && worker.rejectionReason == "Missing evidence" &&
                    !worker.approved && worker.whips == 1 && worker.attempts == 2, "Rejection recorded");
            });
            Test("rule-8-all-done", () =>
            {
                var session = Session("openai", "gemini");
                Check(!session.AllDone, "Idle is not done");
                session.Start();
                Check(!session.AllDone, "Thinking is not done");
                session.CompleteWorker("w0", "A");
                Check(!session.AllDone, "Partial completion");
                session.CompleteWorker("w1", "B");
                Check(session.AllDone, "All done before approval");
                session.Whip("w1");
                Check(!session.AllDone, "Rejected is not done");
            });
            Test("rule-9-summary-approval", () =>
            {
                var session = Session("openai", "gemini");
                session.Start();
                session.Approve("w1");
                Check(!session.workers[1].approved, "Cannot approve unfinished work");
                session.CompleteWorker("w0", "A");
                session.CompleteWorker("w1", "B");
                session.Approve("w0");
                Check(session.Summary().Contains("w0 provider=openai state=Done approved=yes") &&
                    session.Summary().Contains("w1 provider=gemini state=Done approved=no"), "Per-worker approval");
                session.Reject("w0", "Revise");
                Check(session.Summary().Contains("approved=no reason=Revise"), "Summary rejection");
            });
            Test("rule-10-unknown-worker", () =>
                Throws<KeyNotFoundException>(() => Session().Whip("missing")));
            Test("retry-cycle", () =>
            {
                var session = Session("openai", "gemini");
                session.Start();
                session.CompleteWorker("w0", "Old");
                session.CompleteWorker("w1", "Keep");
                session.Approve("w1");
                session.Whip("w0");
                session.Start();
                Check(session.workers[0].state == WorkerState.Thinking && session.workers[0].attempts == 2 &&
                    session.workers[1].state == WorkerState.Done && session.workers[1].approved, "Retry dispatch");
                session.CompleteWorker("w0", "Revised");
                session.Approve("w0");
                Check(session.AllDone && session.workers.All(w => w.approved) &&
                    session.workers[0].output == "Revised", "Retry accepted");
            });
            Test("duplicate-provider-stations", () =>
            {
                var session = Session("openai", "openai");
                session.Start();
                Throws<ArgumentException>(() => session.CompleteWorker("openai", "Ambiguous"));
                session.CompleteWorker("w1", "Second");
                session.Whip("w1");
                Check(session.workers[0].state == WorkerState.Thinking && session.workers[0].whips == 0 &&
                    session.workers[1].state == WorkerState.Rejected && session.workers[1].whips == 1, "ID isolation");
            });

            Debug.Log($"BEAST TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("Beast tests failed");
        }
    }
}
