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
    private sealed class WallpaperHostForm : Form
    {
        private static readonly HashSet<string> KNOWN_GAME_CLASSES = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "WINDOWSCLIENT", "Roblox", "UnrealWindow", "LaunchUnrealUWindowsClient",
            "UnityWndClass", "RiotWindowClass", "Valve001", "SDL_app", "GLFW30",
            "LWJGL", "grcWindow", "CryENGINE", "Direct3DWindowClass", "Frostbite", "REDengine"
        };

        private static readonly HashSet<string> DESKTOP_SHELL_CLASSES = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland"
        };

        private readonly AppSettings _settings;
        private readonly Action _onShowPanelRequested;
        private readonly Action _onExplorerRestarted;
        private readonly uint _ownPid;
        private readonly object _surfaceLock = new object();
        private readonly Dictionary<int, GlyphAtlas> _atlasCache = new Dictionary<int, GlyphAtlas>();
        private MonitorEyeSurface[] _surfaces = new MonitorEyeSurface[0];

        private Rectangle _virtualBounds;
        private IntPtr _desktopParent = IntPtr.Zero, _defViewHwnd = IntPtr.Zero, _workerWInProgman = IntPtr.Zero;
        private bool _isRaisedDesktop = false;
        private System.Windows.Forms.Timer _reattachTimer = null;
        private int _reattachRetriesLeft = 0;

        private Thread _renderThread;
        private volatile bool _running = false;
        private volatile bool _isPausedByGame = false;
        private volatile bool _isGameWindowFocused = false;
        private volatile bool _centerGazeDuringGame = false;
        private const uint TIMER_ALL_ACCESS = 0x1F0003;
        private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x00000002;
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWaitableTimerExW(IntPtr lpTimerAttributes, string lpTimerName, uint dwFlags, uint dwDesiredAccess);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetWaitableTimer(IntPtr hTimer, ref long pDueTime, int lPeriod, IntPtr pfnCompletionRoutine, IntPtr lpArgToCompletionRoutine, bool fResume);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        private volatile int _measuredFps = 0;
        private volatile float _lastFrameMs = 0f;
        private volatile bool _isIdleThrottled = false;
        private volatile int _activeCellCount = 0;
        private volatile int _wakeRequest = 0;
        private volatile int _needBgClear = 1;
        private float _wakeProgress = 1.0f;
        private bool _wasPausedLastFrame = false;
        private volatile int _pendingPupilArgb, _pendingIrisArgb, _pendingScleraArgb, _pendingEyelidArgb, _pendingBrightnessPct;
        private volatile int _colorDirty = 0;
        private volatile int _pendingLashesEnabled, _pendingLashVariant, _pendingCharSetMode, _charSetDirty = 0;
        private volatile int _pendingHybridBackdropPct, _pendingLimbalRingPct, _pendingCatchlightStyle;
        private volatile string _pendingCustomText;
        private volatile int _pairCenterX = 0, _pairCenterY = 0;
        private volatile bool _pairSyncActive = false;

        public bool IsPausedByGame { get { return _isPausedByGame; } }
        public bool IsGameWindowFocused { get { return _isGameWindowFocused; } }
        public int MeasuredFps { get { return _measuredFps; } }
        public float LastFrameMs { get { return _lastFrameMs; } }
        public bool IsIdleThrottled { get { return _isIdleThrottled; } }
        public int ActiveCellCount { get { return _activeCellCount; } }
        public Action OnDisplaysChanged;

        public static Screen[] GetOrderedScreens()
        {
            Screen[] screens = Screen.AllScreens;
            Array.Sort(screens, delegate(Screen a, Screen b)
            {
                int cmp = a.Bounds.Left.CompareTo(b.Bounds.Left);
                if (cmp != 0) return cmp;
                return a.Bounds.Top.CompareTo(b.Bounds.Top);
            });
            return screens;
        }

        public WallpaperHostForm(AppSettings settings, Action onShowPanelRequested, Action onExplorerRestarted)
        {
            _settings = settings;
            _onShowPanelRequested = onShowPanelRequested;
            _onExplorerRestarted = onExplorerRestarted;
            _ownPid = (uint)Process.GetCurrentProcess().Id;
            _pendingPupilArgb = settings.PupilColor.ToArgb();
            _pendingIrisArgb = settings.IrisColor.ToArgb();
            _pendingScleraArgb = settings.ScleraColor.ToArgb();
            _pendingEyelidArgb = settings.EyelidColor.ToArgb();
            _pendingBrightnessPct = settings.EyeBrightnessPct;
            _pendingLashesEnabled = settings.EyelashesEnabled ? 1 : 0;
            _pendingLashVariant = Math.Max(0, Math.Min(4, settings.EyelashVariant));
            _pendingCharSetMode = Math.Max(0, Math.Min(3, settings.CharSetMode));
            _pendingHybridBackdropPct = Math.Max(0, Math.Min(45, settings.HybridBackdropPct));
            _pendingLimbalRingPct = Math.Max(0, Math.Min(100, settings.LimbalRingPct));
            _pendingCatchlightStyle = Math.Max(0, Math.Min(2, settings.CatchlightStyle));
            _pendingCustomText = settings.CustomCharText ?? "01";

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            SetStyle(ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE; return cp; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_ERASEBKGND) { m.Result = new IntPtr(1); return; }
            if (m.Msg == WM_DISPLAYCHANGE)
            {
                BeginInvoke(new Action(delegate
                {
                    RebuildSurfaces();
                    Action cb = OnDisplaysChanged;
                    if (cb != null) cb();
                }));
            }
            else if (WM_SHOW_PANEL != 0 && m.Msg == (int)WM_SHOW_PANEL)
            {
                if (_onShowPanelRequested != null) _onShowPanelRequested();
                return;
            }
            else if (WM_TASKBAR_CREATED != 0 && m.Msg == (int)WM_TASKBAR_CREATED)
            {
                BeginInvoke(new Action(delegate
                {
                    ReattachToDesktop();
                    if (_onExplorerRestarted != null) _onExplorerRestarted();
                }));
            }
            base.WndProc(ref m);
        }

        public void TriggerWakeAnimation()
        {
            Interlocked.Exchange(ref _wakeRequest, 1);
            Interlocked.Exchange(ref _needBgClear, 1);
        }

        public void UpdateAppearanceLive(Color pupil, Color iris, Color sclera, Color eyelid, int brightnessPct)
        {
            _pendingPupilArgb = pupil.ToArgb();
            _pendingIrisArgb = iris.ToArgb();
            _pendingScleraArgb = sclera.ToArgb();
            _pendingEyelidArgb = eyelid.ToArgb();
            _pendingBrightnessPct = brightnessPct;
            Interlocked.Exchange(ref _colorDirty, 1);
        }

        public void UpdateEyelashesLive(bool enabled, int variant)
        {
            _pendingLashesEnabled = enabled ? 1 : 0;
            _pendingLashVariant = Math.Max(0, Math.Min(4, variant));
        }

        public void UpdateCharSetLive(int mode, string customText)
        {
            _pendingCharSetMode = Math.Max(0, Math.Min(3, mode));
            _pendingCustomText = customText ?? "01";
            Interlocked.Exchange(ref _charSetDirty, 1);
        }

        public void UpdateScanLookLive(int backdropPct, int limbalPct, int catchlightStyle)
        {
            _pendingHybridBackdropPct = Math.Max(0, Math.Min(45, backdropPct));
            _pendingLimbalRingPct = Math.Max(0, Math.Min(100, limbalPct));
            _pendingCatchlightStyle = Math.Max(0, Math.Min(2, catchlightStyle));
        }

        public void AttachAndStart()
        {
            CreateHandle();
            ReattachToDesktop();
            RebuildSurfaces();
            if (_settings.WakeAnimation) TriggerWakeAnimation();

            _running = true;
            _renderThread = new Thread(RenderLoop);
            _renderThread.IsBackground = true;
            _renderThread.Priority = ThreadPriority.AboveNormal;
            _renderThread.Start();
        }

        private void ScheduleReattachRetry()
        {
            if (_reattachTimer == null)
            {
                _reattachTimer = new System.Windows.Forms.Timer { Interval = 150 };
                _reattachTimer.Tick += delegate
                {
                    if (_reattachRetriesLeft <= 0 || IsDisposed)
                    {
                        _reattachTimer.Stop();
                        return;
                    }
                    _reattachRetriesLeft--;
                    if (TryAttachDesktopOnce())
                    {
                        _reattachTimer.Stop();
                        if (_surfaces.Length == 0 || _virtualBounds != SystemInformation.VirtualScreen)
                        {
                            RebuildSurfaces();
                        }
                    }
                };
            }
            if (!_reattachTimer.Enabled)
            {
                _reattachRetriesLeft = 80;
                _reattachTimer.Start();
            }
        }

        private void ReattachToDesktop()
        {
            if (!TryAttachDesktopOnce())
            {
                ScheduleReattachRetry();
            }
        }

        private bool TryAttachDesktopOnce()
        {
            try
            {
                _desktopParent = IntPtr.Zero; _defViewHwnd = IntPtr.Zero; _workerWInProgman = IntPtr.Zero;
                _isRaisedDesktop = false;

                IntPtr progman = FindWindow("Progman", null);
                if (progman == IntPtr.Zero) return false;

                int progmanEx = GetWindowLong(progman, GWL_EXSTYLE);
                bool hasNoRedir = (progmanEx & WS_EX_NOREDIRECTIONBITMAP) != 0;
                IntPtr defInProgman = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                IntPtr workerInProgman = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);

                IntPtr classicWorker = IntPtr.Zero;
                IntPtr classicDefView = IntPtr.Zero;
                bool hasRaisedWorker = (defInProgman != IntPtr.Zero && workerInProgman != IntPtr.Zero);

                if (!hasRaisedWorker)
                {
                    IntPtr res;
                    SendMessageTimeout(progman, 0x052C, new IntPtr(0x0D), new IntPtr(0x01), SMTO_ABORTIFHUNG, 1000, out res);
                    defInProgman = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                    workerInProgman = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
                    hasRaisedWorker = (defInProgman != IntPtr.Zero && workerInProgman != IntPtr.Zero);

                    if (!hasRaisedWorker)
                    {
                        SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 1000, out res);
                        defInProgman = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                        workerInProgman = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
                        hasRaisedWorker = (defInProgman != IntPtr.Zero && workerInProgman != IntPtr.Zero);
                    }

                    if (!hasRaisedWorker)
                    {
                        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                        {
                            IntPtr dv = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                            if (dv != IntPtr.Zero) { classicDefView = dv; classicWorker = FindWindowEx(IntPtr.Zero, hWnd, "WorkerW", null); return false; }
                            return true;
                        }, IntPtr.Zero);
                    }
                }

                if (hasNoRedir || hasRaisedWorker)
                {
                    _isRaisedDesktop = true;
                    _desktopParent = progman;
                    _defViewHwnd = defInProgman;
                    _workerWInProgman = workerInProgman;
                }
                else
                {
                    _defViewHwnd = classicDefView;
                    _desktopParent = (classicWorker != IntPtr.Zero) ? classicWorker : progman;
                }

                _virtualBounds = SystemInformation.VirtualScreen;
                int style = (GetWindowLong(Handle, GWL_STYLE) & ~WS_POPUP) | WS_CHILD;
                SetWindowLong(Handle, GWL_STYLE, style);

                int exStyle = GetWindowLong(Handle, GWL_EXSTYLE);
                if (_isRaisedDesktop)
                {
                    SetWindowLong(Handle, GWL_EXSTYLE, exStyle | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                    SetLayeredWindowAttributes(Handle, 0, 255, LWA_ALPHA);
                }
                else
                {
                    SetWindowLong(Handle, GWL_EXSTYLE, (exStyle & ~WS_EX_LAYERED) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                }

                SetParent(Handle, _desktopParent);
                if (_isRaisedDesktop) SetLayeredWindowAttributes(Handle, 0, 255, LWA_ALPHA);

                RECT pr;
                int relX = 0, relY = 0;
                if (GetWindowRect(_desktopParent, out pr)) { relX = _virtualBounds.Left - pr.Left; relY = _virtualBounds.Top - pr.Top; }

                IntPtr zAfter = (_isRaisedDesktop && _defViewHwnd != IntPtr.Zero) ? _defViewHwnd : HWND_TOP;
                SetWindowPos(Handle, zAfter, relX, relY, _virtualBounds.Width, _virtualBounds.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_FRAMECHANGED);
                if (_isRaisedDesktop && _workerWInProgman != IntPtr.Zero)
                    SetWindowPos(_workerWInProgman, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

                ShowWindow(Handle, SW_SHOW);
                Interlocked.Exchange(ref _needBgClear, 1);
                Invalidate();

                if (_isRaisedDesktop) return (_defViewHwnd != IntPtr.Zero && _workerWInProgman != IntPtr.Zero);
                return (_defViewHwnd != IntPtr.Zero);
            }
            catch { return false; }
        }

        public void RebuildSurfaces()
        {
            lock (_surfaceLock)
            {
                for (int i = 0; i < _surfaces.Length; i++) _surfaces[i].Dispose();
                _virtualBounds = SystemInformation.VirtualScreen;

                RECT pr;
                int relX = 0, relY = 0;
                if (_desktopParent != IntPtr.Zero && GetWindowRect(_desktopParent, out pr))
                { relX = _virtualBounds.Left - pr.Left; relY = _virtualBounds.Top - pr.Top; }

                IntPtr zAfter = (_isRaisedDesktop && _defViewHwnd != IntPtr.Zero) ? _defViewHwnd : HWND_TOP;
                SetWindowPos(Handle, zAfter, relX, relY, _virtualBounds.Width, _virtualBounds.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                if (_isRaisedDesktop && _workerWInProgman != IntPtr.Zero)
                    SetWindowPos(_workerWInProgman, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

                Screen[] allScreens = GetOrderedScreens();
                int mode = _settings.MonitorMode;
                if (mode < 0 || mode > allScreens.Length) mode = 0;
                List<Screen> ordered = new List<Screen>(allScreens.Length);
                if (mode == 0)
                {
                    for (int i = 0; i < allScreens.Length; i++) ordered.Add(allScreens[i]);
                }
                else
                {
                    ordered.Add(allScreens[mode - 1]);
                }

                List<MonitorEyeSurface> list = new List<MonitorEyeSurface>();
                bool pairActive = _settings.PairOfEyes && ordered.Count >= 2;
                if (pairActive)
                {
                    long sumX = 0, sumY = 0;
                    for (int i = 0; i < ordered.Count; i++)
                    {
                        Rectangle sb = ordered[i].Bounds;
                        sumX += sb.Left + sb.Width / 2;
                        sumY += sb.Top + sb.Height / 2;
                    }
                    _pairCenterX = (int)(sumX / ordered.Count);
                    _pairCenterY = (int)(sumY / ordered.Count);
                    _pairSyncActive = true;
                }
                else
                {
                    _pairSyncActive = false;
                    _pairCenterX = 0;
                    _pairCenterY = 0;
                }
                int density = Math.Max(0, Math.Min(2, _settings.GridDensity));
                for (int i = 0; i < ordered.Count; i++)
                {
                    Rectangle sb = ordered[i].Bounds;
                    int minDim = Math.Min(sb.Width, sb.Height);
                    int cellSz;
                    if (density <= 0)
                        cellSz = Math.Max(10, Math.Min(22, (int)Math.Round(minDim / 68.0)));
                    else if (density >= 2)
                        cellSz = Math.Max(7, Math.Min(14, (int)Math.Round(minDim / 116.0)));
                    else
                        cellSz = Math.Max(8, Math.Min(18, (int)Math.Round(minDim / 90.0)));
                    GlyphAtlas atlas;
                    if (!_atlasCache.TryGetValue(cellSz, out atlas))
                    {
                        atlas = new GlyphAtlas(
                            cellSz,
                            Color.FromArgb(_pendingPupilArgb),
                            Color.FromArgb(_pendingIrisArgb),
                            Color.FromArgb(_pendingScleraArgb),
                            Color.FromArgb(_pendingEyelidArgb),
                            _pendingBrightnessPct);
                        atlas.RebuildGlyphs(_pendingCharSetMode, _pendingCustomText);
                        _atlasCache[cellSz] = atlas;
                    }
                    bool mirror = pairActive && (i < ordered.Count / 2);
                    list.Add(new MonitorEyeSurface(sb, _virtualBounds, atlas, i + 1, mirror, density));
                }
                _surfaces = list.ToArray();
                int totalCells = 0;
                for (int i = 0; i < _surfaces.Length; i++) totalCells += _surfaces[i].CellCount;
                _activeCellCount = totalCells;
            }
            Interlocked.Exchange(ref _needBgClear, 1);
        }

        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Color.Black); }

        private void CheckFullscreenAndOcclusion()
        {
            bool fullscreenGame = false, gameFocused = false;
            int quns;
            if (SHQueryUserNotificationState(out quns) == 0 && (quns == 2 || quns == 3 || quns == 4))
            { fullscreenGame = true; gameFocused = true; }

            IntPtr fg = GetForegroundWindow();
            RECT fgRect = new RECT();
            bool hasFg = (fg != IntPtr.Zero && fg != Handle && IsWindowVisible(fg) && !IsIconic(fg) && GetWindowRect(fg, out fgRect));
            bool fgIsShellOrOwn = false;

            if (hasFg)
            {
                uint fgPid; GetWindowThreadProcessId(fg, out fgPid);
                StringBuilder sb = new StringBuilder(64); GetClassName(fg, sb, sb.Capacity);
                string cls = sb.ToString();

                if (fgPid == _ownPid || DESKTOP_SHELL_CLASSES.Contains(cls)) fgIsShellOrOwn = true;
                else if (KNOWN_GAME_CLASSES.Contains(cls))
                {
                    gameFocused = true;
                    if (!fullscreenGame)
                    {
                        Screen scr = Screen.FromHandle(fg);
                        int gw = fgRect.Right - fgRect.Left, gh = fgRect.Bottom - fgRect.Top;
                        if (gw >= scr.Bounds.Width * 0.92 && gh >= scr.Bounds.Height * 0.92) fullscreenGame = true;
                    }
                }
                else if (!fullscreenGame)
                {
                    int style = GetWindowLong(fg, GWL_STYLE);
                    if ((style & WS_CAPTION) == 0)
                    {
                        Screen scr = Screen.FromHandle(fg);
                        if (fgRect.Left <= scr.Bounds.Left + 2 && fgRect.Top <= scr.Bounds.Top + 2 &&
                            fgRect.Right >= scr.Bounds.Right - 2 && fgRect.Bottom >= scr.Bounds.Bottom - 2)
                        { fullscreenGame = true; gameFocused = true; }
                    }
                }
            }

            bool isGameActive = (gameFocused || fullscreenGame);
            bool fgZoomed = hasFg && !fgIsShellOrOwn && IsZoomed(fg);
            bool fgCanCover = hasFg && !fgIsShellOrOwn;
            bool allOccluded = true;

            lock (_surfaceLock)
            {
                if (_surfaces.Length == 0)
                {
                    allOccluded = fullscreenGame;
                }
                else
                {
                    for (int i = 0; i < _surfaces.Length; i++)
                    {
                        bool occ = false;
                        Rectangle b = _surfaces[i].ScreenBounds;
                        if (fullscreenGame && !fgCanCover)
                        {
                            occ = true;
                        }
                        else if (fgCanCover)
                        {
                            if (fgZoomed && fgRect.Left <= b.Left + 12 && fgRect.Top <= b.Top + 12 &&
                                fgRect.Right >= b.Right - 12 && fgRect.Bottom >= b.Bottom - 60)
                            {
                                occ = true;
                            }
                            else if (isGameActive)
                            {
                                int ixLeft = fgRect.Left > b.Left ? fgRect.Left : b.Left;
                                int ixTop = fgRect.Top > b.Top ? fgRect.Top : b.Top;
                                int ixRight = fgRect.Right < b.Right ? fgRect.Right : b.Right;
                                int ixBottom = fgRect.Bottom < b.Bottom ? fgRect.Bottom : b.Bottom;
                                int ixW = ixRight - ixLeft;
                                int ixH = ixBottom - ixTop;
                                if (ixW >= b.Width * 0.92 && ixH >= b.Height * 0.92)
                                    occ = true;
                            }
                        }
                        _surfaces[i].IsOccluded = occ;
                        if (!occ) allOccluded = false;
                    }
                }
            }

            _isGameWindowFocused = gameFocused;
            _isPausedByGame = isGameActive && allOccluded;
            _centerGazeDuringGame = isGameActive && !allOccluded;
            if (_isPausedByGame) _measuredFps = 0;
        }

        private void RenderLoop()
        {
            timeBeginPeriod(1);
            IntPtr paceTimer = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
            if (paceTimer == IntPtr.Zero)
                paceTimer = CreateWaitableTimerExW(IntPtr.Zero, null, 0, TIMER_ALL_ACCESS);
            Stopwatch sw = Stopwatch.StartNew();
            double lastSec = sw.Elapsed.TotalSeconds, lastCheckSec = -1.0, fpsWin = lastSec;
            int fpsFrames = 0;

            try
            {
                while (_running)
                {
                    double frameStart = sw.Elapsed.TotalSeconds;
                    if (frameStart - lastCheckSec >= 0.35) { CheckFullscreenAndOcclusion(); lastCheckSec = frameStart; }

                    if (_isPausedByGame)
                    {
                        _wasPausedLastFrame = true; _measuredFps = 0; _lastFrameMs = 0f; _isIdleThrottled = false; Thread.Sleep(180);
                        lastSec = sw.Elapsed.TotalSeconds; fpsWin = lastSec; fpsFrames = 0;
                        continue;
                    }

                    if (_wasPausedLastFrame)
                    {
                        _wasPausedLastFrame = false;
                        Interlocked.Exchange(ref _needBgClear, 1);
                        if (_settings.WakeAnimation) _wakeProgress = 0.0f;
                    }
                    if (Interlocked.Exchange(ref _wakeRequest, 0) == 1) _wakeProgress = 0.0f;

                    double dt = frameStart - lastSec;
                    if (dt > 0.05) dt = 0.05; else if (dt < 0.0005) dt = 0.0005;
                    lastSec = frameStart;

                    if (_wakeProgress < 1.0f) _wakeProgress = (float)Math.Min(1.0, _wakeProgress + dt / 1.15);

                    if (Interlocked.Exchange(ref _colorDirty, 0) == 1)
                    {
                        Color pc = Color.FromArgb(_pendingPupilArgb);
                        Color ic = Color.FromArgb(_pendingIrisArgb);
                        Color sc = Color.FromArgb(_pendingScleraArgb);
                        Color el = Color.FromArgb(_pendingEyelidArgb);
                        int br = _pendingBrightnessPct;
                        lock (_surfaceLock)
                        {
                            foreach (KeyValuePair<int, GlyphAtlas> kv in _atlasCache)
                                kv.Value.RebuildPalettes(pc, ic, sc, el, br);
                        }
                    }

                    if (Interlocked.Exchange(ref _charSetDirty, 0) == 1)
                    {
                        int csMode = _pendingCharSetMode;
                        string csText = _pendingCustomText;
                        lock (_surfaceLock)
                        {
                            foreach (KeyValuePair<int, GlyphAtlas> kv in _atlasCache)
                                kv.Value.RebuildGlyphs(csMode, csText);
                        }
                    }

                    bool anyActive = false;
                    POINT pt; GetCursorPos(out pt);
                    IntPtr dc = GetDC(Handle);
                    if (dc != IntPtr.Zero)
                    {
                        try
                        {
                            if (Interlocked.Exchange(ref _needBgClear, 0) == 1)
                                PatBlt(dc, 0, 0, _virtualBounds.Width, _virtualBounds.Height, BLACKNESS);

                            bool useCustom = _settings.UseCustomIris;
                            bool useTc = _settings.CustomIrisTrueColor;
                            bool darkPupil = _settings.CustomIrisDarkPupil;
                            bool catMode = _settings.CatPupilMode;
                            bool lashesOn = (_pendingLashesEnabled != 0);
                            int lashVar = _pendingLashVariant;
                            bool liveReflexes = _settings.LiveReflexes;
                            int backdropPct = _pendingHybridBackdropPct;
                            int limbalPct = _pendingLimbalRingPct;
                            int catchStyle = _pendingCatchlightStyle;
                            bool pairSync = _pairSyncActive;
                            int pairCx = _pairCenterX;
                            int pairCy = _pairCenterY;
                            bool centerGaze = _centerGazeDuringGame;
                            lock (_surfaceLock)
                            {
                                for (int i = 0; i < _surfaces.Length; i++)
                                {
                                    _surfaces[i].RenderFrame(dc, frameStart, dt, pt.X, pt.Y, _wakeProgress, useCustom, useTc, darkPupil, catMode, lashesOn, lashVar, liveReflexes, backdropPct, limbalPct, catchStyle, pairSync, pairCx, pairCy, centerGaze);
                                    if (!_surfaces[i].IsOccluded && _surfaces[i].WantsFullRefreshRate) anyActive = true;
                                }
                            }
                        }
                        finally { ReleaseDC(Handle, dc); }
                    }

                    double renderMs = (sw.Elapsed.TotalSeconds - frameStart) * 1000.0;
                    _lastFrameMs = _lastFrameMs <= 0f ? (float)renderMs : (float)(_lastFrameMs * 0.85 + renderMs * 0.15);

                    fpsFrames++;
                    double nowSec = sw.Elapsed.TotalSeconds;
                    if (nowSec - fpsWin >= 0.5) { _measuredFps = (int)Math.Round(fpsFrames / (nowSec - fpsWin)); fpsFrames = 0; fpsWin = nowSec; }

                    int targetFps = _settings.TargetFps;
                    bool idleNow = _settings.AdaptiveIdleFps && !anyActive && _wakeProgress >= 1.0f;
                    _isIdleThrottled = idleNow;
                    int effFps = idleNow ? Math.Min(targetFps, 40) : targetFps;
                    double targetDur = 1.0 / (effFps > 0 ? effFps : 165);
                    double rem = targetDur - (sw.Elapsed.TotalSeconds - frameStart);
                    if (rem > 0.0002)
                    {
                        if (paceTimer != IntPtr.Zero)
                        {
                            long due = -(long)(rem * 10000000.0);
                            if (due < -1000)
                            {
                                SetWaitableTimer(paceTimer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false);
                                WaitForSingleObject(paceTimer, 60);
                            }
                        }
                        else if (rem > 0.002)
                        {
                            Thread.Sleep((int)((rem - 0.001) * 1000.0));
                        }
                    }
                }
            }
            catch { }
            finally
            {
                if (paceTimer != IntPtr.Zero) CloseHandle(paceTimer);
                timeEndPeriod(1);
            }
        }

        public void StopAndDispose()
        {
            _running = false;
            try { if (_reattachTimer != null) { _reattachTimer.Stop(); _reattachTimer.Dispose(); _reattachTimer = null; } } catch { }
            try { if (_renderThread != null && _renderThread.IsAlive) _renderThread.Join(500); } catch { }
            lock (_surfaceLock)
            {
                for (int i = 0; i < _surfaces.Length; i++) _surfaces[i].Dispose();
                _surfaces = new MonitorEyeSurface[0];
            }
            try { if (!IsDisposed) Close(); } catch { }
        }
    }
}
