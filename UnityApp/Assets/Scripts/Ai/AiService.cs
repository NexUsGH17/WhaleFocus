using System;
using System.Collections;
using UnityEngine;

namespace WhaleFocus.Ai
{
    /// <summary>
    /// 把「面板输入 → 会话 → provider 流 → 面板」串起来的那一层。
    /// 只管调度，不碰网络细节（transport）也不碰协议（provider）。
    /// </summary>
    public class AiService : MonoBehaviour
    {
        public ChatPanel panel;
        public ChatSession session;
        public ChatConfig config;
        public IChatProvider provider;
        public IChatTransport transport;

        public bool Busy { get; private set; }
        int generation;
        void Invalidate()
        {
            generation++;
            if(Busy && transport is UnityChatTransport active)active.Cancel();
            Busy=false;
            Mouth.Reset();
        }
        bool Intercept(string text)
        {
            if(text.Trim()=="/stop"){
                panel.InputText="";
                if(Busy){
                    Invalidate();
                    panel.ShowError("已停止回复，可点此重试");
                }
                return true;
            }
            if(LocalControl?.Invoke(text)==true){panel.InputText="";return true;}
            return Busy;
        }
        public event Action<string> Failed;

        public event Action UserSpoke, ProviderChanged;
        public event Action<string> Answered;
        internal event Action<string> ReplyChunk;
        internal readonly SpeechPace Mouth=new SpeechPace();
        string lastUser,opening;
        internal string CompanionStyle;
        DateTime openingUntil;
        internal Func<string,bool> LocalControl;
        public string CharacterId {get;private set;}
        public string PreferredName { get; private set; } = UserAddress.Default;

        public void SetPreferredName(string value)
        {
            string name = UserAddress.Normalize(value);
            if (PreferredName == name) return;
            PreferredName = name;
            // Refresh the system message only. Keep history, drafts, retries and
            // in-flight responses intact, including on a name-only settings save.
            if (session != null)
                session.SystemPrompt = Initiative.PersonaPrompt(PersonaTable.Find(CharacterId), PreferredName);
        }

        public string CharacterScope {get;private set;}
        public event Action<string> CompletedUserTurn;
        public void RememberOpening(string text) { opening=text; openingUntil=DateTime.UtcNow.AddMinutes(30); }

        /// <summary>协程执行器；默认 StartCoroutine。编辑器测试里换成同步泵，走的仍是真实 Send 路径。</summary>
        public Action<IEnumerator> runner;

        void Launch(IEnumerator co)
        {
            if (runner != null) runner(co); else StartCoroutine(co);
        }

        void Awake() { Bind(); }

        /// <summary>幂等接线：场景里字段填好后再调一次也安全。</summary>
        public void Bind()
        {
            if (panel == null) return;
            panel.OnSend -= Send;
            panel.OnRetry -= Retry;
            panel.Intercept=Intercept;
            panel.OnSend += Send;
            panel.OnRetry += Retry;
        }

        void OnDestroy()
        {
            Invalidate();
            if (panel == null) return;
            panel.Intercept=null;
            panel.OnSend -= Send;
            panel.OnRetry -= Retry;
        }

        /// <summary>换 provider = 换人：就地改 config（transport 共用同一份），按协议换实例，清空对话。</summary>
        public void ApplyProvider(ProviderConfig pc, string apiKey, string preferredName = null, ModelChoice choice = null)
        {
            if (pc == null) return;
            Invalidate();
            if (config == null) config = new ChatConfig();
            config.baseUrl = pc.baseUrl;
            (choice ?? ModelChoice.Read(null, pc)).Apply(config);
            config.apiKey = ModelCatalog.Matches(pc.id, apiKey) ? apiKey ?? "" : "";
            config.timeoutSeconds = 75;

            switch (pc.protocol)
            {
                case Protocol.Anthropic: provider = new AnthropicProvider(); break;
                case Protocol.Gemini: provider = new GeminiProvider(); break;
                default: provider = new OpenAiCompatProvider(); break;
            }

            var persona = PersonaTable.Find(pc.personaId);
            CharacterId=pc.personaId;
            CharacterScope=pc.id+"|"+pc.personaId+"|"+pc.baseUrl+"|"+(pc.memoryModel ?? pc.model);
            if (preferredName != null) PreferredName = UserAddress.Normalize(preferredName);
            string prompt=Initiative.PersonaPrompt(persona, PreferredName);
            if (session == null) session = new ChatSession(prompt);
            else { session.Clear(); session.SystemPrompt = prompt; }
            lastUser = opening = null;
            ProviderChanged?.Invoke();
            panel?.Clear();
        }

        public void Send(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if(LocalControl?.Invoke(text)==true)return;
            // 面板已经把用户气泡加上了，下面每条拒绝都必须给可见反馈，不能静默
            if (Busy) { Fail("上一句还在回复中，稍等一下再发"); return; }
            if (!Ready()) { Fail("AI 未配置：缺少 provider / transport / 会话"); return; }
            if (config.IsPlan) { Fail("千问 Token Plan 仅用于交互式 Agent。聊天请填写百炼按量密钥。"); return; }
            UserSpoke?.Invoke();
            if (string.IsNullOrEmpty(config.apiKey)) { Fail("还没填 API Key：在设置里选模型并填写密钥"); return; }
            lastUser = text;
            Debug.Log("[WF] CHAT send len=" + text.Length + " provider=" + provider.GetType().Name);
            Launch(Run(text, true));
        }

        /// <summary>重试上一次没发出去的那句，不重复加用户气泡。</summary>
        public void Retry()
        {
            if (Busy || string.IsNullOrEmpty(lastUser)) return;
            if (!Ready()) { Fail("AI 未配置：缺少 provider / transport / 会话"); return; }
            Launch(Run(lastUser, false));
        }

        void Fail(string msg)
        {
            if(!string.IsNullOrEmpty(config?.apiKey) && msg!=null)msg=msg.Replace(config.apiKey,"[已隐藏]");
            Debug.LogWarning("[WF] CHAT request failed");
            panel?.ShowError(msg);
            Failed?.Invoke(msg);
        }

        bool Ready() { return provider != null && transport != null && session != null && config != null; }

        IEnumerator Run(string text, bool appendUser)
        {
            int turn=generation;
            Busy = true;
            Mouth.Reset();
            bool complete=false;
            try
            {
                if (appendUser) session.AddUser(text);
                panel?.BeginAssistant();

                string acc = "";
                string err = null;
                var context=session.BuildContext();
                if(!string.IsNullOrEmpty(CompanionStyle))
                    context[0]=new ChatMessage(Role.System,context[0].text+CompanionStyle);
                // Only the next reply needs the opening. Keep the real transcript intact.
                if(!string.IsNullOrEmpty(opening) && DateTime.UtcNow<openingUntil && context.Count>1)
                {
                    context.Insert(context.Count-1,new ChatMessage(Role.Assistant,opening));
                    context.Insert(context.Count-2,new ChatMessage(Role.User,"（此前你主动开口，以下是当时的原话。）"));
                }
                yield return provider.StreamChat(config, context, transport,
                    delta => { if(turn!=generation)return; acc += delta; panel?.AppendDelta(delta); ReplyChunk?.Invoke(delta); },
                    e => { err = e; },
                    () => { });

                if(turn!=generation)yield break;
                if (err == null && string.IsNullOrWhiteSpace(acc))
                    err = "她没有回复（空响应或请求被中断），点这里重试";
                if (err != null)
                {
                    Fail(err);
                }
                else
                {
                    panel?.EndAssistant();
                    session.AddAssistant(acc);
                    opening=null;
                    CompletedUserTurn?.Invoke(text);
                    Answered?.Invoke(acc);
                    complete=true;
                }
            }
            finally
            {
                if(turn==generation){
                    if(!complete)Mouth.Reset();
                    Busy = false;
                }
            }
        }

        /// <summary>batchmode / 编辑器测试用：手动泵协程（编辑模式不会自动跑 StartCoroutine）。</summary>
        public IEnumerator RunForTest(string text, bool appendUser)
        {
            yield return Run(text, appendUser);
        }
    }
}
