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
using Wpf = System.Windows;
using WpfInt = System.Windows.Forms.Integration;

[assembly: System.Reflection.AssemblyTitle("Binary Eye Studio")]
[assembly: System.Reflection.AssemblyProduct("Binary Eye Studio")]
[assembly: System.Reflection.AssemblyCompany("M!lozz")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 M!lozz")]
[assembly: System.Reflection.AssemblyVersion("17.7.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("17.7.0.0")]

public static partial class Program
{
    private const string APP_NAME = "Binary Eye Wallpaper";
    private const string APP_VERSION = "v17.7";
    public const string APP_AUTHOR = "M!lozz";
    private const string BUILD_SIG = "BE-v17.7::M!lozz";
    private const string MUTEX_NAME = "Global\\BinaryEyeWallpaper_SingleInstance_v16";
    private const string RUN_REG_KEY = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RUN_REG_VAL = "BinaryEyeWallpaper";
    private const string TASK_SCHED_NAME = "BinaryEyeWallpaper_FastAutostart";

    private static readonly Guid CLSID_TASKBAR_TAP = new Guid("7A4E91C2-3D58-4B8F-9A21-6C8E4F02B116");
    private const string TAP_SHM_NAME = "Local\\BinaryEye_TaskbarTap_State_v17";
    private const string TAP_WAKE_NAME = "Local\\BinaryEye_TaskbarTap_Wake_v17";
    private const uint TAP_STATE_MAGIC = 0x42455450u;
    private const uint TAP_STATE_VERSION = 3u;

    private sealed class WallpaperAppContext : ApplicationContext
    {
        private readonly AppSettings _settings;
        private readonly TaskbarTapController _taskbar;
        private readonly WallpaperHostForm _host;
        private StudioWindow _studio = null;
        private readonly NotifyIcon _tray;
        private readonly Icon _trayIcon;
        private readonly ToolStripMenuItem _miOpenStudio;
        private readonly ToolStripMenuItem _miIris;
        private readonly ToolStripMenuItem _miStyles;
        private readonly ToolStripMenuItem[] _miStyleItems = new ToolStripMenuItem[5];
        private readonly ToolStripMenuItem _miThemes;
        private readonly ToolStripMenuItem _miLashesToggle;
        private readonly ToolStripMenuItem _miLashMenu;
        private readonly ToolStripMenuItem _miCharMenu;
        private readonly ToolStripMenuItem _miTestWake;
        private readonly ToolStripMenuItem _miResetEye;
        private readonly ToolStripMenuItem _miTbFullClear;
        private readonly ToolStripMenuItem _miTbHideAll;
        private readonly ToolStripMenuItem _miTaskbarMacOsDock;
        private readonly ToolStripMenuItem _miExit;
        private readonly ToolStripMenuItem[] _miLashVariants = new ToolStripMenuItem[5];
        private readonly ToolStripMenuItem[] _miCharSets = new ToolStripMenuItem[4];
        private bool _exiting = false;

        public WallpaperAppContext()
        {
            _settings = AppSettings.Load();
            Loc.ApplyLanguage(_settings.Language);
            _taskbar = new TaskbarTapController(_settings);
            _host = new WallpaperHostForm(_settings, delegate { OpenOrFocusStudio(0); }, delegate { _taskbar.OnExplorerRestarted(); });
            _host.OnDisplaysChanged = delegate
            {
                StudioWindow s = _studio;
                if (s != null) s.RefreshMonitorsList();
            };
            _host.AttachAndStart();

            UpdateChecker.CheckOnceAsync(APP_VERSION, delegate
            {
                StudioWindow s = _studio;
                if (s != null)
                {
                    try { s.Dispatcher.BeginInvoke(new Action(delegate { s.RefreshUpdateBanner(); })); }
                    catch { }
                }
            });

            ThreadPool.QueueUserWorkItem(delegate
            {
                if (_settings.HideDesktopIcons) DesktopIconsManager.ApplyWithStartupRetry(true);
                _taskbar.NotifyConfigChanged();
                EnsureAutostartArgUpToDate();
            });

            _trayIcon = CreateEyeTrayIcon();
            _tray = new NotifyIcon { Text = "Binary Eye Studio " + APP_VERSION + " by " + APP_AUTHOR, Icon = _trayIcon, Tag = BUILD_SIG };

            ContextMenuStrip menu = new ContextMenuStrip();
            _miOpenStudio = new ToolStripMenuItem(Loc.T("tray_open_studio"), null, delegate { OpenOrFocusStudio(0); });
            _miOpenStudio.Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(_miOpenStudio);
            _miIris = new ToolStripMenuItem(Loc.T("tray_iris_scanner"), null, delegate { OpenOrFocusStudio(2); });
            menu.Items.Add(_miIris);

            _miStyles = new ToolStripMenuItem(Loc.T("tray_quick_styles"));
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                ToolStripMenuItem smi = new ToolStripMenuItem(Loc.T("style_" + i + "_name"), null, delegate { ApplyQuickStyle(idx); });
                _miStyleItems[i] = smi;
                _miStyles.DropDownItems.Add(smi);
            }
            menu.Items.Add(_miStyles);

            _miThemes = new ToolStripMenuItem(Loc.T("tray_quick_themes"));
            List<ColorTheme> builtIns = AppSettings.GetBuiltInThemes();
            for (int i = 0; i < builtIns.Count; i++)
            {
                ColorTheme t = builtIns[i];
                _miThemes.DropDownItems.Add(t.Name, null, delegate { ApplyQuickTheme(t.Pupil, t.Iris, t.Sclera, t.Eyelid); });
            }
            menu.Items.Add(_miThemes);

            _miLashesToggle = new ToolStripMenuItem(Loc.T("tray_lashes_on"), null, delegate
            {
                ApplyQuickEyelashes(!_settings.EyelashesEnabled, _settings.EyelashVariant);
            });
            menu.Items.Add(_miLashesToggle);

            _miLashMenu = new ToolStripMenuItem(Loc.T("tray_lash_style"));
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                ToolStripMenuItem mi = new ToolStripMenuItem(Loc.T("lash_" + i), null, delegate
                {
                    ApplyQuickEyelashes(true, idx);
                });
                _miLashVariants[i] = mi;
                _miLashMenu.DropDownItems.Add(mi);
            }
            menu.Items.Add(_miLashMenu);

            _miCharMenu = new ToolStripMenuItem(Loc.T("tray_charset"));
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                ToolStripMenuItem mi = new ToolStripMenuItem(Loc.T("tray_charset_" + i), null, delegate
                {
                    ApplyQuickCharSet(idx);
                });
                _miCharSets[i] = mi;
                _miCharMenu.DropDownItems.Add(mi);
            }
            menu.Items.Add(_miCharMenu);

            _miTestWake = new ToolStripMenuItem(Loc.T("tray_test_wake"), null, delegate { _host.TriggerWakeAnimation(); });
            menu.Items.Add(_miTestWake);
            _miResetEye = new ToolStripMenuItem(Loc.T("tray_reset_eye"), null, delegate { ResetEyeQuick(); });
            menu.Items.Add(_miResetEye);
            menu.Items.Add(new ToolStripSeparator());
            _miTbFullClear = new ToolStripMenuItem(Loc.T("tray_tb_full_clear"), null, delegate
            {
                _settings.TaskbarHideCompletely = false;
                _settings.ApplyTaskbarPresetFullTransparent();
                _settings.Save();
                _taskbar.NotifyConfigChanged();
                if (_studio != null) _studio.RefreshTaskbarUi();
                UpdateTrayMenus();
            });
            menu.Items.Add(_miTbFullClear);
            _miTbHideAll = new ToolStripMenuItem(Loc.T("tb_hide_all"), null, delegate
            {
                _settings.TaskbarHideCompletely = !_settings.TaskbarHideCompletely;
                _settings.Save();
                _taskbar.NotifyConfigChanged();
                if (_studio != null) _studio.RefreshTaskbarUi();
                UpdateTrayMenus();
            });
            menu.Items.Add(_miTbHideAll);
            _miTaskbarMacOsDock = new ToolStripMenuItem(Loc.T("tray_tb_macos_dock"), null, delegate
            {
                _settings.TaskbarMacOsDock = !_settings.TaskbarMacOsDock;
                _settings.Save();
                _taskbar.NotifyConfigChanged();
                if (_studio != null) _studio.RefreshTaskbarUi();
                UpdateTrayMenus();
            });
            menu.Items.Add(_miTaskbarMacOsDock);
            menu.Items.Add(new ToolStripSeparator());
            _miExit = new ToolStripMenuItem(Loc.T("tray_exit"), null, delegate { ExitCleanly(); });
            menu.Items.Add(_miExit);

            _tray.ContextMenuStrip = menu;
            _tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenOrFocusStudio(0); };
            _tray.Visible = true;
            UpdateTrayMenus();

            SystemEvents.SessionEnding += delegate { ExitCleanly(); };
            SystemEvents.DisplaySettingsChanged += delegate
            {
                try
                {
                    _host.BeginInvoke(new Action(delegate
                    {
                        _host.RebuildSurfaces();
                        StudioWindow s = _studio;
                        if (s != null) s.RefreshMonitorsList();
                    }));
                }
                catch { }
            };
        }

        private void OpenOrFocusStudio(int tabIndex)
        {
            if (_exiting) return;
            if (_studio == null)
            {
                StudioWindow created = new StudioWindow(_settings, _host, _taskbar, UpdateTrayMenus, OnLanguageChanged, ExitCleanly, UninstallCleanly);
                _studio = created;
                created.Closed += delegate { if (_studio == created) _studio = null; };
                WpfInt.ElementHost.EnableModelessKeyboardInterop(created);
                created.SwitchToTab(tabIndex);
                created.Show();
                return;
            }
            if (_studio.WindowState == Wpf.WindowState.Minimized)
                _studio.WindowState = Wpf.WindowState.Normal;
            _studio.SwitchToTab(tabIndex);
            _studio.Activate();
        }

        private void OnLanguageChanged()
        {
            if (_exiting) return;
            StudioWindow old = _studio;
            int tab = (old != null) ? old.ActiveTabIndex : 4;
            _studio = null;
            try
            {
                _host.BeginInvoke(new Action(delegate
                {
                    if (_exiting) return;
                    try { if (old != null) old.Close(); } catch { }
                    OpenOrFocusStudio(tab);
                }));
            }
            catch { }
        }

        private void ApplyQuickStyle(int presetIdx)
        {
            if (_studio != null)
            {
                _studio.ApplyQuickLookPreset(presetIdx);
                return;
            }
            int oldDensity = _settings.GridDensity;
            if (presetIdx == 0)
            {
                _settings.CharSetMode = 0; _settings.GridDensity = 1; _settings.EyelashesEnabled = false;
                _settings.HybridBackdropPct = 0; _settings.LimbalRingPct = 0; _settings.CatchlightStyle = 0;
                _settings.CatPupilMode = false; _settings.UseCustomIris = false; _settings.CustomIrisTrueColor = false;
                _settings.PupilColor = Color.FromArgb(255, 0xFF, 0x1E, 0x1E);
                _settings.IrisColor = Color.White; _settings.ScleraColor = Color.White; _settings.EyelidColor = Color.White;
                _settings.EyeBrightnessPct = 100;
            }
            else if (presetIdx == 1)
            {
                _settings.CharSetMode = 2; _settings.GridDensity = 2; _settings.EyelashesEnabled = true; _settings.EyelashVariant = 0;
                _settings.HybridBackdropPct = 28; _settings.LimbalRingPct = 55; _settings.CatchlightStyle = 1;
                _settings.CatPupilMode = false; _settings.EyeBrightnessPct = 100;
            }
            else if (presetIdx == 2)
            {
                _settings.CharSetMode = 1; _settings.GridDensity = 1; _settings.EyelashesEnabled = true; _settings.EyelashVariant = 4;
                _settings.HybridBackdropPct = 0; _settings.LimbalRingPct = 40; _settings.CatchlightStyle = 1;
                _settings.CatPupilMode = false; _settings.CustomIrisTrueColor = false;
                _settings.PupilColor = Color.FromArgb(255, 0x00, 0xE6, 0xFF);
                _settings.IrisColor = Color.FromArgb(255, 0xD7, 0xF5, 0xFF);
                _settings.ScleraColor = Color.FromArgb(255, 0xD7, 0xF5, 0xFF);
                _settings.EyelidColor = Color.FromArgb(255, 0xB8, 0xDC, 0xE8);
            }
            else if (presetIdx == 3)
            {
                _settings.CharSetMode = 2; _settings.GridDensity = 1; _settings.CatPupilMode = true;
                _settings.EyelashesEnabled = true; _settings.EyelashVariant = 3;
                _settings.HybridBackdropPct = 20; _settings.LimbalRingPct = 60; _settings.CatchlightStyle = 1;
                _settings.EyeBrightnessPct = 100;
            }
            else if (presetIdx == 4)
            {
                _settings.CharSetMode = 0; _settings.GridDensity = 0; _settings.EyelashesEnabled = false;
                _settings.HybridBackdropPct = 0; _settings.LimbalRingPct = 25; _settings.CatchlightStyle = 2;
                _settings.EyeBrightnessPct = 45;
            }
            _settings.Save();
            _host.UpdateAppearanceLive(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor, _settings.EyeBrightnessPct);
            _host.UpdateEyelashesLive(_settings.EyelashesEnabled, _settings.EyelashVariant);
            _host.UpdateCharSetLive(_settings.CharSetMode, _settings.CustomCharText);
            _host.UpdateScanLookLive(_settings.HybridBackdropPct, _settings.LimbalRingPct, _settings.CatchlightStyle);
            if (_settings.GridDensity != oldDensity) _host.RebuildSurfaces();
            _taskbar.NotifyConfigChanged();
            UpdateTrayMenus();
        }

        private void UpdateTrayMenus()
        {
            if (_miOpenStudio != null) _miOpenStudio.Text = Loc.T("tray_open_studio");
            if (_miIris != null) _miIris.Text = Loc.T("tray_iris_scanner");
            if (_miStyles != null) _miStyles.Text = Loc.T("tray_quick_styles");
            for (int i = 0; i < _miStyleItems.Length; i++)
            {
                if (_miStyleItems[i] != null)
                    _miStyleItems[i].Text = Loc.T("style_" + i + "_name");
            }
            if (_miThemes != null) _miThemes.Text = Loc.T("tray_quick_themes");
            if (_miLashesToggle != null)
            {
                _miLashesToggle.Text = _settings.EyelashesEnabled ? Loc.T("tray_lashes_on") : Loc.T("tray_lashes_off");
                _miLashesToggle.Checked = _settings.EyelashesEnabled;
            }
            if (_miLashMenu != null) _miLashMenu.Text = Loc.T("tray_lash_style");
            if (_miCharMenu != null) _miCharMenu.Text = Loc.T("tray_charset");
            if (_miTestWake != null) _miTestWake.Text = Loc.T("tray_test_wake");
            if (_miResetEye != null) _miResetEye.Text = Loc.T("tray_reset_eye");
            if (_miTbFullClear != null) _miTbFullClear.Text = Loc.T("tray_tb_full_clear");
            if (_miTbHideAll != null)
            {
                _miTbHideAll.Text = Loc.T("tb_hide_all");
                _miTbHideAll.Checked = _settings.TaskbarHideCompletely;
            }
            if (_miTaskbarMacOsDock != null)
            {
                _miTaskbarMacOsDock.Text = Loc.T("tray_tb_macos_dock");
                _miTaskbarMacOsDock.Checked = _settings.TaskbarMacOsDock;
            }
            if (_miExit != null) _miExit.Text = Loc.T("tray_exit");
            int lv = Math.Max(0, Math.Min(4, _settings.EyelashVariant));
            for (int i = 0; i < _miLashVariants.Length; i++)
            {
                if (_miLashVariants[i] != null)
                {
                    _miLashVariants[i].Text = Loc.T("lash_" + i);
                    _miLashVariants[i].Checked = (i == lv);
                }
            }
            int cv = Math.Max(0, Math.Min(3, _settings.CharSetMode));
            for (int i = 0; i < _miCharSets.Length; i++)
            {
                if (_miCharSets[i] != null)
                {
                    _miCharSets[i].Text = Loc.T("tray_charset_" + i);
                    _miCharSets[i].Checked = (i == cv);
                }
            }
        }

        private void ApplyQuickTheme(Color pupil, Color iris, Color sclera, Color eyelid)
        {
            if (_studio != null)
            {
                if (_settings.CustomIrisTrueColor) _settings.CustomIrisTrueColor = false;
                _studio.ApplyColors(pupil, iris, sclera, eyelid, true);
                return;
            }
            _settings.PupilColor = pupil;
            _settings.IrisColor = iris;
            _settings.ScleraColor = sclera;
            _settings.EyelidColor = eyelid;
            _settings.CustomIrisTrueColor = false;
            _settings.Save();
            _host.UpdateAppearanceLive(pupil, iris, sclera, eyelid, _settings.EyeBrightnessPct);
            _taskbar.NotifyConfigChanged();
        }

        private void ApplyQuickEyelashes(bool enabled, int variant)
        {
            if (_studio != null)
            {
                _studio.ApplyEyelashes(enabled, variant);
                return;
            }
            int v = Math.Max(0, Math.Min(4, variant));
            _settings.EyelashesEnabled = enabled;
            _settings.EyelashVariant = v;
            _settings.Save();
            _host.UpdateEyelashesLive(enabled, v);
            UpdateTrayMenus();
        }

        private void ApplyQuickCharSet(int mode)
        {
            if (_studio != null)
            {
                _studio.ApplyCharSet(mode, _settings.CustomCharText);
                return;
            }
            int m = Math.Max(0, Math.Min(3, mode));
            _settings.CharSetMode = m;
            _settings.Save();
            _host.UpdateCharSetLive(m, _settings.CustomCharText);
            UpdateTrayMenus();
        }

        private void ResetEyeQuick()
        {
            if (_studio != null)
            {
                _studio.ResetEyeToDefaults();
                return;
            }
            _settings.UseCustomIris = false;
            _settings.CustomIrisTrueColor = false;
            _settings.CatPupilMode = false;
            _settings.CustomIrisDarkPupil = true;
            _settings.PupilColor = Color.FromArgb(255, 255, 30, 30);
            _settings.IrisColor = Color.White;
            _settings.ScleraColor = Color.White;
            _settings.EyelidColor = Color.White;
            _settings.EyeBrightnessPct = 100;
            _settings.EyelashesEnabled = false;
            _settings.EyelashVariant = 0;
            _settings.CharSetMode = 0;
            _settings.GridDensity = 1;
            _settings.HybridBackdropPct = 0;
            _settings.LimbalRingPct = 0;
            _settings.CatchlightStyle = 0;
            _settings.LiveReflexes = true;
            _settings.TaskbarHideCompletely = false;
            _settings.Save();
            _host.UpdateAppearanceLive(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor, _settings.EyeBrightnessPct);
            _host.UpdateEyelashesLive(_settings.EyelashesEnabled, _settings.EyelashVariant);
            _host.UpdateCharSetLive(_settings.CharSetMode, _settings.CustomCharText);
            _host.UpdateScanLookLive(0, 0, 0);
            _host.RebuildSurfaces();
            _taskbar.NotifyConfigChanged();
            UpdateTrayMenus();
            _host.TriggerWakeAnimation();
        }

        private void ExitCleanly()
        {
            if (_exiting) return;
            _exiting = true;
            try { _tray.Visible = false; _tray.Dispose(); } catch { }
            try { if (_trayIcon != null) _trayIcon.Dispose(); } catch { }
            try { if (_studio != null) { _studio.Close(); _studio = null; } } catch { }
            try { _host.StopAndDispose(); } catch { }
            try { _taskbar.Dispose(); } catch { }
            try { DesktopIconsManager.RestoreIfHidden(); } catch { }
            ExitThread();
        }

        private void UninstallCleanly()
        {
            if (_exiting) return;
            _exiting = true;
            try { _tray.Visible = false; _tray.Dispose(); } catch { }
            try { if (_trayIcon != null) _trayIcon.Dispose(); } catch { }
            try { if (_studio != null) { _studio.Close(); _studio = null; } } catch { }
            try { _host.StopAndDispose(); } catch { }
            try { _taskbar.Dispose(); } catch { }
            try { PerformCleanUninstall(); } catch { }
            try
            {
                string appDataPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BinaryEyeWallpaper");
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c timeout /t 2 /nobreak >nul & rd /s /q \"" + appDataPath + "\" >nul 2>&1";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch { }
            ExitThread();
        }
    }

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            ProfileOptimization.SetProfileRoot(AppDataDir);
            ProfileOptimization.StartProfile("startup_v16.profile");
        }
        catch { }

        bool isAutostart = false;
        if (args != null)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--autostart", StringComparison.OrdinalIgnoreCase))
                {
                    isAutostart = true;
                    break;
                }
            }
        }

        if (isAutostart)
        {
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
            ThreadPool.QueueUserWorkItem(delegate
            {
                Thread.Sleep(2500);
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal; } catch { }
            });
        }

        try { SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2); }
        catch { try { SetProcessDPIAware(); } catch { } }

        WM_SHOW_PANEL = RegisterWindowMessage("BinaryEyeWallpaper_ShowPanel_v16");
        WM_TASKBAR_CREATED = RegisterWindowMessage("TaskbarCreated");

        bool createdNew;
        using (Mutex mutex = new Mutex(true, MUTEX_NAME, out createdNew))
        {
            if (!createdNew)
            {
                PostMessage(HWND_BROADCAST, WM_SHOW_PANEL, IntPtr.Zero, IntPtr.Zero);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new WallpaperAppContext());
        }
    }
}
