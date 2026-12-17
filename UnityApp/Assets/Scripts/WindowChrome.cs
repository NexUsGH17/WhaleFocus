using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WhaleFocus
{
    /// <summary>
    /// 桌面常驻窗口：置顶（F9 切换）+ 记住位置/大小。
    /// 只在 Windows 播放器里生效；编辑器与 batchmode 一律跳过，避免动到编辑器窗口。
    /// </summary>
    public class WindowChrome : MonoBehaviour
    {
        const int GWL_STYLE = -16;
        const long WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000,
            WS_MINIMIZEBOX = 0x00020000, WS_MAXIMIZEBOX = 0x00010000, WS_SYSMENU = 0x00080000;

        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)] static extern IntPtr GetWindowLongPtr64(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)] static extern int GetWindowLong32(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] static extern IntPtr SetWindowLongPtr64(IntPtr window, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)] static extern int SetWindowLong32(IntPtr window, int index, int value);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] static extern bool AdjustWindowRectEx(ref RECT rect, int style, bool menu, int exStyle);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref RECT rect, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr monitor, ref MONITORINFO info);

        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        const uint SWP_NOSIZE = 0x0001;
        const uint SWP_NOMOVE = 0x0002;
        const uint SWP_NOZORDER = 0x0004;
        const uint SWP_NOACTIVATE = 0x0010;
        const uint SWP_SHOWWINDOW = 0x0040;
        const uint SWP_FRAMECHANGED = 0x0020;

        const string KeyX = "wf.win.x", KeyY = "wf.win.y", KeyTop = "wf.win.top";

        IntPtr hwnd;
        bool topmost = true;
        float saveTimer;
        bool dragging, framed, diagnostic;
        POINT dragCursor;
        const string KeyW="wf.win.width", KeyH="wf.win.height", KeyMax="wf.win.max";
        bool lastMaximized;
        RECT dragRect;
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        long Style() => IntPtr.Size == 8 ? GetWindowLongPtr64(hwnd, GWL_STYLE).ToInt64()
            : GetWindowLong32(hwnd, GWL_STYLE);
        IntPtr SetStyle(long style) => IntPtr.Size == 8
            ? SetWindowLongPtr64(hwnd, GWL_STYLE, new IntPtr(style))
            : new IntPtr(SetWindowLong32(hwnd, GWL_STYLE, unchecked((int)style)));

        void Awake()
        {
            if (!Active()) { enabled = false; return; }
            try
            {
                using (var process = System.Diagnostics.Process.GetCurrentProcess())
                {
                    hwnd = GetActiveWindow();
                    GetWindowThreadProcessId(hwnd, out uint id);
                    if (hwnd == IntPtr.Zero || id != (uint)process.Id) hwnd = process.MainWindowHandle;
                    GetWindowThreadProcessId(hwnd, out id);
                    if (id != (uint)process.Id) hwnd = IntPtr.Zero;
                }
            }
            catch (Exception e) { Debug.LogWarning("[WF] Window degraded: " + e.Message); }
            if (hwnd == IntPtr.Zero) { Debug.LogWarning("[WF] 找不到窗口句柄，窗口常驻不生效"); enabled = false; return; }

            diagnostic=AppBootstrap.HasArg("-wfSmoke");
            topmost = !diagnostic && PlayerPrefs.GetInt(KeyTop, 1) == 1;
            savedTop = topmost;
            if (!Screen.fullScreen) RestoreWindow();
            ApplyTopmost();
        }

        // Use the real caption and system menu. This also gives Windows control
        // of snap, title-bar double-click, keyboard shortcuts and accessibility.
        void RestoreWindow()
        {
            framed = true;
            if (IsZoomed(hwnd) || IsIconic(hwnd)) ShowWindow(hwnd, 9);
            long style = Style();
            long normal = (style & ~0x80000000L) | WS_CAPTION | WS_SYSMENU |
                          WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX;
            if (style != 0 && style != normal)
                SetStyle(unchecked((int)normal));
            if (!GetWindowRect(hwnd, out var r)) return;
            var size = new RECT { Right=1600, Bottom=900 };
            AdjustWindowRectEx(ref size, unchecked((int)normal), false, 0);
            int w = Mathf.Clamp(PlayerPrefs.GetInt(KeyW, size.Right-size.Left), 640, 16384);
            int h = Mathf.Clamp(PlayerPrefs.GetInt(KeyH, size.Bottom-size.Top), 400, 16384);
            bool positioned = PlayerPrefs.HasKey(KeyX) && PlayerPrefs.HasKey(KeyY);
            int x = Mathf.Clamp(PlayerPrefs.GetInt(KeyX,r.Left),-100000,100000);
            int y = Mathf.Clamp(PlayerPrefs.GetInt(KeyY,r.Top),-100000,100000);
            var desired = new RECT { Left=x, Top=y, Right=x+w, Bottom=y+h };
            var info = new MONITORINFO { Size=Marshal.SizeOf(typeof(MONITORINFO)) };
            if (GetMonitorInfoW(MonitorFromRect(ref desired, 2), ref info))
            {
                var a = info.Work;
                int aw = a.Right-a.Left, ah = a.Bottom-a.Top;
                float fit = Mathf.Min(1f, Mathf.Min((float)aw/w, (float)ah/h));
                w = Mathf.FloorToInt(w*fit);
                h = Mathf.FloorToInt(h*fit);
                x = positioned ? Mathf.Clamp(x,a.Left,a.Right-w) : a.Left+(aw-w)/2;
                y = positioned ? Mathf.Clamp(y,a.Top,a.Bottom-h) : a.Top+(ah-h)/2;
            }
            SetWindowPos(hwnd,IntPtr.Zero,x,y,w,h,SWP_FRAMECHANGED | SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            lastMaximized = PlayerPrefs.GetInt(KeyMax,0)==1;
            ShowWindow(hwnd,lastMaximized ? 3 : 5);
            Debug.Log($"[WF] Window frame ready caption={((Style() & WS_CAPTION) == WS_CAPTION)} size={w}x{h}");
        }

        bool OverControl()
        {
            if (EventSystem.current == null) return false;
            hits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Input.mousePosition }, hits);
            foreach (var hit in hits)
                if (hit.gameObject.GetComponentInParent<Selectable>() != null ||
                    hit.gameObject.GetComponentInParent<ScrollRect>() != null) return true;
            return false;
        }

        void UpdateDrag()
        {
            if (!Application.isFocused || !IsWindowVisible(hwnd)) { EndDrag(); return; }
            if (dragging && !Input.GetMouseButton(1)) EndDrag();
            if (!GetCursorPos(out var cursor) || !GetWindowRect(hwnd, out var rect)) return;
            if (Input.GetMouseButtonDown(1) && !IsZoomed(hwnd) && !OverControl())
            {
                dragging = true;
                dragCursor = cursor;
                dragRect = rect;
            }
            if (dragging && !SetWindowPos(hwnd, IntPtr.Zero,
                dragRect.Left + cursor.X - dragCursor.X, dragRect.Top + cursor.Y - dragCursor.Y,
                0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE))
            {
                EndDrag();
                Debug.LogWarning("[WF] Window drag failed");
            }
        }

        void EndDrag()
        {
            if (!dragging) return;
            dragging = false;
            Save(true);
        }

        static bool Active()
        {
            return Application.isPlaying && !Application.isBatchMode && Application.platform == RuntimePlatform.WindowsPlayer;
        }

        int originalSync=-1,originalFps,originalAA;
        int budget=-1, fps;
        long nextFrame;

        // With the Unity 6.6 D3D11 software limiter the player can miss its
        // presentation wait every frame. Leave the render thread uncapped
        // and sleep on the game thread using monotonic, drift-free deadlines.
        void Pace()
        {
            long now=System.Diagnostics.Stopwatch.GetTimestamp();
            long frequency=System.Diagnostics.Stopwatch.Frequency;
            long period=frequency/fps;
            long left=nextFrame-now;
            if (left>0 && left<=period)
            {
                int milliseconds=(int)((left*1000+frequency/2)/frequency);
                if(milliseconds>0) System.Threading.Thread.Sleep(milliseconds);
            }
            if (left<=-period || left>period) nextFrame=now;
            nextFrame+=period;
        }
        internal Camera sceneCamera;
        bool suspended;
        internal static bool OnDesktop { get; private set; }

        void FrameBudget()
        {
            OnDesktop = IsWindowVisible(hwnd) && !IsIconic(hwnd);
            int quality = DesktopQuality.Level;
            int state = (OnDesktop ? (Application.isFocused ? 2 : 1) : 0) * 3 + quality;
            if (budget==state) return;
            if (originalSync<0)
            {
                originalSync=QualitySettings.vSyncCount;
                originalFps=Application.targetFrameRate;
                originalAA=QualitySettings.antiAliasing;
            }
            QualitySettings.vSyncCount=0;
            int aa = quality==0 ? 0 : quality==1 ? 2 : 4;
            if (QualitySettings.antiAliasing!=aa) QualitySettings.antiAliasing=aa;
            Application.targetFrameRate=-1;
            fps=DesktopQuality.FrameLimit(quality,OnDesktop,Application.isFocused);
            nextFrame=0;
            if(!sceneCamera) sceneCamera=FindAnyObjectByType<Camera>();
            if(!OnDesktop && sceneCamera && sceneCamera.enabled)
            {
                sceneCamera.enabled=false;
                suspended=true;
            }
            else if(OnDesktop && suspended && sceneCamera)
            {
                sceneCamera.enabled=true;
                suspended=false;
            }
            budget=state;
            if(diagnostic)Debug.Log($"[WF] Budget desktop={OnDesktop} fps={fps} camera={(sceneCamera&&sceneCamera.enabled)}");
        }
        void OnDisable()
        {
            if(originalSync<0)return;
            if(suspended&&sceneCamera)sceneCamera.enabled=true;
            suspended=false;
            QualitySettings.vSyncCount=originalSync;
            Application.targetFrameRate=originalFps;
            QualitySettings.antiAliasing=originalAA;
            originalSync=budget=-1;
        }

        void Update()
        {
            if (hwnd == IntPtr.Zero) return;
            FrameBudget();
            Pace();
            if (Screen.fullScreen) framed=false;
            else if (!framed) RestoreWindow();
            else if (dragging || Input.GetMouseButtonDown(1)) UpdateDrag();

            if (Input.GetKeyDown(KeyCode.F9))
            {
                topmost = !topmost;
                ApplyTopmost();
                Save(true);
            }

            saveTimer += Time.unscaledDeltaTime;
            if (saveTimer >= 2f) { saveTimer = 0f; Save(); }
        }

        void OnApplicationQuit() { if (Active()) Save(true); }

        void ApplyTopmost()
        {
            SetWindowPos(hwnd, topmost ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0,
                         SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        bool warnedPrefs;
        int? savedX, savedY, savedW, savedH;
        bool? savedTop;
        void Save(bool flush = false)
        {
            if (hwnd == IntPtr.Zero || diagnostic) return;
            try
            {
                if (savedTop != topmost)
                {
                    PlayerPrefs.SetInt(KeyTop, topmost ? 1 : 0);
                    savedTop = topmost;
                }
                if (framed && !Screen.fullScreen && !IsIconic(hwnd) && IsWindowVisible(hwnd))
                {
                    bool maximized=IsZoomed(hwnd);
                    if (lastMaximized!=maximized)
                    {
                        PlayerPrefs.SetInt(KeyMax, maximized ? 1 : 0);
                        lastMaximized=maximized;
                    }
                    if (!maximized && GetWindowRect(hwnd,out var r))
                    {
                        int w=r.Right-r.Left, h=r.Bottom-r.Top;
                        if (w>=320 && h>=200 && (savedX!=r.Left || savedY!=r.Top || savedW!=w || savedH!=h))
                        {
                            PlayerPrefs.SetInt(KeyX,r.Left); PlayerPrefs.SetInt(KeyY,r.Top);
                            PlayerPrefs.SetInt(KeyW,w); PlayerPrefs.SetInt(KeyH,h);
                            savedX=r.Left; savedY=r.Top; savedW=w; savedH=h;
                        }
                    }
                }
                if (flush) PlayerPrefs.Save();
            }
            catch (PlayerPrefsException)
            {
                savedTop = null;
                savedX = savedY = savedW = savedH = null;
                if (!warnedPrefs) Debug.LogWarning("[WF] 窗口位置或置顶偏好写入失败，将稍后重试");
                warnedPrefs = true;
            }
        }

    }
}
