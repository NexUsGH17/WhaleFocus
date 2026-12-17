// Run the editor's actual provider fixtures against a fake transport.
using System;
using System.Text.Json;
namespace UnityEngine {
    static class JsonUtility {
        public static T FromJson<T>(string s)=>JsonSerializer.Deserialize<T>(s,new JsonSerializerOptions{IncludeFields=true});
    }
    static class Debug {
        public static void Log(string s){if(s.StartsWith("GEM"))Console.WriteLine(s);}
        public static void LogError(string s)=>Console.Error.WriteLine(s);
    }
}
namespace WhaleFocus.Ai {
    interface IChatCancellationState {bool IsCancelled{get;}}
    abstract class UnityChatTransport:IChatTransport {
        public int Generation=>0;
        public abstract System.Collections.IEnumerator Post(string url,string body,
            System.Collections.Generic.Dictionary<string,string> headers,Action<string> chunk,Action<string> error,Action done);
    }
    class CheckGemini {static void Main()=>TestGemini.Run();}
}
