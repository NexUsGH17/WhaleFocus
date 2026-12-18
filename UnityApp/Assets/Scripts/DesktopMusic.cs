using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;

namespace WhaleFocus
{
    [Serializable]
    internal sealed class DesktopTrack
    {
#pragma warning disable 0649 // Populated by JsonUtility from the local Windows adapter.
        public string source, title, artist, error;
        public int token, index, count;
        public bool playing, canPlay, canPause, previous, next, seek;
        public long elapsed, duration;
#pragma warning restore 0649
    }

    // One adapter per open panel. Only this worker touches the process pipes.
    // Keep requests bounded even if the selected player stops responding.
    internal sealed class DesktopMusic : IDisposable
    {
        readonly object gate = new object();
        readonly string path;
        string request, reply;
        bool stopped, failed;
        internal DesktopMusic(string path)
        {
            this.path = path;
            new Thread(Run) { IsBackground = true, Name = "WhaleFocus music" }.Start();
        }

        internal bool Send(string command)
        {
            lock (gate) {
                if (stopped || failed || request != null) return false;
                request = command;
                Monitor.Pulse(gate);
                return true;
            }
        }

        internal bool Receive(out string data)
        {
            lock (gate) {
                data = reply;
                reply = null;
                return !failed;
            }
        }

        public void Dispose()
        {
            lock (gate) {
                stopped = true;
                request = reply = null;
                Monitor.Pulse(gate);
            }
        }

        void Run()
        {
            try {
                using (var proc = Process.Start(new ProcessStartInfo {
                    FileName = path, WorkingDirectory = Path.GetDirectoryName(path),
                    UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                    RedirectStandardInput = true, RedirectStandardOutput = true,
                    StandardOutputEncoding = new UTF8Encoding(false)
                })) {
                    try {
                        while (true) {
                            string command;
                            lock (gate) {
                                while (!stopped && request == null) Monitor.Wait(gate);
                                if (stopped) break;
                                command = request;
                                request = null;
                            }
                            byte[] bytes = Encoding.ASCII.GetBytes(command + "\n");
                            var pipe = proc.StandardInput.BaseStream;
                            pipe.Write(bytes, 0, bytes.Length);
                            pipe.Flush();
                            var read = proc.StandardOutput.ReadLineAsync();
                            if (!read.Wait(5000) || read.Result == null) throw new IOException();
                            lock (gate) {
                                if (stopped) break;
                                reply = read.Result;
                            }
                        }
                    } finally {
                        try { proc.StandardInput.Close(); } catch {}
                        if (!proc.WaitForExit(500)) proc.Kill();
                    }
                }
            } catch {
                lock (gate) failed = true;
            }
        }
    }
}
