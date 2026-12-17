namespace WhaleFocus.Ai
{
    public interface IChatTransport
    {
        // 把请求发出去，每收到一段文本就回调 onChunk；正常结束 onDone；失败 onError(可读错误)
        System.Collections.IEnumerator Post(string url, string jsonBody,
            System.Collections.Generic.Dictionary<string, string> headers,
            System.Action<string> onChunk, System.Action<string> onError, System.Action onDone);
    }

    public interface IChatProvider
    {
        string Id { get; }
        System.Collections.IEnumerator StreamChat(ChatConfig cfg,
            System.Collections.Generic.IList<ChatMessage> messages,
            IChatTransport transport,
            System.Action<string> onDelta, System.Action<string> onError, System.Action onDone);
    }
}
