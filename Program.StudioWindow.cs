using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Wpf = System.Windows;
using WpfC = System.Windows.Controls;
using WpfP = System.Windows.Controls.Primitives;
using WpfM = System.Windows.Media;
using WpfI = System.Windows.Media.Imaging;
using WpfA = System.Windows.Media.Animation;
using WpfS = System.Windows.Shapes;
using WpfInput = System.Windows.Input;
using WpfMarkup = System.Windows.Markup;
using WpfShell = System.Windows.Shell;
using WpfInterop = System.Windows.Interop;
using WpfThreading = System.Windows.Threading;
using Gdi = System.Drawing;
using WinForms = System.Windows.Forms;

public static partial class Program
{
    private sealed class StudioWindow : Wpf.Window
    {
        private readonly AppSettings _settings;
        private readonly WallpaperHostForm _host;
        private readonly TaskbarTapController _taskbar;
        private readonly Action _onTraySync;
        private readonly Action _onLanguageChanged;
        private readonly Action _onRequestExit;
        private readonly Action _onRequestUninstall;

        private readonly WpfM.TranslateTransform _openTx;
        private readonly WpfThreading.DispatcherTimer _statusTimer;

        private readonly WpfC.Border _badgeTap;
        private readonly WpfC.TextBlock _txtTapBadge;
        private readonly WpfC.TextBlock _txtFpsBadge;
        private readonly WpfC.Border _badgeIdle;

        private readonly WpfC.Border _updateBanner;
        private readonly WpfC.TextBlock _txtUpdateBanner;
        private bool _updateBannerDismissed = false;

        private readonly WpfC.Border[] _navItems = new WpfC.Border[5];
        private readonly WpfC.Border[] _navBars = new WpfC.Border[5];
        private readonly WpfC.TextBlock[] _navLabels = new WpfC.TextBlock[5];
        private readonly Wpf.UIElement[] _pages = new Wpf.UIElement[5];
        private int _activeTab = 0;

        private readonly VectorEyeWidget _heroEye;
        private readonly WpfC.Slider _slBrightness;
        private readonly WpfC.TextBlock _lblBrightness;
        private readonly WpfTheme.SegmentedControl _segDensity;
        private readonly WpfTheme.FluentToggle _tgStudioLashes;
        private readonly WpfC.ComboBox _cbStudioLashVariant;
        private readonly WpfTheme.FluentToggle _tgStudioCustomScan;
        private readonly WpfC.WrapPanel _studioThemesWrap;

        private readonly VectorEyeWidget _pickerEye;
        private readonly WpfC.Border[] _zoneBtns = new WpfC.Border[4];
        private readonly WpfS.Ellipse[] _zoneDots = new WpfS.Ellipse[4];
        private readonly WpfC.Border _activeSwatch;
        private readonly WpfC.TextBox _tbActiveHex;
        private readonly WpfTheme.WpfColorRainbowSlider _colorSlider;
        private readonly WpfC.WrapPanel _allThemesWrap;
        private readonly WpfC.Button _btnDeleteCustomTheme;
        private readonly WpfTheme.SegmentedControl _segCharSet;
        private readonly WpfC.TextBox _tbCustomChars;
        private readonly WpfC.Button _btnApplyChars;
        private readonly WpfTheme.SegmentedControl _segCatchlight;
        private readonly WpfC.Slider _slBackdrop;
        private readonly WpfC.TextBlock _lblBackdrop;
        private readonly WpfC.Slider _slLimbal;
        private readonly WpfC.TextBlock _lblLimbal;
        private int _selectedZone = 0;
        private string _selectedThemeName = "";

        private readonly WpfIrisScannerView _irisView;
        private readonly WpfC.Border _pillScanActive;
        private readonly WpfC.Border _pillTrueColor;
        private readonly WpfC.Border _pillDarkPupil;
        private readonly WpfC.Border _pillCatPupil;

        private readonly WpfS.Ellipse _tapStatusDot;
        private readonly WpfC.TextBlock _lblTapStatusMain;
        private readonly WpfC.TextBlock _lblTapLiveState;
        private readonly WpfTheme.FluentToggle _tgTbHideAll;
        private readonly WpfTheme.FluentToggle _tgTbRevealHover;
        private readonly WpfTheme.FluentToggle _tgTbDesktopClear;
        private readonly WpfTheme.FluentToggle _tgTbHideLine;
        private readonly WpfTheme.FluentToggle _tgTbMaxDim;
        private readonly WpfTheme.FluentToggle _tgTbEyeSync;
        private readonly WpfTheme.FluentToggle _tgTbRestoreStart;
        private readonly WpfTheme.FluentToggle _tgTbMacOsAnim;
        private readonly WpfC.StackPanel _tbAdvBody;
        private readonly WpfC.TextBlock _lblTbAdvArrow;
        private readonly WpfC.TextBlock _lblTbAdvHint;
        private readonly WpfC.Slider _slTbAlpha;
        private readonly WpfC.TextBlock _lblTbAlpha;
        private readonly WpfC.Border _swTbTint;
        private readonly WpfC.TextBox _tbTbHex;
        private readonly WpfC.Button _btnTbPick;

        private readonly WpfC.TextBlock _kpiFps;
        private readonly WpfC.TextBlock _kpiFrameMs;
        private readonly WpfC.TextBlock _kpiCells;
        private readonly WpfC.TextBlock _kpiEngine;
        private readonly WpfC.ComboBox _cbLanguage;
        private readonly WpfC.ComboBox _cbMonitor;
        private readonly WpfC.ComboBox _cbFps;
        private readonly WpfTheme.FluentToggle _tgAdaptiveIdle;
        private readonly WpfTheme.FluentToggle _tgLiveReflexes;
        private readonly WpfTheme.FluentToggle _tgPairEyes;
        private readonly WpfTheme.FluentToggle _tgHideIcons;
        private readonly WpfTheme.FluentToggle _tgWakeAnim;
        private readonly WpfTheme.FluentToggle _tgAutostart;

        private bool _updatingUi = false;

        public int ActiveTabIndex { get { return _activeTab; } }

        private static readonly string[] LANG_CODES = new string[]
        {
            "auto", "pl", "en", "es", "pt-BR", "ru", "zh-CN"
        };

        private static readonly string[] NAV_KEYS = new string[]
        {
            "nav_studio", "nav_colors", "nav_iris", "nav_taskbar", "nav_perf"
        };

        private static readonly string[] ZONE_KEYS = new string[]
        {
            "zone_pupil", "zone_iris", "zone_sclera", "zone_eyelid"
        };

        private static readonly string[] LASH_KEYS = new string[]
        {
            "lash_0", "lash_1", "lash_2", "lash_3", "lash_4"
        };

        private static readonly string[] STATE_KEYS = new string[]
        {
            "tb_state_0", "tb_state_1", "tb_state_2", "tb_state_3", "tb_state_4", "tb_state_5"
        };

        private static readonly string[] STYLE_KEYS = new string[]
        {
            "tb_style_0", "tb_style_1", "tb_style_2", "tb_style_3", "tb_style_4", "tb_style_5"
        };

        private static readonly int[] FPS_OPTIONS = new int[] { 30, 60, 120, 165, 240 };

        private static readonly Gdi.Color[] QUICK_SWATCHES = new Gdi.Color[]
        {
            Gdi.Color.FromArgb(255, 0xFF, 0x1E, 0x1E), Gdi.Color.FromArgb(255, 0xFF, 0x6E, 0x14),
            Gdi.Color.FromArgb(255, 0xC9, 0x8A, 0x32), Gdi.Color.FromArgb(255, 0xFF, 0xC8, 0x19),
            Gdi.Color.FromArgb(255, 0x2E, 0xB8, 0x72), Gdi.Color.FromArgb(255, 0x2D, 0xFF, 0x64),
            Gdi.Color.FromArgb(255, 0x00, 0xEB, 0xFF), Gdi.Color.FromArgb(255, 0x6A, 0xA8, 0xD8),
            Gdi.Color.FromArgb(255, 0x2D, 0x7D, 0xFF), Gdi.Color.FromArgb(255, 0x9B, 0x46, 0xFF),
            Gdi.Color.FromArgb(255, 0xFF, 0x2D, 0xAF), Gdi.Color.FromArgb(255, 0x7E, 0x4C, 0x28),
            Gdi.Color.FromArgb(255, 0x8E, 0xA3, 0xB5), Gdi.Color.FromArgb(255, 0xE8, 0xC8, 0xB0),
            Gdi.Color.FromArgb(255, 0xFF, 0xFF, 0xFF), Gdi.Color.FromArgb(255, 0x05, 0x05, 0x07)
        };

        public StudioWindow(AppSettings settings, WallpaperHostForm host, TaskbarTapController taskbar, Action onTraySync, Action onLanguageChanged, Action onRequestExit, Action onRequestUninstall)
        {
            _settings = settings;
            _host = host;
            _taskbar = taskbar;
            _onTraySync = onTraySync;
            _onLanguageChanged = onLanguageChanged;
            _onRequestExit = onRequestExit;
            _onRequestUninstall = onRequestUninstall;

            Title = "Binary Eye Studio";
            WpfM.ImageSource appLogo = LoadAppLogoImageSource();
            if (appLogo != null) Icon = appLogo;
            Width = 1000;
            Height = 660;
            MinWidth = 880;
            MinHeight = 580;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            WindowStartupLocation = Wpf.WindowStartupLocation.CenterScreen;
            WindowStyle = Wpf.WindowStyle.None;
            AllowsTransparency = false;
            Background = WpfTheme.BrBgBase;
            Foreground = WpfTheme.BrTextPrimary;
            FontFamily = WpfTheme.UiFont;

            WpfShell.WindowChrome chrome = new WpfShell.WindowChrome();
            chrome.CaptionHeight = 44;
            chrome.GlassFrameThickness = new Wpf.Thickness(1);
            chrome.ResizeBorderThickness = new Wpf.Thickness(6);
            chrome.CornerRadius = new Wpf.CornerRadius(10);
            chrome.UseAeroCaptionButtons = false;
            WpfShell.WindowChrome.SetWindowChrome(this, chrome);
            WpfTheme.ApplyDarkDwmFrame(this);

            WpfM.SolidColorBrush accent = WpfTheme.GetSafeAccentBrush(_settings.PupilColor);

            _openTx = new WpfM.TranslateTransform(0, 16);
            WpfC.Border outerFrame = new WpfC.Border();
            outerFrame.Background = WpfTheme.BrBgBase;
            outerFrame.BorderBrush = WpfTheme.BrBorderSubtle;
            outerFrame.BorderThickness = new Wpf.Thickness(1);
            outerFrame.RenderTransform = _openTx;

            WpfC.Grid shell = new WpfC.Grid();
            shell.RowDefinitions.Add(new WpfC.RowDefinition { Height = new Wpf.GridLength(44) });
            shell.RowDefinitions.Add(new WpfC.RowDefinition { Height = new Wpf.GridLength(1, Wpf.GridUnitType.Star) });

            WpfC.Border titleBar = new WpfC.Border();
            titleBar.Background = WpfTheme.BrBgSidebar;
            titleBar.BorderBrush = WpfTheme.BrBorderSubtle;
            titleBar.BorderThickness = new Wpf.Thickness(0, 0, 0, 1);

            WpfC.DockPanel titleRow = new WpfC.DockPanel();
            titleRow.Margin = new Wpf.Thickness(14, 0, 6, 0);
            titleRow.LastChildFill = false;

            WpfC.StackPanel brand = new WpfC.StackPanel();
            brand.Orientation = WpfC.Orientation.Horizontal;
            brand.VerticalAlignment = Wpf.VerticalAlignment.Center;
            if (appLogo != null)
            {
                WpfC.Image logoImg = new WpfC.Image();
                logoImg.Source = appLogo;
                logoImg.Width = 20;
                logoImg.Height = 20;
                logoImg.VerticalAlignment = Wpf.VerticalAlignment.Center;
                WpfM.RenderOptions.SetBitmapScalingMode(logoImg, WpfM.BitmapScalingMode.HighQuality);
                brand.Children.Add(logoImg);
            }
            else
            {
                brand.Children.Add(CreateMiniEyeIcon());
            }

            WpfC.TextBlock appTitle = new WpfC.TextBlock();
            appTitle.Text = "Binary Eye Studio";
            appTitle.FontSize = 13.5;
            appTitle.FontWeight = Wpf.FontWeights.SemiBold;
            appTitle.Foreground = WpfTheme.BrTextPrimary;
            appTitle.Margin = new Wpf.Thickness(9, 0, 8, 0);
            appTitle.VerticalAlignment = Wpf.VerticalAlignment.Center;
            brand.Children.Add(appTitle);

            WpfC.TextBlock verTxt = new WpfC.TextBlock();
            verTxt.Text = APP_VERSION;
            verTxt.FontFamily = WpfTheme.MonoFont;
            verTxt.FontSize = 11;
            verTxt.Foreground = WpfTheme.BrTextSecondary;
            verTxt.VerticalAlignment = Wpf.VerticalAlignment.Center;
            brand.Children.Add(verTxt);

            WpfC.DockPanel.SetDock(brand, WpfC.Dock.Left);
            titleRow.Children.Add(brand);

            WpfC.StackPanel rightBar = new WpfC.StackPanel();
            rightBar.Orientation = WpfC.Orientation.Horizontal;
            rightBar.VerticalAlignment = Wpf.VerticalAlignment.Center;

            WpfC.Border acBadge = WpfTheme.MakePillBadge("AC SAFE", WpfTheme.Success, WpfM.Color.FromArgb(40, 0x4A, 0xDE, 0x80));
            acBadge.Margin = new Wpf.Thickness(0, 0, 6, 0);
            acBadge.ToolTip = Loc.T("tip_ac_safe");
            rightBar.Children.Add(acBadge);

            _badgeTap = WpfTheme.MakePillBadge("TAP: ...", WpfTheme.Warning, WpfM.Color.FromArgb(40, 0xF5, 0xC4, 0x51));
            _txtTapBadge = (WpfC.TextBlock)_badgeTap.Child;
            _badgeTap.Margin = new Wpf.Thickness(0, 0, 6, 0);
            rightBar.Children.Add(_badgeTap);

            WpfC.Border fpsBadge = WpfTheme.MakePillBadge("165 FPS | 1.0 ms", WpfTheme.Cyan, WpfM.Color.FromArgb(32, 0x00, 0xE0, 0xFF));
            _txtFpsBadge = (WpfC.TextBlock)fpsBadge.Child;
            fpsBadge.Margin = new Wpf.Thickness(0, 0, 6, 0);
            rightBar.Children.Add(fpsBadge);

            _badgeIdle = WpfTheme.MakePillBadge(Loc.T("badge_idle"), WpfTheme.TextSecondary, WpfM.Color.FromArgb(44, 0x9B, 0xA3, 0xB8));
            _badgeIdle.Margin = new Wpf.Thickness(0, 0, 8, 0);
            _badgeIdle.Visibility = Wpf.Visibility.Collapsed;
            rightBar.Children.Add(_badgeIdle);

            WpfC.Button btnMin = MakeCaptionButton("—", false);
            btnMin.Click += delegate { WindowState = Wpf.WindowState.Minimized; };
            WpfShell.WindowChrome.SetIsHitTestVisibleInChrome(btnMin, true);
            rightBar.Children.Add(btnMin);

            WpfC.Button btnClose = MakeCaptionButton("×", true);
            btnClose.ToolTip = Loc.T("tip_close_studio");
            btnClose.Click += delegate { Close(); };
            WpfShell.WindowChrome.SetIsHitTestVisibleInChrome(btnClose, true);
            rightBar.Children.Add(btnClose);

            WpfC.DockPanel.SetDock(rightBar, WpfC.Dock.Right);
            titleRow.Children.Add(rightBar);
            titleBar.Child = titleRow;
            WpfC.Grid.SetRow(titleBar, 0);
            shell.Children.Add(titleBar);

            WpfC.Grid body = new WpfC.Grid();
            body.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(206) });
            body.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1, Wpf.GridUnitType.Star) });

            WpfC.Border sidebar = new WpfC.Border();
            sidebar.Background = WpfTheme.BrBgSidebar;
            sidebar.BorderBrush = WpfTheme.BrBorderSubtle;
            sidebar.BorderThickness = new Wpf.Thickness(0, 0, 1, 0);
            sidebar.Padding = new Wpf.Thickness(10, 14, 10, 12);

            WpfC.DockPanel sideDock = new WpfC.DockPanel();
            WpfC.StackPanel sideBottom = new WpfC.StackPanel();
            WpfC.DockPanel.SetDock(sideBottom, WpfC.Dock.Bottom);

            WpfC.Button btnReset = WpfTheme.MakeButton(Loc.T("btn_reset_eye"), WpfTheme.BtnVariant.Normal, accent);
            btnReset.Margin = new Wpf.Thickness(0, 0, 0, 7);
            btnReset.Height = 32;
            btnReset.Click += delegate { ResetEyeToDefaults(); };
            sideBottom.Children.Add(btnReset);

            WpfC.Button btnExit = WpfTheme.MakeButton(Loc.T("btn_exit_wallpaper"), WpfTheme.BtnVariant.Danger, accent);
            btnExit.Height = 32;
            btnExit.Click += delegate { if (_onRequestExit != null) _onRequestExit(); };
            sideBottom.Children.Add(btnExit);

            WpfC.TextBlock authorSig = new WpfC.TextBlock();
            authorSig.Text = "by " + APP_AUTHOR;
            authorSig.FontFamily = WpfTheme.MonoFont;
            authorSig.FontSize = 10.5;
            authorSig.Foreground = WpfTheme.BrTextSecondary;
            authorSig.Opacity = 0.55;
            authorSig.HorizontalAlignment = Wpf.HorizontalAlignment.Center;
            authorSig.Margin = new Wpf.Thickness(0, 8, 0, 0);
            sideBottom.Children.Add(authorSig);
            sideDock.Children.Add(sideBottom);

            WpfC.StackPanel navStack = new WpfC.StackPanel();
            for (int i = 0; i < NAV_KEYS.Length; i++)
            {
                int idx = i;
                WpfC.Border navBar = new WpfC.Border();
                navBar.Width = 3;
                navBar.CornerRadius = new Wpf.CornerRadius(2);
                navBar.Background = accent;
                navBar.Margin = new Wpf.Thickness(0, 6, 10, 6);
                navBar.Visibility = Wpf.Visibility.Hidden;

                WpfC.TextBlock navLbl = new WpfC.TextBlock();
                navLbl.Text = Loc.T(NAV_KEYS[i]);
                navLbl.FontSize = 13.0;
                navLbl.VerticalAlignment = Wpf.VerticalAlignment.Center;
                navLbl.Foreground = WpfTheme.BrTextSecondary;

                WpfC.DockPanel navRow = new WpfC.DockPanel();
                WpfC.DockPanel.SetDock(navBar, WpfC.Dock.Left);
                navRow.Children.Add(navBar);
                navRow.Children.Add(navLbl);

                WpfC.Border navItem = new WpfC.Border();
                navItem.Height = 38;
                navItem.CornerRadius = new Wpf.CornerRadius(8);
                navItem.Margin = new Wpf.Thickness(0, 0, 0, 4);
                navItem.Padding = new Wpf.Thickness(4, 0, 10, 0);
                navItem.Background = WpfTheme.BrTransparent;
                navItem.Cursor = WpfInput.Cursors.Hand;
                navItem.Child = navRow;
                navItem.MouseEnter += delegate { if (_activeTab != idx) navItem.Background = WpfTheme.BrBgHover; };
                navItem.MouseLeave += delegate { if (_activeTab != idx) navItem.Background = WpfTheme.BrTransparent; };
                navItem.MouseLeftButtonDown += delegate { SwitchToTab(idx); };

                _navItems[i] = navItem;
                _navBars[i] = navBar;
                _navLabels[i] = navLbl;
                navStack.Children.Add(navItem);
            }
            sideDock.Children.Add(navStack);
            sidebar.Child = sideDock;
            WpfC.Grid.SetColumn(sidebar, 0);
            body.Children.Add(sidebar);

            WpfC.Grid rightCol = new WpfC.Grid();
            rightCol.Margin = new Wpf.Thickness(16);
            rightCol.RowDefinitions.Add(new WpfC.RowDefinition { Height = Wpf.GridLength.Auto });
            rightCol.RowDefinitions.Add(new WpfC.RowDefinition { Height = new Wpf.GridLength(1, Wpf.GridUnitType.Star) });

            _updateBanner = new WpfC.Border();
            _updateBanner.Background = new WpfM.SolidColorBrush(WpfM.Color.FromRgb(0x1B, 0x2B, 0x44));
            _updateBanner.BorderBrush = new WpfM.SolidColorBrush(WpfM.Color.FromRgb(0x3B, 0x82, 0xF6));
            _updateBanner.BorderThickness = new Wpf.Thickness(1);
            _updateBanner.CornerRadius = new Wpf.CornerRadius(8);
            _updateBanner.Padding = new Wpf.Thickness(12, 7, 8, 7);
            _updateBanner.Margin = new Wpf.Thickness(0, 0, 0, 10);
            _updateBanner.Visibility = Wpf.Visibility.Collapsed;

            WpfC.DockPanel bannerDock = new WpfC.DockPanel();
            WpfC.StackPanel bannerActions = new WpfC.StackPanel();
            bannerActions.Orientation = WpfC.Orientation.Horizontal;
            bannerActions.VerticalAlignment = Wpf.VerticalAlignment.Center;

            string dlBtnTpl =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' Background='#2563EB' CornerRadius='6' Padding='12,0' Height='26'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='#3B82F6'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            WpfC.Button btnUpdateDownload = new WpfC.Button();
            btnUpdateDownload.Content = Loc.T("update_download");
            btnUpdateDownload.FontSize = 12;
            btnUpdateDownload.FontWeight = Wpf.FontWeights.SemiBold;
            btnUpdateDownload.Foreground = WpfM.Brushes.White;
            btnUpdateDownload.Cursor = WpfInput.Cursors.Hand;
            btnUpdateDownload.Focusable = false;
            btnUpdateDownload.Margin = new Wpf.Thickness(8, 0, 6, 0);
            try { btnUpdateDownload.Template = (WpfC.ControlTemplate)WpfMarkup.XamlReader.Parse(dlBtnTpl); } catch { }
            btnUpdateDownload.Click += delegate { UpdateChecker.OpenReleasePage(); };
            bannerActions.Children.Add(btnUpdateDownload);

            string dismissBtnTpl =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' Background='Transparent' CornerRadius='5' Width='24' Height='24'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='#273957'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            WpfC.Button btnUpdateDismiss = new WpfC.Button();
            btnUpdateDismiss.Content = "×";
            btnUpdateDismiss.FontSize = 15;
            btnUpdateDismiss.Foreground = WpfTheme.BrTextPrimary;
            btnUpdateDismiss.ToolTip = Loc.T("update_dismiss");
            btnUpdateDismiss.Cursor = WpfInput.Cursors.Hand;
            btnUpdateDismiss.Focusable = false;
            try { btnUpdateDismiss.Template = (WpfC.ControlTemplate)WpfMarkup.XamlReader.Parse(dismissBtnTpl); } catch { }
            btnUpdateDismiss.Click += delegate
            {
                _updateBannerDismissed = true;
                _updateBanner.Visibility = Wpf.Visibility.Collapsed;
            };
            bannerActions.Children.Add(btnUpdateDismiss);

            WpfC.DockPanel.SetDock(bannerActions, WpfC.Dock.Right);
            bannerDock.Children.Add(bannerActions);

            _txtUpdateBanner = new WpfC.TextBlock();
            _txtUpdateBanner.Foreground = WpfTheme.BrTextPrimary;
            _txtUpdateBanner.FontSize = 12.5;
            _txtUpdateBanner.FontWeight = Wpf.FontWeights.Medium;
            _txtUpdateBanner.VerticalAlignment = Wpf.VerticalAlignment.Center;
            _txtUpdateBanner.TextTrimming = Wpf.TextTrimming.CharacterEllipsis;
            bannerDock.Children.Add(_txtUpdateBanner);

            _updateBanner.Child = bannerDock;
            WpfC.Grid.SetRow(_updateBanner, 0);
            rightCol.Children.Add(_updateBanner);

            WpfC.Grid contentHost = new WpfC.Grid();

            _pages[0] = BuildStudioPage(accent, out _heroEye, out _slBrightness, out _lblBrightness,
                out _segDensity, out _tgStudioLashes, out _cbStudioLashVariant, out _tgStudioCustomScan, out _studioThemesWrap);

            _pages[1] = BuildColorsPage(accent, out _pickerEye, out _activeSwatch, out _tbActiveHex, out _colorSlider,
                out _allThemesWrap, out _btnDeleteCustomTheme, out _segCharSet, out _tbCustomChars, out _btnApplyChars,
                out _segCatchlight, out _slBackdrop, out _lblBackdrop, out _slLimbal, out _lblLimbal);

            _pages[2] = BuildIrisPage(out _irisView, out _pillScanActive, out _pillTrueColor, out _pillDarkPupil, out _pillCatPupil);

            _pages[3] = BuildTaskbarPage(accent, out _tapStatusDot, out _lblTapStatusMain, out _lblTapLiveState,
                out _tgTbHideAll, out _tgTbRevealHover,
                out _tgTbDesktopClear, out _tgTbHideLine, out _tgTbMaxDim, out _tgTbEyeSync, out _tgTbRestoreStart,
                out _tgTbMacOsAnim,
                out _tbAdvBody, out _lblTbAdvArrow, out _lblTbAdvHint,
                out _slTbAlpha, out _lblTbAlpha, out _swTbTint, out _tbTbHex, out _btnTbPick);

            _pages[4] = BuildPerfPage(accent, out _kpiFps, out _kpiFrameMs, out _kpiCells, out _kpiEngine,
                out _cbLanguage, out _cbMonitor, out _cbFps, out _tgAdaptiveIdle, out _tgLiveReflexes, out _tgPairEyes,
                out _tgHideIcons, out _tgWakeAnim, out _tgAutostart);

            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visibility = (i == 0) ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
                contentHost.Children.Add(_pages[i]);
            }

            WpfC.Grid.SetRow(contentHost, 1);
            rightCol.Children.Add(contentHost);
            WpfC.Grid.SetColumn(rightCol, 1);
            body.Children.Add(rightCol);
            WpfC.Grid.SetRow(body, 1);
            shell.Children.Add(body);
            outerFrame.Child = shell;
            Content = outerFrame;

            MouseMove += delegate(object s, WpfInput.MouseEventArgs e)
            {
                Wpf.Point p = e.GetPosition(this);
                double nx = Math.Max(-1.0, Math.Min(1.0, (p.X / Math.Max(1.0, ActualWidth)) * 2.0 - 1.0));
                double ny = Math.Max(-1.0, Math.Min(1.0, (p.Y / Math.Max(1.0, ActualHeight)) * 2.0 - 1.0));
                if (_heroEye != null) _heroEye.SetGaze(nx, ny);
                if (_pickerEye != null) _pickerEye.SetGaze(nx * 0.45, ny * 0.45);
            };

            Loaded += delegate
            {
                Opacity = 0.0;
                _openTx.Y = 16.0;
                WpfA.CubicEase ease = new WpfA.CubicEase();
                ease.EasingMode = WpfA.EasingMode.EaseOut;
                WpfA.DoubleAnimation fade = new WpfA.DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180));
                fade.EasingFunction = ease;
                WpfA.DoubleAnimation slide = new WpfA.DoubleAnimation(16.0, 0.0, TimeSpan.FromMilliseconds(180));
                slide.EasingFunction = ease;
                BeginAnimation(Wpf.UIElement.OpacityProperty, fade);
                _openTx.BeginAnimation(WpfM.TranslateTransform.YProperty, slide);
            };

            _statusTimer = new WpfThreading.DispatcherTimer();
            _statusTimer.Interval = TimeSpan.FromMilliseconds(400);
            _statusTimer.Tick += OnStatusTick;
            _statusTimer.Start();

            SelectColorZone(0);
            SyncUiFromSettings();
            SwitchToTab(0);
            OnStatusTick(this, EventArgs.Empty);
            RefreshUpdateBanner();
        }

        public void RefreshUpdateBanner()
        {
            if (!Dispatcher.CheckAccess())
            {
                try { Dispatcher.BeginInvoke(new Action(RefreshUpdateBanner)); }
                catch { }
                return;
            }
            if (UpdateChecker.HasUpdate && !_updateBannerDismissed)
            {
                _txtUpdateBanner.Text = string.Format(Loc.T("update_available"), UpdateChecker.LatestVersion);
                _updateBanner.Visibility = Wpf.Visibility.Visible;
            }
            else
            {
                _updateBanner.Visibility = Wpf.Visibility.Collapsed;
            }
        }

        private static WpfC.Button MakeCaptionButton(string glyph, bool isClose)
        {
            string hoverBg = isClose ? "#C42B3B" : "#272D3C";
            string tpl =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' Background='Transparent' Width='36' Height='30' CornerRadius='6'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='" + hoverBg + "'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            WpfC.Button b = new WpfC.Button();
            b.Content = glyph;
            b.FontSize = isClose ? 16 : 13;
            b.Foreground = WpfTheme.BrTextPrimary;
            b.Cursor = WpfInput.Cursors.Hand;
            b.Focusable = false;
            try { b.Template = (WpfC.ControlTemplate)WpfMarkup.XamlReader.Parse(tpl); } catch { }
            return b;
        }

        private static WpfM.ImageSource LoadAppLogoImageSource()
        {
            try
            {
                string icoPath = Path.Combine(ExeDir, "logo.ico");
                if (File.Exists(icoPath))
                {
                    WpfI.BitmapImage bi = new WpfI.BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = WpfI.BitmapCacheOption.OnLoad;
                    bi.UriSource = new Uri(icoPath, UriKind.Absolute);
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            catch { }

            try
            {
                using (Gdi.Icon ico = Gdi.Icon.ExtractAssociatedIcon(WinForms.Application.ExecutablePath))
                {
                    if (ico != null)
                    {
                        WpfI.BitmapSource bs = WpfInterop.Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle,
                            Wpf.Int32Rect.Empty,
                            WpfI.BitmapSizeOptions.FromEmptyOptions());
                        bs.Freeze();
                        return bs;
                    }
                }
            }
            catch { }

            return null;
        }

        private static Wpf.UIElement CreateMiniEyeIcon()
        {
            WpfC.Canvas c = new WpfC.Canvas();
            c.Width = 22;
            c.Height = 16;
            WpfS.Path eye = new WpfS.Path();
            eye.Data = WpfM.Geometry.Parse("M 1,8 Q 11,0 21,8 Q 11,16 1,8 Z");
            eye.Fill = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0x28, 0x30, 0x42));
            eye.Stroke = WpfTheme.BrCyan;
            eye.StrokeThickness = 1.2;
            c.Children.Add(eye);

            WpfS.Ellipse iris = new WpfS.Ellipse();
            iris.Width = 8; iris.Height = 8;
            iris.Fill = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0xFF, 0x2A, 0x3A));
            WpfC.Canvas.SetLeft(iris, 7); WpfC.Canvas.SetTop(iris, 4);
            c.Children.Add(iris);

            WpfS.Ellipse glint = new WpfS.Ellipse();
            glint.Width = 2.6; glint.Height = 2.6;
            glint.Fill = WpfTheme.BrWhite;
            WpfC.Canvas.SetLeft(glint, 10.5); WpfC.Canvas.SetTop(glint, 5.2);
            c.Children.Add(glint);
            return c;
        }

        private Wpf.UIElement BuildStudioPage(
            WpfM.SolidColorBrush accent,
            out VectorEyeWidget heroEye,
            out WpfC.Slider slBrightness,
            out WpfC.TextBlock lblBrightness,
            out WpfTheme.SegmentedControl segDensity,
            out WpfTheme.FluentToggle tgLashes,
            out WpfC.ComboBox cbLashVar,
            out WpfTheme.FluentToggle tgCustomScan,
            out WpfC.WrapPanel themesWrap)
        {
            WpfC.StackPanel root = new WpfC.StackPanel();

            WpfC.TextBlock hdrPresets = WpfTheme.MakeSectionTitle(Loc.T("studio_quick_styles"));
            hdrPresets.Margin = new Wpf.Thickness(0, 0, 0, 8);
            root.Children.Add(hdrPresets);

            WpfP.UniformGrid presetGrid = new WpfP.UniformGrid();
            presetGrid.Rows = 1;
            presetGrid.Margin = new Wpf.Thickness(0, 0, 0, 14);
            string[] pNames = new string[] { Loc.T("style_0_name"), Loc.T("style_1_name"), Loc.T("style_2_name"), Loc.T("style_3_name"), Loc.T("style_4_name") };
            string[] pSubs = new string[] { Loc.T("style_0_sub"), Loc.T("style_1_sub"), Loc.T("style_2_sub"), Loc.T("style_3_sub"), Loc.T("style_4_sub") };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                WpfC.StackPanel sp = new WpfC.StackPanel();
                WpfC.TextBlock t1 = new WpfC.TextBlock();
                t1.Text = pNames[i];
                t1.FontSize = 13.0;
                t1.FontWeight = Wpf.FontWeights.SemiBold;
                t1.Foreground = WpfTheme.BrTextPrimary;
                WpfC.TextBlock t2 = WpfTheme.MakeSubLabel(pSubs[i]);
                t2.FontSize = 11.0;
                t2.Margin = new Wpf.Thickness(0, 2, 0, 0);
                sp.Children.Add(t1);
                sp.Children.Add(t2);

                WpfC.Border card = WpfTheme.MakeCard(sp, new Wpf.Thickness(12, 10, 12, 10));
                card.Margin = new Wpf.Thickness(0, 0, i == 4 ? 0 : 8, 0);
                card.Cursor = WpfInput.Cursors.Hand;
                card.MouseEnter += delegate { card.Background = WpfTheme.BrBgHover; };
                card.MouseLeave += delegate { card.Background = WpfTheme.BrBgCard; };
                card.MouseLeftButtonDown += delegate { ApplyQuickLookPreset(idx); };
                presetGrid.Children.Add(card);
            }
            root.Children.Add(presetGrid);

            WpfC.Grid mid = new WpfC.Grid();
            mid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1.05, Wpf.GridUnitType.Star) });
            mid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(12) });
            mid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1.0, Wpf.GridUnitType.Star) });
            mid.Margin = new Wpf.Thickness(0, 0, 0, 14);

            WpfC.StackPanel eyeStack = new WpfC.StackPanel();
            eyeStack.Children.Add(WpfTheme.MakeSectionTitle(Loc.T("studio_live_preview")));
            WpfC.TextBlock eyeSub = WpfTheme.MakeSubLabel(Loc.T("studio_live_preview_sub"));
            eyeSub.Margin = new Wpf.Thickness(0, 2, 0, 8);
            eyeStack.Children.Add(eyeSub);

            heroEye = new VectorEyeWidget(false, null);
            heroEye.Height = 166;
            eyeStack.Children.Add(heroEye);

            WpfC.Border eyeCard = WpfTheme.MakeCard(eyeStack, new Wpf.Thickness(14));
            WpfC.Grid.SetColumn(eyeCard, 0);
            mid.Children.Add(eyeCard);

            WpfC.StackPanel ctrlStack = new WpfC.StackPanel();
            WpfC.DockPanel brRow = new WpfC.DockPanel();
            lblBrightness = WpfTheme.MakeSubLabel("100%");
            lblBrightness.Foreground = WpfTheme.BrTextPrimary;
            lblBrightness.FontFamily = WpfTheme.MonoFont;
            WpfC.DockPanel.SetDock(lblBrightness, WpfC.Dock.Right);
            brRow.Children.Add(lblBrightness);
            brRow.Children.Add(WpfTheme.MakeSubLabel(Loc.T("studio_brightness")));
            ctrlStack.Children.Add(brRow);

            slBrightness = WpfTheme.MakeFluentSlider(30, 100, _settings.EyeBrightnessPct, accent);
            slBrightness.Margin = new Wpf.Thickness(0, 2, 0, 12);
            slBrightness.ValueChanged += delegate
            {
                if (_updatingUi) return;
                int v = (int)Math.Round(_slBrightness.Value);
                _settings.EyeBrightnessPct = v;
                _lblBrightness.Text = v + "%";
                _settings.Save();
                _host.UpdateAppearanceLive(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor, v);
            };
            ctrlStack.Children.Add(slBrightness);

            WpfC.TextBlock densLbl = WpfTheme.MakeSubLabel(Loc.T("studio_density"));
            densLbl.Margin = new Wpf.Thickness(0, 0, 0, 5);
            ctrlStack.Children.Add(densLbl);

            segDensity = new WpfTheme.SegmentedControl(
                new string[] { Loc.T("density_0"), Loc.T("density_1"), Loc.T("density_2") }, _settings.GridDensity, accent,
                delegate(int idx)
                {
                    if (_updatingUi) return;
                    _settings.GridDensity = idx;
                    _settings.Save();
                    _host.RebuildSurfaces();
                });
            segDensity.Margin = new Wpf.Thickness(0, 0, 0, 12);
            ctrlStack.Children.Add(segDensity);

            tgLashes = new WpfTheme.FluentToggle(Loc.T("studio_lashes"), _settings.EyelashesEnabled, accent);
            tgLashes.Margin = new Wpf.Thickness(0, 0, 0, 6);
            tgLashes.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                ApplyEyelashes(_tgStudioLashes.IsChecked, _settings.EyelashVariant);
            };
            ctrlStack.Children.Add(tgLashes);

            cbLashVar = WpfTheme.MakeDarkComboBox();
            for (int i = 0; i < LASH_KEYS.Length; i++) cbLashVar.Items.Add(Loc.T(LASH_KEYS[i]));
            cbLashVar.Margin = new Wpf.Thickness(0, 0, 0, 12);
            cbLashVar.SelectionChanged += delegate
            {
                if (_updatingUi || _cbStudioLashVariant.SelectedIndex < 0) return;
                ApplyEyelashes(_settings.EyelashesEnabled, _cbStudioLashVariant.SelectedIndex);
            };
            ctrlStack.Children.Add(cbLashVar);

            tgCustomScan = new WpfTheme.FluentToggle(Loc.T("studio_custom_scan"), _settings.UseCustomIris, accent);
            tgCustomScan.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                if (_tgStudioCustomScan.IsChecked)
                {
                    MonitorEyeSurface.EnsureCustomIrisLoaded();
                    if (MonitorEyeSurface.ActiveCustomIris == null)
                    {
                        _tgStudioCustomScan.SetCheckedSilently(false);
                        SwitchToTab(2);
                        return;
                    }
                }
                _settings.UseCustomIris = _tgStudioCustomScan.IsChecked;
                _settings.Save();
                SyncUiFromSettings();
            };
            ctrlStack.Children.Add(tgCustomScan);

            WpfC.Border ctrlCard = WpfTheme.MakeCard(ctrlStack, new Wpf.Thickness(14));
            WpfC.Grid.SetColumn(ctrlCard, 2);
            mid.Children.Add(ctrlCard);
            root.Children.Add(mid);

            WpfC.TextBlock thTitle = WpfTheme.MakeSectionTitle(Loc.T("studio_popular_themes"));
            thTitle.Margin = new Wpf.Thickness(0, 0, 0, 8);
            root.Children.Add(thTitle);

            themesWrap = new WpfC.WrapPanel();
            root.Children.Add(WpfTheme.MakeCard(themesWrap, new Wpf.Thickness(10)));

            return WpfTheme.MakeScrollViewer(root);
        }

        private Wpf.UIElement BuildColorsPage(
            WpfM.SolidColorBrush accent,
            out VectorEyeWidget pickerEye,
            out WpfC.Border activeSwatch,
            out WpfC.TextBox tbActiveHex,
            out WpfTheme.WpfColorRainbowSlider colorSlider,
            out WpfC.WrapPanel allThemesWrap,
            out WpfC.Button btnDeleteCustom,
            out WpfTheme.SegmentedControl segCharSet,
            out WpfC.TextBox tbCustomChars,
            out WpfC.Button btnApplyChars,
            out WpfTheme.SegmentedControl segCatchlight,
            out WpfC.Slider slBackdrop,
            out WpfC.TextBlock lblBackdrop,
            out WpfC.Slider slLimbal,
            out WpfC.TextBlock lblLimbal)
        {
            WpfC.StackPanel root = new WpfC.StackPanel();

            WpfC.Grid topGrid = new WpfC.Grid();
            topGrid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1.15, Wpf.GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(14) });
            topGrid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1.0, Wpf.GridUnitType.Star) });

            WpfC.StackPanel mapLeft = new WpfC.StackPanel();
            mapLeft.Children.Add(WpfTheme.MakeSectionTitle(Loc.T("colors_map_title")));
            WpfC.TextBlock mapHint = WpfTheme.MakeSubLabel(Loc.T("colors_map_hint"));
            mapHint.Margin = new Wpf.Thickness(0, 2, 0, 8);
            mapLeft.Children.Add(mapHint);

            pickerEye = new VectorEyeWidget(true, delegate(int z) { SelectColorZone(z); });
            pickerEye.Height = 148;
            mapLeft.Children.Add(pickerEye);
            WpfC.Grid.SetColumn(mapLeft, 0);
            topGrid.Children.Add(mapLeft);

            WpfC.StackPanel zonesRight = new WpfC.StackPanel();
            zonesRight.VerticalAlignment = Wpf.VerticalAlignment.Center;
            for (int z = 0; z < 4; z++)
            {
                int zi = z;
                WpfS.Ellipse dot = new WpfS.Ellipse();
                dot.Width = 14; dot.Height = 14;
                dot.Stroke = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(130, 255, 255, 255));
                dot.StrokeThickness = 1;
                dot.Margin = new Wpf.Thickness(0, 0, 10, 0);

                WpfC.TextBlock lbl = new WpfC.TextBlock();
                lbl.Text = Loc.T(ZONE_KEYS[z]);
                lbl.FontSize = 12.6;
                lbl.Foreground = WpfTheme.BrTextPrimary;
                lbl.VerticalAlignment = Wpf.VerticalAlignment.Center;

                WpfC.StackPanel row = new WpfC.StackPanel();
                row.Orientation = WpfC.Orientation.Horizontal;
                row.Children.Add(dot);
                row.Children.Add(lbl);

                WpfC.Border btn = new WpfC.Border();
                btn.CornerRadius = new Wpf.CornerRadius(7);
                btn.Padding = new Wpf.Thickness(10, 7, 10, 7);
                btn.Margin = new Wpf.Thickness(0, 0, 0, 6);
                btn.BorderThickness = new Wpf.Thickness(1);
                btn.Cursor = WpfInput.Cursors.Hand;
                btn.Child = row;
                btn.MouseLeftButtonDown += delegate { SelectColorZone(zi); };

                _zoneBtns[z] = btn;
                _zoneDots[z] = dot;
                zonesRight.Children.Add(btn);
            }
            WpfC.Grid.SetColumn(zonesRight, 2);
            topGrid.Children.Add(zonesRight);

            WpfC.StackPanel editorStack = new WpfC.StackPanel();
            editorStack.Children.Add(topGrid);

            WpfC.Border sep = new WpfC.Border();
            sep.Height = 1;
            sep.Background = WpfTheme.BrBorderSubtle;
            sep.Margin = new Wpf.Thickness(0, 10, 0, 12);
            editorStack.Children.Add(sep);

            WpfC.StackPanel hexRow = new WpfC.StackPanel();
            hexRow.Orientation = WpfC.Orientation.Horizontal;
            hexRow.Margin = new Wpf.Thickness(0, 0, 0, 8);

            activeSwatch = new WpfC.Border();
            activeSwatch.Width = 30; activeSwatch.Height = 30;
            activeSwatch.CornerRadius = new Wpf.CornerRadius(6);
            activeSwatch.BorderBrush = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(140, 255, 255, 255));
            activeSwatch.BorderThickness = new Wpf.Thickness(1);
            activeSwatch.Margin = new Wpf.Thickness(0, 0, 10, 0);
            hexRow.Children.Add(activeSwatch);

            tbActiveHex = WpfTheme.MakeDarkTextBox("#FF1E1E", 7);
            tbActiveHex.Width = 98;
            tbActiveHex.Margin = new Wpf.Thickness(0, 0, 8, 0);
            tbActiveHex.KeyDown += delegate(object s, WpfInput.KeyEventArgs e)
            {
                if (e.Key == WpfInput.Key.Enter) { ApplyActiveHex(); e.Handled = true; }
            };
            tbActiveHex.LostFocus += delegate { ApplyActiveHex(); };
            hexRow.Children.Add(tbActiveHex);

            WpfC.Button btnPalette = WpfTheme.MakeButton(Loc.T("colors_btn_palette"), WpfTheme.BtnVariant.Normal, accent);
            btnPalette.Margin = new Wpf.Thickness(0, 0, 8, 0);
            btnPalette.Click += delegate { PickActiveZoneColorDialog(); };
            hexRow.Children.Add(btnPalette);

            WpfC.Button btnDef = WpfTheme.MakeButton(Loc.T("colors_btn_default"), WpfTheme.BtnVariant.Ghost, accent);
            btnDef.Click += delegate
            {
                Gdi.Color def = (_selectedZone == 0) ? Gdi.Color.FromArgb(255, 255, 30, 30) : Gdi.Color.White;
                SetZoneColor(_selectedZone, def, true);
            };
            hexRow.Children.Add(btnDef);
            editorStack.Children.Add(hexRow);

            colorSlider = new WpfTheme.WpfColorRainbowSlider(false);
            colorSlider.Margin = new Wpf.Thickness(0, 0, 0, 10);
            colorSlider.ColorChanged += delegate
            {
                if (_updatingUi) return;
                SetZoneColor(_selectedZone, _colorSlider.SelectedColor, false);
            };
            editorStack.Children.Add(colorSlider);

            WpfC.WrapPanel swatches = new WpfC.WrapPanel();
            for (int i = 0; i < QUICK_SWATCHES.Length; i++)
            {
                Gdi.Color swCol = QUICK_SWATCHES[i];
                WpfS.Ellipse circle = new WpfS.Ellipse();
                circle.Width = 22; circle.Height = 22;
                circle.Fill = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(swCol));
                circle.Stroke = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(110, 255, 255, 255));
                circle.StrokeThickness = 1;
                circle.Margin = new Wpf.Thickness(0, 0, 7, 4);
                circle.Cursor = WpfInput.Cursors.Hand;
                circle.ToolTip = ColorToHex(swCol);
                circle.MouseLeftButtonDown += delegate { SetZoneColor(_selectedZone, swCol, true); };
                swatches.Children.Add(circle);
            }
            editorStack.Children.Add(swatches);

            WpfC.Border editorCard = WpfTheme.MakeCard(editorStack, new Wpf.Thickness(14));
            editorCard.Margin = new Wpf.Thickness(0, 0, 0, 14);
            root.Children.Add(editorCard);

            WpfC.DockPanel themeHdr = new WpfC.DockPanel();
            themeHdr.Margin = new Wpf.Thickness(0, 0, 0, 8);
            WpfC.StackPanel themeBtns = new WpfC.StackPanel();
            themeBtns.Orientation = WpfC.Orientation.Horizontal;

            WpfC.Button btnSaveTheme = WpfTheme.MakeButton(Loc.T("colors_btn_save_theme"), WpfTheme.BtnVariant.Normal, accent);
            btnSaveTheme.Padding = new Wpf.Thickness(10, 4, 10, 4);
            btnSaveTheme.FontSize = 11.4;
            btnSaveTheme.Margin = new Wpf.Thickness(0, 0, 6, 0);
            btnSaveTheme.Click += delegate { SaveCurrentTheme(); };
            themeBtns.Children.Add(btnSaveTheme);

            btnDeleteCustom = WpfTheme.MakeButton(Loc.T("colors_btn_del_theme"), WpfTheme.BtnVariant.Danger, accent);
            btnDeleteCustom.Padding = new Wpf.Thickness(10, 4, 10, 4);
            btnDeleteCustom.FontSize = 11.4;
            btnDeleteCustom.IsEnabled = false;
            btnDeleteCustom.Click += delegate { DeleteSelectedCustomTheme(); };
            themeBtns.Children.Add(btnDeleteCustom);

            WpfC.DockPanel.SetDock(themeBtns, WpfC.Dock.Right);
            themeHdr.Children.Add(themeBtns);
            themeHdr.Children.Add(WpfTheme.MakeSectionTitle(Loc.T("colors_themes_title")));

            allThemesWrap = new WpfC.WrapPanel();
            WpfC.StackPanel themesBox = new WpfC.StackPanel();
            themesBox.Children.Add(themeHdr);
            themesBox.Children.Add(allThemesWrap);

            WpfC.Border themesCard = WpfTheme.MakeCard(themesBox, new Wpf.Thickness(14));
            themesCard.Margin = new Wpf.Thickness(0, 0, 0, 14);
            root.Children.Add(themesCard);

            WpfC.StackPanel detailStack = new WpfC.StackPanel();
            detailStack.Children.Add(WpfTheme.MakeSectionTitle(Loc.T("colors_details_title")));

            WpfC.TextBlock csLbl = WpfTheme.MakeSubLabel(Loc.T("colors_chars_lbl"));
            csLbl.Margin = new Wpf.Thickness(0, 10, 0, 4);
            detailStack.Children.Add(csLbl);

            segCharSet = new WpfTheme.SegmentedControl(
                new string[] { Loc.T("charset_0"), Loc.T("charset_1"), Loc.T("charset_2"), Loc.T("charset_3") }, _settings.CharSetMode, accent,
                delegate(int idx)
                {
                    if (_updatingUi) return;
                    ApplyCharSet(idx, _tbCustomChars.Text);
                });
            detailStack.Children.Add(segCharSet);

            WpfC.StackPanel customRow = new WpfC.StackPanel();
            customRow.Orientation = WpfC.Orientation.Horizontal;
            customRow.Margin = new Wpf.Thickness(0, 8, 0, 12);

            tbCustomChars = WpfTheme.MakeDarkTextBox(_settings.CustomCharText ?? "01", 32);
            tbCustomChars.Width = 220;
            tbCustomChars.ToolTip = Loc.T("colors_custom_chars_tip");
            tbCustomChars.Margin = new Wpf.Thickness(0, 0, 8, 0);
            tbCustomChars.KeyDown += delegate(object s, WpfInput.KeyEventArgs e)
            {
                if (e.Key == WpfInput.Key.Enter) { ApplyCharSet(3, _tbCustomChars.Text); e.Handled = true; }
            };
            customRow.Children.Add(tbCustomChars);

            btnApplyChars = WpfTheme.MakeButton("OK", WpfTheme.BtnVariant.Primary, accent);
            btnApplyChars.Click += delegate { ApplyCharSet(3, _tbCustomChars.Text); };
            customRow.Children.Add(btnApplyChars);
            detailStack.Children.Add(customRow);

            WpfC.TextBlock clLbl = WpfTheme.MakeSubLabel(Loc.T("colors_catchlight_lbl"));
            clLbl.Margin = new Wpf.Thickness(0, 0, 0, 4);
            detailStack.Children.Add(clLbl);

            segCatchlight = new WpfTheme.SegmentedControl(
                new string[] { Loc.T("catchlight_0"), Loc.T("catchlight_1"), Loc.T("catchlight_2") }, _settings.CatchlightStyle, accent,
                delegate(int idx)
                {
                    if (_updatingUi) return;
                    _settings.CatchlightStyle = idx;
                    _settings.Save();
                    _host.UpdateScanLookLive(_settings.HybridBackdropPct, _settings.LimbalRingPct, idx);
                });
            segCatchlight.Margin = new Wpf.Thickness(0, 0, 0, 12);
            detailStack.Children.Add(segCatchlight);

            WpfC.DockPanel bdRow = new WpfC.DockPanel();
            lblBackdrop = WpfTheme.MakeSubLabel(_settings.HybridBackdropPct + "%");
            lblBackdrop.Foreground = WpfTheme.BrTextPrimary;
            lblBackdrop.FontFamily = WpfTheme.MonoFont;
            WpfC.DockPanel.SetDock(lblBackdrop, WpfC.Dock.Right);
            bdRow.Children.Add(lblBackdrop);
            bdRow.Children.Add(WpfTheme.MakeSubLabel(Loc.T("colors_backdrop_lbl")));
            detailStack.Children.Add(bdRow);

            slBackdrop = WpfTheme.MakeFluentSlider(0, 45, _settings.HybridBackdropPct, accent);
            slBackdrop.Margin = new Wpf.Thickness(0, 2, 0, 10);
            slBackdrop.ValueChanged += delegate
            {
                if (_updatingUi) return;
                int v = (int)Math.Round(_slBackdrop.Value);
                _settings.HybridBackdropPct = v;
                _lblBackdrop.Text = v + "%";
                _settings.Save();
                _host.UpdateScanLookLive(v, _settings.LimbalRingPct, _settings.CatchlightStyle);
            };
            detailStack.Children.Add(slBackdrop);

            WpfC.DockPanel lmRow = new WpfC.DockPanel();
            lblLimbal = WpfTheme.MakeSubLabel(_settings.LimbalRingPct + "%");
            lblLimbal.Foreground = WpfTheme.BrTextPrimary;
            lblLimbal.FontFamily = WpfTheme.MonoFont;
            WpfC.DockPanel.SetDock(lblLimbal, WpfC.Dock.Right);
            lmRow.Children.Add(lblLimbal);
            lmRow.Children.Add(WpfTheme.MakeSubLabel(Loc.T("colors_limbal_lbl")));
            detailStack.Children.Add(lmRow);

            slLimbal = WpfTheme.MakeFluentSlider(0, 100, _settings.LimbalRingPct, accent);
            slLimbal.ValueChanged += delegate
            {
                if (_updatingUi) return;
                int v = (int)Math.Round(_slLimbal.Value);
                _settings.LimbalRingPct = v;
                _lblLimbal.Text = v + "%";
                _settings.Save();
                _host.UpdateScanLookLive(_settings.HybridBackdropPct, v, _settings.CatchlightStyle);
            };
            detailStack.Children.Add(slLimbal);

            root.Children.Add(WpfTheme.MakeCard(detailStack, new Wpf.Thickness(14)));
            return WpfTheme.MakeScrollViewer(root);
        }

        private Wpf.UIElement BuildIrisPage(
            out WpfIrisScannerView irisView,
            out WpfC.Border pillScan,
            out WpfC.Border pillTc,
            out WpfC.Border pillDark,
            out WpfC.Border pillCat)
        {
            WpfC.Grid grid = new WpfC.Grid();
            grid.RowDefinitions.Add(new WpfC.RowDefinition { Height = Wpf.GridLength.Auto });
            grid.RowDefinitions.Add(new WpfC.RowDefinition { Height = new Wpf.GridLength(1, Wpf.GridUnitType.Star) });

            WpfC.WrapPanel pills = new WpfC.WrapPanel();
            pills.Margin = new Wpf.Thickness(0, 0, 0, 10);
            pillScan = WpfTheme.MakePillBadge(Loc.T("pill_custom_scan") + ": —", WpfTheme.TextSecondary, WpfTheme.BgInput);
            pillScan.Margin = new Wpf.Thickness(0, 0, 6, 4);
            pillTc = WpfTheme.MakePillBadge(Loc.T("pill_truecolor") + ": —", WpfTheme.TextSecondary, WpfTheme.BgInput);
            pillTc.Margin = new Wpf.Thickness(0, 0, 6, 4);
            pillDark = WpfTheme.MakePillBadge(Loc.T("pill_dark_pupil") + ": —", WpfTheme.TextSecondary, WpfTheme.BgInput);
            pillDark.Margin = new Wpf.Thickness(0, 0, 6, 4);
            pillCat = WpfTheme.MakePillBadge(Loc.T("pill_cat_pupil") + ": —", WpfTheme.TextSecondary, WpfTheme.BgInput);
            pillCat.Margin = new Wpf.Thickness(0, 0, 6, 4);
            pills.Children.Add(pillScan);
            pills.Children.Add(pillTc);
            pills.Children.Add(pillDark);
            pills.Children.Add(pillCat);
            WpfC.Grid.SetRow(pills, 0);
            grid.Children.Add(pills);

            irisView = new WpfIrisScannerView(_settings, _host, delegate
            {
                SyncUiFromSettings();
                if (_onTraySync != null) _onTraySync();
            });
            WpfC.Grid.SetRow(irisView, 1);
            grid.Children.Add(irisView);
            return grid;
        }

        private Wpf.UIElement BuildTaskbarPage(
            WpfM.SolidColorBrush accent,
            out WpfS.Ellipse statusDot,
            out WpfC.TextBlock lblMain,
            out WpfC.TextBlock lblLive,
            out WpfTheme.FluentToggle tgHideAll,
            out WpfTheme.FluentToggle tgRevealHover,
            out WpfTheme.FluentToggle tgDesktopClear,
            out WpfTheme.FluentToggle tgHideLine,
            out WpfTheme.FluentToggle tgMaxDim,
            out WpfTheme.FluentToggle tgEyeSync,
            out WpfTheme.FluentToggle tgRestoreStart,
            out WpfTheme.FluentToggle tgMacOsAnim,
            out WpfC.StackPanel advBody,
            out WpfC.TextBlock lblAdvArrow,
            out WpfC.TextBlock lblAdvHint,
            out WpfC.Slider slAlpha,
            out WpfC.TextBlock lblAlpha,
            out WpfC.Border swTint,
            out WpfC.TextBox tbHex,
            out WpfC.Button btnPick)
        {
            WpfC.StackPanel root = new WpfC.StackPanel();

            WpfC.DockPanel stRow = new WpfC.DockPanel();
            WpfC.Button btnReconnect = WpfTheme.MakeButton(Loc.T("tb_btn_reconnect"), WpfTheme.BtnVariant.Normal, accent);
            btnReconnect.Click += delegate { _taskbar.ForceReconnectTap(); };
            WpfC.DockPanel.SetDock(btnReconnect, WpfC.Dock.Right);
            stRow.Children.Add(btnReconnect);

            WpfC.StackPanel stLeft = new WpfC.StackPanel();
            WpfC.StackPanel dotLine = new WpfC.StackPanel();
            dotLine.Orientation = WpfC.Orientation.Horizontal;
            statusDot = new WpfS.Ellipse();
            statusDot.Width = 10; statusDot.Height = 10;
            statusDot.Fill = WpfTheme.BrWarning;
            statusDot.Margin = new Wpf.Thickness(0, 0, 8, 0);
            statusDot.VerticalAlignment = Wpf.VerticalAlignment.Center;
            dotLine.Children.Add(statusDot);

            lblMain = WpfTheme.MakeSectionTitle(Loc.T("tb_tap_waiting"));
            dotLine.Children.Add(lblMain);
            stLeft.Children.Add(dotLine);

            lblLive = WpfTheme.MakeSubLabel(Loc.T("tb_live_state_init"));
            lblLive.Margin = new Wpf.Thickness(18, 3, 0, 0);
            stLeft.Children.Add(lblLive);
            stRow.Children.Add(stLeft);

            WpfC.Border stCard = WpfTheme.MakeCard(stRow, new Wpf.Thickness(14));
            stCard.Margin = new Wpf.Thickness(0, 0, 0, 12);
            root.Children.Add(stCard);

            WpfC.Button btnOneClickClear = WpfTheme.MakeButton(Loc.T("tb_btn_oneclick"), WpfTheme.BtnVariant.Primary, accent);
            btnOneClickClear.Height = 36;
            btnOneClickClear.HorizontalAlignment = Wpf.HorizontalAlignment.Stretch;
            btnOneClickClear.Margin = new Wpf.Thickness(0, 0, 0, 12);
            btnOneClickClear.Click += delegate
            {
                _settings.TaskbarHideCompletely = false;
                _settings.ApplyTaskbarPresetFullTransparent();
                _settings.Save();
                _taskbar.NotifyConfigChanged();
                RefreshSelectedTaskbarStateUi();
                if (_onTraySync != null) _onTraySync();
            };
            root.Children.Add(btnOneClickClear);

            WpfC.StackPanel dockBox = new WpfC.StackPanel();
            WpfC.TextBlock dockTitle = WpfTheme.MakeSectionTitle(Loc.T("tb_dock_title"));
            dockTitle.Margin = new Wpf.Thickness(0, 0, 0, 10);
            dockBox.Children.Add(dockTitle);

            tgMacOsAnim = new WpfTheme.FluentToggle(Loc.T("tb_tg_macos_anim"), _settings.TaskbarMacOsAnim, accent);
            tgMacOsAnim.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                _settings.TaskbarMacOsAnim = _tgTbMacOsAnim.IsChecked;
                _settings.Save();
                _taskbar.NotifyConfigChanged();
                if (_onTraySync != null) _onTraySync();
            };
            dockBox.Children.Add(tgMacOsAnim);
            WpfC.TextBlock descAnim = WpfTheme.MakeSubLabel(Loc.T("tb_desc_macos_anim"));
            descAnim.FontSize = 11.2;
            descAnim.TextWrapping = Wpf.TextWrapping.Wrap;
            descAnim.Margin = new Wpf.Thickness(0, 2, 0, 0);
            dockBox.Children.Add(descAnim);

            WpfC.Border dockCard = WpfTheme.MakeCard(dockBox, new Wpf.Thickness(14));
            dockCard.Margin = new Wpf.Thickness(0, 0, 0, 12);
            root.Children.Add(dockCard);

            WpfC.StackPanel mainToggles = new WpfC.StackPanel();
            WpfC.TextBlock sec1Title = WpfTheme.MakeSectionTitle(Loc.T("tb_sec_main"));
            sec1Title.Margin = new Wpf.Thickness(0, 0, 0, 10);
            mainToggles.Children.Add(sec1Title);

            tgHideAll = new WpfTheme.FluentToggle(Loc.T("tb_hide_all"), _settings.TaskbarHideCompletely, accent);
            tgHideAll.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                _settings.TaskbarHideCompletely = _tgTbHideAll.IsChecked;
                _settings.Save();
                _taskbar.NotifyConfigChanged();
                UpdateTaskbarControlsEnabled();
                if (_onTraySync != null) _onTraySync();
            };
            mainToggles.Children.Add(tgHideAll);
            WpfC.TextBlock descHideAll = WpfTheme.MakeSubLabel(Loc.T("tb_hide_all_desc"));
            descHideAll.FontSize = 11.2;
            descHideAll.TextWrapping = Wpf.TextWrapping.Wrap;
            descHideAll.Margin = new Wpf.Thickness(0, 2, 0, 8);
            mainToggles.Children.Add(descHideAll);

            tgRevealHover = new WpfTheme.FluentToggle(Loc.T("tb_reveal_hover"), _settings.TaskbarRevealOnHover, accent);
            tgRevealHover.Margin = new Wpf.Thickness(0, 0, 0, 12);
            tgRevealHover.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                _settings.TaskbarRevealOnHover = _tgTbRevealHover.IsChecked;
                _settings.Save();
                _taskbar.NotifyConfigChanged();
            };
            mainToggles.Children.Add(tgRevealHover);

            tgDesktopClear = new WpfTheme.FluentToggle(Loc.T("tb_tg_desktop_clear"), true, accent);
            tgDesktopClear.CheckedChanged += delegate { if (!_updatingUi) ApplyTaskbarTogglesFromUi(); };
            mainToggles.Children.Add(tgDesktopClear);
            WpfC.TextBlock descDesk = WpfTheme.MakeSubLabel(Loc.T("tb_desc_desktop_clear"));
            descDesk.FontSize = 11.2;
            descDesk.TextWrapping = Wpf.TextWrapping.Wrap;
            descDesk.Margin = new Wpf.Thickness(0, 2, 0, 10);
            mainToggles.Children.Add(descDesk);

            tgHideLine = new WpfTheme.FluentToggle(Loc.T("tb_tg_hide_line"), true, accent);
            tgHideLine.CheckedChanged += delegate { if (!_updatingUi) ApplyTaskbarTogglesFromUi(); };
            mainToggles.Children.Add(tgHideLine);
            WpfC.TextBlock descLine = WpfTheme.MakeSubLabel(Loc.T("tb_desc_hide_line"));
            descLine.FontSize = 11.2;
            descLine.TextWrapping = Wpf.TextWrapping.Wrap;
            descLine.Margin = new Wpf.Thickness(0, 2, 0, 10);
            mainToggles.Children.Add(descLine);

            tgMaxDim = new WpfTheme.FluentToggle(Loc.T("tb_tg_max_dim"), true, accent);
            tgMaxDim.CheckedChanged += delegate { if (!_updatingUi) ApplyTaskbarTogglesFromUi(); };
            mainToggles.Children.Add(tgMaxDim);
            WpfC.TextBlock descMax = WpfTheme.MakeSubLabel(Loc.T("tb_desc_max_dim"));
            descMax.FontSize = 11.2;
            descMax.TextWrapping = Wpf.TextWrapping.Wrap;
            descMax.Margin = new Wpf.Thickness(0, 2, 0, 10);
            mainToggles.Children.Add(descMax);

            tgEyeSync = new WpfTheme.FluentToggle(Loc.T("tb_tg_eye_sync"), false, accent);
            tgEyeSync.CheckedChanged += delegate { if (!_updatingUi) ApplyTaskbarTogglesFromUi(); };
            mainToggles.Children.Add(tgEyeSync);
            WpfC.TextBlock descEye = WpfTheme.MakeSubLabel(Loc.T("tb_desc_eye_sync"));
            descEye.FontSize = 11.2;
            descEye.TextWrapping = Wpf.TextWrapping.Wrap;
            descEye.Margin = new Wpf.Thickness(0, 2, 0, 10);
            mainToggles.Children.Add(descEye);

            tgRestoreStart = new WpfTheme.FluentToggle(Loc.T("tb_tg_restore_start"), true, accent);
            tgRestoreStart.CheckedChanged += delegate { if (!_updatingUi) ApplyTaskbarTogglesFromUi(); };
            mainToggles.Children.Add(tgRestoreStart);
            WpfC.TextBlock descStart = WpfTheme.MakeSubLabel(Loc.T("tb_desc_restore_start"));
            descStart.FontSize = 11.2;
            descStart.TextWrapping = Wpf.TextWrapping.Wrap;
            descStart.Margin = new Wpf.Thickness(0, 2, 0, 0);
            mainToggles.Children.Add(descStart);

            WpfC.Border mainCard = WpfTheme.MakeCard(mainToggles, new Wpf.Thickness(14));
            mainCard.Margin = new Wpf.Thickness(0, 0, 0, 12);
            root.Children.Add(mainCard);

            WpfC.StackPanel presetBox = new WpfC.StackPanel();
            WpfC.TextBlock sec2Title = WpfTheme.MakeSectionTitle(Loc.T("tb_sec_presets"));
            sec2Title.Margin = new Wpf.Thickness(0, 0, 0, 8);
            presetBox.Children.Add(sec2Title);

            WpfP.UniformGrid presetGrid = new WpfP.UniformGrid();
            presetGrid.Rows = 1;
            presetGrid.Columns = 4;

            WpfC.Button pClean = WpfTheme.MakeButton(Loc.T("tb_preset_clean"), WpfTheme.BtnVariant.Normal, accent);
            pClean.Margin = new Wpf.Thickness(0, 0, 8, 0);
            pClean.Click += delegate
            {
                _settings.ApplyTaskbarPresetCleanEye();
                _settings.Save(); _taskbar.NotifyConfigChanged(); RefreshSelectedTaskbarStateUi();
            };
            presetGrid.Children.Add(pClean);

            WpfC.Button pClear = WpfTheme.MakeButton(Loc.T("tb_preset_clear"), WpfTheme.BtnVariant.Normal, accent);
            pClear.Margin = new Wpf.Thickness(0, 0, 8, 0);
            pClear.Click += delegate
            {
                _settings.ApplyTaskbarPresetFullClear();
                _settings.Save(); _taskbar.NotifyConfigChanged(); RefreshSelectedTaskbarStateUi();
            };
            presetGrid.Children.Add(pClear);

            WpfC.Button pSync = WpfTheme.MakeButton(Loc.T("tb_preset_sync"), WpfTheme.BtnVariant.Normal, accent);
            pSync.Margin = new Wpf.Thickness(0, 0, 8, 0);
            pSync.Click += delegate
            {
                _settings.ApplyTaskbarPresetEyeSync();
                _settings.Save(); _taskbar.NotifyConfigChanged(); RefreshSelectedTaskbarStateUi();
            };
            presetGrid.Children.Add(pSync);

            WpfC.Button pDefault = WpfTheme.MakeButton(Loc.T("tb_preset_default"), WpfTheme.BtnVariant.Normal, accent);
            pDefault.Click += delegate
            {
                ApplyTaskbarPresetDefaultWindows();
                _settings.Save(); _taskbar.NotifyConfigChanged(); RefreshSelectedTaskbarStateUi();
            };
            presetGrid.Children.Add(pDefault);

            presetBox.Children.Add(presetGrid);
            WpfC.Border presetCard = WpfTheme.MakeCard(presetBox, new Wpf.Thickness(14));
            presetCard.Margin = new Wpf.Thickness(0, 0, 0, 12);
            root.Children.Add(presetCard);

            WpfC.StackPanel advRoot = new WpfC.StackPanel();

            WpfC.StackPanel advHeaderRow = new WpfC.StackPanel();
            advHeaderRow.Orientation = WpfC.Orientation.Horizontal;
            advHeaderRow.Cursor = WpfInput.Cursors.Hand;
            advHeaderRow.Background = WpfTheme.BrTransparent;

            lblAdvArrow = new WpfC.TextBlock();
            lblAdvArrow.Text = "▸";
            lblAdvArrow.FontSize = 13.0;
            lblAdvArrow.Foreground = WpfTheme.BrTextSecondary;
            lblAdvArrow.Width = 18;
            lblAdvArrow.VerticalAlignment = Wpf.VerticalAlignment.Center;
            advHeaderRow.Children.Add(lblAdvArrow);

            advHeaderRow.Children.Add(WpfTheme.MakeSectionTitle(Loc.T("tb_sec_adv")));

            WpfC.StackPanel advContent = new WpfC.StackPanel();
            advContent.Visibility = Wpf.Visibility.Collapsed;
            advContent.Margin = new Wpf.Thickness(0, 10, 0, 0);
            advBody = advContent;

            WpfC.TextBlock arrowRef = lblAdvArrow;
            advHeaderRow.MouseLeftButtonDown += delegate
            {
                bool expand = (advContent.Visibility != Wpf.Visibility.Visible);
                advContent.Visibility = expand ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
                arrowRef.Text = expand ? "▾" : "▸";
            };
            advRoot.Children.Add(advHeaderRow);

            lblAdvHint = WpfTheme.MakeSubLabel(Loc.T("tb_adv_hint_off"));
            lblAdvHint.FontSize = 11.2;
            lblAdvHint.TextWrapping = Wpf.TextWrapping.Wrap;
            lblAdvHint.Margin = new Wpf.Thickness(0, 0, 0, 10);
            advContent.Children.Add(lblAdvHint);

            WpfC.DockPanel alphaRow = new WpfC.DockPanel();
            lblAlpha = WpfTheme.MakeSubLabel("73%");
            lblAlpha.Foreground = WpfTheme.BrTextPrimary;
            lblAlpha.FontFamily = WpfTheme.MonoFont;
            WpfC.DockPanel.SetDock(lblAlpha, WpfC.Dock.Right);
            alphaRow.Children.Add(lblAlpha);
            alphaRow.Children.Add(WpfTheme.MakeSubLabel(Loc.T("tb_lbl_alpha")));
            advContent.Children.Add(alphaRow);

            slAlpha = WpfTheme.MakeFluentSlider(0, 100, 73, accent);
            slAlpha.Margin = new Wpf.Thickness(0, 2, 0, 12);
            slAlpha.ValueChanged += delegate
            {
                if (_updatingUi) return;
                int pct = (int)Math.Round(_slTbAlpha.Value);
                _lblTbAlpha.Text = pct + "%";
                byte a = ClampByte((int)Math.Round(pct * 255.0 / 100.0));
                _settings.TaskbarRules[(int)TaskbarSystemState.MaximizedWindow].Alpha = a;
                if (_tgTbEyeSync.IsChecked)
                {
                    _settings.TaskbarRules[(int)TaskbarSystemState.VisibleWindow].Alpha = a;
                    _settings.TaskbarRules[(int)TaskbarSystemState.StartOpened].Alpha = a;
                    _settings.TaskbarRules[(int)TaskbarSystemState.SearchOpened].Alpha = a;
                }
                _settings.Save();
                _taskbar.NotifyConfigChanged();
            };
            advContent.Children.Add(slAlpha);

            advContent.Children.Add(WpfTheme.MakeSubLabel(Loc.T("tb_lbl_tint")));
            WpfC.StackPanel tintRow = new WpfC.StackPanel();
            tintRow.Orientation = WpfC.Orientation.Horizontal;
            tintRow.Margin = new Wpf.Thickness(0, 4, 0, 0);

            swTint = new WpfC.Border();
            swTint.Width = 30; swTint.Height = 30;
            swTint.CornerRadius = new Wpf.CornerRadius(6);
            swTint.BorderBrush = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(130, 255, 255, 255));
            swTint.BorderThickness = new Wpf.Thickness(1);
            swTint.Margin = new Wpf.Thickness(0, 0, 10, 0);
            tintRow.Children.Add(swTint);

            tbHex = WpfTheme.MakeDarkTextBox("#12141C", 7);
            tbHex.Width = 98;
            tbHex.Margin = new Wpf.Thickness(0, 0, 8, 0);
            tbHex.KeyDown += delegate(object s, WpfInput.KeyEventArgs e)
            {
                if (e.Key == WpfInput.Key.Enter) { ApplyTaskbarHex(); e.Handled = true; }
            };
            tbHex.LostFocus += delegate { ApplyTaskbarHex(); };
            tintRow.Children.Add(tbHex);

            btnPick = WpfTheme.MakeButton(Loc.T("tb_btn_pick_color"), WpfTheme.BtnVariant.Normal, accent);
            btnPick.Click += delegate { PickTaskbarColorDialog(); };
            tintRow.Children.Add(btnPick);
            advContent.Children.Add(tintRow);

            advRoot.Children.Add(advContent);
            root.Children.Add(WpfTheme.MakeCard(advRoot, new Wpf.Thickness(14)));
            return WpfTheme.MakeScrollViewer(root);
        }

        private Wpf.UIElement BuildPerfPage(
            WpfM.SolidColorBrush accent,
            out WpfC.TextBlock kpiFps,
            out WpfC.TextBlock kpiFrameMs,
            out WpfC.TextBlock kpiCells,
            out WpfC.TextBlock kpiEngine,
            out WpfC.ComboBox cbLanguage,
            out WpfC.ComboBox cbMonitor,
            out WpfC.ComboBox cbFps,
            out WpfTheme.FluentToggle tgAdaptive,
            out WpfTheme.FluentToggle tgReflex,
            out WpfTheme.FluentToggle tgPair,
            out WpfTheme.FluentToggle tgHideIcons,
            out WpfTheme.FluentToggle tgWake,
            out WpfTheme.FluentToggle tgAutostart)
        {
            WpfC.StackPanel root = new WpfC.StackPanel();

            WpfP.UniformGrid kpis = new WpfP.UniformGrid();
            kpis.Rows = 1;
            kpis.Margin = new Wpf.Thickness(0, 0, 0, 14);
            kpis.Children.Add(MakeKpiTile(Loc.T("perf_kpi_fps"), "—", out kpiFps, new Wpf.Thickness(0, 0, 8, 0)));
            kpis.Children.Add(MakeKpiTile(Loc.T("perf_kpi_frame_ms"), "—", out kpiFrameMs, new Wpf.Thickness(0, 0, 8, 0)));
            kpis.Children.Add(MakeKpiTile(Loc.T("perf_kpi_cells"), "—", out kpiCells, new Wpf.Thickness(0, 0, 8, 0)));
            kpis.Children.Add(MakeKpiTile(Loc.T("perf_kpi_engine"), "—", out kpiEngine, new Wpf.Thickness(0)));
            root.Children.Add(kpis);

            WpfC.StackPanel cfgOuter = new WpfC.StackPanel();

            cfgOuter.Children.Add(WpfTheme.MakeSubLabel(Loc.T("perf_lbl_language")));
            cbLanguage = WpfTheme.MakeDarkComboBox();
            cbLanguage.Margin = new Wpf.Thickness(0, 4, 0, 12);
            cbLanguage.Items.Add(Loc.T("lang_auto"));
            cbLanguage.Items.Add("Polski");
            cbLanguage.Items.Add("English");
            cbLanguage.Items.Add("Español");
            cbLanguage.Items.Add("Português (BR)");
            cbLanguage.Items.Add("Русский");
            cbLanguage.Items.Add("简体中文");
            cbLanguage.SelectionChanged += delegate
            {
                if (_updatingUi || _cbLanguage.SelectedIndex < 0 || _cbLanguage.SelectedIndex >= LANG_CODES.Length) return;
                string chosen = LANG_CODES[_cbLanguage.SelectedIndex];
                if (string.Equals(_settings.Language, chosen, StringComparison.OrdinalIgnoreCase)) return;
                _settings.Language = chosen;
                _settings.Save();
                Loc.ApplyLanguage(chosen);
                if (_onTraySync != null) _onTraySync();
                if (_onLanguageChanged != null) _onLanguageChanged();
            };
            cfgOuter.Children.Add(cbLanguage);

            WpfC.Grid cfg = new WpfC.Grid();
            cfg.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1.4, Wpf.GridUnitType.Star) });
            cfg.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(12) });
            cfg.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1.0, Wpf.GridUnitType.Star) });

            WpfC.StackPanel mCol = new WpfC.StackPanel();
            mCol.Children.Add(WpfTheme.MakeSubLabel(Loc.T("perf_lbl_monitor")));
            cbMonitor = WpfTheme.MakeDarkComboBox();
            cbMonitor.Margin = new Wpf.Thickness(0, 4, 0, 0);
            PopulateMonitorsCombo(cbMonitor);
            cbMonitor.SelectionChanged += delegate
            {
                if (_updatingUi || _cbMonitor.SelectedIndex < 0) return;
                _settings.MonitorMode = _cbMonitor.SelectedIndex;
                _settings.Save();
                _host.RebuildSurfaces();
            };
            mCol.Children.Add(cbMonitor);
            WpfC.Grid.SetColumn(mCol, 0);
            cfg.Children.Add(mCol);

            WpfC.StackPanel fCol = new WpfC.StackPanel();
            fCol.Children.Add(WpfTheme.MakeSubLabel(Loc.T("perf_lbl_refresh")));
            cbFps = WpfTheme.MakeDarkComboBox();
            cbFps.Margin = new Wpf.Thickness(0, 4, 0, 0);
            for (int i = 0; i < FPS_OPTIONS.Length; i++) cbFps.Items.Add(FPS_OPTIONS[i] + " Hz");
            cbFps.SelectionChanged += delegate
            {
                if (_updatingUi || _cbFps.SelectedIndex < 0 || _cbFps.SelectedIndex >= FPS_OPTIONS.Length) return;
                _settings.TargetFps = FPS_OPTIONS[_cbFps.SelectedIndex];
                _settings.Save();
            };
            fCol.Children.Add(cbFps);
            WpfC.Grid.SetColumn(fCol, 2);
            cfg.Children.Add(fCol);

            cfgOuter.Children.Add(cfg);

            WpfC.Border cfgCard = WpfTheme.MakeCard(cfgOuter, new Wpf.Thickness(14));
            cfgCard.Margin = new Wpf.Thickness(0, 0, 0, 14);
            root.Children.Add(cfgCard);

            WpfC.StackPanel toggles = new WpfC.StackPanel();
            toggles.Children.Add(WpfTheme.MakeSectionTitle(Loc.T("perf_sec_opt")));

            tgAdaptive = new WpfTheme.FluentToggle(Loc.T("perf_tg_adaptive"), _settings.AdaptiveIdleFps, accent);
            tgAdaptive.Margin = new Wpf.Thickness(0, 10, 0, 8);
            tgAdaptive.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                _settings.AdaptiveIdleFps = _tgAdaptiveIdle.IsChecked;
                _settings.Save();
            };
            toggles.Children.Add(tgAdaptive);

            tgReflex = new WpfTheme.FluentToggle(Loc.T("perf_tg_reflex"), _settings.LiveReflexes, accent);
            tgReflex.Margin = new Wpf.Thickness(0, 0, 0, 8);
            tgReflex.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                _settings.LiveReflexes = _tgLiveReflexes.IsChecked;
                _settings.Save();
            };
            toggles.Children.Add(tgReflex);

            tgPair = new WpfTheme.FluentToggle(Loc.T("perf_tg_pair"), _settings.PairOfEyes, accent);
            tgPair.Margin = new Wpf.Thickness(0, 0, 0, 8);
            tgPair.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                _settings.PairOfEyes = _tgPairEyes.IsChecked;
                _settings.Save();
                _host.RebuildSurfaces();
            };
            toggles.Children.Add(tgPair);

            tgHideIcons = new WpfTheme.FluentToggle(Loc.T("perf_tg_hide_icons"), _settings.HideDesktopIcons, accent);
            tgHideIcons.Margin = new Wpf.Thickness(0, 0, 0, 8);
            tgHideIcons.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                _settings.HideDesktopIcons = _tgHideIcons.IsChecked;
                _settings.Save();
                DesktopIconsManager.Apply(_settings.HideDesktopIcons);
            };
            toggles.Children.Add(tgHideIcons);

            WpfC.DockPanel wakeRow = new WpfC.DockPanel();
            wakeRow.Margin = new Wpf.Thickness(0, 0, 0, 8);
            WpfC.Button btnWake = WpfTheme.MakeButton(Loc.T("perf_btn_wake"), WpfTheme.BtnVariant.Normal, accent);
            btnWake.Padding = new Wpf.Thickness(10, 4, 10, 4);
            btnWake.FontSize = 11.4;
            btnWake.Click += delegate { _host.TriggerWakeAnimation(); };
            WpfC.DockPanel.SetDock(btnWake, WpfC.Dock.Right);
            wakeRow.Children.Add(btnWake);

            tgWake = new WpfTheme.FluentToggle(Loc.T("perf_tg_wake"), _settings.WakeAnimation, accent);
            tgWake.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                _settings.WakeAnimation = _tgWakeAnim.IsChecked;
                _settings.Save();
            };
            wakeRow.Children.Add(tgWake);
            toggles.Children.Add(wakeRow);

            tgAutostart = new WpfTheme.FluentToggle(Loc.T("perf_tg_autostart"), IsAutostartEnabled(), accent);
            tgAutostart.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                SetAutostartEnabled(_tgAutostart.IsChecked);
            };
            toggles.Children.Add(tgAutostart);

            WpfC.Border togglesCard = WpfTheme.MakeCard(toggles, new Wpf.Thickness(14));
            togglesCard.Margin = new Wpf.Thickness(0, 0, 0, 14);
            root.Children.Add(togglesCard);

            WpfC.DockPanel uninstallRow = new WpfC.DockPanel();
            uninstallRow.LastChildFill = true;

            WpfC.Button btnUninstall = WpfTheme.MakeButton(Loc.T("perf_btn_uninstall"), WpfTheme.BtnVariant.Danger, accent);
            btnUninstall.Padding = new Wpf.Thickness(14, 6, 14, 6);
            btnUninstall.VerticalAlignment = Wpf.VerticalAlignment.Center;
            btnUninstall.Margin = new Wpf.Thickness(14, 0, 0, 0);
            btnUninstall.Click += delegate
            {
                Wpf.MessageBoxResult res = Wpf.MessageBox.Show(
                    this,
                    Loc.T("uninstall_confirm_msg"),
                    Loc.T("uninstall_confirm_title"),
                    Wpf.MessageBoxButton.YesNo,
                    Wpf.MessageBoxImage.Warning);
                if (res == Wpf.MessageBoxResult.Yes && _onRequestUninstall != null)
                {
                    _onRequestUninstall();
                }
            };
            WpfC.DockPanel.SetDock(btnUninstall, WpfC.Dock.Right);
            uninstallRow.Children.Add(btnUninstall);

            WpfC.StackPanel uninstallText = new WpfC.StackPanel();
            uninstallText.VerticalAlignment = Wpf.VerticalAlignment.Center;
            uninstallText.Children.Add(WpfTheme.MakeSectionTitle(Loc.T("perf_sec_uninstall")));
            WpfC.TextBlock uninstallDesc = WpfTheme.MakeSubLabel(Loc.T("perf_desc_uninstall"));
            uninstallDesc.TextWrapping = Wpf.TextWrapping.Wrap;
            uninstallDesc.Margin = new Wpf.Thickness(0, 2, 0, 0);
            uninstallText.Children.Add(uninstallDesc);
            uninstallRow.Children.Add(uninstallText);

            root.Children.Add(WpfTheme.MakeCard(uninstallRow, new Wpf.Thickness(14)));
            return WpfTheme.MakeScrollViewer(root);
        }

        private static WpfC.Border MakeKpiTile(string caption, string initial, out WpfC.TextBlock valueTxt, Wpf.Thickness margin)
        {
            WpfC.StackPanel sp = new WpfC.StackPanel();
            WpfC.TextBlock cap = WpfTheme.MakeSubLabel(caption);
            cap.FontSize = 11.2;
            valueTxt = new WpfC.TextBlock();
            valueTxt.Text = initial;
            valueTxt.FontFamily = WpfTheme.MonoFont;
            valueTxt.FontSize = 18.0;
            valueTxt.FontWeight = Wpf.FontWeights.Bold;
            valueTxt.Foreground = WpfTheme.BrTextPrimary;
            valueTxt.Margin = new Wpf.Thickness(0, 4, 0, 0);
            sp.Children.Add(cap);
            sp.Children.Add(valueTxt);

            WpfC.Border bd = WpfTheme.MakeCard(sp, new Wpf.Thickness(12, 10, 12, 10));
            bd.Margin = margin;
            return bd;
        }

        public void SwitchToTab(int tabIdx)
        {
            int t = Math.Max(0, Math.Min(_pages.Length - 1, tabIdx));
            _activeTab = t;
            WpfM.SolidColorBrush accent = WpfTheme.GetSafeAccentBrush(_settings.PupilColor);

            for (int i = 0; i < _pages.Length; i++)
            {
                bool active = (i == t);
                _pages[i].Visibility = active ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
                _navBars[i].Background = accent;
                _navBars[i].Visibility = active ? Wpf.Visibility.Visible : Wpf.Visibility.Hidden;
                _navItems[i].Background = active ? WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0x1E, 0x24, 0x33)) : WpfTheme.BrTransparent;
                _navLabels[i].Foreground = active ? WpfTheme.BrTextPrimary : WpfTheme.BrTextSecondary;
                _navLabels[i].FontWeight = active ? Wpf.FontWeights.SemiBold : Wpf.FontWeights.Normal;
            }

            if (t == 2) _irisView.RefreshAccentAndColors();
            else if (t == 3) RefreshSelectedTaskbarStateUi();
        }

        private static void PopulateMonitorsCombo(WpfC.ComboBox cb)
        {
            cb.Items.Clear();
            WinForms.Screen[] scrs = WallpaperHostForm.GetOrderedScreens();
            cb.Items.Add(Loc.T("perf_all_monitors") + " (" + scrs.Length + ")");
            for (int i = 0; i < scrs.Length; i++)
                cb.Items.Add(Loc.F("perf_monitor_fmt", i + 1, scrs[i].Bounds.Width, scrs[i].Bounds.Height));
        }

        public void RefreshMonitorsList()
        {
            if (!Dispatcher.CheckAccess())
            {
                try { Dispatcher.BeginInvoke(new Action(RefreshMonitorsList)); }
                catch { }
                return;
            }
            bool prev = _updatingUi;
            _updatingUi = true;
            try
            {
                PopulateMonitorsCombo(_cbMonitor);
                int sel = (_settings.MonitorMode >= 0 && _settings.MonitorMode < _cbMonitor.Items.Count) ? _settings.MonitorMode : 0;
                _cbMonitor.SelectedIndex = sel;
            }
            finally { _updatingUi = prev; }
        }

        public void SyncUiFromSettings()
        {
            _updatingUi = true;
            try
            {
                WpfM.SolidColorBrush accent = WpfTheme.GetSafeAccentBrush(_settings.PupilColor);

                for (int i = 0; i < _navBars.Length; i++) _navBars[i].Background = accent;
                _slBrightness.Foreground = accent;
                _slBrightness.Value = Math.Max(30, Math.Min(100, _settings.EyeBrightnessPct));
                _lblBrightness.Text = _settings.EyeBrightnessPct + "%";

                _segDensity.SetAccent(accent);
                _segDensity.SetSelectedIndexSilently(Math.Max(0, Math.Min(2, _settings.GridDensity)));

                _tgStudioLashes.SetAccent(accent);
                _tgStudioLashes.SetCheckedSilently(_settings.EyelashesEnabled);
                _cbStudioLashVariant.SelectedIndex = Math.Max(0, Math.Min(LASH_KEYS.Length - 1, _settings.EyelashVariant));

                _tgStudioCustomScan.SetAccent(accent);
                _tgStudioCustomScan.SetCheckedSilently(_settings.UseCustomIris && MonitorEyeSurface.HasCustomIrisAvailable);

                for (int z = 0; z < 4; z++)
                    _zoneDots[z].Fill = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(GetZoneColor(z)));

                Gdi.Color actCol = GetZoneColor(_selectedZone);
                _activeSwatch.Background = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(actCol));
                _tbActiveHex.Text = ColorToHex(actCol);
                _colorSlider.SetWhiteZone(_selectedZone != 0);
                _colorSlider.SetColorSilently(actCol);

                _heroEye.UpdateEye(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor,
                    _settings.CatPupilMode, _settings.EyelashesEnabled, _settings.EyelashVariant);
                _pickerEye.UpdateEye(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor,
                    _settings.CatPupilMode, _settings.EyelashesEnabled, _settings.EyelashVariant);

                _segCharSet.SetAccent(accent);
                int cs = Math.Max(0, Math.Min(3, _settings.CharSetMode));
                _segCharSet.SetSelectedIndexSilently(cs);
                _tbCustomChars.Text = _settings.CustomCharText ?? "01";
                _tbCustomChars.IsEnabled = (cs == 3);
                _btnApplyChars.IsEnabled = (cs == 3);

                _segCatchlight.SetAccent(accent);
                _segCatchlight.SetSelectedIndexSilently(Math.Max(0, Math.Min(2, _settings.CatchlightStyle)));

                _slBackdrop.Foreground = accent;
                _slBackdrop.Value = Math.Max(0, Math.Min(45, _settings.HybridBackdropPct));
                _lblBackdrop.Text = _settings.HybridBackdropPct + "%";

                _slLimbal.Foreground = accent;
                _slLimbal.Value = Math.Max(0, Math.Min(100, _settings.LimbalRingPct));
                _lblLimbal.Text = _settings.LimbalRingPct + "%";

                UpdateStatusPill(_pillScanActive, Loc.T("pill_custom_scan"), _settings.UseCustomIris && MonitorEyeSurface.HasCustomIrisAvailable);
                UpdateStatusPill(_pillTrueColor, Loc.T("pill_truecolor"), _settings.CustomIrisTrueColor);
                UpdateStatusPill(_pillDarkPupil, Loc.T("pill_dark_pupil"), _settings.CustomIrisDarkPupil);
                UpdateStatusPill(_pillCatPupil, Loc.T("pill_cat_pupil"), _settings.CatPupilMode);
                _irisView.RefreshAccentAndColors();

                _tgTbHideAll.SetAccent(accent);
                _tgTbRevealHover.SetAccent(accent);
                _tgTbDesktopClear.SetAccent(accent);
                _tgTbHideLine.SetAccent(accent);
                _tgTbMaxDim.SetAccent(accent);
                _tgTbEyeSync.SetAccent(accent);
                _tgTbRestoreStart.SetAccent(accent);
                _tgTbMacOsAnim.SetAccent(accent);
                _slTbAlpha.Foreground = accent;

                int langIdx = 0;
                for (int i = 0; i < LANG_CODES.Length; i++)
                {
                    if (string.Equals(LANG_CODES[i], _settings.Language, StringComparison.OrdinalIgnoreCase))
                    {
                        langIdx = i;
                        break;
                    }
                }
                _cbLanguage.SelectedIndex = langIdx;
                _cbMonitor.SelectedIndex = (_settings.MonitorMode >= 0 && _settings.MonitorMode < _cbMonitor.Items.Count) ? _settings.MonitorMode : 0;
                int fi = Array.IndexOf(FPS_OPTIONS, _settings.TargetFps);
                _cbFps.SelectedIndex = fi >= 0 ? fi : 3;
                _tgAdaptiveIdle.SetAccent(accent); _tgAdaptiveIdle.SetCheckedSilently(_settings.AdaptiveIdleFps);
                _tgLiveReflexes.SetAccent(accent); _tgLiveReflexes.SetCheckedSilently(_settings.LiveReflexes);
                _tgPairEyes.SetAccent(accent); _tgPairEyes.SetCheckedSilently(_settings.PairOfEyes);
                _tgHideIcons.SetAccent(accent); _tgHideIcons.SetCheckedSilently(_settings.HideDesktopIcons);
                _tgWakeAnim.SetAccent(accent); _tgWakeAnim.SetCheckedSilently(_settings.WakeAnimation);
                _tgAutostart.SetAccent(accent); _tgAutostart.SetCheckedSilently(IsAutostartEnabled());

                RebuildThemeTiles();
                RefreshSelectedTaskbarStateUi();
            }
            finally { _updatingUi = false; }
        }

        private static void UpdateStatusPill(WpfC.Border pill, string label, bool active)
        {
            WpfC.TextBlock tb = (WpfC.TextBlock)pill.Child;
            tb.Text = label + ": " + (active ? Loc.T("state_on") : Loc.T("state_off"));
            tb.Foreground = active ? WpfTheme.BrSuccess : WpfTheme.BrTextSecondary;
            pill.Background = active ? WpfTheme.FreezeBrush(WpfM.Color.FromArgb(34, 0x4A, 0xDE, 0x80)) : WpfTheme.BrBgInput;
        }

        private void RebuildThemeTiles()
        {
            WpfM.SolidColorBrush accent = WpfTheme.GetSafeAccentBrush(_settings.PupilColor);
            List<ColorTheme> builtIn = AppSettings.GetBuiltInThemes();

            _studioThemesWrap.Children.Clear();
            int quickCount = Math.Min(8, builtIn.Count);
            for (int i = 0; i < quickCount; i++)
            {
                ColorTheme t = builtIn[i];
                bool sel = string.Equals(t.Name, _selectedThemeName, StringComparison.OrdinalIgnoreCase);
                WpfC.Border tile = WpfTheme.MakeThemeTile(t, sel, accent, delegate
                {
                    _selectedThemeName = t.Name;
                    if (_settings.CustomIrisTrueColor) _settings.CustomIrisTrueColor = false;
                    ApplyColors(t.Pupil, t.Iris, t.Sclera, t.Eyelid, true);
                });
                tile.Width = 172;
                tile.Margin = new Wpf.Thickness(0, 0, 8, 8);
                _studioThemesWrap.Children.Add(tile);
            }

            _allThemesWrap.Children.Clear();
            List<ColorTheme> all = new List<ColorTheme>(builtIn);
            all.AddRange(_settings.CustomThemes);
            bool selectedIsCustom = false;

            for (int i = 0; i < all.Count; i++)
            {
                ColorTheme t = all[i];
                bool sel = string.Equals(t.Name, _selectedThemeName, StringComparison.OrdinalIgnoreCase);
                if (sel && !t.BuiltIn) selectedIsCustom = true;
                WpfC.Border tile = WpfTheme.MakeThemeTile(t, sel, accent, delegate
                {
                    _selectedThemeName = t.Name;
                    if (_settings.CustomIrisTrueColor) _settings.CustomIrisTrueColor = false;
                    ApplyColors(t.Pupil, t.Iris, t.Sclera, t.Eyelid, true);
                });
                tile.Width = 174;
                tile.Margin = new Wpf.Thickness(0, 0, 8, 8);
                _allThemesWrap.Children.Add(tile);
            }
            _btnDeleteCustomTheme.IsEnabled = selectedIsCustom;
        }

        private Gdi.Color GetZoneColor(int z)
        {
            if (z == 0) return _settings.PupilColor;
            if (z == 1) return _settings.IrisColor;
            if (z == 2) return _settings.ScleraColor;
            return _settings.EyelidColor;
        }

        private void SelectColorZone(int z)
        {
            _selectedZone = Math.Max(0, Math.Min(3, z));
            WpfM.SolidColorBrush accent = WpfTheme.GetSafeAccentBrush(_settings.PupilColor);
            WpfM.Color ac = WpfTheme.GetSafeAccentColor(_settings.PupilColor);
            for (int i = 0; i < 4; i++)
            {
                bool active = (i == _selectedZone);
                _zoneBtns[i].Background = active ? WpfTheme.FreezeBrush(WpfM.Color.FromArgb(44, ac.R, ac.G, ac.B)) : WpfTheme.BrBgInput;
                _zoneBtns[i].BorderBrush = active ? accent : WpfTheme.BrBorderSubtle;
            }
            _pickerEye.SetSelectedZone(_selectedZone);

            bool prev = _updatingUi;
            _updatingUi = true;
            try
            {
                Gdi.Color zc = GetZoneColor(_selectedZone);
                _activeSwatch.Background = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(zc));
                _tbActiveHex.Text = ColorToHex(zc);
                _colorSlider.SetWhiteZone(_selectedZone != 0);
                _colorSlider.SetColorSilently(zc);
            }
            finally { _updatingUi = prev; }
        }

        private void SetZoneColor(int z, Gdi.Color col, bool updateSlider)
        {
            Gdi.Color p = _settings.PupilColor;
            Gdi.Color ir = _settings.IrisColor;
            Gdi.Color sc = _settings.ScleraColor;
            Gdi.Color el = _settings.EyelidColor;
            if (z == 0) p = col;
            else if (z == 1)
            {
                ir = col;
                if (_settings.CustomIrisTrueColor) _settings.CustomIrisTrueColor = false;
            }
            else if (z == 2) sc = col;
            else el = col;
            ApplyColors(p, ir, sc, el, updateSlider);
        }

        private void ApplyActiveHex()
        {
            Gdi.Color c;
            if (TryParseHexColor(_tbActiveHex.Text, out c)) SetZoneColor(_selectedZone, c, true);
            else _tbActiveHex.Text = ColorToHex(GetZoneColor(_selectedZone));
        }

        private void PickActiveZoneColorDialog()
        {
            using (WinForms.ColorDialog cd = new WinForms.ColorDialog())
            {
                cd.FullOpen = true;
                cd.Color = GetZoneColor(_selectedZone);
                if (cd.ShowDialog(new WpfTheme.WpfOwnerWin32(this)) == WinForms.DialogResult.OK)
                {
                    SetZoneColor(_selectedZone, cd.Color, true);
                }
            }
        }

        private void SaveCurrentTheme()
        {
            string name = Loc.T("colors_custom_prefix") + " #" + (_settings.CustomThemes.Count + 1) + " (" + ColorToHex(_settings.PupilColor) + ")";
            _settings.CustomThemes.Add(new ColorTheme(name, _settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor, false));
            _selectedThemeName = name;
            _settings.Save();
            RebuildThemeTiles();
        }

        private void DeleteSelectedCustomTheme()
        {
            for (int i = _settings.CustomThemes.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_settings.CustomThemes[i].Name, _selectedThemeName, StringComparison.OrdinalIgnoreCase))
                {
                    _settings.CustomThemes.RemoveAt(i);
                    _selectedThemeName = "";
                    _settings.Save();
                    RebuildThemeTiles();
                    break;
                }
            }
        }

        public void ApplyColors(Gdi.Color pupil, Gdi.Color iris, Gdi.Color sclera, Gdi.Color eyelid, bool updateSliders)
        {
            _settings.PupilColor = pupil;
            _settings.IrisColor = iris;
            _settings.ScleraColor = sclera;
            _settings.EyelidColor = eyelid;
            _settings.Save();
            _host.UpdateAppearanceLive(pupil, iris, sclera, eyelid, _settings.EyeBrightnessPct);
            _taskbar.NotifyConfigChanged();

            bool prev = _updatingUi;
            _updatingUi = true;
            try
            {
                for (int z = 0; z < 4; z++)
                    _zoneDots[z].Fill = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(GetZoneColor(z)));
                Gdi.Color act = GetZoneColor(_selectedZone);
                _activeSwatch.Background = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(act));
                _tbActiveHex.Text = ColorToHex(act);
                if (updateSliders) _colorSlider.SetColorSilently(act);
                _heroEye.UpdateEye(pupil, iris, sclera, eyelid, _settings.CatPupilMode, _settings.EyelashesEnabled, _settings.EyelashVariant);
                _pickerEye.UpdateEye(pupil, iris, sclera, eyelid, _settings.CatPupilMode, _settings.EyelashesEnabled, _settings.EyelashVariant);
                RebuildThemeTiles();
            }
            finally { _updatingUi = prev; }
        }

        public void ApplyEyelashes(bool enabled, int variant)
        {
            int v = Math.Max(0, Math.Min(4, variant));
            _settings.EyelashesEnabled = enabled;
            _settings.EyelashVariant = v;
            _settings.Save();
            _host.UpdateEyelashesLive(enabled, v);
            SyncUiFromSettings();
            if (_onTraySync != null) _onTraySync();
        }

        public void ApplyCharSet(int mode, string customText)
        {
            int m = Math.Max(0, Math.Min(3, mode));
            string ct = (customText ?? "").Replace("\r", "").Replace("\n", "").Replace("\t", "");
            if (ct.Length > 32) ct = ct.Substring(0, 32);
            if (ct.Length == 0) ct = "01";
            _settings.CharSetMode = m;
            _settings.CustomCharText = ct;
            _settings.Save();
            _host.UpdateCharSetLive(m, ct);
            SyncUiFromSettings();
            if (_onTraySync != null) _onTraySync();
        }

        public void ApplyQuickLookPreset(int presetIdx)
        {
            int oldDensity = _settings.GridDensity;
            if (presetIdx == 0)
            {
                _settings.CharSetMode = 0;
                _settings.GridDensity = 1;
                _settings.EyelashesEnabled = false;
                _settings.HybridBackdropPct = 0;
                _settings.LimbalRingPct = 0;
                _settings.CatchlightStyle = 0;
                _settings.CatPupilMode = false;
                _settings.UseCustomIris = false;
                _settings.CustomIrisTrueColor = false;
                _settings.PupilColor = Gdi.Color.FromArgb(255, 0xFF, 0x1E, 0x1E);
                _settings.IrisColor = Gdi.Color.White;
                _settings.ScleraColor = Gdi.Color.White;
                _settings.EyelidColor = Gdi.Color.White;
                _settings.EyeBrightnessPct = 100;
            }
            else if (presetIdx == 1)
            {
                _settings.CharSetMode = 2;
                _settings.GridDensity = 2;
                _settings.EyelashesEnabled = true;
                _settings.EyelashVariant = 0;
                _settings.HybridBackdropPct = 28;
                _settings.LimbalRingPct = 55;
                _settings.CatchlightStyle = 1;
                _settings.CatPupilMode = false;
                _settings.EyeBrightnessPct = 100;
            }
            else if (presetIdx == 2)
            {
                _settings.CharSetMode = 1;
                _settings.GridDensity = 1;
                _settings.EyelashesEnabled = true;
                _settings.EyelashVariant = 4;
                _settings.HybridBackdropPct = 0;
                _settings.LimbalRingPct = 40;
                _settings.CatchlightStyle = 1;
                _settings.CatPupilMode = false;
                _settings.CustomIrisTrueColor = false;
                _settings.PupilColor = Gdi.Color.FromArgb(255, 0x00, 0xE6, 0xFF);
                _settings.IrisColor = Gdi.Color.FromArgb(255, 0xD7, 0xF5, 0xFF);
                _settings.ScleraColor = Gdi.Color.FromArgb(255, 0xD7, 0xF5, 0xFF);
                _settings.EyelidColor = Gdi.Color.FromArgb(255, 0xB8, 0xDC, 0xE8);
            }
            else if (presetIdx == 3)
            {
                _settings.CharSetMode = 2;
                _settings.GridDensity = 1;
                _settings.CatPupilMode = true;
                _settings.EyelashesEnabled = true;
                _settings.EyelashVariant = 3;
                _settings.HybridBackdropPct = 20;
                _settings.LimbalRingPct = 60;
                _settings.CatchlightStyle = 1;
                _settings.EyeBrightnessPct = 100;
            }
            else if (presetIdx == 4)
            {
                _settings.CharSetMode = 0;
                _settings.GridDensity = 0;
                _settings.EyelashesEnabled = false;
                _settings.HybridBackdropPct = 0;
                _settings.LimbalRingPct = 25;
                _settings.CatchlightStyle = 2;
                _settings.EyeBrightnessPct = 45;
            }

            _settings.Save();
            _host.UpdateAppearanceLive(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor, _settings.EyeBrightnessPct);
            _host.UpdateEyelashesLive(_settings.EyelashesEnabled, _settings.EyelashVariant);
            _host.UpdateCharSetLive(_settings.CharSetMode, _settings.CustomCharText);
            _host.UpdateScanLookLive(_settings.HybridBackdropPct, _settings.LimbalRingPct, _settings.CatchlightStyle);
            if (_settings.GridDensity != oldDensity) _host.RebuildSurfaces();
            _taskbar.NotifyConfigChanged();

            SyncUiFromSettings();
            if (_onTraySync != null) _onTraySync();
        }

        public void ResetEyeToDefaults()
        {
            _settings.UseCustomIris = false;
            _settings.CustomIrisTrueColor = false;
            _settings.CatPupilMode = false;
            _settings.CustomIrisDarkPupil = true;
            _settings.PupilColor = Gdi.Color.FromArgb(255, 255, 30, 30);
            _settings.IrisColor = Gdi.Color.White;
            _settings.ScleraColor = Gdi.Color.White;
            _settings.EyelidColor = Gdi.Color.White;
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
            _selectedThemeName = "";
            _settings.Save();

            _host.UpdateAppearanceLive(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor, _settings.EyeBrightnessPct);
            _host.UpdateEyelashesLive(_settings.EyelashesEnabled, _settings.EyelashVariant);
            _host.UpdateCharSetLive(_settings.CharSetMode, _settings.CustomCharText);
            _host.UpdateScanLookLive(0, 0, 0);
            _host.RebuildSurfaces();
            _taskbar.NotifyConfigChanged();

            SyncUiFromSettings();
            if (_onTraySync != null) _onTraySync();
            _host.TriggerWakeAnimation();
        }

        private void ApplyTaskbarPresetDefaultWindows()
        {
            _settings.TaskbarHideCompletely = false;
            for (int i = 0; i < 6; i++)
            {
                _settings.TaskbarRules[i] = new TaskbarStateRule(
                    i == 0,
                    TaskbarAccentStyle.NormalWindows,
                    Gdi.Color.Black,
                    255,
                    false);
            }
        }

        public void RefreshTaskbarUi()
        {
            RefreshSelectedTaskbarStateUi();
        }

        private void RefreshSelectedTaskbarStateUi()
        {
            bool prev = _updatingUi;
            _updatingUi = true;
            try
            {
                TaskbarStateRule desk = _settings.TaskbarRules[(int)TaskbarSystemState.Desktop];
                TaskbarStateRule vis = _settings.TaskbarRules[(int)TaskbarSystemState.VisibleWindow];
                TaskbarStateRule max = _settings.TaskbarRules[(int)TaskbarSystemState.MaximizedWindow];
                TaskbarStateRule start = _settings.TaskbarRules[(int)TaskbarSystemState.StartOpened];
                TaskbarStateRule search = _settings.TaskbarRules[(int)TaskbarSystemState.SearchOpened];

                bool deskClear = (desk.Style != TaskbarAccentStyle.NormalWindows);
                bool hideLine = desk.HideBorderLine;
                bool maxDim = max.Enabled && max.Style != TaskbarAccentStyle.Clear && max.Style != TaskbarAccentStyle.NormalWindows;
                bool eyeSync = (vis.Enabled && vis.Style == TaskbarAccentStyle.EyeSyncAcrylic) || (max.Enabled && max.Style == TaskbarAccentStyle.EyeSyncAcrylic);
                bool restoreStart = (start.Enabled && start.Style != TaskbarAccentStyle.Clear) || (search.Enabled && search.Style != TaskbarAccentStyle.Clear);

                _tgTbHideAll.SetCheckedSilently(_settings.TaskbarHideCompletely);
                _tgTbRevealHover.SetCheckedSilently(_settings.TaskbarRevealOnHover);
                _tgTbDesktopClear.SetCheckedSilently(deskClear);
                _tgTbHideLine.SetCheckedSilently(hideLine);
                _tgTbMaxDim.SetCheckedSilently(maxDim);
                _tgTbEyeSync.SetCheckedSilently(eyeSync);
                _tgTbRestoreStart.SetCheckedSilently(restoreStart);
                _tgTbMacOsAnim.SetCheckedSilently(_settings.TaskbarMacOsAnim);

                byte alphaByte = (!maxDim && eyeSync) ? vis.Alpha : max.Alpha;
                int pct = (int)Math.Round(alphaByte * 100.0 / 255.0);
                _slTbAlpha.Value = pct;
                _lblTbAlpha.Text = pct + "%";

                Gdi.Color tint = max.TintColor;
                _swTbTint.Background = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(tint));
                _tbTbHex.Text = ColorToHex(tint);

                UpdateTaskbarControlsEnabled();
            }
            finally { _updatingUi = prev; }
        }

        private void UpdateTaskbarControlsEnabled()
        {
            bool hideAll = _tgTbHideAll.IsChecked;
            _tgTbRevealHover.IsEnabled = hideAll;
            _tgTbRevealHover.Opacity = hideAll ? 1.0 : 0.45;

            bool eyeSync = _tgTbEyeSync.IsChecked;
            bool maxDim = _tgTbMaxDim.IsChecked;
            bool advActive = eyeSync || maxDim;
            bool colorActive = maxDim && !eyeSync;

            _slTbAlpha.IsEnabled = advActive;
            _tbTbHex.IsEnabled = colorActive;
            _btnTbPick.IsEnabled = colorActive;
            _swTbTint.Opacity = colorActive ? 1.0 : 0.4;
            _tgTbHideLine.IsEnabled = _tgTbDesktopClear.IsChecked || maxDim || eyeSync;

            if (!advActive)
                _lblTbAdvHint.Text = Loc.T("tb_adv_hint_off");
            else if (eyeSync)
                _lblTbAdvHint.Text = Loc.T("tb_adv_hint_sync");
            else
                _lblTbAdvHint.Text = Loc.T("tb_adv_hint_max");
        }

        private void ApplyTaskbarTogglesFromUi()
        {
            bool deskClear = _tgTbDesktopClear.IsChecked;
            bool hideLine = _tgTbHideLine.IsChecked;
            bool maxDim = _tgTbMaxDim.IsChecked;
            bool eyeSync = _tgTbEyeSync.IsChecked;
            bool restoreStart = _tgTbRestoreStart.IsChecked;

            byte alpha = ClampByte((int)Math.Round(_slTbAlpha.Value * 255.0 / 100.0));
            byte effAlpha = (alpha < 24) ? (byte)185 : alpha;

            TaskbarStateRule desk = _settings.TaskbarRules[(int)TaskbarSystemState.Desktop];
            desk.Enabled = true;
            desk.Style = deskClear ? TaskbarAccentStyle.Clear : TaskbarAccentStyle.NormalWindows;
            desk.HideBorderLine = hideLine;

            TaskbarStateRule vis = _settings.TaskbarRules[(int)TaskbarSystemState.VisibleWindow];
            if (eyeSync)
            {
                vis.Enabled = true;
                vis.Style = TaskbarAccentStyle.EyeSyncAcrylic;
                vis.Alpha = effAlpha;
                vis.HideBorderLine = hideLine;
            }
            else
            {
                vis.Enabled = false;
                vis.Style = TaskbarAccentStyle.Blur;
                vis.HideBorderLine = hideLine;
            }

            TaskbarStateRule max = _settings.TaskbarRules[(int)TaskbarSystemState.MaximizedWindow];
            if (maxDim)
            {
                max.Enabled = true;
                max.Style = eyeSync ? TaskbarAccentStyle.EyeSyncAcrylic : TaskbarAccentStyle.Acrylic;
                if (max.Alpha < 24) max.Alpha = effAlpha;
                max.HideBorderLine = hideLine;
            }
            else
            {
                max.Enabled = false;
                max.HideBorderLine = hideLine;
            }

            TaskbarStateRule start = _settings.TaskbarRules[(int)TaskbarSystemState.StartOpened];
            TaskbarStateRule search = _settings.TaskbarRules[(int)TaskbarSystemState.SearchOpened];
            if (restoreStart)
            {
                start.Enabled = true;
                start.Style = eyeSync ? TaskbarAccentStyle.EyeSyncAcrylic : TaskbarAccentStyle.NormalWindows;
                if (eyeSync && start.Alpha < 24) start.Alpha = 210;
                start.HideBorderLine = false;

                search.Enabled = true;
                search.Style = eyeSync ? TaskbarAccentStyle.EyeSyncAcrylic : TaskbarAccentStyle.NormalWindows;
                if (eyeSync && search.Alpha < 24) search.Alpha = 210;
                search.HideBorderLine = false;
            }
            else
            {
                start.Enabled = false;
                search.Enabled = false;
            }

            if ((maxDim || eyeSync) && alpha < 24)
            {
                bool prev = _updatingUi;
                _updatingUi = true;
                try
                {
                    int pct = (int)Math.Round(effAlpha * 100.0 / 255.0);
                    _slTbAlpha.Value = pct;
                    _lblTbAlpha.Text = pct + "%";
                }
                finally { _updatingUi = prev; }
            }

            _settings.Save();
            _taskbar.NotifyConfigChanged();
            UpdateTaskbarControlsEnabled();
        }

        private void ApplyTaskbarHex()
        {
            Gdi.Color c;
            if (TryParseHexColor(_tbTbHex.Text, out c))
            {
                _settings.TaskbarRules[(int)TaskbarSystemState.MaximizedWindow].TintColor = c;
                _settings.TaskbarRules[(int)TaskbarSystemState.VisibleWindow].TintColor = c;
                _swTbTint.Background = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(c));
                _settings.Save();
                _taskbar.NotifyConfigChanged();
            }
            else
            {
                _tbTbHex.Text = ColorToHex(_settings.TaskbarRules[(int)TaskbarSystemState.MaximizedWindow].TintColor);
            }
        }

        private void PickTaskbarColorDialog()
        {
            using (WinForms.ColorDialog cd = new WinForms.ColorDialog())
            {
                cd.FullOpen = true;
                cd.Color = _settings.TaskbarRules[(int)TaskbarSystemState.MaximizedWindow].TintColor;
                if (cd.ShowDialog(new WpfTheme.WpfOwnerWin32(this)) == WinForms.DialogResult.OK)
                {
                    _settings.TaskbarRules[(int)TaskbarSystemState.MaximizedWindow].TintColor = cd.Color;
                    _settings.TaskbarRules[(int)TaskbarSystemState.VisibleWindow].TintColor = cd.Color;
                    _swTbTint.Background = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(cd.Color));
                    _tbTbHex.Text = ColorToHex(cd.Color);
                    _settings.Save();
                    _taskbar.NotifyConfigChanged();
                }
            }
        }

        private void OnStatusTick(object sender, EventArgs e)
        {
            if (_host.IsPausedByGame)
            {
                _txtFpsBadge.Text = Loc.T("badge_game_pause");
                _txtFpsBadge.Foreground = WpfTheme.BrWarning;
                _kpiFps.Text = "0";
                _kpiFrameMs.Text = "0.0";
                _kpiEngine.Text = Loc.T("engine_game_pause");
                _kpiEngine.Foreground = WpfTheme.BrWarning;
            }
            else
            {
                _txtFpsBadge.Text = string.Format("{0} FPS | {1:0.0} ms", _host.MeasuredFps, _host.LastFrameMs);
                _txtFpsBadge.Foreground = WpfTheme.BrCyan;
                _kpiFps.Text = _host.MeasuredFps.ToString();
                _kpiFrameMs.Text = string.Format("{0:0.0}", _host.LastFrameMs);
                if (_host.IsIdleThrottled)
                {
                    _kpiEngine.Text = Loc.T("engine_idle");
                    _kpiEngine.Foreground = WpfTheme.BrTextSecondary;
                }
                else
                {
                    _kpiEngine.Text = Loc.T("engine_active");
                    _kpiEngine.Foreground = WpfTheme.BrSuccess;
                }
            }
            _kpiCells.Text = _host.ActiveCellCount.ToString();
            _badgeIdle.Visibility = (_host.IsIdleThrottled && !_host.IsPausedByGame) ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;

            if (_taskbar.IsTapConnected)
            {
                _txtTapBadge.Text = "XAML TAP";
                _txtTapBadge.Foreground = WpfTheme.BrSuccess;
                _badgeTap.Background = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(40, 0x4A, 0xDE, 0x80));
                _tapStatusDot.Fill = WpfTheme.BrSuccess;
                _lblTapStatusMain.Text = Loc.F("tb_tap_active", _taskbar.TrackedFills, _taskbar.TrackedStrokes);
            }
            else if (!_taskbar.HasTapDll)
            {
                _txtTapBadge.Text = "NO DLL";
                _txtTapBadge.Foreground = WpfTheme.BrWarning;
                _badgeTap.Background = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(40, 0xF5, 0xC4, 0x51));
                _tapStatusDot.Fill = WpfTheme.BrWarning;
                _lblTapStatusMain.Text = Loc.T("tb_tap_no_dll");
            }
            else
            {
                _txtTapBadge.Text = "FALLBACK";
                _txtTapBadge.Foreground = WpfTheme.BrWarning;
                _badgeTap.Background = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(40, 0xF5, 0xC4, 0x51));
                _tapStatusDot.Fill = WpfTheme.BrWarning;
                _lblTapStatusMain.Text = Loc.F("tb_tap_hr", _taskbar.LastTapHr);
            }

            int stIdx = Math.Max(0, Math.Min(5, (int)_taskbar.CurrentState));
            int syIdx = Math.Max(0, Math.Min(5, (int)_taskbar.CurrentStyle));
            _lblTapLiveState.Text = Loc.F("tb_live_state", Loc.T(STATE_KEYS[stIdx]).Split('(')[0].Trim(), Loc.T(STYLE_KEYS[syIdx]).Split('(')[0].Trim());
        }

        protected override void OnClosed(EventArgs e)
        {
            try { _statusTimer.Stop(); } catch { }
            try { _irisView.StopTimers(); } catch { }
            base.OnClosed(e);
        }
    }

    private sealed class VectorEyeWidget : WpfC.Border
    {
        private readonly bool _interactive;
        private readonly Action<int> _onZoneClick;
        private readonly WpfS.Path _eyelidBg;
        private readonly WpfS.Path _scleraShape;
        private readonly WpfS.Ellipse _irisShape;
        private readonly WpfS.Ellipse _pupilShape;
        private readonly WpfS.Ellipse _glintShape;
        private readonly WpfS.Path _lashesPath;
        private readonly WpfC.Canvas _canvas;

        private int _selectedZone = -1;
        private bool _catMode = false;
        private double _gazeX = 0.0, _gazeY = 0.0;

        public VectorEyeWidget(bool interactive, Action<int> onZoneClick)
        {
            _interactive = interactive;
            _onZoneClick = onZoneClick;
            Background = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0x0B, 0x0D, 0x12));
            BorderBrush = WpfTheme.BrBorderSubtle;
            BorderThickness = new Wpf.Thickness(1);
            CornerRadius = new Wpf.CornerRadius(9);
            ClipToBounds = true;

            _canvas = new WpfC.Canvas();
            _canvas.Width = 280;
            _canvas.Height = 140;

            _eyelidBg = new WpfS.Path();
            _eyelidBg.Data = WpfM.Geometry.Parse("M 10,70 Q 140,-10 270,70 Q 140,150 10,70 Z");
            _eyelidBg.StrokeThickness = 2.0;
            if (_interactive) _eyelidBg.Cursor = WpfInput.Cursors.Hand;
            _eyelidBg.MouseLeftButtonDown += delegate(object s, WpfInput.MouseButtonEventArgs e)
            { if (_interactive && _onZoneClick != null) { _onZoneClick(3); e.Handled = true; } };
            _canvas.Children.Add(_eyelidBg);

            _scleraShape = new WpfS.Path();
            _scleraShape.Data = WpfM.Geometry.Parse("M 26,70 Q 140,6 254,70 Q 140,134 26,70 Z");
            _scleraShape.StrokeThickness = 1.6;
            if (_interactive) _scleraShape.Cursor = WpfInput.Cursors.Hand;
            _scleraShape.MouseLeftButtonDown += delegate(object s, WpfInput.MouseButtonEventArgs e)
            { if (_interactive && _onZoneClick != null) { _onZoneClick(2); e.Handled = true; } };
            _canvas.Children.Add(_scleraShape);

            _irisShape = new WpfS.Ellipse();
            _irisShape.Width = 76; _irisShape.Height = 76;
            _irisShape.StrokeThickness = 2.0;
            if (_interactive) _irisShape.Cursor = WpfInput.Cursors.Hand;
            _irisShape.MouseLeftButtonDown += delegate(object s, WpfInput.MouseButtonEventArgs e)
            { if (_interactive && _onZoneClick != null) { _onZoneClick(1); e.Handled = true; } };
            _canvas.Children.Add(_irisShape);

            _pupilShape = new WpfS.Ellipse();
            _pupilShape.Width = 34; _pupilShape.Height = 34;
            _pupilShape.StrokeThickness = 1.6;
            if (_interactive) _pupilShape.Cursor = WpfInput.Cursors.Hand;
            _pupilShape.MouseLeftButtonDown += delegate(object s, WpfInput.MouseButtonEventArgs e)
            { if (_interactive && _onZoneClick != null) { _onZoneClick(0); e.Handled = true; } };
            _canvas.Children.Add(_pupilShape);

            _glintShape = new WpfS.Ellipse();
            _glintShape.Width = 10; _glintShape.Height = 10;
            _glintShape.Fill = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(225, 255, 255, 255));
            _glintShape.IsHitTestVisible = false;
            _canvas.Children.Add(_glintShape);

            _lashesPath = new WpfS.Path();
            _lashesPath.Data = WpfM.Geometry.Parse(
                "M 52,44 L 38,24 M 84,26 L 76,6 M 118,16 L 116,0 M 156,16 L 160,0 M 196,26 L 208,6 M 228,44 L 246,24");
            _lashesPath.StrokeThickness = 2.2;
            _lashesPath.StrokeStartLineCap = WpfM.PenLineCap.Round;
            _lashesPath.StrokeEndLineCap = WpfM.PenLineCap.Round;
            _lashesPath.IsHitTestVisible = false;
            _canvas.Children.Add(_lashesPath);

            WpfC.Viewbox vb = new WpfC.Viewbox();
            vb.Stretch = WpfM.Stretch.Uniform;
            vb.Margin = new Wpf.Thickness(6);
            vb.Child = _canvas;
            Child = vb;

            PositionGaze();
        }

        public void SetSelectedZone(int z)
        {
            _selectedZone = z;
            _eyelidBg.Stroke = (z == 3) ? WpfTheme.BrCyan : WpfTheme.BrBorderSubtle;
            _scleraShape.Stroke = (z == 2) ? WpfTheme.BrCyan : WpfTheme.FreezeBrush(WpfM.Color.FromArgb(90, 0, 0, 0));
            _irisShape.Stroke = (z == 1) ? WpfTheme.BrCyan : WpfTheme.FreezeBrush(WpfM.Color.FromArgb(120, 0, 0, 0));
            _pupilShape.Stroke = (z == 0) ? WpfTheme.BrCyan : WpfTheme.BrTransparent;
        }

        public void SetGaze(double nx, double ny)
        {
            _gazeX = nx;
            _gazeY = ny;
            PositionGaze();
        }

        private void PositionGaze()
        {
            double ox = _gazeX * 16.0;
            double oy = _gazeY * 7.0;
            double icx = 140.0 + ox;
            double icy = 70.0 + oy;
            WpfC.Canvas.SetLeft(_irisShape, icx - _irisShape.Width * 0.5);
            WpfC.Canvas.SetTop(_irisShape, icy - _irisShape.Height * 0.5);

            double pw = _catMode ? 14.0 : 34.0;
            double ph = _catMode ? 52.0 : 34.0;
            _pupilShape.Width = pw;
            _pupilShape.Height = ph;
            WpfC.Canvas.SetLeft(_pupilShape, icx - pw * 0.5);
            WpfC.Canvas.SetTop(_pupilShape, icy - ph * 0.5);

            WpfC.Canvas.SetLeft(_glintShape, icx - 14.0);
            WpfC.Canvas.SetTop(_glintShape, icy - 16.0);
        }

        public void UpdateEye(Gdi.Color pupil, Gdi.Color iris, Gdi.Color sclera, Gdi.Color eyelid,
            bool catMode, bool lashesOn, int lashVariant)
        {
            _catMode = catMode;
            _eyelidBg.Fill = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(115, eyelid.R, eyelid.G, eyelid.B));
            _scleraShape.Fill = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(sclera));
            _irisShape.Fill = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(iris));
            _pupilShape.Fill = WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(pupil));
            _lashesPath.Visibility = lashesOn ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
            _lashesPath.Stroke = (lashVariant == 4)
                ? WpfTheme.FreezeBrush(WpfTheme.ToWpfColor(pupil))
                : WpfTheme.FreezeBrush(WpfM.Color.FromArgb(220, eyelid.R, eyelid.G, eyelid.B));
            _lashesPath.StrokeThickness = (lashVariant == 2) ? 3.2 : (lashVariant == 1 ? 1.5 : 2.2);
            PositionGaze();
            if (_interactive && _selectedZone >= 0) SetSelectedZone(_selectedZone);
        }
    }
}
