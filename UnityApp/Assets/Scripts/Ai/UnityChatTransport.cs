using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine.Networking;

namespace WhaleFocus.Ai
{
    public class UnityChatTransport : IChatTransport
    {
        readonly int timeoutSeconds;
        UnityWebRequest active;
        internal int Generation { get; private set; }

        public UnityChatTransport(int timeoutSeconds = 30) { this.timeoutSeconds = timeoutSeconds; }
        public UnityChatTransport(ChatConfig cfg) : this(cfg.timeoutSeconds) { }

        public void Cancel()
        {
            Generation++;
            var request = active;
            active = null;
            request?.Abort();
        }

        // 保留 UTF-8 解码器状态，中文字符的字节可以分属两次收包。
        sealed class Receiver : DownloadHandlerScript
        {
            readonly Decoder decoder = Encoding.UTF8.GetDecoder();
            readonly char[] chars = new char[Encoding.UTF8.GetMaxCharCount(8192)];
            readonly StringBuilder pending = new StringBuilder();

            public Receiver() : base(new byte[8192]) { }

            protected override bool ReceiveData(byte[] data, int length)
            {
                if (length > 0)
                    pending.Append(chars, 0, decoder.GetChars(data, 0, length, chars, 0));
                return true;
            }

            protected override void CompleteContent()
            {
                pending.Append(chars, 0, decoder.GetChars(Array.Empty<byte>(), 0, 0, chars, 0, true));
            }

            public string Take()
            {
                string chunk = pending.ToString();
                pending.Clear();
                return chunk;
            }
        }

        static string SafeError(long code)
        {
            string reason=code==401?"请检查所选服务的 API Key":
                code==403?"当前账户没有访问权限":
                code==429?"请求过于频繁或额度不足，请稍后重试":
                code==404?"请检查模型名称和服务地址":
                code>=500?"模型服务暂时不可用，请稍后重试":
                code>=300 && code<400?"服务地址发生跳转，已停止请求":
                "请求未成功，请检查服务配置";
            return $"HTTP {code} · {reason}";
        }

        public IEnumerator Post(string url, string jsonBody, Dictionary<string, string> headers,
            Action<string> onChunk, Action<string> onError, Action onDone)
        {
            return Send(Generation, url, jsonBody, headers, onChunk, onError, onDone);
        }

        IEnumerator Send(int generation, string url, string body, Dictionary<string, string> headers,
            Action<string> onChunk, Action<string> onError, Action onDone)
        {
            if (generation != Generation) yield break;
            if (active != null)
            {
                onError?.Invoke("已有请求正在传输");
                yield break;
            }

            UnityWebRequest request = null;
            Receiver receiver = null;
            string error = null;

            try
            {
                try
                {
                    active = request = new UnityWebRequest(url, "POST");
                    request.timeout = timeoutSeconds;
                    request.redirectLimit = 0;
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    request.downloadHandler = receiver = new Receiver();
                    foreach (var header in headers) request.SetRequestHeader(header.Key, header.Value);
                    request.SendWebRequest();
                }
                catch (Exception ex) { error = ex.Message; }

                while (generation == Generation && error == null)
                {
                    try
                    {
                        bool done = request.isDone;
                        long code = request.responseCode;
                        if (code > 0 || done)
                        {
                            string chunk = receiver.Take();
                            if (code >= 200 && code < 300)
                            {
                                if (chunk.Length > 0) onChunk?.Invoke(chunk);
                            }
                            else
                            {
                                // API error bodies may echo a prompt or authentication data.
                                if(done && code>0)error=SafeError(code);
                            }
                        }
                        if (done)
                        {
                            if (error == null && request.result != UnityWebRequest.Result.Success)
                                error = request.error ?? "网络请求失败";
                            break;
                        }
                    }
                    catch (Exception ex) { error = ex.Message; }
                    if (generation == Generation && error == null) yield return null;
                }
            }
            finally
            {
                if (ReferenceEquals(active, request)) active = null;
                if (request != null)
                {
                    try { if (!request.isDone) request.Abort(); }
                    finally { request.Dispose(); }
                }
            }
            if (generation != Generation) yield break;
            if (error != null) onError?.Invoke(error);
            else onDone?.Invoke();
        }
    }
}
