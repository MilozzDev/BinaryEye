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
    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;

    private const int WS_CHILD = 0x40000000;
    private const int WS_POPUP = unchecked((int)0x80000000);
    private const int WS_CAPTION = 0x00C00000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;

    private const uint LWA_COLORKEY = 0x00000001;
    private const uint LWA_ALPHA = 0x00000002;

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SWP_ASYNCWINDOWPOS = 0x4000;
    private const uint SMTO_NORMAL = 0x0000;
    private const uint SMTO_ABORTIFHUNG = 0x0002;
    private const uint GA_ROOT = 2;

    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;

    private const uint SRCCOPY = 0x00CC0020;
    private const uint BLACKNESS = 0x00000042;
    private const uint DIB_RGB_COLORS = 0;

    private const uint PAGE_READWRITE = 0x04;
    private const uint FILE_MAP_ALL_ACCESS = 0x000F001F;

    private const int DWMWA_CLOAKED = 14;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const int DWMWA_BORDER_COLOR = 34;

    private const int WM_ERASEBKGND = 0x0014;
    private const int WM_DISPLAYCHANGE = 0x007E;

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
    private const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;
    private const uint EVENT_OBJECT_DESTROY = 0x8001;
    private const uint EVENT_OBJECT_SHOW = 0x8002;
    private const uint EVENT_OBJECT_HIDE = 0x8003;
    private const uint EVENT_OBJECT_CLOAKED = 0x8017;
    private const uint EVENT_OBJECT_UNCLOAKED = 0x8018;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
    private const int OBJID_WINDOW = 0;
    private const int CHILDID_SELF = 0;

    private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
    private static readonly IntPtr HWND_TOP = IntPtr.Zero;
    private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
    private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
    private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);
    private static uint WM_SHOW_PANEL = 0;
    private static uint WM_TASKBAR_CREATED = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize; public int biWidth; public int biHeight;
        public ushort biPlanes; public ushort biBitCount; public uint biCompression;
        public uint biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter;
        public uint biClrUsed; public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; public uint bmiColors; }

    [StructLayout(LayoutKind.Sequential)]
    private struct ACCENT_POLICY { public int AccentState; public int AccentFlags; public uint GradientColor; public int AnimationId; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWCOMPOSITIONATTRIBDATA { public int Attribute; public IntPtr Data; public int SizeOfData; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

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
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string lpString);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] private static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint pcrKey, out byte pbAlpha, out uint pdwFlags);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr hIcon);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hWinEventHook);
    [DllImport("user32.dll")] private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight, IntPtr hdcSrc, int nXSrc, int nYSrc, uint dwRop);
    [DllImport("gdi32.dll")] private static extern bool PatBlt(IntPtr hdc, int nXLeft, int nYLeft, int nWidth, int nHeight, uint dwRop);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int pquns);
    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint uPeriod);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint uPeriod);
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateFileMappingW(IntPtr hFile, IntPtr lpAttributes, uint flProtect, uint dwMaxSizeHigh, uint dwMaxSizeLow, string lpName);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr MapViewOfFile(IntPtr hFileMappingObject, uint dwDesiredAccess, uint dwFileOffsetHigh, uint dwFileOffsetLow, UIntPtr dwNumberOfBytesToMap);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool UnmapViewOfFile(IntPtr lpBaseAddress);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateEventW(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetEvent(IntPtr hEvent);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);
    [DllImport("Windows.UI.Xaml.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int InitializeXamlDiagnosticsEx(
        [MarshalAs(UnmanagedType.LPWStr)] string endPointName,
        uint pid,
        [MarshalAs(UnmanagedType.LPWStr)] string wszDllXamlDiagnostics,
        [MarshalAs(UnmanagedType.LPWStr)] string wszTAPDllName,
        Guid tapClsid,
        [MarshalAs(UnmanagedType.LPWStr)] string wszInitializationData);

    private static string AppDataDir
    {
        get
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BinaryEyeWallpaper");
            if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            return d;
        }
    }

    private static string ExeDir
    {
        get { return Path.GetDirectoryName(Application.ExecutablePath) ?? AppDomain.CurrentDomain.BaseDirectory; }
    }

    private static double FluentDecelerate(double t)
    {
        if (t <= 0.0) return 0.0;
        if (t >= 1.0) return 1.0;
        double inv = 1.0 - t;
        return 1.0 - inv * inv * inv;
    }

    private static byte ClampByte(int v)
    {
        if (v < 0) return 0;
        if (v > 255) return 255;
        return (byte)v;
    }

    private static Color HsvToColor(double hueDeg, double sat, double val)
    {
        double h = ((hueDeg % 360.0) + 360.0) % 360.0;
        double c = val * sat;
        double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        double m = val - c;
        double r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; }
        else if (h < 120) { r = x; g = c; }
        else if (h < 180) { g = c; b = x; }
        else if (h < 240) { r = x; b = c; }
        else if (h < 300) { r = x; b = c; }
        else { r = c; b = x; }
        return Color.FromArgb(255, ClampByte((int)Math.Round((r + m) * 255.0)), ClampByte((int)Math.Round((g + m) * 255.0)), ClampByte((int)Math.Round((b + m) * 255.0)));
    }

    private static void ColorToHsv(Color col, out double hueDeg, out double sat, out double val)
    {
        double r = col.R / 255.0, g = col.G / 255.0, b = col.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double d = max - min;
        val = max;
        sat = max <= 0.0001 ? 0.0 : d / max;
        if (d <= 0.0001) { hueDeg = 0.0; return; }
        if (max == r) hueDeg = 60.0 * (((g - b) / d) % 6.0);
        else if (max == g) hueDeg = 60.0 * (((b - r) / d) + 2.0);
        else hueDeg = 60.0 * (((r - g) / d) + 4.0);
        if (hueDeg < 0.0) hueDeg += 360.0;
    }

    private static string ColorToHex(Color c)
    {
        return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
    }

    private static bool TryParseHexColor(string s, out Color color)
    {
        color = Color.White;
        if (string.IsNullOrEmpty(s)) return false;
        string t = s.Trim();
        if (t.StartsWith("#")) t = t.Substring(1);
        if (t.Length != 6) return false;
        int val;
        if (!int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val)) return false;
        color = Color.FromArgb(255, (val >> 16) & 0xFF, (val >> 8) & 0xFF, val & 0xFF);
        return true;
    }

    private static Icon CreateEyeTrayIcon()
    {
        try
        {
            string icoPath = Path.Combine(ExeDir, "logo.ico");
            if (File.Exists(icoPath))
            {
                using (Icon fileIcon = new Icon(icoPath, 32, 32))
                {
                    return (Icon)fileIcon.Clone();
                }
            }
        }
        catch { }

        try
        {
            Icon assoc = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (assoc != null) return assoc;
        }
        catch { }

        try
        {
            using (Bitmap bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(255, 10, 10, 14))) g.FillEllipse(bg, 1, 1, 30, 30);
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddBezier(4, 16, 10, 7, 22, 7, 28, 16);
                    gp.AddBezier(28, 16, 22, 25, 10, 25, 4, 16);
                    gp.CloseFigure();
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(255, 228, 232, 242))) g.FillPath(sb, gp);
                }
                using (SolidBrush ib = new SolidBrush(Color.FromArgb(255, 48, 52, 62))) g.FillEllipse(ib, 10, 10, 12, 12);
                using (SolidBrush pb = new SolidBrush(Color.FromArgb(255, 255, 36, 36))) g.FillEllipse(pb, 12, 12, 8, 8);
                using (SolidBrush gb = new SolidBrush(Color.FromArgb(255, 255, 175, 175))) g.FillEllipse(gb, 14, 13, 3, 3);
                using (Pen rp = new Pen(Color.FromArgb(220, 255, 40, 40), 1.3f)) g.DrawEllipse(rp, 1.5f, 1.5f, 29, 29);

                IntPtr hIcon = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(hIcon).Clone(); }
                finally { DestroyIcon(hIcon); }
            }
        }
        catch { return SystemIcons.Application; }
    }

    private static bool IsRegistryAutostartEnabled()
    {
        try
        {
            using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RUN_REG_KEY, false))
            {
                if (rk == null) return false;
                object val = rk.GetValue(RUN_REG_VAL);
                return val != null && val.ToString().Length > 0;
            }
        }
        catch { return false; }
    }

    private static void DeleteRegistryAutostart()
    {
        try
        {
            using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RUN_REG_KEY, true))
            {
                if (rk != null && rk.GetValue(RUN_REG_VAL) != null) rk.DeleteValue(RUN_REG_VAL, false);
            }
        }
        catch { }
    }

    private static bool IsScheduledAutostartEnabled()
    {
        object service = null;
        object root = null;
        object task = null;
        try
        {
            Type t = Type.GetTypeFromProgID("Schedule.Service");
            if (t == null) return false;
            service = Activator.CreateInstance(t);
            t.InvokeMember("Connect", BindingFlags.InvokeMethod, null, service, null);
            root = t.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, service, new object[] { "\\" });
            task = root.GetType().InvokeMember("GetTask", BindingFlags.InvokeMethod, null, root, new object[] { TASK_SCHED_NAME });
            return task != null;
        }
        catch { return false; }
        finally
        {
            if (task != null) try { Marshal.FinalReleaseComObject(task); } catch { }
            if (root != null) try { Marshal.FinalReleaseComObject(root); } catch { }
            if (service != null) try { Marshal.FinalReleaseComObject(service); } catch { }
        }
    }

    private static bool TryRegisterScheduledAutostart()
    {
        object service = null;
        object root = null;
        object registered = null;
        try
        {
            Type t = Type.GetTypeFromProgID("Schedule.Service");
            if (t == null) return false;

            WindowsIdentity id = WindowsIdentity.GetCurrent();
            string userName = (id != null && !string.IsNullOrEmpty(id.Name))
                ? id.Name
                : (Environment.UserDomainName + "\\" + Environment.UserName);
            string userSid = (id != null && id.User != null) ? id.User.Value : userName;

            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo>\r\n" +
                "    <Description>Binary Eye Wallpaper - natychmiastowy autostart przy logowaniu (omija 10s Startup Delay Windows)</Description>\r\n" +
                "  </RegistrationInfo>\r\n" +
                "  <Triggers>\r\n" +
                "    <LogonTrigger>\r\n" +
                "      <Enabled>true</Enabled>\r\n" +
                "      <UserId>" + SecurityElement.Escape(userName) + "</UserId>\r\n" +
                "    </LogonTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\">\r\n" +
                "      <UserId>" + SecurityElement.Escape(userSid) + "</UserId>\r\n" +
                "      <LogonType>InteractiveToken</LogonType>\r\n" +
                "      <RunLevel>LeastPrivilege</RunLevel>\r\n" +
                "    </Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>false</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <WakeToRun>false</WakeToRun>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>4</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec>\r\n" +
                "      <Command>" + SecurityElement.Escape(Application.ExecutablePath) + "</Command>\r\n" +
                "      <Arguments>--autostart</Arguments>\r\n" +
                "      <WorkingDirectory>" + SecurityElement.Escape(ExeDir) + "</WorkingDirectory>\r\n" +
                "    </Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>";

            service = Activator.CreateInstance(t);
            t.InvokeMember("Connect", BindingFlags.InvokeMethod, null, service, null);
            root = t.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, service, new object[] { "\\" });
            registered = root.GetType().InvokeMember("RegisterTask", BindingFlags.InvokeMethod, null, root,
                new object[] { TASK_SCHED_NAME, xml, 6, null, null, 3, null });
            return registered != null;
        }
        catch { return false; }
        finally
        {
            if (registered != null) try { Marshal.FinalReleaseComObject(registered); } catch { }
            if (root != null) try { Marshal.FinalReleaseComObject(root); } catch { }
            if (service != null) try { Marshal.FinalReleaseComObject(service); } catch { }
        }
    }

    private static void DeleteScheduledAutostart()
    {
        object service = null;
        object root = null;
        try
        {
            Type t = Type.GetTypeFromProgID("Schedule.Service");
            if (t == null) return;
            service = Activator.CreateInstance(t);
            t.InvokeMember("Connect", BindingFlags.InvokeMethod, null, service, null);
            root = t.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, service, new object[] { "\\" });
            root.GetType().InvokeMember("DeleteTask", BindingFlags.InvokeMethod, null, root, new object[] { TASK_SCHED_NAME, 0 });
        }
        catch { }
        finally
        {
            if (root != null) try { Marshal.FinalReleaseComObject(root); } catch { }
            if (service != null) try { Marshal.FinalReleaseComObject(service); } catch { }
        }
    }

    private static bool IsAutostartEnabled()
    {
        return IsScheduledAutostartEnabled() || IsRegistryAutostartEnabled();
    }

    private static void SetAutostartEnabled(bool enabled)
    {
        if (enabled)
        {
            if (TryRegisterScheduledAutostart())
            {
                DeleteRegistryAutostart();
                return;
            }
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.CreateSubKey(RUN_REG_KEY))
                {
                    if (rk != null) rk.SetValue(RUN_REG_VAL, "\"" + Application.ExecutablePath + "\" --autostart");
                }
            }
            catch { }
        }
        else
        {
            DeleteScheduledAutostart();
            DeleteRegistryAutostart();
        }
    }

    private static void EnsureAutostartArgUpToDate()
    {
        try
        {
            if (IsRegistryAutostartEnabled() || IsScheduledAutostartEnabled())
            {
                SetAutostartEnabled(true);
            }
        }
        catch { }
    }

    public static void PerformCleanUninstall()
    {
        try { DesktopIconsManager.RestoreIfHidden(); } catch { }
        try { DesktopIconsManager.Apply(false); } catch { }

        try { DeleteScheduledAutostart(); } catch { }
        try { DeleteRegistryAutostart(); } catch { }

        try
        {
            string startMenuLnk = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                "Binary Eye Wallpaper.lnk");
            if (File.Exists(startMenuLnk)) File.Delete(startMenuLnk);
        }
        catch { }

        string appDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BinaryEyeWallpaper");
        try
        {
            if (Directory.Exists(appDataPath))
            {
                try
                {
                    Directory.Delete(appDataPath, true);
                }
                catch
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(appDataPath, "*", SearchOption.AllDirectories))
                        {
                            try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { }
                        }
                        string[] dirs = Directory.GetDirectories(appDataPath, "*", SearchOption.AllDirectories);
                        Array.Sort(dirs, delegate(string a, string b) { return b.Length.CompareTo(a.Length); });
                        foreach (string d in dirs)
                        {
                            try { Directory.Delete(d, true); } catch { }
                        }
                        Directory.Delete(appDataPath, true);
                    }
                    catch { }
                }

                if (Directory.Exists(appDataPath))
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "cmd.exe";
                    psi.Arguments = "/c timeout /t 2 /nobreak >nul & rd /s /q \"" + appDataPath + "\" >nul 2>&1";
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.WindowStyle = ProcessWindowStyle.Hidden;
                    Process.Start(psi);
                }
            }
        }
        catch { }
    }

    private static class DesktopIconsManager
    {
        private static bool _hiddenByUs = false;

        private static IntPtr FindDesktopListView()
        {
            IntPtr progman = FindWindow("Progman", null);
            IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView == IntPtr.Zero)
            {
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    IntPtr dv = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (dv != IntPtr.Zero) { defView = dv; return false; }
                    return true;
                }, IntPtr.Zero);
            }
            return defView == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
        }

        public static bool TryApplyOnce(bool hide)
        {
            try
            {
                IntPtr lv = FindDesktopListView();
                if (lv == IntPtr.Zero) return false;
                ShowWindow(lv, hide ? SW_HIDE : SW_SHOW);
                _hiddenByUs = hide;
                return true;
            }
            catch { return false; }
        }

        public static void Apply(bool hide)
        {
            TryApplyOnce(hide);
        }

        public static void ApplyWithStartupRetry(bool hide)
        {
            if (TryApplyOnce(hide)) return;
            for (int i = 0; i < 40; i++)
            {
                Thread.Sleep(150);
                if (TryApplyOnce(hide)) return;
            }
        }

        public static void RestoreIfHidden()
        {
            if (_hiddenByUs) Apply(false);
        }
    }
}
