using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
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
using GdiImg = System.Drawing.Imaging;
using WinForms = System.Windows.Forms;

public static partial class Program
{
    private sealed class WpfIrisScannerView : WpfC.UserControl
    {
        private readonly AppSettings _settings;
        private readonly WallpaperHostForm _host;
        private readonly Action _onApplied;

        private readonly WpfIrisCanvas _canvas;
        private readonly WpfIrisLivePreview _preview;
        private readonly WpfTheme.SegmentedControl _segPreviewMode;
        private readonly WpfTheme.FluentToggle _tgActiveScan;
        private readonly WpfTheme.FluentToggle _tgAutoClean;
        private readonly WpfTheme.FluentToggle _tgTrueColor;
        private readonly WpfTheme.FluentToggle _tgCatPupil;
        private readonly WpfTheme.FluentToggle _tgDarkPupil;
        private readonly WpfTheme.FluentToggle _tgSyncPupil;
        private readonly WpfC.Slider _slVivid;
        private readonly WpfC.TextBlock _lblVivid;
        private readonly WpfC.Border _statusBanner;
        private readonly WpfC.TextBlock _lblStatus;
        private readonly WpfC.Button _btnEraser;
        private readonly WpfC.Button _btnClearMask;
        private readonly WpfC.Button _btnApply;
        private readonly WpfC.StackPanel _historyStrip;
        private readonly WpfC.Button _btnDelHist;
        private readonly WpfC.Button _btnClearHist;

        private readonly WpfThreading.DispatcherTimer _debounceTimer;
        private readonly WpfThreading.DispatcherTimer _previewAnimTimer;
        private long _lastGeoChangeTicks = 0;
        private bool _scanPending = false;
        private bool _updatingUi = false;

        private Gdi.Bitmap _currentBmp = null;
        private CustomIrisData _scannedData = null;
        private string _currentSourcePath = "";
        private string _activeHistoryId = "";
        private int _rot90Steps = 0;
        private List<IrisPhotoHistory.HistoryEntry> _historyEntries = new List<IrisPhotoHistory.HistoryEntry>();

        public WpfIrisScannerView(AppSettings settings, WallpaperHostForm host, Action onApplied)
        {
            _settings = settings;
            _host = host;
            _onApplied = onApplied;

            WpfM.SolidColorBrush accent = WpfTheme.GetSafeAccentBrush(_settings.PupilColor);

            WpfC.Grid root = new WpfC.Grid();
            root.RowDefinitions.Add(new WpfC.RowDefinition { Height = new Wpf.GridLength(1, Wpf.GridUnitType.Star) });
            root.RowDefinitions.Add(new WpfC.RowDefinition { Height = Wpf.GridLength.Auto });

            WpfC.Grid mainSplit = new WpfC.Grid();
            mainSplit.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1, Wpf.GridUnitType.Star) });
            mainSplit.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(12) });
            mainSplit.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(332) });

            WpfC.Grid leftCol = new WpfC.Grid();
            leftCol.RowDefinitions.Add(new WpfC.RowDefinition { Height = Wpf.GridLength.Auto });
            leftCol.RowDefinitions.Add(new WpfC.RowDefinition { Height = new Wpf.GridLength(1, Wpf.GridUnitType.Star) });
            leftCol.RowDefinitions.Add(new WpfC.RowDefinition { Height = Wpf.GridLength.Auto });

            WpfC.WrapPanel toolbar = new WpfC.WrapPanel();
            toolbar.Margin = new Wpf.Thickness(0, 0, 0, 8);

            WpfC.Button btnLoad = WpfTheme.MakeButton(Loc.T("iris_btn_load"), WpfTheme.BtnVariant.Normal, accent);
            btnLoad.Margin = new Wpf.Thickness(0, 0, 6, 4);
            btnLoad.Click += delegate { OpenImageFileDialog(); };
            toolbar.Children.Add(btnLoad);

            WpfC.Button btnRotate = WpfTheme.MakeButton(Loc.T("iris_btn_rotate"), WpfTheme.BtnVariant.Normal, accent);
            btnRotate.Margin = new Wpf.Thickness(0, 0, 6, 4);
            btnRotate.Click += delegate { RotateCurrentImage90(); };
            toolbar.Children.Add(btnRotate);

            WpfC.Button btnAuto = WpfTheme.MakeButton(Loc.T("iris_btn_auto"), WpfTheme.BtnVariant.Normal, accent);
            btnAuto.Margin = new Wpf.Thickness(0, 0, 6, 4);
            btnAuto.Click += delegate { RunAutoDetect(true); };
            toolbar.Children.Add(btnAuto);

            WpfC.Button btnReset = WpfTheme.MakeButton(Loc.T("iris_btn_reset"), WpfTheme.BtnVariant.Normal, accent);
            btnReset.Margin = new Wpf.Thickness(0, 0, 6, 4);
            btnReset.Click += delegate { ResetCirclesDefault(); };
            toolbar.Children.Add(btnReset);

            _btnEraser = WpfTheme.MakeButton(Loc.T("iris_btn_eraser"), WpfTheme.BtnVariant.Normal, accent);
            _btnEraser.Margin = new Wpf.Thickness(0, 0, 6, 4);
            _btnEraser.ToolTip = Loc.T("iris_tip_eraser");
            _btnEraser.Click += delegate { ToggleEraserMode(); };
            toolbar.Children.Add(_btnEraser);

            _btnClearMask = WpfTheme.MakeButton(Loc.T("iris_btn_clear_mask"), WpfTheme.BtnVariant.Ghost, accent);
            _btnClearMask.Margin = new Wpf.Thickness(0, 0, 0, 4);
            _btnClearMask.Click += delegate
            {
                _canvas.ClearGlareMask();
                ScheduleRescan();
            };
            toolbar.Children.Add(_btnClearMask);

            WpfC.Grid.SetRow(toolbar, 0);
            leftCol.Children.Add(toolbar);

            _canvas = new WpfIrisCanvas();
            _canvas.EmptyCanvasClicked += delegate { OpenImageFileDialog(); };
            _canvas.FileDropped += OnCanvasFileDropped;
            _canvas.GeometryChanged += delegate { ScheduleRescan(); };
            WpfC.Grid.SetRow(_canvas, 1);
            leftCol.Children.Add(_canvas);

            WpfC.TextBlock hint = WpfTheme.MakeSubLabel(Loc.T("iris_canvas_hint"));
            hint.Margin = new Wpf.Thickness(2, 6, 2, 0);
            hint.FontSize = 11.0;
            hint.TextTrimming = Wpf.TextTrimming.CharacterEllipsis;
            WpfC.Grid.SetRow(hint, 2);
            leftCol.Children.Add(hint);

            WpfC.Border leftCard = WpfTheme.MakeCard(leftCol, new Wpf.Thickness(12));
            WpfC.Grid.SetColumn(leftCard, 0);
            mainSplit.Children.Add(leftCard);

            WpfC.StackPanel rightStack = new WpfC.StackPanel();

            _tgActiveScan = new WpfTheme.FluentToggle(Loc.T("iris_tg_active"), _settings.UseCustomIris, accent);
            _tgActiveScan.Margin = new Wpf.Thickness(0, 0, 0, 10);
            _tgActiveScan.CheckedChanged += delegate
            {
                if (_updatingUi) return;
                if (_tgActiveScan.IsChecked)
                {
                    MonitorEyeSurface.EnsureCustomIrisLoaded();
                    if (MonitorEyeSurface.ActiveCustomIris == null && _scannedData == null)
                    {
                        _tgActiveScan.SetCheckedSilently(false);
                        SetStatus(Loc.T("iris_status_need_photo"), false);
                        return;
                    }
                    if (MonitorEyeSurface.ActiveCustomIris == null && _scannedData != null)
                    {
                        _scannedData.SaveToDisk();
                        MonitorEyeSurface.ActiveCustomIris = _scannedData;
                    }
                }
                _settings.UseCustomIris = _tgActiveScan.IsChecked;
                _settings.Save();
                if (_onApplied != null) _onApplied();
            };
            rightStack.Children.Add(_tgActiveScan);

            _segPreviewMode = new WpfTheme.SegmentedControl(
                new string[] { Loc.T("iris_seg_live_eye"), Loc.T("iris_seg_disc_360") }, 0, accent,
                delegate(int idx) { _preview.PreviewMode = idx; });
            _segPreviewMode.Margin = new Wpf.Thickness(0, 0, 0, 8);
            rightStack.Children.Add(_segPreviewMode);

            _preview = new WpfIrisLivePreview(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor);
            WpfC.Border previewFrame = new WpfC.Border();
            previewFrame.CornerRadius = new Wpf.CornerRadius(8);
            previewFrame.BorderBrush = WpfTheme.BrBorderSubtle;
            previewFrame.BorderThickness = new Wpf.Thickness(1);
            previewFrame.ClipToBounds = true;
            previewFrame.HorizontalAlignment = Wpf.HorizontalAlignment.Center;
            previewFrame.Margin = new Wpf.Thickness(0, 0, 0, 10);
            previewFrame.Child = _preview;
            rightStack.Children.Add(previewFrame);

            _tgAutoClean = new WpfTheme.FluentToggle(Loc.T("iris_tg_autoclean"), true, accent);
            _tgAutoClean.CheckedChanged += delegate { ScheduleRescan(); };
            rightStack.Children.Add(_tgAutoClean);

            _tgTrueColor = new WpfTheme.FluentToggle(Loc.T("iris_tg_truecolor"), _settings.CustomIrisTrueColor, accent);
            _tgTrueColor.CheckedChanged += delegate
            {
                _preview.UpdatePreviewConfig(_scannedData, _tgTrueColor.IsChecked, _tgCatPupil.IsChecked, _tgDarkPupil.IsChecked,
                    _settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor);
            };
            rightStack.Children.Add(_tgTrueColor);

            _tgCatPupil = new WpfTheme.FluentToggle(Loc.T("iris_tg_cat"), _settings.CatPupilMode, accent);
            _tgCatPupil.CheckedChanged += delegate
            {
                _canvas.CatPupil = _tgCatPupil.IsChecked;
                ScheduleRescan();
            };
            rightStack.Children.Add(_tgCatPupil);

            _tgDarkPupil = new WpfTheme.FluentToggle(Loc.T("iris_tg_dark_pupil"), _settings.CustomIrisDarkPupil, accent);
            _tgDarkPupil.CheckedChanged += delegate
            {
                _preview.UpdatePreviewConfig(_scannedData, _tgTrueColor.IsChecked, _tgCatPupil.IsChecked, _tgDarkPupil.IsChecked,
                    _settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor);
            };
            rightStack.Children.Add(_tgDarkPupil);

            _tgSyncPupil = new WpfTheme.FluentToggle(Loc.T("iris_tg_sync_pupil"), false, accent);
            rightStack.Children.Add(_tgSyncPupil);

            WpfC.DockPanel vivHeader = new WpfC.DockPanel();
            vivHeader.Margin = new Wpf.Thickness(0, 8, 0, 2);
            WpfC.TextBlock vivTitle = WpfTheme.MakeSubLabel(Loc.T("iris_lbl_vivid"));
            _lblVivid = WpfTheme.MakeSubLabel("68%");
            _lblVivid.Foreground = WpfTheme.BrTextPrimary;
            _lblVivid.FontFamily = WpfTheme.MonoFont;
            WpfC.DockPanel.SetDock(_lblVivid, WpfC.Dock.Right);
            vivHeader.Children.Add(_lblVivid);
            vivHeader.Children.Add(vivTitle);
            rightStack.Children.Add(vivHeader);

            _slVivid = WpfTheme.MakeFluentSlider(0, 100, 68, accent);
            _slVivid.ValueChanged += delegate
            {
                int v = (int)Math.Round(_slVivid.Value);
                if (_lblVivid != null) _lblVivid.Text = v + "%";
                ScheduleRescan();
            };
            rightStack.Children.Add(_slVivid);

            _lblStatus = new WpfC.TextBlock();
            _lblStatus.Text = Loc.T("iris_status_initial");
            _lblStatus.FontFamily = WpfTheme.UiFont;
            _lblStatus.FontSize = 11.4;
            _lblStatus.Foreground = WpfTheme.BrTextSecondary;
            _lblStatus.TextWrapping = Wpf.TextWrapping.Wrap;

            _statusBanner = new WpfC.Border();
            _statusBanner.Background = WpfTheme.BrBgInput;
            _statusBanner.BorderBrush = WpfTheme.BrBorderSubtle;
            _statusBanner.BorderThickness = new Wpf.Thickness(1);
            _statusBanner.CornerRadius = new Wpf.CornerRadius(7);
            _statusBanner.Padding = new Wpf.Thickness(10, 7, 10, 7);
            _statusBanner.Margin = new Wpf.Thickness(0, 8, 0, 10);
            _statusBanner.Child = _lblStatus;
            rightStack.Children.Add(_statusBanner);

            _btnApply = WpfTheme.MakeButton(Loc.T("iris_btn_apply"), WpfTheme.BtnVariant.Primary, accent);
            _btnApply.Height = 36;
            _btnApply.IsEnabled = false;
            _btnApply.Click += delegate { ApplyScanToWallpaper(); };
            rightStack.Children.Add(_btnApply);

            WpfC.Border rightCard = WpfTheme.MakeCard(WpfTheme.MakeScrollViewer(rightStack), new Wpf.Thickness(12));
            WpfC.Grid.SetColumn(rightCard, 2);
            mainSplit.Children.Add(rightCard);

            WpfC.Grid.SetRow(mainSplit, 0);
            root.Children.Add(mainSplit);

            WpfC.Grid histGrid = new WpfC.Grid();
            histGrid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = Wpf.GridLength.Auto });
            histGrid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = new Wpf.GridLength(1, Wpf.GridUnitType.Star) });
            histGrid.ColumnDefinitions.Add(new WpfC.ColumnDefinition { Width = Wpf.GridLength.Auto });

            WpfC.StackPanel histLabel = new WpfC.StackPanel();
            histLabel.VerticalAlignment = Wpf.VerticalAlignment.Center;
            histLabel.Margin = new Wpf.Thickness(0, 0, 12, 0);
            histLabel.Children.Add(WpfTheme.MakeSectionTitle(Loc.T("iris_hist_title")));
            WpfC.TextBlock histSub = WpfTheme.MakeSubLabel(Loc.T("iris_hist_sub"));
            histSub.FontSize = 10.8;
            histLabel.Children.Add(histSub);
            WpfC.Grid.SetColumn(histLabel, 0);
            histGrid.Children.Add(histLabel);

            _historyStrip = new WpfC.StackPanel();
            _historyStrip.Orientation = WpfC.Orientation.Horizontal;
            _historyStrip.VerticalAlignment = Wpf.VerticalAlignment.Center;

            WpfC.ScrollViewer histScroll = new WpfC.ScrollViewer();
            histScroll.HorizontalScrollBarVisibility = WpfC.ScrollBarVisibility.Auto;
            histScroll.VerticalScrollBarVisibility = WpfC.ScrollBarVisibility.Disabled;
            histScroll.Content = _historyStrip;
            histScroll.Resources.Add(typeof(WpfP.ScrollBar), WpfTheme.MakeDarkScrollBarStyle());
            WpfC.Grid.SetColumn(histScroll, 1);
            histGrid.Children.Add(histScroll);

            WpfC.StackPanel histBtns = new WpfC.StackPanel();
            histBtns.Orientation = WpfC.Orientation.Vertical;
            histBtns.VerticalAlignment = Wpf.VerticalAlignment.Center;
            histBtns.Margin = new Wpf.Thickness(12, 0, 0, 0);

            _btnDelHist = WpfTheme.MakeButton(Loc.T("iris_btn_del_hist"), WpfTheme.BtnVariant.Normal, accent);
            _btnDelHist.Padding = new Wpf.Thickness(10, 4, 10, 4);
            _btnDelHist.FontSize = 11.2;
            _btnDelHist.Margin = new Wpf.Thickness(0, 0, 0, 4);
            _btnDelHist.Click += delegate { DeleteActiveHistoryEntry(); };

            _btnClearHist = WpfTheme.MakeButton(Loc.T("iris_btn_clear_hist"), WpfTheme.BtnVariant.Ghost, accent);
            _btnClearHist.Padding = new Wpf.Thickness(10, 4, 10, 4);
            _btnClearHist.FontSize = 11.2;
            _btnClearHist.Click += delegate { ClearAllHistory(); };

            histBtns.Children.Add(_btnDelHist);
            histBtns.Children.Add(_btnClearHist);
            WpfC.Grid.SetColumn(histBtns, 2);
            histGrid.Children.Add(histBtns);

            WpfC.Border histCard = WpfTheme.MakeCard(histGrid, new Wpf.Thickness(12, 8, 12, 8));
            histCard.Margin = new Wpf.Thickness(0, 12, 0, 0);
            histCard.MinHeight = 76;
            WpfC.Grid.SetRow(histCard, 1);
            root.Children.Add(histCard);

            Content = root;

            _debounceTimer = new WpfThreading.DispatcherTimer();
            _debounceTimer.Interval = TimeSpan.FromMilliseconds(35);
            _debounceTimer.Tick += OnDebounceTick;

            _previewAnimTimer = new WpfThreading.DispatcherTimer();
            _previewAnimTimer.Interval = TimeSpan.FromMilliseconds(28);
            _previewAnimTimer.Tick += delegate { _preview.StepAnimation(); };
            _previewAnimTimer.Start();

            ReloadHistoryUi();
        }

        public void RefreshAccentAndColors()
        {
            WpfM.SolidColorBrush accent = WpfTheme.GetSafeAccentBrush(_settings.PupilColor);
            _updatingUi = true;
            try
            {
                _tgActiveScan.SetAccent(accent);
                _tgActiveScan.SetCheckedSilently(_settings.UseCustomIris && MonitorEyeSurface.HasCustomIrisAvailable);
                _tgAutoClean.SetAccent(accent);
                _tgTrueColor.SetAccent(accent);
                _tgTrueColor.SetCheckedSilently(_settings.CustomIrisTrueColor);
                _tgCatPupil.SetAccent(accent);
                _tgCatPupil.SetCheckedSilently(_settings.CatPupilMode);
                _tgDarkPupil.SetAccent(accent);
                _tgDarkPupil.SetCheckedSilently(_settings.CustomIrisDarkPupil);
                _tgSyncPupil.SetAccent(accent);
                _segPreviewMode.SetAccent(accent);
                _slVivid.Foreground = accent;
            }
            finally { _updatingUi = false; }

            _canvas.CatPupil = _settings.CatPupilMode;
            _preview.UpdatePreviewConfig(
                _scannedData ?? MonitorEyeSurface.ActiveCustomIris,
                _tgTrueColor.IsChecked, _tgCatPupil.IsChecked, _tgDarkPupil.IsChecked,
                _settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor);
        }

        public void StopTimers()
        {
            try { _debounceTimer.Stop(); } catch { }
            try { _previewAnimTimer.Stop(); } catch { }
            try { if (_currentBmp != null) { _currentBmp.Dispose(); _currentBmp = null; } } catch { }
        }

        private void SetStatus(string text, bool isSuccess)
        {
            _lblStatus.Text = text;
            if (isSuccess)
            {
                _lblStatus.Foreground = WpfTheme.BrSuccess;
                _statusBanner.Background = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(30, 0x4A, 0xDE, 0x80));
                _statusBanner.BorderBrush = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(95, 0x4A, 0xDE, 0x80));
            }
            else
            {
                _lblStatus.Foreground = WpfTheme.BrWarning;
                _statusBanner.Background = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(30, 0xF5, 0xC4, 0x51));
                _statusBanner.BorderBrush = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(95, 0xF5, 0xC4, 0x51));
            }
        }

        private void ToggleEraserMode()
        {
            bool next = !_canvas.EraserMode;
            _canvas.EraserMode = next;
            if (next)
            {
                _btnEraser.Foreground = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0xFF, 0xB8, 0xC0));
                string tpl =
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                    "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                    "<Border Background='#5E232E' BorderBrush='#E04B5A' BorderThickness='1' CornerRadius='7' Padding='{TemplateBinding Padding}'>" +
                    "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>";
                try { _btnEraser.Template = (WpfC.ControlTemplate)WpfMarkup.XamlReader.Parse(tpl); } catch { }
                SetStatus(Loc.T("iris_status_eraser_on"), true);
            }
            else
            {
                WpfC.Button fresh = WpfTheme.MakeButton(Loc.T("iris_btn_eraser"), WpfTheme.BtnVariant.Normal, WpfTheme.GetSafeAccentBrush(_settings.PupilColor));
                _btnEraser.Template = fresh.Template;
                _btnEraser.Foreground = fresh.Foreground;
            }
        }

        private void OpenImageFileDialog()
        {
            Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
            ofd.Title = Loc.T("iris_ofd_title");
            ofd.Filter = Loc.T("iris_ofd_filter");
            Wpf.Window owner = Wpf.Window.GetWindow(this);
            bool? ok = owner != null ? ofd.ShowDialog(owner) : ofd.ShowDialog();
            if (ok == true && !string.IsNullOrEmpty(ofd.FileName))
            {
                LoadPhotoFromPath(ofd.FileName, null);
            }
        }

        private void OnCanvasFileDropped(string path)
        {
            if (!string.IsNullOrEmpty(path))
                LoadPhotoFromPath(path, null);
        }

        private static bool IsValidGeo(IrisPhotoHistory.HistoryEntry e, int w, int h)
        {
            if (e == null || !e.HasSavedGeo) return false;
            if (float.IsNaN(e.IrisCx) || float.IsInfinity(e.IrisCx) ||
                float.IsNaN(e.IrisCy) || float.IsInfinity(e.IrisCy) ||
                float.IsNaN(e.IrisR) || float.IsInfinity(e.IrisR) ||
                float.IsNaN(e.PupilCx) || float.IsInfinity(e.PupilCx) ||
                float.IsNaN(e.PupilCy) || float.IsInfinity(e.PupilCy) ||
                float.IsNaN(e.PupilR) || float.IsInfinity(e.PupilR))
                return false;
            if (e.IrisR < 8f || e.PupilR < 3f || e.IrisR <= e.PupilR * 1.15f) return false;
            if (e.IrisCx < -w * 0.25f || e.IrisCx > w * 1.25f || e.IrisCy < -h * 0.25f || e.IrisCy > h * 1.25f) return false;
            return true;
        }

        private void LoadPhotoFromPath(string path, IrisPhotoHistory.HistoryEntry histEntry)
        {
            try
            {
                Gdi.Bitmap loaded = IrisScannerProcessor.LoadBitmapUnlocked(path);
                if (loaded == null)
                {
                    SetStatus(Loc.T("iris_status_load_fail"), false);
                    return;
                }

                if (_currentBmp != null) _currentBmp.Dispose();
                _currentBmp = loaded;
                _currentSourcePath = histEntry != null ? "" : path;
                _rot90Steps = 0;

                if (histEntry != null)
                {
                    int targetRot = ((histEntry.Rot90Steps % 4) + 4) % 4;
                    if (targetRot == 1) _currentBmp.RotateFlip(Gdi.RotateFlipType.Rotate90FlipNone);
                    else if (targetRot == 2) _currentBmp.RotateFlip(Gdi.RotateFlipType.Rotate180FlipNone);
                    else if (targetRot == 3) _currentBmp.RotateFlip(Gdi.RotateFlipType.Rotate270FlipNone);
                    _rot90Steps = targetRot;
                    _activeHistoryId = histEntry.Id;
                }

                _canvas.SetImage(_currentBmp, true);

                if (histEntry != null && IsValidGeo(histEntry, _currentBmp.Width, _currentBmp.Height))
                {
                    _canvas.ApplyImageGeometry(
                        histEntry.IrisCx, histEntry.IrisCy, histEntry.IrisR,
                        histEntry.PupilCx, histEntry.PupilCy, histEntry.PupilR);
                    SetStatus(Loc.T("iris_status_loaded_hist"), true);
                    ExecuteScanNow();
                }
                else
                {
                    RunAutoDetect(true);
                    if (histEntry == null)
                    {
                        float icx, icy, ir, pcx, pcy, pr;
                        _canvas.GetImageGeometry(out icx, out icy, out ir, out pcx, out pcy, out pr);
                        IrisPhotoHistory.HistoryEntry saved = IrisPhotoHistory.AddOrUpdate(
                            path, loaded, 0, true, icx, icy, ir, pcx, pcy, pr);
                        if (saved != null) _activeHistoryId = saved.Id;
                    }
                }

                _btnApply.IsEnabled = (_scannedData != null);
                ReloadHistoryUi();
            }
            catch (Exception ex)
            {
                SetStatus(Loc.F("iris_status_load_err", ex.Message), false);
            }
        }

        private void RotateCurrentImage90()
        {
            if (_currentBmp == null) return;
            _currentBmp.RotateFlip(Gdi.RotateFlipType.Rotate90FlipNone);
            _rot90Steps = (_rot90Steps + 1) % 4;
            _canvas.ClearGlareMask();
            _canvas.SetImage(_currentBmp, true);
            RunAutoDetect(true);
        }

        private void ResetCirclesDefault()
        {
            if (_currentBmp == null) return;
            float icx = _currentBmp.Width * 0.5f;
            float icy = _currentBmp.Height * 0.5f;
            float ir = Math.Min(_currentBmp.Width, _currentBmp.Height) * 0.34f;
            float pr = ir * 0.34f;
            _canvas.ApplyImageGeometry(icx, icy, ir, icx, icy, pr);
            SetStatus(Loc.T("iris_status_reset"), true);
            ExecuteScanNow();
        }

        private void RunAutoDetect(bool runScanAfter)
        {
            if (_currentBmp == null) return;
            float icx, icy, ir, pcx, pcy, pr;
            bool ok = IrisScannerProcessor.AutoDetectEyeCircles(_currentBmp, out icx, out icy, out ir, out pcx, out pcy, out pr);
            if (ok)
            {
                _canvas.ApplyImageGeometry(icx, icy, ir, pcx, pcy, pr);
                SetStatus(Loc.T("iris_status_auto_ok"), true);
            }
            else
            {
                _canvas.ApplyImageGeometry(
                    _currentBmp.Width * 0.5f, _currentBmp.Height * 0.5f,
                    Math.Min(_currentBmp.Width, _currentBmp.Height) * 0.34f,
                    _currentBmp.Width * 0.5f, _currentBmp.Height * 0.5f,
                    Math.Min(_currentBmp.Width, _currentBmp.Height) * 0.34f * 0.34f);
                SetStatus(Loc.T("iris_status_auto_unsure"), false);
            }
            if (runScanAfter) ExecuteScanNow();
        }

        private void ScheduleRescan()
        {
            if (_currentBmp == null) return;
            _lastGeoChangeTicks = Stopwatch.GetTimestamp();
            _scanPending = true;
            if (!_debounceTimer.IsEnabled) _debounceTimer.Start();
        }

        private void OnDebounceTick(object sender, EventArgs e)
        {
            if (!_scanPending)
            {
                _debounceTimer.Stop();
                return;
            }
            double elapsedMs = (Stopwatch.GetTimestamp() - _lastGeoChangeTicks) * 1000.0 / Stopwatch.Frequency;
            if (elapsedMs >= 140.0)
            {
                _scanPending = false;
                _debounceTimer.Stop();
                ExecuteScanNow();
            }
        }

        private void ExecuteScanNow()
        {
            if (_currentBmp == null) return;
            float icx, icy, ir, pcx, pcy, pr;
            _canvas.GetImageGeometry(out icx, out icy, out ir, out pcx, out pcy, out pr);
            byte[] mask; int mw, mh;
            _canvas.GetGlareMask(out mask, out mw, out mh);
            float vivid = (float)(_slVivid.Value / 100.0);

            CustomIrisData data = IrisScannerProcessor.ScanBitmapToCustomIris(
                _currentBmp, icx, icy, ir, pcx, pcy, pr,
                _tgCatPupil.IsChecked, _tgAutoClean.IsChecked, vivid,
                mask, mw, mh);

            _scannedData = data;
            _btnApply.IsEnabled = (data != null);
            _preview.UpdatePreviewConfig(
                data, _tgTrueColor.IsChecked, _tgCatPupil.IsChecked, _tgDarkPupil.IsChecked,
                _settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor);
        }

        private void ApplyScanToWallpaper()
        {
            if (_currentBmp != null && _scannedData == null) ExecuteScanNow();
            if (_scannedData == null)
            {
                SetStatus(Loc.T("iris_status_no_scan"), false);
                return;
            }

            _scannedData.SaveToDisk();
            MonitorEyeSurface.ActiveCustomIris = _scannedData;

            float icx, icy, ir, pcx, pcy, pr;
            _canvas.GetImageGeometry(out icx, out icy, out ir, out pcx, out pcy, out pr);
            if (!string.IsNullOrEmpty(_activeHistoryId))
            {
                IrisPhotoHistory.UpdateEntryGeometry(_activeHistoryId, _rot90Steps, icx, icy, ir, pcx, pcy, pr);
            }
            else if (_currentBmp != null)
            {
                IrisPhotoHistory.HistoryEntry added = IrisPhotoHistory.AddOrUpdate(
                    _currentSourcePath, _currentBmp, _rot90Steps, true, icx, icy, ir, pcx, pcy, pr);
                if (added != null) _activeHistoryId = added.Id;
            }

            _settings.UseCustomIris = true;
            _settings.CustomIrisTrueColor = _tgTrueColor.IsChecked;
            _settings.CatPupilMode = _tgCatPupil.IsChecked;
            _settings.CustomIrisDarkPupil = _tgDarkPupil.IsChecked;
            if (_tgSyncPupil.IsChecked)
            {
                _settings.PupilColor = _scannedData.DominantColor;
                _host.UpdateAppearanceLive(_settings.PupilColor, _settings.IrisColor, _settings.ScleraColor, _settings.EyelidColor, _settings.EyeBrightnessPct);
            }
            _settings.Save();
            _updatingUi = true;
            try { _tgActiveScan.SetCheckedSilently(true); }
            finally { _updatingUi = false; }

            _host.TriggerWakeAnimation();
            SetStatus(Loc.T("iris_status_applied"), true);
            ReloadHistoryUi();
            if (_onApplied != null) _onApplied();
        }

        private void ReloadHistoryUi()
        {
            _historyEntries = IrisPhotoHistory.Load();
            _historyStrip.Children.Clear();
            _btnDelHist.IsEnabled = !string.IsNullOrEmpty(_activeHistoryId) && _historyEntries.Count > 0;
            _btnClearHist.IsEnabled = _historyEntries.Count > 0;

            if (_historyEntries.Count == 0)
            {
                WpfC.TextBlock empty = WpfTheme.MakeSubLabel(Loc.T("iris_hist_empty"));
                empty.VerticalAlignment = Wpf.VerticalAlignment.Center;
                empty.Margin = new Wpf.Thickness(4, 0, 4, 0);
                _historyStrip.Children.Add(empty);
                return;
            }

            for (int i = 0; i < _historyEntries.Count; i++)
            {
                IrisPhotoHistory.HistoryEntry entry = _historyEntries[i];
                bool isActive = string.Equals(entry.Id, _activeHistoryId, StringComparison.OrdinalIgnoreCase);

                WpfC.Border tile = new WpfC.Border();
                tile.Width = 56;
                tile.Height = 56;
                tile.CornerRadius = new Wpf.CornerRadius(8);
                tile.Margin = new Wpf.Thickness(0, 0, 8, 0);
                tile.BorderThickness = new Wpf.Thickness(isActive ? 2 : 1);
                tile.BorderBrush = isActive ? WpfTheme.BrCyan : WpfTheme.BrBorderSubtle;
                tile.Background = WpfTheme.BrBgInput;
                tile.ClipToBounds = true;
                tile.Cursor = WpfInput.Cursors.Hand;
                tile.ToolTip = entry.DisplayName;

                WpfI.BitmapImage thumb = WpfTheme.LoadFrozenBitmapFromFile(IrisPhotoHistory.GetFullThumbPath(entry));
                if (thumb != null)
                {
                    WpfC.Image img = new WpfC.Image();
                    img.Source = thumb;
                    img.Stretch = WpfM.Stretch.UniformToFill;
                    tile.Child = img;
                }
                else
                {
                    WpfC.TextBlock fallback = WpfTheme.MakeSubLabel("?");
                    fallback.HorizontalAlignment = Wpf.HorizontalAlignment.Center;
                    fallback.VerticalAlignment = Wpf.VerticalAlignment.Center;
                    tile.Child = fallback;
                }

                tile.MouseLeftButtonDown += delegate(object s, WpfInput.MouseButtonEventArgs e)
                {
                    string imgPath = IrisPhotoHistory.GetFullImagePath(entry);
                    if (File.Exists(imgPath))
                    {
                        LoadPhotoFromPath(imgPath, entry);
                    }
                    e.Handled = true;
                };

                _historyStrip.Children.Add(tile);
            }
        }

        private void DeleteActiveHistoryEntry()
        {
            if (string.IsNullOrEmpty(_activeHistoryId)) return;
            IrisPhotoHistory.DeleteEntry(_activeHistoryId);
            _activeHistoryId = "";
            ReloadHistoryUi();
        }

        private void ClearAllHistory()
        {
            IrisPhotoHistory.ClearAll();
            _activeHistoryId = "";
            ReloadHistoryUi();
        }
    }

    private sealed class WpfIrisCanvas : WpfC.Border
    {
        private enum DragKind
        {
            None,
            PanImage,
            ResizeIris,
            ResizePupil,
            MovePupilCenter,
            PaintGlareMask
        }

        private readonly WpfC.Canvas _stage;
        private readonly WpfC.Image _imgView;
        private readonly WpfC.Image _maskView;
        private readonly WpfS.Path _dimPath;
        private readonly WpfS.Ellipse _irisCircle;
        private readonly WpfS.Ellipse _pupilCircle;
        private readonly WpfS.Polygon _catPoly;
        private readonly WpfS.Line _crossH;
        private readonly WpfS.Line _crossV;
        private readonly WpfS.Ellipse[] _handles = new WpfS.Ellipse[6];
        private readonly WpfC.StackPanel _emptyHint;

        private Gdi.Bitmap _bmp = null;
        private WpfI.BitmapSource _bmpSource = null;
        private byte[] _glareMask = null;
        private int _maskW = 0, _maskH = 0;
        private WpfI.WriteableBitmap _maskWb = null;
        private int[] _maskPixels = null;

        private float _viewImgCx = 0f, _viewImgCy = 0f;
        private float _zoom = 1.0f;
        private float _irisScreenR = 110f;
        private float _pupilScreenR = 38f;
        private float _pupilOffX = 0f, _pupilOffY = 0f;
        private bool _catPupil = false;
        private bool _eraserMode = false;

        private DragKind _drag = DragKind.None;
        private byte _paintVal = 1;
        private Wpf.Point _lastPt;

        public event EventHandler EmptyCanvasClicked;
        public event EventHandler GeometryChanged;
        public event Action<string> FileDropped;

        public bool CatPupil
        {
            get { return _catPupil; }
            set { if (_catPupil != value) { _catPupil = value; UpdateOverlay(); } }
        }

        public bool EraserMode
        {
            get { return _eraserMode; }
            set
            {
                _eraserMode = value;
                Cursor = _eraserMode ? WpfInput.Cursors.Cross : WpfInput.Cursors.Arrow;
            }
        }

        public WpfIrisCanvas()
        {
            Background = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0x0B, 0x0D, 0x12));
            BorderBrush = WpfTheme.BrBorderSubtle;
            BorderThickness = new Wpf.Thickness(1);
            CornerRadius = new Wpf.CornerRadius(8);
            ClipToBounds = true;
            AllowDrop = true;
            MinHeight = 320;

            WpfC.Grid grid = new WpfC.Grid();

            _stage = new WpfC.Canvas();
            _stage.ClipToBounds = true;

            _imgView = new WpfC.Image();
            _imgView.Stretch = WpfM.Stretch.Fill;
            WpfM.RenderOptions.SetBitmapScalingMode(_imgView, WpfM.BitmapScalingMode.HighQuality);
            _stage.Children.Add(_imgView);

            _maskView = new WpfC.Image();
            _maskView.Stretch = WpfM.Stretch.Fill;
            _maskView.IsHitTestVisible = false;
            _stage.Children.Add(_maskView);

            _dimPath = new WpfS.Path();
            _dimPath.Fill = WpfTheme.FreezeBrush(WpfM.Color.FromArgb(148, 0x0A, 0x0B, 0x10));
            _dimPath.IsHitTestVisible = false;
            _stage.Children.Add(_dimPath);

            WpfM.DoubleCollection dash = new WpfM.DoubleCollection(new double[] { 5, 3 });
            dash.Freeze();

            _irisCircle = new WpfS.Ellipse();
            _irisCircle.Stroke = WpfTheme.BrCyan;
            _irisCircle.StrokeThickness = 1.8;
            _irisCircle.StrokeDashArray = dash;
            _irisCircle.IsHitTestVisible = false;
            _stage.Children.Add(_irisCircle);

            _pupilCircle = new WpfS.Ellipse();
            _pupilCircle.Stroke = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0xFF, 0x5C, 0x48));
            _pupilCircle.StrokeThickness = 1.8;
            _pupilCircle.StrokeDashArray = dash;
            _pupilCircle.IsHitTestVisible = false;
            _stage.Children.Add(_pupilCircle);

            _catPoly = new WpfS.Polygon();
            _catPoly.Stroke = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0xFF, 0x5C, 0x48));
            _catPoly.StrokeThickness = 1.8;
            _catPoly.StrokeDashArray = dash;
            _catPoly.Visibility = Wpf.Visibility.Collapsed;
            _catPoly.IsHitTestVisible = false;
            _stage.Children.Add(_catPoly);

            _crossH = new WpfS.Line();
            _crossH.Stroke = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0xFF, 0x5C, 0x48));
            _crossH.StrokeThickness = 1.8;
            _crossH.IsHitTestVisible = false;
            _stage.Children.Add(_crossH);

            _crossV = new WpfS.Line();
            _crossV.Stroke = WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0xFF, 0x5C, 0x48));
            _crossV.StrokeThickness = 1.8;
            _crossV.IsHitTestVisible = false;
            _stage.Children.Add(_crossV);

            for (int i = 0; i < _handles.Length; i++)
            {
                WpfS.Ellipse hd = new WpfS.Ellipse();
                hd.Width = 9;
                hd.Height = 9;
                hd.Fill = (i < 4) ? WpfTheme.BrCyan : WpfTheme.FreezeBrush(WpfM.Color.FromRgb(0xFF, 0x5C, 0x48));
                hd.Stroke = WpfTheme.FreezeBrush(WpfTheme.BgBase);
                hd.StrokeThickness = 1.3;
                hd.IsHitTestVisible = false;
                _handles[i] = hd;
                _stage.Children.Add(hd);
            }

            grid.Children.Add(_stage);

            _emptyHint = new WpfC.StackPanel();
            _emptyHint.HorizontalAlignment = Wpf.HorizontalAlignment.Center;
            _emptyHint.VerticalAlignment = Wpf.VerticalAlignment.Center;
            _emptyHint.IsHitTestVisible = false;

            WpfC.TextBlock t1 = new WpfC.TextBlock();
            t1.Text = Loc.T("iris_empty_t1");
            t1.FontFamily = WpfTheme.UiFont;
            t1.FontSize = 14;
            t1.FontWeight = Wpf.FontWeights.SemiBold;
            t1.Foreground = WpfTheme.BrTextPrimary;
            t1.HorizontalAlignment = Wpf.HorizontalAlignment.Center;

            WpfC.TextBlock t2 = new WpfC.TextBlock();
            t2.Text = Loc.T("iris_empty_t2");
            t2.FontFamily = WpfTheme.UiFont;
            t2.FontSize = 12;
            t2.Foreground = WpfTheme.BrTextSecondary;
            t2.HorizontalAlignment = Wpf.HorizontalAlignment.Center;
            t2.Margin = new Wpf.Thickness(0, 5, 0, 0);

            _emptyHint.Children.Add(t1);
            _emptyHint.Children.Add(t2);
            grid.Children.Add(_emptyHint);

            Child = grid;

            SizeChanged += delegate { UpdateOverlay(); };
            MouseDown += OnMouseDownHandler;
            MouseMove += OnMouseMoveHandler;
            MouseUp += OnMouseUpHandler;
            MouseWheel += OnMouseWheelHandler;
            DragOver += OnDragOverHandler;
            Drop += OnDropHandler;
            UpdateOverlay();
        }

        public void SetImage(Gdi.Bitmap bmp, bool fitView)
        {
            _bmp = bmp;
            _bmpSource = WpfTheme.GdiBitmapToBitmapSource(bmp);
            _imgView.Source = _bmpSource;
            _emptyHint.Visibility = (_bmp == null) ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;

            if (_bmp != null)
            {
                InitGlareMask(_bmp.Width, _bmp.Height);
                if (fitView)
                {
                    _viewImgCx = _bmp.Width * 0.5f;
                    _viewImgCy = _bmp.Height * 0.5f;
                    double aw = Math.Max(200.0, ActualWidth);
                    double ah = Math.Max(200.0, ActualHeight);
                    _zoom = (float)Math.Min(aw / _bmp.Width, ah / _bmp.Height);
                    _irisScreenR = (float)(Math.Min(aw, ah) * 0.30);
                    _pupilScreenR = _irisScreenR * 0.34f;
                    _pupilOffX = 0f;
                    _pupilOffY = 0f;
                }
            }
            else
            {
                _glareMask = null;
                _maskWb = null;
                _maskView.Source = null;
            }
            UpdateOverlay();
        }

        private void InitGlareMask(int imgW, int imgH)
        {
            double sc = Math.Min(1.0, 260.0 / Math.Max(imgW, imgH));
            _maskW = Math.Max(16, (int)Math.Round(imgW * sc));
            _maskH = Math.Max(16, (int)Math.Round(imgH * sc));
            _glareMask = new byte[_maskW * _maskH];
            _maskPixels = new int[_maskW * _maskH];
            _maskWb = new WpfI.WriteableBitmap(_maskW, _maskH, 96, 96, WpfM.PixelFormats.Bgra32, null);
            _maskView.Source = _maskWb;
        }

        public void ClearGlareMask()
        {
            if (_glareMask == null || _maskWb == null) return;
            Array.Clear(_glareMask, 0, _glareMask.Length);
            Array.Clear(_maskPixels, 0, _maskPixels.Length);
            _maskWb.WritePixels(new Wpf.Int32Rect(0, 0, _maskW, _maskH), _maskPixels, _maskW * 4, 0);
        }

        public void GetGlareMask(out byte[] mask, out int w, out int h)
        {
            mask = _glareMask;
            w = _maskW;
            h = _maskH;
        }

        public void ApplyImageGeometry(float icx, float icy, float ir, float pcx, float pcy, float pr)
        {
            if (_bmp == null) return;
            double aw = Math.Max(200.0, ActualWidth);
            double ah = Math.Max(200.0, ActualHeight);
            double targetR = Math.Min(aw, ah) * 0.30;
            _zoom = (float)Math.Max(0.08, Math.Min(16.0, targetR / Math.Max(8.0, ir)));
            _viewImgCx = icx;
            _viewImgCy = icy;
            _irisScreenR = Math.Max(20f, ir * _zoom);
            _pupilScreenR = Math.Max(6f, pr * _zoom);
            _pupilOffX = (pcx - icx) * _zoom;
            _pupilOffY = (pcy - icy) * _zoom;
            ClampCircles();
            UpdateOverlay();
        }

        public void GetImageGeometry(out float icx, out float icy, out float ir, out float pcx, out float pcy, out float pr)
        {
            float z = Math.Max(0.01f, _zoom);
            icx = _viewImgCx;
            icy = _viewImgCy;
            ir = Math.Max(6f, _irisScreenR / z);
            pcx = _viewImgCx + _pupilOffX / z;
            pcy = _viewImgCy + _pupilOffY / z;
            pr = Math.Max(3f, _pupilScreenR / z);
        }

        private void ClampCircles()
        {
            _irisScreenR = Math.Max(22f, Math.Min(420f, _irisScreenR));
            _pupilScreenR = Math.Max(6f, Math.Min(_irisScreenR * 0.85f, _pupilScreenR));
            float maxOff = _irisScreenR * 0.48f;
            float d = (float)Math.Sqrt(_pupilOffX * _pupilOffX + _pupilOffY * _pupilOffY);
            if (d > maxOff && d > 0.001f)
            {
                _pupilOffX = _pupilOffX * maxOff / d;
                _pupilOffY = _pupilOffY * maxOff / d;
            }
        }

        private void UpdateOverlay()
        {
            double aw = ActualWidth > 0 ? ActualWidth : 520;
            double ah = ActualHeight > 0 ? ActualHeight : 380;
            bool hasImg = (_bmp != null);

            _imgView.Visibility = hasImg ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
            _maskView.Visibility = hasImg ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
            _dimPath.Visibility = hasImg ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
            _irisCircle.Visibility = hasImg ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
            _crossH.Visibility = hasImg ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
            _crossV.Visibility = hasImg ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
            for (int i = 0; i < _handles.Length; i++)
                _handles[i].Visibility = hasImg ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;

            if (!hasImg)
            {
                _pupilCircle.Visibility = Wpf.Visibility.Collapsed;
                _catPoly.Visibility = Wpf.Visibility.Collapsed;
                return;
            }

            double cx = aw * 0.5;
            double cy = ah * 0.5;
            double dstX = cx - _viewImgCx * _zoom;
            double dstY = cy - _viewImgCy * _zoom;
            double dstW = _bmp.Width * _zoom;
            double dstH = _bmp.Height * _zoom;

            WpfC.Canvas.SetLeft(_imgView, dstX);
            WpfC.Canvas.SetTop(_imgView, dstY);
            _imgView.Width = dstW;
            _imgView.Height = dstH;

            WpfC.Canvas.SetLeft(_maskView, dstX);
            WpfC.Canvas.SetTop(_maskView, dstY);
            _maskView.Width = dstW;
            _maskView.Height = dstH;

            WpfM.RectangleGeometry outer = new WpfM.RectangleGeometry(new Wpf.Rect(0, 0, aw, ah));
            WpfM.EllipseGeometry hole = new WpfM.EllipseGeometry(new Wpf.Point(cx, cy), _irisScreenR, _irisScreenR);
            WpfM.CombinedGeometry cg = new WpfM.CombinedGeometry(WpfM.GeometryCombineMode.Exclude, outer, hole);
            cg.Freeze();
            _dimPath.Data = cg;

            WpfC.Canvas.SetLeft(_irisCircle, cx - _irisScreenR);
            WpfC.Canvas.SetTop(_irisCircle, cy - _irisScreenR);
            _irisCircle.Width = _irisScreenR * 2.0;
            _irisCircle.Height = _irisScreenR * 2.0;

            double px = cx + _pupilOffX;
            double py = cy + _pupilOffY;

            if (_catPupil)
            {
                _pupilCircle.Visibility = Wpf.Visibility.Collapsed;
                _catPoly.Visibility = Wpf.Visibility.Visible;
                WpfM.PointCollection pts = new WpfM.PointCollection(72);
                float catW, catH;
                IrisScannerProcessor.GetCatAxesFromSelection(_irisScreenR, _pupilScreenR, out catW, out catH);
                for (int i = 0; i < 72; i++)
                {
                    double th = (i / 72.0) * Math.PI * 2.0;
                    double c = Math.Cos(th), s = Math.Sin(th);
                    double r = IrisScannerProcessor.GetCatPupilRadius(Math.Abs(c), Math.Abs(s), catW, catH);
                    pts.Add(new Wpf.Point(px + c * r, py + s * r));
                }
                _catPoly.Points = pts;
                PlaceHandle(4, px + catW, py);
                PlaceHandle(5, px - catW, py);
            }
            else
            {
                _catPoly.Visibility = Wpf.Visibility.Collapsed;
                _pupilCircle.Visibility = Wpf.Visibility.Visible;
                WpfC.Canvas.SetLeft(_pupilCircle, px - _pupilScreenR);
                WpfC.Canvas.SetTop(_pupilCircle, py - _pupilScreenR);
                _pupilCircle.Width = _pupilScreenR * 2.0;
                _pupilCircle.Height = _pupilScreenR * 2.0;
                PlaceHandle(4, px + _pupilScreenR, py);
                PlaceHandle(5, px - _pupilScreenR, py);
            }

            PlaceHandle(0, cx + _irisScreenR, cy);
            PlaceHandle(1, cx - _irisScreenR, cy);
            PlaceHandle(2, cx, cy - _irisScreenR);
            PlaceHandle(3, cx, cy + _irisScreenR);

            _crossH.X1 = px - 6; _crossH.Y1 = py; _crossH.X2 = px + 6; _crossH.Y2 = py;
            _crossV.X1 = px; _crossV.Y1 = py - 6; _crossV.X2 = px; _crossV.Y2 = py + 6;
        }

        private void PlaceHandle(int idx, double x, double y)
        {
            WpfC.Canvas.SetLeft(_handles[idx], x - 4.5);
            WpfC.Canvas.SetTop(_handles[idx], y - 4.5);
        }

        private float GetPupilBoundaryAt(float dx, float dy)
        {
            if (!_catPupil) return _pupilScreenR;
            double d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 0.001) return _pupilScreenR * 0.56f;
            float catW, catH;
            IrisScannerProcessor.GetCatAxesFromSelection(_irisScreenR, _pupilScreenR, out catW, out catH);
            return (float)IrisScannerProcessor.GetCatPupilRadius(Math.Abs(dx / d), Math.Abs(dy / d), catW, catH);
        }

        private DragKind HitTest(Wpf.Point p)
        {
            double cx = ActualWidth * 0.5, cy = ActualHeight * 0.5;
            float px = (float)(cx + _pupilOffX), py = (float)(cy + _pupilOffY);
            float dpx = (float)(p.X - px), dpy = (float)(p.Y - py);
            float dp = (float)Math.Sqrt(dpx * dpx + dpy * dpy);
            if (dp <= 10f) return DragKind.MovePupilCenter;
            if (Math.Abs(dp - GetPupilBoundaryAt(dpx, dpy)) <= 9f) return DragKind.ResizePupil;
            float dix = (float)(p.X - cx), diy = (float)(p.Y - cy);
            float di = (float)Math.Sqrt(dix * dix + diy * diy);
            if (Math.Abs(di - _irisScreenR) <= 9f) return DragKind.ResizeIris;
            return DragKind.PanImage;
        }

        private void PaintMaskAt(Wpf.Point p, byte val)
        {
            if (_bmp == null || _glareMask == null || _maskWb == null) return;
            double cx = ActualWidth * 0.5, cy = ActualHeight * 0.5;
            double imgX = _viewImgCx + (p.X - cx) / _zoom;
            double imgY = _viewImgCy + (p.Y - cy) / _zoom;
            int mx = (int)Math.Round(imgX * _maskW / _bmp.Width);
            int my = (int)Math.Round(imgY * _maskH / _bmp.Height);
            int brushR = Math.Max(3, (int)Math.Round((_maskW / (double)_bmp.Width) * (10.0 / Math.Max(0.2, _zoom))));
            int r2 = brushR * brushR;
            int redArgb = unchecked((int)0x78FF3737);
            bool changed = false;

            for (int y = Math.Max(0, my - brushR); y <= Math.Min(_maskH - 1, my + brushR); y++)
            {
                int dy = y - my;
                int row = y * _maskW;
                for (int x = Math.Max(0, mx - brushR); x <= Math.Min(_maskW - 1, mx + brushR); x++)
                {
                    int dx = x - mx;
                    if (dx * dx + dy * dy <= r2)
                    {
                        int idx = row + x;
                        if (_glareMask[idx] != val)
                        {
                            _glareMask[idx] = val;
                            _maskPixels[idx] = (val != 0) ? redArgb : 0;
                            changed = true;
                        }
                    }
                }
            }
            if (changed)
                _maskWb.WritePixels(new Wpf.Int32Rect(0, 0, _maskW, _maskH), _maskPixels, _maskW * 4, 0);
        }

        private void OnMouseDownHandler(object sender, WpfInput.MouseButtonEventArgs e)
        {
            Wpf.Point pt = e.GetPosition(this);
            if (_bmp == null)
            {
                if (e.ChangedButton == WpfInput.MouseButton.Left && EmptyCanvasClicked != null)
                    EmptyCanvasClicked(this, EventArgs.Empty);
                return;
            }

            if (e.ChangedButton == WpfInput.MouseButton.Left)
            {
                if (_eraserMode)
                {
                    _drag = DragKind.PaintGlareMask;
                    bool shift = (WpfInput.Keyboard.Modifiers & WpfInput.ModifierKeys.Shift) != 0;
                    _paintVal = shift ? (byte)0 : (byte)1;
                    PaintMaskAt(pt, _paintVal);
                    if (GeometryChanged != null) GeometryChanged(this, EventArgs.Empty);
                    CaptureMouse();
                }
                else
                {
                    _drag = HitTest(pt);
                    _lastPt = pt;
                    CaptureMouse();
                }
            }
            else if (e.ChangedButton == WpfInput.MouseButton.Right || e.ChangedButton == WpfInput.MouseButton.Middle)
            {
                _drag = DragKind.PanImage;
                _lastPt = pt;
                CaptureMouse();
            }
        }

        private void OnMouseMoveHandler(object sender, WpfInput.MouseEventArgs e)
        {
            Wpf.Point pt = e.GetPosition(this);
            if (_bmp == null) { Cursor = WpfInput.Cursors.Hand; return; }

            if (_drag == DragKind.None)
            {
                if (_eraserMode) { Cursor = WpfInput.Cursors.Cross; return; }
                DragKind ht = HitTest(pt);
                if (ht == DragKind.MovePupilCenter) Cursor = WpfInput.Cursors.SizeAll;
                else if (ht == DragKind.ResizeIris || ht == DragKind.ResizePupil) Cursor = WpfInput.Cursors.Hand;
                else Cursor = WpfInput.Cursors.Arrow;
                return;
            }

            if (_drag == DragKind.PaintGlareMask)
            {
                PaintMaskAt(pt, _paintVal);
                return;
            }

            double cx = ActualWidth * 0.5, cy = ActualHeight * 0.5;
            if (_drag == DragKind.PanImage)
            {
                _viewImgCx -= (float)((pt.X - _lastPt.X) / _zoom);
                _viewImgCy -= (float)((pt.Y - _lastPt.Y) / _zoom);
                _lastPt = pt;
            }
            else if (_drag == DragKind.ResizeIris)
            {
                double dx = pt.X - cx, dy = pt.Y - cy;
                _irisScreenR = (float)Math.Sqrt(dx * dx + dy * dy);
                ClampCircles();
            }
            else if (_drag == DragKind.ResizePupil)
            {
                double px = cx + _pupilOffX, py = cy + _pupilOffY;
                double dpx = pt.X - px, dpy = pt.Y - py;
                double dist = Math.Sqrt(dpx * dpx + dpy * dpy);
                if (_catPupil)
                {
                    double ax = Math.Abs(dpx);
                    _pupilScreenR = (float)(ax > Math.Abs(dpy) * 0.35 ? ax / 0.56 : dist * 0.62);
                }
                else
                {
                    _pupilScreenR = (float)dist;
                }
                ClampCircles();
            }
            else if (_drag == DragKind.MovePupilCenter)
            {
                _pupilOffX += (float)(pt.X - _lastPt.X);
                _pupilOffY += (float)(pt.Y - _lastPt.Y);
                _lastPt = pt;
                ClampCircles();
            }

            UpdateOverlay();
            if (GeometryChanged != null) GeometryChanged(this, EventArgs.Empty);
        }

        private void OnMouseUpHandler(object sender, WpfInput.MouseButtonEventArgs e)
        {
            if (_drag != DragKind.None)
            {
                if (_drag == DragKind.PaintGlareMask && GeometryChanged != null)
                    GeometryChanged(this, EventArgs.Empty);
                _drag = DragKind.None;
                ReleaseMouseCapture();
            }
        }

        private void OnMouseWheelHandler(object sender, WpfInput.MouseWheelEventArgs e)
        {
            if (_bmp == null) return;
            float f = e.Delta > 0 ? 1.13f : (1.0f / 1.13f);
            _zoom = Math.Max(0.05f, Math.Min(18.0f, _zoom * f));
            UpdateOverlay();
            if (GeometryChanged != null) GeometryChanged(this, EventArgs.Empty);
            e.Handled = true;
        }

        private void OnDragOverHandler(object sender, Wpf.DragEventArgs e)
        {
            if (e.Data.GetDataPresent(Wpf.DataFormats.FileDrop))
                e.Effects = Wpf.DragDropEffects.Copy;
            else
                e.Effects = Wpf.DragDropEffects.None;
            e.Handled = true;
        }

        private void OnDropHandler(object sender, Wpf.DragEventArgs e)
        {
            if (e.Data.GetDataPresent(Wpf.DataFormats.FileDrop))
            {
                string[] files = e.Data.GetData(Wpf.DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0 && FileDropped != null)
                    FileDropped(files[0]);
            }
        }
    }

    private sealed class WpfIrisLivePreview : WpfC.Image
    {
        private const int PW = 300;
        private const int PH = 160;
        private const int OPAQUE_ALPHA = unchecked((int)0xFF000000);

        private readonly GlyphAtlas _atlas;
        private readonly WpfI.WriteableBitmap _wb;
        private readonly int[] _pixels = new int[PW * PH];
        private readonly int[] _blackBg = new int[PW * PH];

        private int _cols;
        private double[] _colLidBase, _colUpperArch, _colLowerArch, _colCreaseBase, _colCreaseArch;
        private bool[] _colInFissure;
        private double[] _colYUpper, _colYLower, _colCreaseY;
        private int _cellCount;
        private double[] _cy, _envFade, _nx, _ny, _nz, _sclera;
        private int[] _cCol, _px, _py;
        private byte[] _bit;
        private readonly double[] _catLut = new double[CustomIrisData.ANGLES];

        private CustomIrisData _irisData = null;
        private bool _trueColor = true;
        private bool _catPupil = false;
        private bool _darkPupil = true;
        private int _previewMode = 0;
        private uint _lcg = 0x13579BDFu;
        private readonly Stopwatch _sw = Stopwatch.StartNew();

        public int PreviewMode
        {
            get { return _previewMode; }
            set { if (_previewMode != value) { _previewMode = value; RenderFrame(); } }
        }

        public WpfIrisLivePreview(Gdi.Color pupil, Gdi.Color iris, Gdi.Color sclera, Gdi.Color eyelid)
        {
            Width = PW;
            Height = PH;
            Stretch = WpfM.Stretch.Fill;
            _wb = new WpfI.WriteableBitmap(PW, PH, 96, 96, WpfM.PixelFormats.Bgra32, null);
            Source = _wb;
            for (int i = 0; i < _blackBg.Length; i++) _blackBg[i] = OPAQUE_ALPHA;
            _atlas = new GlyphAtlas(9, pupil, iris, sclera, eyelid, 100);
            BuildGrid();
            RenderFrame();
        }

        public void UpdatePreviewConfig(CustomIrisData data, bool trueColor, bool catPupil, bool darkPupil,
            Gdi.Color pupil, Gdi.Color iris, Gdi.Color sclera, Gdi.Color eyelid)
        {
            _irisData = data;
            _trueColor = trueColor;
            _catPupil = catPupil;
            _darkPupil = darkPupil;
            _atlas.RebuildPalettes(pupil, iris, sclera, eyelid, 100);
            RenderFrame();
        }

        public void StepAnimation()
        {
            if (_irisData == null) return;
            if (_cellCount > 0 && _previewMode == 0)
            {
                for (int k = 0; k < 2; k++)
                {
                    _lcg = _lcg * 1664525u + 1013904223u;
                    _bit[(int)(_lcg % (uint)_cellCount)] ^= 1;
                }
            }
            RenderFrame();
        }

        private void BuildGrid()
        {
            int cellSz = _atlas.CellSize;
            double boundX = 1.54, boundY = 0.93;
            double eyeScale = Math.Min((PW * 0.46) / boundX, (PH * 0.47) / boundY);
            _cols = Math.Max(30, (int)(PW / (cellSz * 0.86)));
            int rows = Math.Max(18, (int)(PH / (cellSz * 0.88)));

            _colLidBase = new double[_cols]; _colUpperArch = new double[_cols]; _colLowerArch = new double[_cols];
            _colCreaseBase = new double[_cols]; _colCreaseArch = new double[_cols];
            _colInFissure = new bool[_cols];
            _colYUpper = new double[_cols]; _colYLower = new double[_cols]; _colCreaseY = new double[_cols];

            double[] colX = new double[_cols];
            for (int c = 0; c < _cols; c++)
            {
                double x = (((c + 0.5) / _cols) * 2.0 - 1.0) * boundX;
                colX[c] = x;
                _colInFissure[c] = (x >= -1.0 && x <= 1.0);
                double clx = Math.Max(-1.0, Math.Min(1.0, x));
                double t = (clx + 1.0) * 0.5;
                _colLidBase[c] = 0.055 * (1.0 - t) - 0.035 * t;
                _colUpperArch[c] = Math.Sin(Math.PI * Math.Pow(t, 0.84));
                _colLowerArch[c] = Math.Sin(Math.PI * Math.Pow(t, 1.16));
                double cxc = Math.Max(-1.12, Math.Min(1.12, x));
                double tc = Math.Max(0.0, Math.Min(1.0, (cxc + 1.12) / 2.24));
                _colCreaseBase[c] = -0.02 * (1.0 - tc) - 0.07 * tc;
                _colCreaseArch[c] = Math.Sin(Math.PI * Math.Pow(tc, 0.88));
            }

            List<double> lcy = new List<double>(), lenv = new List<double>();
            List<double> lnx = new List<double>(), lny = new List<double>(), lnz = new List<double>(), lscl = new List<double>();
            List<int> lcol = new List<int>(), lpx = new List<int>(), lpy = new List<int>();
            List<byte> lbit = new List<byte>();

            double halfW = PW * 0.5, halfH = PH * 0.5;
            double eyeballR = 0.96, eyeballR2 = eyeballR * eyeballR, invR = 1.0 / eyeballR;

            for (int r = 0; r < rows; r++)
            {
                double y = (((r + 0.5) / rows) * 2.0 - 1.0) * boundY;
                double ey = (y + 0.03) / 0.86;
                if (ey * ey >= 1.0) continue;
                double shift = (r % 2 == 0) ? 0.0 : (0.35 / _cols) * 2.0 * boundX;
                for (int c = 0; c < _cols; c++)
                {
                    double x = colX[c] + shift;
                    double ex = x / 1.48;
                    double envR2 = ex * ex + ey * ey;
                    if (envR2 >= 1.0) continue;
                    int px = (int)Math.Round(halfW + x * eyeScale - cellSz * 0.5);
                    int py = (int)Math.Round(halfH + y * eyeScale - cellSz * 0.5);
                    if (px < 0 || py < 0 || px + cellSz > PW || py + cellSz > PH) continue;
                    double z = Math.Sqrt(Math.Max(0.02, eyeballR2 - (x * x + y * y)));
                    double nx = x * invR, ny = y * invR, nz = z * invR;
                    double ldot = Math.Max(0.0, nx * -0.25 + ny * -0.22 + nz * 0.94);
                    double sclera = (0.28 + 0.62 * Math.Pow(ldot, 1.35)) * (1.0 - 0.38 * Math.Pow(Math.Abs(x), 2.2));
                    lcy.Add(y); lcol.Add(c); lpx.Add(px); lpy.Add(py);
                    lenv.Add(Math.Pow(1.0 - envR2, 1.35));
                    lnx.Add(nx); lny.Add(ny); lnz.Add(nz); lscl.Add(sclera);
                    _lcg = _lcg * 1664525u + 1013904223u;
                    lbit.Add((byte)((_lcg >> 16) & 1));
                }
            }

            _cellCount = lcy.Count;
            _cy = lcy.ToArray(); _cCol = lcol.ToArray(); _px = lpx.ToArray(); _py = lpy.ToArray();
            _envFade = lenv.ToArray(); _nx = lnx.ToArray(); _ny = lny.ToArray(); _nz = lnz.ToArray();
            _sclera = lscl.ToArray(); _bit = lbit.ToArray();
        }

        private void RenderCleanDisc(int centerX, int centerY, int outerRadiusPx)
        {
            int maxLvl = GlyphAtlas.BRIGHTNESS_LEVELS - 1;
            int[] irR = _atlas.IrisPaletteR, irG = _atlas.IrisPaletteG, irB = _atlas.IrisPaletteB;
            int[] pR = _atlas.PupilPaletteR, pG = _atlas.PupilPaletteG, pB = _atlas.PupilPaletteB;
            double twoPi = Math.PI * 2.0;
            double angleToLut = CustomIrisData.ANGLES / twoPi;

            double pRatio = _darkPupil
                ? Math.Max(0.365, Math.Min(0.46, _irisData.PupilToIrisRatio * 1.12))
                : ((_irisData.PupilToIrisRatio >= 0.18f) ? Math.Max(0.24, Math.Min(0.45, _irisData.PupilToIrisRatio)) : 0.34);
            double pupilRad = outerRadiusPx * pRatio;
            if (_catPupil)
            {
                double catW = pupilRad * 0.46, catH = outerRadiusPx * 0.79;
                for (int a = 0; a < CustomIrisData.ANGLES; a++)
                {
                    double th = (a / (double)CustomIrisData.ANGLES) * twoPi;
                    _catLut[a] = IrisScannerProcessor.GetCatPupilRadius(Math.Abs(Math.Cos(th)), Math.Abs(Math.Sin(th)), catW, catH);
                }
            }

            int x0 = Math.Max(0, centerX - outerRadiusPx - 1);
            int x1 = Math.Min(PW - 1, centerX + outerRadiusPx + 1);
            int y0 = Math.Max(0, centerY - outerRadiusPx - 1);
            int y1 = Math.Min(PH - 1, centerY + outerRadiusPx + 1);
            double rMax2 = outerRadiusPx * (double)outerRadiusPx;

            for (int py = y0; py <= y1; py++)
            {
                double dy = py - centerY;
                int rowOff = py * PW;
                for (int px = x0; px <= x1; px++)
                {
                    double dx = px - centerX;
                    double d2 = dx * dx + dy * dy;
                    if (d2 > rMax2) continue;

                    double dist = Math.Sqrt(d2);
                    double ang = Math.Atan2(dy, dx);
                    if (ang < 0.0) ang += twoPi;
                    int ai = ((int)(ang * angleToLut)) & (CustomIrisData.ANGLES - 1);
                    double locPR = _catPupil ? _catLut[ai] : pupilRad;

                    int cr, cg, cb;
                    if (dist < locPR && _darkPupil)
                    {
                        double clx = dx + outerRadiusPx * 0.22;
                        double cly = dy + outerRadiusPx * 0.20;
                        double hw = Math.Max(2.0, outerRadiusPx * 0.085);
                        double rotX = clx * 0.94 + cly * 0.34;
                        double rotY = -clx * 0.34 + cly * 0.94;
                        double mullion = Math.Max(0.8, hw * 0.19);
                        if (Math.Abs(rotX) <= hw && Math.Abs(rotY) <= hw &&
                            Math.Abs(rotX) >= mullion && Math.Abs(rotY) >= mullion)
                        { cr = 250; cg = 252; cb = 255; }
                        else { cr = 0; cg = 0; cb = 0; }
                    }
                    else if (dist < locPR)
                    {
                        double edgeT = dist / Math.Max(1.0, locPR);
                        double cdx = (dx + outerRadiusPx * 0.05) / Math.Max(2.0, _catPupil ? outerRadiusPx * 0.06 : outerRadiusPx * 0.13);
                        double cdy = (dy + outerRadiusPx * 0.04) / Math.Max(2.0, outerRadiusPx * 0.11);
                        double glow = Math.Exp(-(cdx * cdx + cdy * cdy) * 1.9) * 0.90;
                        double pLum = Math.Min(1.0, Math.Max(0.16 + 0.42 * Math.Pow(edgeT, 1.5), glow));
                        int lvl = Math.Max(1, Math.Min(maxLvl, (int)(pLum * maxLvl)));
                        cr = pR[lvl]; cg = pG[lvl]; cb = pB[lvl];
                    }
                    else
                    {
                        double rNorm = (dist - locPR) / Math.Max(1.0, outerRadiusPx - locPR);
                        double af = ang * angleToLut;
                        int a0 = ((int)af) & (CustomIrisData.ANGLES - 1);
                        int a1 = (a0 + 1) & (CustomIrisData.ANGLES - 1);
                        double fa = af - Math.Floor(af);
                        double rf = rNorm * (CustomIrisData.RADII - 1);
                        int r0 = (int)rf;
                        if (r0 < 0) r0 = 0; else if (r0 >= CustomIrisData.RADII - 1) r0 = CustomIrisData.RADII - 2;
                        int r1 = r0 + 1;
                        double fr = rf - r0;
                        double i00 = (1.0 - fa) * (1.0 - fr), i10 = fa * (1.0 - fr);
                        double i01 = (1.0 - fa) * fr, i11 = fa * fr;
                        int idx00 = a0 * CustomIrisData.RADII + r0;
                        int idx10 = a1 * CustomIrisData.RADII + r0;
                        int idx01 = idx00 + 1;
                        int idx11 = idx10 + 1;
                        double cDx = (dx / outerRadiusPx) - 0.36;
                        double cDy = (dy / outerRadiusPx) - 0.32;
                        double caustic = 1.0 + 0.14 * Math.Exp(-(cDx * cDx + cDy * cDy) * 4.5);

                        if (_trueColor)
                        {
                            cr = ClampByte((int)((_irisData.TrueR[idx00] * i00 + _irisData.TrueR[idx10] * i10 + _irisData.TrueR[idx01] * i01 + _irisData.TrueR[idx11] * i11) * caustic));
                            cg = ClampByte((int)((_irisData.TrueG[idx00] * i00 + _irisData.TrueG[idx10] * i10 + _irisData.TrueG[idx01] * i01 + _irisData.TrueG[idx11] * i11) * caustic));
                            cb = ClampByte((int)((_irisData.TrueB[idx00] * i00 + _irisData.TrueB[idx10] * i10 + _irisData.TrueB[idx01] * i01 + _irisData.TrueB[idx11] * i11) * caustic));
                        }
                        else
                        {
                            double lv = (_irisData.Lum[idx00] * i00 + _irisData.Lum[idx10] * i10 + _irisData.Lum[idx01] * i01 + _irisData.Lum[idx11] * i11) * caustic;
                            int lvl = Math.Max(1, Math.Min(maxLvl, (int)(Math.Min(1.0, lv) * maxLvl)));
                            cr = irR[lvl]; cg = irG[lvl]; cb = irB[lvl];
                        }
                    }
                    _pixels[rowOff + px] = OPAQUE_ALPHA | (cr << 16) | (cg << 8) | cb;
                }
            }
        }

        private void RenderFrame()
        {
            if (_irisData == null)
            {
                Buffer.BlockCopy(_blackBg, 0, _pixels, 0, _pixels.Length * 4);
                _wb.WritePixels(new Wpf.Int32Rect(0, 0, PW, PH), _pixels, PW * 4, 0);
                return;
            }

            Buffer.BlockCopy(_blackBg, 0, _pixels, 0, _pixels.Length * 4);

            if (_previewMode == 1)
            {
                RenderCleanDisc(PW / 2, PH / 2, Math.Min(PW, PH) / 2 - 8);
                _wb.WritePixels(new Wpf.Int32Rect(0, 0, PW, PH), _pixels, PW * 4, 0);
                return;
            }

            double t = _sw.Elapsed.TotalSeconds;
            double gx = Math.Sin(t * 1.15) * 0.13;
            double gy = Math.Cos(t * 0.82) * 0.06;
            double gz = Math.Sqrt(Math.Max(0.01, 1.0 - gx * gx - gy * gy));
            double uLen = Math.Sqrt(gz * gz + gx * gx);
            double ux = gz / uLen, uz = -gx / uLen;
            double vx = gy * uz, vy = gz * ux - gx * uz, vz = -gy * ux;

            double irisR = 0.435, irisR2 = irisR * irisR;
            double pRatio = _darkPupil
                ? Math.Max(0.365, Math.Min(0.46, _irisData.PupilToIrisRatio * 1.12))
                : ((_irisData.PupilToIrisRatio >= 0.18f) ? Math.Max(0.24, Math.Min(0.45, _irisData.PupilToIrisRatio)) : (0.148 / 0.435));
            double pupilR = irisR * pRatio + Math.Sin(t * 1.6) * 0.007;
            double pCoreX = -0.022 + gx * 0.08, pCoreY = -0.018 + gy * 0.08;

            if (_catPupil)
            {
                double catW = pupilR * 0.46, catH = 0.345;
                for (int a = 0; a < CustomIrisData.ANGLES; a++)
                {
                    double th = (a / (double)CustomIrisData.ANGLES) * Math.PI * 2.0;
                    _catLut[a] = IrisScannerProcessor.GetCatPupilRadius(Math.Abs(Math.Cos(th)), Math.Abs(Math.Sin(th)), catW, catH);
                }
            }

            double upperAmp = 0.435 - gy * 0.22;
            double lowerAmp = 0.335 + gy * 0.10;
            double creaseAmp = 0.61 - gy * 0.18;
            for (int c = 0; c < _cols; c++)
            {
                _colYUpper[c] = _colLidBase[c] - _colUpperArch[c] * upperAmp;
                _colYLower[c] = _colLidBase[c] + _colLowerArch[c] * lowerAmp;
                _colCreaseY[c] = _colCreaseBase[c] - _colCreaseArch[c] * creaseAmp;
            }

            int cellSz = _atlas.CellSize;
            int maxLvl = GlyphAtlas.BRIGHTNESS_LEVELS - 1;
            int[] pR = _atlas.PupilPaletteR, pG = _atlas.PupilPaletteG, pB = _atlas.PupilPaletteB;
            int[] irR = _atlas.IrisPaletteR, irG = _atlas.IrisPaletteG, irB = _atlas.IrisPaletteB;
            int[] scR = _atlas.ScleraPaletteR, scG = _atlas.ScleraPaletteG, scB = _atlas.ScleraPaletteB;
            int[] elR = _atlas.EyelidPaletteR, elG = _atlas.EyelidPaletteG, elB = _atlas.EyelidPaletteB;
            double twoPi = Math.PI * 2.0;
            double angleToLut = CustomIrisData.ANGLES / twoPi;

            for (int i = 0; i < _cellCount; i++)
            {
                int col = _cCol[i];
                double y = _cy[i], yU = _colYUpper[col], yL = _colYLower[col];
                bool inF = _colInFissure[col];
                int colorZone = 0;
                bool isTc = false, isCatchlight = false;
                int tcR = 0, tcG = 0, tcB = 0;
                double tcShade = 1.0, tcHi = 0.0;
                double lum;

                if (inF && y > yU && y < yL)
                {
                    double nx = _nx[i], ny = _ny[i], nz = _nz[i];
                    double w = nx * gx + ny * gy + nz * gz;
                    double u = 0, v = 0, rDist2 = 9.0;
                    if (w > 0.0)
                    {
                        u = nx * ux + nz * uz;
                        v = nx * vx + ny * vy + nz * vz;
                        rDist2 = u * u + v * v;
                    }

                    if (rDist2 < irisR2)
                    {
                        double rDist = Math.Sqrt(rDist2);
                        double ang = Math.Atan2(v, u);
                        if (ang < 0.0) ang += twoPi;
                        int ai = ((int)(ang * angleToLut)) & (CustomIrisData.ANGLES - 1);
                        double locPR = _catPupil ? _catLut[ai] : pupilR;

                        if (rDist < locPR && _darkPupil)
                        {
                            double uCl = u - (-0.105 + gx * 0.055);
                            double vCl = v - (-0.095 + gy * 0.055);
                            double rX = uCl * 0.94 + vCl * 0.34;
                            double rY = -uCl * 0.34 + vCl * 0.94;
                            if (Math.Abs(rX) <= 0.036 && Math.Abs(rY) <= 0.036 &&
                                Math.Abs(rX) >= 0.006 && Math.Abs(rY) >= 0.006)
                            { lum = 0.98; isCatchlight = true; }
                            else continue;
                        }
                        else if (rDist < locPR)
                        {
                            double edgeT = rDist / Math.Max(0.005, locPR);
                            double cdx = (u - pCoreX) / (_catPupil ? 0.026 : 0.056);
                            double cdy = (v - pCoreY) / 0.048;
                            double cGlow = Math.Exp(-(cdx * cdx + cdy * cdy) * 2.0) * 0.90;
                            lum = Math.Min(1.0, Math.Max(0.20 + 0.42 * edgeT, cGlow));
                            colorZone = 3;
                        }
                        else
                        {
                            colorZone = 2;
                            double rNorm = (rDist - locPR) / Math.Max(0.02, irisR - locPR);
                            double af = ang * angleToLut;
                            int a0 = ((int)af) & (CustomIrisData.ANGLES - 1);
                            int a1 = (a0 + 1) & (CustomIrisData.ANGLES - 1);
                            double fa = af - Math.Floor(af);
                            double rf = rNorm * (CustomIrisData.RADII - 1);
                            int r0 = (int)rf;
                            if (r0 < 0) r0 = 0; else if (r0 >= CustomIrisData.RADII - 1) r0 = CustomIrisData.RADII - 2;
                            int r1 = r0 + 1;
                            double fr = rf - r0;
                            double i00 = (1.0 - fa) * (1.0 - fr), i10 = fa * (1.0 - fr);
                            double i01 = (1.0 - fa) * fr, i11 = fa * fr;
                            int idx00 = a0 * CustomIrisData.RADII + r0;
                            int idx10 = a1 * CustomIrisData.RADII + r0;
                            int idx01 = idx00 + 1;
                            int idx11 = idx10 + 1;
                            double irisVal = _irisData.Lum[idx00] * i00 + _irisData.Lum[idx10] * i10 + _irisData.Lum[idx01] * i01 + _irisData.Lum[idx11] * i11;

                            if (!_trueColor && !_darkPupil && rNorm < 0.14)
                            {
                                colorZone = 3;
                                double bleed = 0.45 * (1.0 - rNorm / 0.14);
                                if (bleed > irisVal) irisVal = bleed;
                            }
                            else if (_darkPupil && rNorm < 0.16)
                            {
                                irisVal *= (1.0 + 0.14 * (1.0 - rNorm / 0.16));
                            }

                            double cDx = u - 0.16, cDy = v - 0.14;
                            double caustic = 0.12 * Math.Exp(-(cDx * cDx + cDy * cDy) * 4.5);
                            double scRaw = (u * 0.55 + v * 0.65) / 0.435 + 0.35;
                            tcShade = 0.94 + 0.16 * (scRaw > 0.0 ? scRaw : 0.0) + caustic;
                            lum = irisVal * tcShade;

                            if (colorZone != 3 && !_darkPupil && rNorm > 0.24)
                            {
                                double c2dx = (u - 0.245) / 0.055;
                                double c2dy = (v - 0.145) / 0.048;
                                double c2d2 = c2dx * c2dx + c2dy * c2dy;
                                if (c2d2 < 1.8)
                                {
                                    double c2 = Math.Exp(-c2d2 * 2.6) * 0.68;
                                    if (c2 > lum) lum = c2;
                                    tcHi = c2;
                                }
                            }

                            if (_trueColor)
                            {
                                isTc = true;
                                tcR = ClampByte((int)(_irisData.TrueR[idx00] * i00 + _irisData.TrueR[idx10] * i10 + _irisData.TrueR[idx01] * i01 + _irisData.TrueR[idx11] * i11));
                                tcG = ClampByte((int)(_irisData.TrueG[idx00] * i00 + _irisData.TrueG[idx10] * i10 + _irisData.TrueG[idx01] * i01 + _irisData.TrueG[idx11] * i11));
                                tcB = ClampByte((int)(_irisData.TrueB[idx00] * i00 + _irisData.TrueB[idx10] * i10 + _irisData.TrueB[idx01] * i01 + _irisData.TrueB[idx11] * i11));
                            }
                        }
                    }
                    else
                    {
                        colorZone = 1;
                        lum = Math.Min(1.0, _sclera[i] * 1.25);
                    }

                    double expU = Math.Exp(-(y - yU) * 9.5);
                    double expL = Math.Exp(-(yL - y) * 16.0);
                    double stdLid = (1.0 - 0.72 * expU) * (1.0 - 0.32 * expL);
                    double tcLid = (1.0 - 0.34 * expU) * (1.0 - 0.16 * expL);
                    lum *= isTc ? tcLid : stdLid;
                    tcShade *= tcLid;
                }
                else
                {
                    colorZone = 0;
                    if (y <= yU)
                    {
                        double da = yU - y;
                        double cy = _colCreaseY[col];
                        double lash = 1.0 - 0.85 * Math.Exp(-da * 22.0);
                        double lht = (da - 0.09) / 0.11;
                        double lidHi = Math.Exp(-lht * lht) * 0.42;
                        double crt = (y - cy) / 0.036;
                        double crDk = 1.0 - 0.76 * Math.Exp(-crt * crt);
                        double brHi = 0.0;
                        if (y < cy)
                        {
                            double brt = (cy - y - 0.14) / 0.20;
                            brHi = Math.Exp(-brt * brt) * 0.34;
                        }
                        lum = (0.14 + lidHi + brHi) * lash * crDk;
                    }
                    else
                    {
                        double db = y - yL;
                        double wl = 0.0;
                        if (inF)
                        {
                            double wlt = (db - 0.020) / 0.022;
                            wl = Math.Exp(-wlt * wlt) * 0.68;
                        }
                        double lft = (db - 0.11) / 0.075;
                        double lf = 1.0 - 0.48 * Math.Exp(-lft * lft);
                        double cgt = (db - 0.24) / 0.22;
                        double cg = Math.Exp(-cgt * cgt) * 0.26;
                        lum = (0.11 + wl + cg) * lf;
                    }
                    lum *= 1.25 * _envFade[i];
                }

                if (lum <= 0.022) continue;
                if (lum > 1.0) lum = 1.0;
                int lvl = (int)(lum * maxLvl);
                if (lvl <= 0) continue;

                int cr, cgCol, cb;
                if (isCatchlight)
                {
                    int wv = ClampByte((int)Math.Round(lum * 255.0));
                    cr = wv; cgCol = wv; cb = wv;
                }
                else if (isTc)
                {
                    int gain = (int)(tcShade * 256.0);
                    cr = (tcR * gain) >> 8; cgCol = (tcG * gain) >> 8; cb = (tcB * gain) >> 8;
                    if (tcHi > 0.06) { int ha = (int)(tcHi * 175.0); cr += ha; cgCol += ha; cb += ha; }
                    if (cr > 255) cr = 255; if (cgCol > 255) cgCol = 255; if (cb > 255) cb = 255;
                }
                else if (colorZone == 3) { cr = pR[lvl]; cgCol = pG[lvl]; cb = pB[lvl]; }
                else if (colorZone == 2) { cr = irR[lvl]; cgCol = irG[lvl]; cb = irB[lvl]; }
                else if (colorZone == 1) { cr = scR[lvl]; cgCol = scG[lvl]; cb = scB[lvl]; }
                else { cr = elR[lvl]; cgCol = elG[lvl]; cb = elB[lvl]; }

                byte[] mask = _atlas.GetMask(_bit[i], lvl);
                int dstBase = _py[i] * PW + _px[i];
                int mIdx = 0;
                for (int gyPx = 0; gyPx < cellSz; gyPx++)
                {
                    int rowDst = dstBase + gyPx * PW;
                    for (int gxPx = 0; gxPx < cellSz; gxPx++)
                    {
                        int a = mask[mIdx++];
                        if (a == 0) continue;
                        int rgb = (((cr * a) >> 8) << 16) | (((cgCol * a) >> 8) << 8) | ((cb * a) >> 8);
                        if (rgb > (_pixels[rowDst + gxPx] & 0x00FFFFFF))
                            _pixels[rowDst + gxPx] = OPAQUE_ALPHA | rgb;
                    }
                }
            }

            RenderCleanDisc(PW - 24, PH - 24, 18);
            _wb.WritePixels(new Wpf.Int32Rect(0, 0, PW, PH), _pixels, PW * 4, 0);
        }
    }
}
