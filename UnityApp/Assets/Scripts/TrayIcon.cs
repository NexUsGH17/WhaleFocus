using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
#endif

namespace WhaleFocus
{
    /// <summary>Windows notification-area lifetime; native callbacks never call application logic.</summary>
    public sealed class TrayIcon : MonoBehaviour
    {
        public WhaleFocusApp app;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        const int GWLP_WNDPROC = -4;
        const uint Callback = 0x8001, WM_COMMAND = 0x111;
        const uint NIM_ADD = 0, NIM_SETVERSION = 4, NOTIFYICON_VERSION_4 = 4;
        const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_SHOWTIP = 0x80;
        const uint ShowHide = 5101, Toggle = 5102, Quit = 5103;
        // Keep the thunk rooted even if teardown fails or another subclass retains it.
        static readonly WindowProc procedure = WndProc;
        static TrayIcon owner;
        static IntPtr previous;
        IntPtr hwnd, icon, receiver;
        bool ownsIcon, registered, hooked, quitting;
        volatile uint pending;
        uint taskbarCreated;
        NotifyIconData data;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate IntPtr WindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NotifyIconData
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID, uFlags, uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public uint dwState, dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public uint uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Point { public int x, y; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool Shell_NotifyIconW(uint message, ref NotifyIconData data);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern uint ExtractIconExW(string file, int index, out IntPtr large, out IntPtr small, uint count);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr LoadIconW(IntPtr module, IntPtr name);
        [DllImport("user32.dll", SetLastError = true)] static extern bool DestroyIcon(IntPtr value);
        // Never subclass the Unity player window. An overlay above our old
        // hook could retain a managed WndProc even after Mono shut down.
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateWindowExW(uint ex, string cls, string title, uint style, int x, int y,
            int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll", SetLastError = true)] static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        static extern IntPtr SetWindowLongPtr64(IntPtr window, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
        static extern IntPtr SetWindowLong32(IntPtr window, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        static extern IntPtr GetWindowLongPtr64(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        static extern IntPtr GetWindowLong32(IntPtr window, int index);
        [DllImport("user32.dll")] static extern IntPtr CallWindowProcW(IntPtr proc, IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool AppendMenuW(IntPtr menu, uint flags, UIntPtr id, string text);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] static extern bool TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr window, IntPtr rect);
        [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string text);

        static IntPtr SetProcedure(IntPtr window, IntPtr value) => IntPtr.Size == 8
            ? SetWindowLongPtr64(window, GWLP_WNDPROC, value) : SetWindowLong32(window, GWLP_WNDPROC, value);
        static void Warn(Exception e) { Debug.LogWarning("[WF] Tray degraded: " + e.Message); }
        static void Require(bool ok, string operation)
        {
            if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error(), operation);
        }

        static IntPtr PlayerWindow(IntPtr candidate)
        {
            if (candidate == IntPtr.Zero) return IntPtr.Zero;
            candidate = GetAncestor(candidate, 2); // GA_ROOT: never register a child window.
            GetWindowThreadProcessId(candidate, out uint process);
            return process == GetCurrentProcessId() ? candidate : IntPtr.Zero;
        }

        bool AddIcon()
        {
            bool added = Shell_NotifyIconW(NIM_ADD, ref data);
            int error = Marshal.GetLastWin32Error();
            Debug.Log($"[WF] Tray NIM_ADD success={added} error={error} receiver=0x{receiver.ToInt64():X} icon=0x{data.hIcon.ToInt64():X} cbSize={data.cbSize}");
            if (added)
            {
                data.uTimeoutOrVersion = NOTIFYICON_VERSION_4;
                if (!Shell_NotifyIconW(NIM_SETVERSION, ref data))
                {
                    int versionError = Marshal.GetLastWin32Error();
                    Shell_NotifyIconW(2, ref data);
                    throw new Win32Exception(versionError, "NIM_SETVERSION");
                }
            }
            return added;
        }

        void Start()
        {
            if (Application.isBatchMode) { enabled = false; return; }
            if (Environment.GetEnvironmentVariable("WF_NO_TRAY") == "1")
            {
                Debug.Log("[WF] Tray disabled by WF_NO_TRAY");
                enabled = false;
                return;
            }
            try
            {
                if (owner != null) { enabled = false; return; }
                hwnd = PlayerWindow(GetActiveWindow());
                if (hwnd == IntPtr.Zero) hwnd = PlayerWindow(GetForegroundWindow());
                // Unity may pump the player window on a different thread, so the
                // scripting thread's active window can be null.
                if (hwnd == IntPtr.Zero)
                {
                    using (var processInfo = System.Diagnostics.Process.GetCurrentProcess())
                        hwnd = PlayerWindow(processInfo.MainWindowHandle);
                }
                GetWindowThreadProcessId(hwnd, out uint process);
                Require(hwnd != IntPtr.Zero && process == GetCurrentProcessId(), "Unity window unavailable");
                icon = LoadIconW(GetModuleHandleW(null), new IntPtr(1));
                if (icon == IntPtr.Zero)
                {
                    ExtractIconExW(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../WhaleFocus.exe")),
                        0, out var large, out var small, 1);
                    icon = small != IntPtr.Zero ? small : large;
                    ownsIcon = icon != IntPtr.Zero;
                    if (large != IntPtr.Zero && large != icon) DestroyIcon(large);
                }
                if (icon == IntPtr.Zero) icon = LoadIconW(IntPtr.Zero, new IntPtr(32512)); // IDI_APPLICATION
                Require(icon != IntPtr.Zero, "Application icon unavailable");
                // An invisible top-level tool window also receives TaskbarCreated.
                receiver = CreateWindowExW(0x80, "STATIC", "WhaleFocus.Tray", 0x80000000u,
                    0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
                Require(receiver != IntPtr.Zero, "CreateWindowExW");
                data = new NotifyIconData
                {
                    cbSize = (uint)Marshal.SizeOf<NotifyIconData>(), hWnd = receiver, uID = 1,
                    uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP,
                    uCallbackMessage = Callback, hIcon = icon,
                    szTip = "WhaleFocus", szInfo = "", szInfoTitle = ""
                };
                registered = AddIcon();
                if (!registered)
                {
                    // An executable resource can yield an unusable handle; retry a shared system icon.
                    data.hIcon = LoadIconW(IntPtr.Zero, new IntPtr(32512));
                    Require(data.hIcon != IntPtr.Zero, "IDI_APPLICATION");
                    registered = AddIcon();
                }
                Require(registered, "NIM_ADD (see error log)");
                owner = this;
                previous = SetProcedure(receiver, Marshal.GetFunctionPointerForDelegate(procedure));
                Require(previous != IntPtr.Zero, "WndProc subclass");
                hooked = true;
                taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
                Application.runInBackground = true;
                Debug.Log("[WF] Tray OK");
            }
            catch (Exception e) { Warn(e); Cleanup(); enabled = false; }
        }

        [AOT.MonoPInvokeCallback(typeof(WindowProc))]
        static IntPtr WndProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                var self = owner;
                if (self != null && window == self.receiver && !self.quitting)
                {
                    if (self.taskbarCreated != 0 && message == self.taskbarCreated)
                    {
                        self.registered = false;
                        self.registered = self.AddIcon();
                        if (!self.registered)
                        {
                            self.Restore();
                            Debug.LogWarning("[WF] Tray re-registration failed; window restored");
                        }
                    }
                    if (self.registered)
                    {
                        // Let Unity and Windows handle minimize, close and Alt+F4.
                        // Only an explicit tray command should hide the window.
                        if (message == Callback)
                        {
                            // Version 4 packs the icon ID into HIWORD(lParam).
                            uint notification = (uint)(lParam.ToInt64() & 0xffff);
                            if (notification == 0x400 || notification == 0x401) self.Restore(); // NIN_SELECT / NIN_KEYSELECT
                            if (notification == 0x7b) self.Menu(); // WM_CONTEXTMENU
                            return IntPtr.Zero;
                        }
                        if (message == WM_COMMAND && lParam == IntPtr.Zero)
                        {
                            uint command = (uint)(wParam.ToInt64() & 0xffff);
                            if (command >= ShowHide && command <= Quit)
                            {
                                self.pending = command;
                                return IntPtr.Zero;
                            }
                        }
                    }
                }
            }
            catch (Exception e) { Warn(e); }
            // No managed exception may cross the reverse P/Invoke boundary.
            try
            {
                return previous != IntPtr.Zero
                    ? CallWindowProcW(previous, window, message, wParam, lParam)
                    : DefWindowProcW(window, message, wParam, lParam);
            }
            catch (Exception e) { Warn(e); return IntPtr.Zero; }
        }

        // Called only inside guarded native callback/Update/cleanup paths.
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        void Restore()
        {
            ShowWindow(hwnd, IsIconic(hwnd) ? 9 : 5);
            Require(SetWindowPos(hwnd, new IntPtr(PlayerPrefs.GetInt("wf.win.top", 1) == 1 ? -1 : -2),
                0, 0, 0, 0, 0x43), "Restore topmost");
            SetForegroundWindow(hwnd);
        }

        void Menu()
        {
            IntPtr menu = CreatePopupMenu();
            Require(menu != IntPtr.Zero, "CreatePopupMenu");
            try
            {
                Require(AppendMenuW(menu, 0, new UIntPtr(ShowHide), IsWindowVisible(hwnd) && !IsIconic(hwnd) ? "隐藏" : "显示"), "Show/hide menu");
                Require(AppendMenuW(menu, app == null || app.Core == null ? 1u : 0u,
                    new UIntPtr(Toggle), app != null && app.Core != null && app.Core.Running ? "暂停" : "继续"), "Pause menu");
                Require(AppendMenuW(menu, 0, new UIntPtr(Quit), "退出 WhaleFocus"), "Quit menu");
                Require(GetCursorPos(out var point), "GetCursorPos");
                SetForegroundWindow(receiver);
                TrackPopupMenu(menu, 2, point.x, point.y, 0, receiver, IntPtr.Zero);
                PostMessageW(receiver, 0, IntPtr.Zero, IntPtr.Zero);
            }
            finally { DestroyMenu(menu); }
        }

        void Update()
        {
            uint command = pending;
            pending = 0;
            try
            {
                if (command == ShowHide)
                {
                    if (IsWindowVisible(hwnd) && !IsIconic(hwnd)) ShowWindow(hwnd, 0);
                    else Restore();
                }
                if (command == Toggle && app != null && app.Core != null)
                {
                    if (app.Core.Running) app.Core.Pause();
                    else app.Core.BeginOrResume();
                    app.SaveNow();
                }
                if (command == Quit)
                {
                    try { app?.SaveNow(); PlayerPrefs.Save(); }
                    catch (Exception e) { Warn(e); }
                    quitting = true;
                    Cleanup();
                    Application.Quit();
                }
            }
            catch (Exception e) { Warn(e); }
        }

        void OnApplicationQuit() { quitting = true; Cleanup(); }
        void OnDestroy() { Cleanup(); }

        void Cleanup()
        {
            // Independent guards ensure a failed native operation cannot skip the others.
            try { if (hooked && !quitting && !IsWindowVisible(hwnd)) Restore(); }
            catch (Exception e) { Warn(e); }
            try
            {
                if (registered) Require(Shell_NotifyIconW(2, ref data), "NIM_DELETE");
                registered = false;
            }
            catch (Exception e) { Warn(e); }
            try
            {
                if (hooked)
                {
                    var current = IntPtr.Size == 8 ? GetWindowLongPtr64(receiver, GWLP_WNDPROC) : GetWindowLong32(receiver, GWLP_WNDPROC);
                    if (current == Marshal.GetFunctionPointerForDelegate(procedure))
                        Require(SetProcedure(receiver, previous) != IntPtr.Zero, "Restore WndProc");
                    hooked = false;
                }
            }
            catch (Exception e) { Warn(e); }
            try
            {
                if (receiver != IntPtr.Zero) Require(DestroyWindow(receiver), "DestroyWindow");
                receiver = IntPtr.Zero;
            }
            catch (Exception e) { Warn(e); }
            if (owner == this) owner = null;
            try
            {
                if (ownsIcon) Require(DestroyIcon(icon), "DestroyIcon");
                ownsIcon = false;
            }
            catch (Exception e) { Warn(e); }
        }
#endif
    }
}
