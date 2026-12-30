using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

public static partial class Program
{
    private sealed class TaskbarTapController : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct TaskbarTapSharedState
        {
            public uint Magic;
            public uint Version;
            public uint Sequence;
            public uint HideBackgroundFill;
            public uint HideBackgroundStroke;
            public uint OwnerPid;
            public uint ShutdownRequested;
            public uint TapAliveCounter;
            public uint TrackedFillCount;
            public uint TrackedStrokeCount;
            public uint MacOsDockEnabled;
            public uint MacOsAnimEnabled;
            public uint DockCornerRadius;
            public uint DockBottomMargin;
            public uint BgTintArgb;
            public uint BgOpacityPct;
        }

        private readonly AppSettings _settings;
        private readonly object _ipcLock = new object();
        private readonly uint _ownPid;
        private readonly long _createdTicks;
        private readonly StringBuilder _clsBuf = new StringBuilder(64);
        private readonly StringBuilder _titleBuf = new StringBuilder(64);
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);

        private IntPtr _hMap = IntPtr.Zero;
        private IntPtr _pShared = IntPtr.Zero;
        private IntPtr _hTapWake = IntPtr.Zero;
        private uint _sequence = 1;
        private uint _lastObservedAlive = 0;
        private uint _attachedExplorerPid = 0;
        private long _lastAttachAttemptTicks = 0;

        private bool _hasLastWrittenState = false;
        private bool _lastHideFill = false;
        private bool _lastHideStroke = false;
        private bool _lastMacOsDock = false;
        private bool _lastMacOsAnim = false;
        private uint _lastDockRadius = 16u;
        private uint _lastDockBottomMargin = 6u;
        private uint _lastBgTintArgb = 0u;
        private uint _lastBgOpacityPct = 100u;
        private bool _lastShutdown = false;

        private Thread _worker;
        private volatile bool _running = true;
        private volatile bool _tapConnected = false;
        private volatile int _lastTapHr = 0;
        private volatile int _trackedFills = 0;
        private volatile int _trackedStrokes = 0;
        private volatile int _currentState = 0;
        private volatile int _currentStyle = 0;
        private volatile bool _forceRefresh = true;
        private bool _disposed = false;

        private readonly Dictionary<IntPtr, bool> _fallbackLayeredBars = new Dictionary<IntPtr, bool>();
        private readonly object _hideLock = new object();
        private readonly Dictionary<IntPtr, bool> _hiddenLayeredAdded = new Dictionary<IntPtr, bool>();
        private readonly Dictionary<IntPtr, byte> _hiddenLastAlpha = new Dictionary<IntPtr, byte>();

        private const uint TB_SWP_NOSIZE = 0x0001u;
        private const uint TB_SWP_NOMOVE = 0x0002u;
        private const uint TB_SWP_NOZORDER = 0x0004u;
        private const uint TB_SWP_NOACTIVATE = 0x0010u;
        private const uint TB_SWP_FRAMECHANGED = 0x0020u;

        [DllImport("user32.dll", EntryPoint = "SetWindowPos", SetLastError = true)]
        private static extern bool SetTaskbarWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        public bool IsTapConnected { get { return _tapConnected; } }
        public bool HasTapDll { get { return !string.IsNullOrEmpty(FindTapDllPath()); } }
        public int LastTapHr { get { return _lastTapHr; } }
        public int TrackedFills { get { return _trackedFills; } }
        public int TrackedStrokes { get { return _trackedStrokes; } }
        public TaskbarSystemState CurrentState { get { return (TaskbarSystemState)_currentState; } }
        public TaskbarAccentStyle CurrentStyle { get { return (TaskbarAccentStyle)_currentStyle; } }

        public TaskbarTapController(AppSettings settings)
        {
            _settings = settings;
            _ownPid = (uint)Process.GetCurrentProcess().Id;
            _createdTicks = Stopwatch.GetTimestamp();
            InitIpc();

            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Start();
        }

        public void NotifyConfigChanged()
        {
            _forceRefresh = true;
            try { _wake.Set(); } catch { }
        }

        public void ForceReconnectTap()
        {
            _attachedExplorerPid = 0;
            _lastAttachAttemptTicks = 0;
            _tapConnected = false;
            _forceRefresh = true;
            try { _wake.Set(); } catch { }
        }

        public void OnExplorerRestarted()
        {
            RestoreCompletelyHiddenTaskbars();
            ForceReconnectTap();
        }

        private void InitIpc()
        {
            try
            {
                int sz = Marshal.SizeOf(typeof(TaskbarTapSharedState));
                _hMap = CreateFileMappingW(INVALID_HANDLE_VALUE, IntPtr.Zero, PAGE_READWRITE, 0, (uint)sz, TAP_SHM_NAME);
                if (_hMap != IntPtr.Zero)
                {
                    _pShared = MapViewOfFile(_hMap, FILE_MAP_ALL_ACCESS, 0, 0, (UIntPtr)sz);
                }
                _hTapWake = CreateEventW(IntPtr.Zero, false, false, TAP_WAKE_NAME);
                TaskbarStateRule deskRule = _settings.TaskbarRules[(int)TaskbarSystemState.Desktop];
                bool hideFill = (deskRule != null && deskRule.Style != TaskbarAccentStyle.NormalWindows);
                bool hideStroke = hideFill && deskRule.HideBorderLine;
                WriteSharedState(hideFill, hideStroke, false, _settings.TaskbarMacOsAnim, 16u, 6u, 0u, hideFill ? 0u : 100u, false);
            }
            catch { }
        }

        private void WriteSharedState(bool hideFill, bool hideStroke, bool macOsDock, bool macOsAnim, uint dockRadius, uint dockBottomMargin, uint bgTintArgb, uint bgOpacityPct, bool shutdown)
        {
            lock (_ipcLock)
            {
                if (_pShared == IntPtr.Zero) return;
                if (_hasLastWrittenState && !_forceRefresh && !shutdown &&
                    hideFill == _lastHideFill &&
                    hideStroke == _lastHideStroke &&
                    macOsDock == _lastMacOsDock &&
                    macOsAnim == _lastMacOsAnim &&
                    dockRadius == _lastDockRadius &&
                    dockBottomMargin == _lastDockBottomMargin &&
                    bgTintArgb == _lastBgTintArgb &&
                    bgOpacityPct == _lastBgOpacityPct &&
                    shutdown == _lastShutdown)
                {
                    return;
                }

                _hasLastWrittenState = true;
                _lastHideFill = hideFill;
                _lastHideStroke = hideStroke;
                _lastMacOsDock = macOsDock;
                _lastMacOsAnim = macOsAnim;
                _lastDockRadius = dockRadius;
                _lastDockBottomMargin = dockBottomMargin;
                _lastBgTintArgb = bgTintArgb;
                _lastBgOpacityPct = bgOpacityPct;
                _lastShutdown = shutdown;

                TaskbarTapSharedState cur = (TaskbarTapSharedState)Marshal.PtrToStructure(_pShared, typeof(TaskbarTapSharedState));
                uint alive = cur.TapAliveCounter;
                uint fills = cur.TrackedFillCount;
                uint strokes = cur.TrackedStrokeCount;

                cur.Magic = TAP_STATE_MAGIC;
                cur.Version = TAP_STATE_VERSION;
                cur.Sequence = ++_sequence;
                cur.HideBackgroundFill = hideFill ? 1u : 0u;
                cur.HideBackgroundStroke = hideStroke ? 1u : 0u;
                cur.OwnerPid = _ownPid;
                cur.ShutdownRequested = shutdown ? 1u : 0u;
                cur.TapAliveCounter = alive;
                cur.TrackedFillCount = fills;
                cur.TrackedStrokeCount = strokes;
                cur.MacOsDockEnabled = macOsDock ? 1u : 0u;
                cur.MacOsAnimEnabled = macOsAnim ? 1u : 0u;
                cur.DockCornerRadius = dockRadius;
                cur.DockBottomMargin = dockBottomMargin;
                cur.BgTintArgb = bgTintArgb;
                cur.BgOpacityPct = bgOpacityPct;

                Marshal.StructureToPtr(cur, _pShared, false);
                if (_hTapWake != IntPtr.Zero) SetEvent(_hTapWake);
            }
        }

        private void PollTapStatus()
        {
            lock (_ipcLock)
            {
                if (_pShared == IntPtr.Zero) { _tapConnected = false; return; }
                TaskbarTapSharedState st = (TaskbarTapSharedState)Marshal.PtrToStructure(_pShared, typeof(TaskbarTapSharedState));
                _trackedFills = (int)st.TrackedFillCount;
                _trackedStrokes = (int)st.TrackedStrokeCount;
                if (st.TapAliveCounter != _lastObservedAlive)
                {
                    _lastObservedAlive = st.TapAliveCounter;
                    _tapConnected = true;
                }
            }
        }

        private string FindTapDllPath()
        {
            string p1 = Path.Combine(ExeDir, "BinaryEye.TaskbarTap.dll");
            if (File.Exists(p1)) return p1;
            string p2 = Path.Combine(AppDataDir, "BinaryEye.TaskbarTap.dll");
            if (File.Exists(p2)) return p2;
            return null;
        }

        private void EnsureTapAttached()
        {
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero || !IsWindow(tray)) return;

            uint explorerPid;
            GetWindowThreadProcessId(tray, out explorerPid);
            if (explorerPid == 0) return;

            if (_tapConnected && _attachedExplorerPid == explorerPid) return;

            long now = Stopwatch.GetTimestamp();
            double sinceBootSec = (now - _createdTicks) / (double)Stopwatch.Frequency;
            double retryCooldown = (sinceBootSec < 12.0) ? 0.25 : 3.0;
            if (_lastAttachAttemptTicks != 0 && (now - _lastAttachAttemptTicks) / (double)Stopwatch.Frequency < retryCooldown) return;
            _lastAttachAttemptTicks = now;

            string dllPath = FindTapDllPath();
            if (string.IsNullOrEmpty(dllPath))
            {
                _tapConnected = false;
                return;
            }

            if (_attachedExplorerPid == explorerPid)
            {
                if (_hTapWake != IntPtr.Zero) SetEvent(_hTapWake);
                Thread.Sleep(25);
                PollTapStatus();
                if (_tapConnected) return;
            }

            try
            {
                for (int i = 1; i <= 60; i++)
                {
                    int hr = InitializeXamlDiagnosticsEx(
                        "VisualDiagConnection" + i,
                        explorerPid,
                        "",
                        dllPath,
                        CLSID_TASKBAR_TAP,
                        "");

                    _lastTapHr = hr;

                    if (hr == 0)
                    {
                        _attachedExplorerPid = explorerPid;
                        for (int p = 0; p < 4; p++)
                        {
                            Thread.Sleep(35);
                            PollTapStatus();
                            if (_tapConnected) break;
                        }
                        break;
                    }
                    if ((uint)hr != 0x80070490u && (uint)hr != 0x80070002u)
                    {
                        break;
                    }
                }
            }
            catch
            {
                _tapConnected = false;
            }
        }

        private TaskbarSystemState DetectCurrentState()
        {
            SYSTEM_POWER_STATUS sps;
            if (GetSystemPowerStatus(out sps) && sps.SystemStatusFlag == 1 &&
                _settings.TaskbarRules[(int)TaskbarSystemState.BatterySaver].Enabled)
            {
                return TaskbarSystemState.BatterySaver;
            }

            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero && IsWindow(fg) && IsWindowVisible(fg) && !IsIconic(fg))
            {
                _clsBuf.Length = 0;
                GetClassName(fg, _clsBuf, _clsBuf.Capacity);
                string cls = _clsBuf.ToString();

                if (cls == "Windows.UI.Core.CoreWindow" || cls == "XamlExplorerHostIslandWindow")
                {
                    _titleBuf.Length = 0;
                    GetWindowText(fg, _titleBuf, _titleBuf.Capacity);
                    string title = _titleBuf.ToString();

                    if (title.IndexOf("Search", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        title.IndexOf("Wyszuk", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (_settings.TaskbarRules[(int)TaskbarSystemState.SearchOpened].Enabled)
                            return TaskbarSystemState.SearchOpened;
                    }
                    else if (title.IndexOf("Start", StringComparison.OrdinalIgnoreCase) >= 0 || title.Length == 0)
                    {
                        if (_settings.TaskbarRules[(int)TaskbarSystemState.StartOpened].Enabled)
                            return TaskbarSystemState.StartOpened;
                    }
                }
            }

            bool hasMaximized = false;
            bool hasVisibleWindow = false;
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd) || IsIconic(hWnd)) return true;
                if (GetAncestor(hWnd, GA_ROOT) != hWnd) return true;

                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pid == 0 || pid == _ownPid) return true;

                int cloaked;
                if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return true;

                int ex = GetWindowLong(hWnd, GWL_EXSTYLE);
                if ((ex & WS_EX_TOOLWINDOW) != 0) return true;

                _clsBuf.Length = 0;
                GetClassName(hWnd, _clsBuf, _clsBuf.Capacity);
                string c = _clsBuf.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" ||
                    c == "Windows.UI.Core.CoreWindow")
                {
                    return true;
                }

                RECT r;
                if (!GetWindowRect(hWnd, out r)) return true;
                if ((r.Right - r.Left) < 160 || (r.Bottom - r.Top) < 120) return true;

                if (IsZoomed(hWnd))
                {
                    hasMaximized = true;
                    return false;
                }
                hasVisibleWindow = true;
                return true;
            }, IntPtr.Zero);

            if (hasMaximized && _settings.TaskbarRules[(int)TaskbarSystemState.MaximizedWindow].Enabled)
                return TaskbarSystemState.MaximizedWindow;

            if (hasVisibleWindow && _settings.TaskbarRules[(int)TaskbarSystemState.VisibleWindow].Enabled)
                return TaskbarSystemState.VisibleWindow;

            return TaskbarSystemState.Desktop;
        }

        private static uint MakeAbgr(byte a, byte r, byte g, byte b)
        {
            return ((uint)a << 24) | ((uint)b << 16) | ((uint)g << 8) | (uint)r;
        }

        private static uint MakeArgb(byte a, byte r, byte g, byte b)
        {
            return ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
        }

        private static void ApplyCompositionToHwnd(IntPtr hwnd, int accentState, uint abgr)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
            ACCENT_POLICY policy = new ACCENT_POLICY();
            policy.AccentState = accentState;
            policy.AccentFlags = (accentState == 0) ? 0 : 2;
            policy.GradientColor = abgr;
            policy.AnimationId = 0;

            int size = Marshal.SizeOf(policy);
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(policy, ptr, false);
                WINDOWCOMPOSITIONATTRIBDATA data = new WINDOWCOMPOSITIONATTRIBDATA();
                data.Attribute = 19;
                data.Data = ptr;
                data.SizeOfData = size;
                SetWindowCompositionAttribute(hwnd, ref data);
            }
            catch { }
            finally { Marshal.FreeHGlobal(ptr); }
        }

        private List<IntPtr> GetAllTaskbarHwnds()
        {
            List<IntPtr> list = new List<IntPtr>(4);
            IntPtr mainTb = FindWindow("Shell_TrayWnd", null);
            if (mainTb != IntPtr.Zero && IsWindow(mainTb)) list.Add(mainTb);
            IntPtr secTb = IntPtr.Zero;
            while (true)
            {
                secTb = FindWindowEx(IntPtr.Zero, secTb, "Shell_SecondaryTrayWnd", null);
                if (secTb == IntPtr.Zero) break;
                if (IsWindow(secTb)) list.Add(secTb);
            }
            return list;
        }

        private bool IsStartOrSearchForeground()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || !IsWindow(fg) || !IsWindowVisible(fg) || IsIconic(fg)) return false;
            _clsBuf.Length = 0;
            GetClassName(fg, _clsBuf, _clsBuf.Capacity);
            string cls = _clsBuf.ToString();
            if (cls == "Windows.UI.Core.CoreWindow" || cls == "XamlExplorerHostIslandWindow")
            {
                _titleBuf.Length = 0;
                GetWindowText(fg, _titleBuf, _titleBuf.Capacity);
                string title = _titleBuf.ToString();
                if (title.IndexOf("Search", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("Wyszuk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("Start", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.Length == 0)
                {
                    return true;
                }
            }
            return false;
        }

        private void RestoreCompletelyHiddenTaskbars()
        {
            lock (_hideLock)
            {
                if (_hiddenLayeredAdded.Count == 0 && _hiddenLastAlpha.Count == 0) return;
                HashSet<IntPtr> handles = new HashSet<IntPtr>(_hiddenLayeredAdded.Keys);
                foreach (IntPtr k in _hiddenLastAlpha.Keys) handles.Add(k);
                foreach (IntPtr h in handles)
                {
                    if (!IsWindow(h)) continue;
                    SetLayeredWindowAttributes(h, 0, 255, LWA_ALPHA);
                    bool addedByUs;
                    if (_hiddenLayeredAdded.TryGetValue(h, out addedByUs) && addedByUs)
                    {
                        int ex = GetWindowLong(h, GWL_EXSTYLE);
                        if ((ex & WS_EX_LAYERED) != 0)
                            SetWindowLong(h, GWL_EXSTYLE, ex & ~WS_EX_LAYERED);
                    }
                    SetTaskbarWindowPos(h, IntPtr.Zero, 0, 0, 0, 0,
                        TB_SWP_NOMOVE | TB_SWP_NOSIZE | TB_SWP_NOZORDER | TB_SWP_NOACTIVATE | TB_SWP_FRAMECHANGED);
                }
                _hiddenLayeredAdded.Clear();
                _hiddenLastAlpha.Clear();
            }
        }

        private void ApplyCompleteHideToTaskbars(List<IntPtr> bars, TaskbarSystemState currentState)
        {
            bool startOrSearch = (currentState == TaskbarSystemState.StartOpened ||
                                  currentState == TaskbarSystemState.SearchOpened ||
                                  IsStartOrSearchForeground());
            bool revealHover = _settings.TaskbarRevealOnHover;
            POINT cursor = new POINT();
            bool hasCursor = !startOrSearch && revealHover && GetCursorPos(out cursor);

            lock (_hideLock)
            {
                if (_hiddenLastAlpha.Count > 0)
                {
                    List<IntPtr> dead = null;
                    foreach (IntPtr k in _hiddenLastAlpha.Keys)
                    {
                        if (!IsWindow(k))
                        {
                            if (dead == null) dead = new List<IntPtr>();
                            dead.Add(k);
                        }
                    }
                    if (dead != null)
                    {
                        for (int i = 0; i < dead.Count; i++)
                        {
                            _hiddenLastAlpha.Remove(dead[i]);
                            _hiddenLayeredAdded.Remove(dead[i]);
                        }
                    }
                }

                for (int i = 0; i < bars.Count; i++)
                {
                    IntPtr h = bars[i];
                    if (h == IntPtr.Zero || !IsWindow(h)) continue;

                    bool reveal = startOrSearch;
                    if (!reveal && hasCursor)
                    {
                        RECT r;
                        if (GetWindowRect(h, out r))
                        {
                            bool inBar = cursor.X >= r.Left && cursor.X <= r.Right &&
                                         cursor.Y >= r.Top && cursor.Y <= r.Bottom;
                            bool onBottomEdge = false;
                            if (!inBar)
                            {
                                Screen scr = Screen.FromRectangle(new Rectangle(
                                    r.Left, r.Top,
                                    Math.Max(1, r.Right - r.Left),
                                    Math.Max(1, r.Bottom - r.Top)));
                                Rectangle b = scr.Bounds;
                                onBottomEdge = cursor.X >= b.Left && cursor.X < b.Right &&
                                               cursor.Y >= b.Bottom - 6 && cursor.Y <= b.Bottom;
                            }
                            reveal = inBar || onBottomEdge;
                        }
                    }

                    byte targetAlpha = reveal ? (byte)255 : (byte)0;

                    int ex = GetWindowLong(h, GWL_EXSTYLE);
                    if ((ex & WS_EX_LAYERED) == 0)
                    {
                        SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_LAYERED);
                        _hiddenLayeredAdded[h] = true;
                    }
                    else if (!_hiddenLayeredAdded.ContainsKey(h))
                    {
                        _hiddenLayeredAdded[h] = false;
                    }

                    byte lastAlpha;
                    if (!_hiddenLastAlpha.TryGetValue(h, out lastAlpha) || lastAlpha != targetAlpha)
                    {
                        SetLayeredWindowAttributes(h, 0, targetAlpha, LWA_ALPHA);
                        _hiddenLastAlpha[h] = targetAlpha;
                    }
                }
            }
        }

        private void ClearFallbackOpacity()
        {
            if (_fallbackLayeredBars.Count == 0) return;
            foreach (KeyValuePair<IntPtr, bool> kv in _fallbackLayeredBars)
            {
                if (IsWindow(kv.Key))
                {
                    SetLayeredWindowAttributes(kv.Key, 0, 255, LWA_ALPHA);
                    int ex = GetWindowLong(kv.Key, GWL_EXSTYLE);
                    SetWindowLong(kv.Key, GWL_EXSTYLE, ex & ~WS_EX_LAYERED);
                }
            }
            _fallbackLayeredBars.Clear();
        }

        private void ApplyRuleToTaskbars(TaskbarStateRule rule, TaskbarSystemState currentState)
        {
            bool dockNow = false;
            bool animNow = _settings.TaskbarMacOsAnim;
            bool hideFill = false;
            uint bgTintArgb = 0u;
            uint bgOpacityPct = 100u;

            if (dockNow)
            {
                hideFill = false;
                if (rule.Style == TaskbarAccentStyle.EyeSyncAcrylic)
                {
                    Color pc = _settings.PupilColor;
                    if (Math.Max(pc.R, Math.Max(pc.G, pc.B)) < 48) pc = _settings.IrisColor;
                    bgTintArgb = MakeArgb(0xB8, pc.R, pc.G, pc.B);
                }
                else
                {
                    bgTintArgb = 0xC8141822u;
                }
                bgOpacityPct = 80u;
            }
            else if (rule.Style == TaskbarAccentStyle.Clear)
            {
                hideFill = true;
                bgTintArgb = 0u;
                bgOpacityPct = 0u;
            }
            else if (rule.Style == TaskbarAccentStyle.EyeSyncAcrylic)
            {
                hideFill = false;
                Color pc = _settings.PupilColor;
                if (Math.Max(pc.R, Math.Max(pc.G, pc.B)) < 48) pc = _settings.IrisColor;
                byte ea = (byte)Math.Max((int)rule.Alpha, 24);
                bgTintArgb = MakeArgb(ea, pc.R, pc.G, pc.B);
                bgOpacityPct = 100u;
            }
            else if (rule.Style == TaskbarAccentStyle.Acrylic ||
                     rule.Style == TaskbarAccentStyle.Blur ||
                     rule.Style == TaskbarAccentStyle.SolidTint)
            {
                hideFill = false;
                Color c = rule.TintColor;
                byte ta = (byte)Math.Max((int)rule.Alpha, 1);
                bgTintArgb = MakeArgb(ta, c.R, c.G, c.B);
                bgOpacityPct = 100u;
            }
            else
            {
                hideFill = false;
                bgTintArgb = 0u;
                bgOpacityPct = 100u;
            }

            bool hideStroke = (dockNow || rule.Style != TaskbarAccentStyle.NormalWindows) && rule.HideBorderLine;

            WriteSharedState(hideFill, hideStroke, dockNow, animNow, 16u, 6u, bgTintArgb, bgOpacityPct, false);

            List<IntPtr> bars = GetAllTaskbarHwnds();

            if (_settings.TaskbarHideCompletely)
            {
                if (_tapConnected)
                {
                    ClearFallbackOpacity();

                    int accentState = 0;
                    uint abgr = 0;
                    Color c = rule.TintColor;
                    byte a = rule.Alpha;

                    if (dockNow || rule.Style == TaskbarAccentStyle.Clear)
                    {
                        accentState = 2;
                        abgr = MakeAbgr(0, 0, 0, 0);
                    }
                    else if (rule.Style == TaskbarAccentStyle.Blur)
                    {
                        accentState = 3;
                        abgr = MakeAbgr(a, c.R, c.G, c.B);
                    }
                    else if (rule.Style == TaskbarAccentStyle.Acrylic)
                    {
                        accentState = 4;
                        abgr = MakeAbgr((byte)Math.Max((int)a, 1), c.R, c.G, c.B);
                    }
                    else if (rule.Style == TaskbarAccentStyle.SolidTint)
                    {
                        accentState = 1;
                        abgr = MakeAbgr(a, c.R, c.G, c.B);
                    }
                    else if (rule.Style == TaskbarAccentStyle.EyeSyncAcrylic)
                    {
                        Color pc = _settings.PupilColor;
                        if (Math.Max(pc.R, Math.Max(pc.G, pc.B)) < 48) pc = _settings.IrisColor;
                        byte er = ClampByte((int)(pc.R * 0.44 + 14));
                        byte eg = ClampByte((int)(pc.G * 0.44 + 14));
                        byte eb = ClampByte((int)(pc.B * 0.44 + 18));
                        accentState = 4;
                        abgr = MakeAbgr((byte)Math.Max((int)a, 24), er, eg, eb);
                    }
                    else
                    {
                        accentState = 0;
                        abgr = 0;
                    }

                    for (int i = 0; i < bars.Count; i++)
                        ApplyCompositionToHwnd(bars[i], accentState, abgr);
                }

                ApplyCompleteHideToTaskbars(bars, currentState);
                return;
            }

            RestoreCompletelyHiddenTaskbars();

            if (_tapConnected)
            {
                ClearFallbackOpacity();
                RestoreCompletelyHiddenTaskbars();

                int accentState = 0;
                uint abgr = 0;
                Color c = rule.TintColor;
                byte a = rule.Alpha;

                if (dockNow || rule.Style == TaskbarAccentStyle.Clear)
                {
                    accentState = 2;
                    abgr = MakeAbgr(0, 0, 0, 0);
                }
                else if (rule.Style == TaskbarAccentStyle.Blur)
                {
                    accentState = 3;
                    abgr = MakeAbgr(a, c.R, c.G, c.B);
                }
                else if (rule.Style == TaskbarAccentStyle.Acrylic)
                {
                    accentState = 4;
                    abgr = MakeAbgr((byte)Math.Max((int)a, 1), c.R, c.G, c.B);
                }
                else if (rule.Style == TaskbarAccentStyle.SolidTint)
                {
                    accentState = 1;
                    abgr = MakeAbgr(a, c.R, c.G, c.B);
                }
                else if (rule.Style == TaskbarAccentStyle.EyeSyncAcrylic)
                {
                    Color pc = _settings.PupilColor;
                    if (Math.Max(pc.R, Math.Max(pc.G, pc.B)) < 48) pc = _settings.IrisColor;
                    byte er = ClampByte((int)(pc.R * 0.44 + 14));
                    byte eg = ClampByte((int)(pc.G * 0.44 + 14));
                    byte eb = ClampByte((int)(pc.B * 0.44 + 18));
                    accentState = 4;
                    abgr = MakeAbgr((byte)Math.Max((int)a, 24), er, eg, eb);
                }
                else
                {
                    accentState = 0;
                    abgr = 0;
                }

                for (int i = 0; i < bars.Count; i++)
                    ApplyCompositionToHwnd(bars[i], accentState, abgr);
            }
            else
            {
                POINT cursor;
                bool hasCursor = GetCursorPos(out cursor);
                for (int i = 0; i < bars.Count; i++)
                {
                    IntPtr h = bars[i];
                    if (rule.Style == TaskbarAccentStyle.NormalWindows)
                    {
                        if (_fallbackLayeredBars.ContainsKey(h))
                        {
                            SetLayeredWindowAttributes(h, 0, 255, LWA_ALPHA);
                            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) & ~WS_EX_LAYERED);
                            _fallbackLayeredBars.Remove(h);
                        }
                        continue;
                    }

                    RECT r;
                    bool hovering = hasCursor && GetWindowRect(h, out r) &&
                        cursor.X >= r.Left - 4 && cursor.X <= r.Right + 4 &&
                        cursor.Y >= r.Top - 14 && cursor.Y <= r.Bottom + 4;

                    byte targetA = hovering ? (byte)255 : (rule.Style == TaskbarAccentStyle.Clear ? (byte)55 : (byte)Math.Max(95, (int)rule.Alpha));
                    int ex = GetWindowLong(h, GWL_EXSTYLE);
                    if ((ex & WS_EX_LAYERED) == 0)
                    {
                        SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_LAYERED);
                        _fallbackLayeredBars[h] = true;
                    }
                    SetLayeredWindowAttributes(h, 0, targetA, LWA_ALPHA);
                }
            }
        }

        private void WorkerLoop()
        {
            while (_running)
            {
                EnsureTapAttached();
                PollTapStatus();

                TaskbarSystemState st = DetectCurrentState();
                TaskbarStateRule rule = _settings.TaskbarRules[(int)st];
                if (!rule.Enabled && st != TaskbarSystemState.Desktop)
                    rule = _settings.TaskbarRules[(int)TaskbarSystemState.Desktop];

                _currentState = (int)st;
                _currentStyle = (int)rule.Style;

                ApplyRuleToTaskbars(rule, st);
                _forceRefresh = false;

                _wake.WaitOne(_settings.TaskbarHideCompletely ? 80 : (_tapConnected ? 180 : 120));
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _running = false;
            try { _wake.Set(); } catch { }
            try { if (_worker != null && _worker.IsAlive) _worker.Join(500); } catch { }

            try
            {
                WriteSharedState(false, false, false, false, 16u, 6u, 0u, 100u, true);
                List<IntPtr> bars = GetAllTaskbarHwnds();
                for (int i = 0; i < bars.Count; i++) ApplyCompositionToHwnd(bars[i], 0, 0);
                ClearFallbackOpacity();
                RestoreCompletelyHiddenTaskbars();
            }
            catch { }

            lock (_ipcLock)
            {
                if (_pShared != IntPtr.Zero) { UnmapViewOfFile(_pShared); _pShared = IntPtr.Zero; }
                if (_hMap != IntPtr.Zero) { CloseHandle(_hMap); _hMap = IntPtr.Zero; }
                if (_hTapWake != IntPtr.Zero) { CloseHandle(_hTapWake); _hTapWake = IntPtr.Zero; }
            }
            try { _wake.Dispose(); } catch { }
        }
    }
}
