using System;
using System.Collections.Generic;
using System.Text;
using WhaleFocus.Ai;

namespace WhaleFocus
{
    public enum WorkerState { Idle, Thinking, Working, Done, Rejected }

    public class BeastTask
    {
        public string id, title, prompt;
    }

    public class BeastWorker
    {
        public string id;
        public string providerId;
        public WorkerState state;
        public string output;
        public int attempts;
        public int whips;
        public string rejectionReason;
        public bool approved;
    }

    // Pure orchestration state; execution and provider calls belong to the caller.
    public class BeastSession
    {
        public string supervisorProviderId;
        public List<BeastWorker> workers;
        public string bigTask;

        public BeastSession(string supervisor, IEnumerable<string> workerProviders, string bigTask)
        {
            if (workerProviders == null) throw new ArgumentNullException(nameof(workerProviders));
            var providers = new List<string>(workerProviders);
            if (providers.Count < 1 || providers.Count > 7)
                throw new ArgumentOutOfRangeException(nameof(workerProviders), "Expected 1–7 workers.");
            ValidateProvider(supervisor, nameof(supervisor));
            workers = new List<BeastWorker>();
            for (int i = 0; i < providers.Count; i++)
            {
                ValidateProvider(providers[i], nameof(workerProviders));
                workers.Add(new BeastWorker { id = "w" + i, providerId = providers[i] });
            }
            supervisorProviderId = supervisor;
            this.bigTask = bigTask;
        }

        static void ValidateProvider(string provider, string parameter)
        {
            if (ProviderRegistry.Find(provider) == null)
                throw new ArgumentException("Unknown provider: " + provider, parameter);
        }

        // IDs always identify one station. A provider is accepted only when unique.
        BeastWorker FindWorker(string workerProviderId)
        {
            foreach (var worker in workers)
                if (worker.id == workerProviderId) return worker;
            BeastWorker match = null;
            foreach (var worker in workers)
            {
                if (worker.providerId != workerProviderId) continue;
                if (match != null)
                    throw new ArgumentException("Ambiguous provider; use a worker ID.", nameof(workerProviderId));
                match = worker;
            }
            return match ?? throw new KeyNotFoundException("Unknown worker: " + workerProviderId);
        }

        public void Start()
        {
            foreach (var worker in workers)
            {
                if (worker.state == WorkerState.Idle)
                    worker.attempts++;
                else if (worker.state != WorkerState.Rejected)
                    continue;
                // Whip already counts the queued retry; dispatch does not count it twice.
                worker.state = WorkerState.Thinking;
            }
        }

        public void CompleteWorker(string workerProviderId, string output)
        {
            var worker = FindWorker(workerProviderId);
            if (worker.state != WorkerState.Thinking && worker.state != WorkerState.Working) return;
            worker.output = output;
            worker.state = WorkerState.Done;
            worker.approved = false;
        }

        public void Whip(string workerProviderId)
        {
            var worker = FindWorker(workerProviderId);
            if (worker.state != WorkerState.Done && worker.state != WorkerState.Rejected) return;
            worker.state = WorkerState.Rejected;
            worker.approved = false;
            worker.whips++;
            worker.attempts++;
        }

        public void Approve(string workerProviderId)
        {
            var worker = FindWorker(workerProviderId);
            if (worker.state != WorkerState.Done) return;
            worker.approved = true;
            worker.rejectionReason = null;
        }

        public void Reject(string workerProviderId, string reason)
        {
            var worker = FindWorker(workerProviderId);
            if (worker.state != WorkerState.Done && worker.state != WorkerState.Rejected) return;
            worker.rejectionReason = reason;
            Whip(worker.id);
        }

        public bool AllDone
        {
            get
            {
                foreach (var worker in workers)
                    if (worker.state != WorkerState.Done) return false;
                return workers.Count > 0;
            }
        }

        public string Summary()
        {
            var summary = new StringBuilder();
            foreach (var worker in workers)
            {
                summary.Append(worker.id).Append(" provider=").Append(worker.providerId)
                    .Append(" state=").Append(worker.state)
                    .Append(" approved=").Append(worker.approved ? "yes" : "no");
                if (!string.IsNullOrEmpty(worker.rejectionReason))
                    summary.Append(" reason=").Append(worker.rejectionReason);
                summary.AppendLine();
            }
            return summary.ToString();
        }
    }
}
