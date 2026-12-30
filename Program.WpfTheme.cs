using System;
using System.Collections.Generic;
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
    private static class WpfTheme
    {
        public static readonly WpfM.Color BgBase = WpfM.Color.FromRgb(0x0E, 0x10, 0x15);
        public static readonly WpfM.Color BgSidebar = WpfM.Color.FromRgb(0x13, 0x16, 0x1E);
        public static readonly WpfM.Color BgCard = WpfM.Color.FromRgb(0x1A, 0x1E, 0x28);
        public static readonly WpfM.Color BgInput = WpfM.Color.FromRgb(0x22, 0x27, 0x34);
        public static readonly WpfM.Color BgHover = WpfM.Color.FromRgb(0x27, 0x2D, 0x3C);
        public static readonly WpfM.Color BorderSubtle = WpfM.Color.FromRgb(0x2A, 0x31, 0x42);
        public static readonly WpfM.Color TextPrimary = WpfM.Color.FromRgb(0xF2, 0xF4, 0xF8);
        public static readonly WpfM.Color TextSecondary = WpfM.Color.FromRgb(0x9B, 0xA3, 0xB8);
        public static readonly WpfM.Color Danger = WpfM.Color.FromRgb(0xE0, 0x4B, 0x5A);
        public static readonly WpfM.Color Success = WpfM.Color.FromRgb(0x4A, 0xDE, 0x80);
        public static readonly WpfM.Color Warning = WpfM.Color.FromRgb(0xF5, 0xC4, 0x51);
        public static readonly WpfM.Color Cyan = WpfM.Color.FromRgb(0x00, 0xE0, 0xFF);
        public static readonly WpfM.Color FallbackAccent = WpfM.Color.FromRgb(0x5C, 0xA8, 0xE6);

        public static readonly WpfM.SolidColorBrush BrBgBase = FreezeBrush(BgBase);
        public static readonly WpfM.SolidColorBrush BrBgSidebar = FreezeBrush(BgSidebar);
        public static readonly WpfM.SolidColorBrush BrBgCard = FreezeBrush(BgCard);
        public static readonly WpfM.SolidColorBrush BrBgInput = FreezeBrush(BgInput);
        public static readonly WpfM.SolidColorBrush BrBgHover = FreezeBrush(BgHover);
        public static readonly WpfM.SolidColorBrush BrBorderSubtle = FreezeBrush(BorderSubtle);
        public static readonly WpfM.SolidColorBrush BrTextPrimary = FreezeBrush(TextPrimary);
        public static readonly WpfM.SolidColorBrush BrTextSecondary = FreezeBrush(TextSecondary);
        public static readonly WpfM.SolidColorBrush BrDanger = FreezeBrush(Danger);
        public static readonly WpfM.SolidColorBrush BrSuccess = FreezeBrush(Success);
        public static readonly WpfM.SolidColorBrush BrWarning = FreezeBrush(Warning);
        public static readonly WpfM.SolidColorBrush BrCyan = FreezeBrush(Cyan);
        public static readonly WpfM.SolidColorBrush BrTransparent = WpfM.Brushes.Transparent;
        public static readonly WpfM.SolidColorBrush BrWhite = WpfM.Brushes.White;

        public static readonly WpfM.FontFamily UiFont = new WpfM.FontFamily("Segoe UI");
        public static readonly WpfM.FontFamily MonoFont = new WpfM.FontFamily("Consolas");

        public enum BtnVariant
        {
            Normal,
            Primary,
            Danger,
            Ghost
        }

        public static WpfM.SolidColorBrush FreezeBrush(WpfM.Color c)
        {
            WpfM.SolidColorBrush b = new WpfM.SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static WpfM.Color ToWpfColor(Gdi.Color c)
        {
            return WpfM.Color.FromArgb(c.A, c.R, c.G, c.B);
        }

        public static Gdi.Color ToGdiColor(WpfM.Color c)
        {
            return Gdi.Color.FromArgb(255, c.R, c.G, c.B);
        }

        public static WpfM.Color GetSafeAccentColor(Gdi.Color pupilColor)
        {
            double lum = 0.299 * pupilColor.R + 0.587 * pupilColor.G + 0.114 * pupilColor.B;
            if (lum < 75.0) return FallbackAccent;
            return WpfM.Color.FromRgb(pupilColor.R, pupilColor.G, pupilColor.B);
        }

        public static WpfM.SolidColorBrush GetSafeAccentBrush(Gdi.Color pupilColor)
        {
            return FreezeBrush(GetSafeAccentColor(pupilColor));
        }

        public static string ColorToHexWpf(WpfM.Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        public sealed class WpfOwnerWin32 : WinForms.IWin32Window
        {
            private readonly IntPtr _hwnd;
            public WpfOwnerWin32(Wpf.Window win)
            {
                if (win != null)
                {
                    try { _hwnd = new WpfInterop.WindowInteropHelper(win).Handle; }
                    catch { _hwnd = IntPtr.Zero; }
                }
                else
                {
                    _hwnd = IntPtr.Zero;
                }
            }
            public IntPtr Handle { get { return _hwnd; } }
        }

        public static void ApplyDarkDwmFrame(Wpf.Window win)
        {
            if (win == null) return;
            Action apply = delegate
            {
                try
                {
                    IntPtr h = new WpfInterop.WindowInteropHelper(win).Handle;
                    if (h == IntPtr.Zero) return;
                    int dark = 1;
                    int round = DWMWCP_ROUND;
                    int border = 0x003D312A;
                    DwmSetWindowAttribute(h, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);
                    DwmSetWindowAttribute(h, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, 4);
                    DwmSetWindowAttribute(h, DWMWA_BORDER_COLOR, ref border, 4);
                }
                catch { }
            };
            IntPtr existing = new WpfInterop.WindowInteropHelper(win).Handle;
            if (existing != IntPtr.Zero) apply();
            else win.SourceInitialized += delegate { apply(); };
        }

        private static Wpf.Style _cachedScrollBarStyle = null;
        private static WpfC.ControlTemplate _cachedComboTemplate = null;
        private static Wpf.Style _cachedComboItemStyle = null;
        private static WpfC.ControlTemplate _cachedTextBoxTemplate = null;
        private static WpfC.ControlTemplate _cachedSliderTemplate = null;

        public static Wpf.Style MakeDarkScrollBarStyle()
        {
            if (_cachedScrollBarStyle != null) return _cachedScrollBarStyle;
            const string xaml =
@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
         xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
         TargetType='ScrollBar'>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Foreground' Value='#3A4358'/>
  <Setter Property='Width' Value='7'/>
  <Setter Property='MinWidth' Value='7'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent' SnapsToDevicePixels='True'>
          <Track x:Name='PART_Track' IsDirectionReversed='True' Margin='1,2,1,2'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' IsTabStop='False'/>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' IsTabStop='False'/>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border x:Name='tb' Background='#3A4358' CornerRadius='3' Margin='0'/>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='tb' Property='Background' Value='#566482'/>
                      </Trigger>
                      <Trigger Property='IsDragging' Value='True'>
                        <Setter TargetName='tb' Property='Background' Value='#6F80A3'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='Orientation' Value='Horizontal'>
            <Setter Property='Width' Value='Auto'/>
            <Setter Property='MinWidth' Value='0'/>
            <Setter Property='Height' Value='7'/>
            <Setter Property='MinHeight' Value='7'/>
            <Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/>
            <Setter TargetName='PART_Track' Property='Margin' Value='2,1,2,1'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
            try
            {
                _cachedScrollBarStyle = (Wpf.Style)WpfMarkup.XamlReader.Parse(xaml);
            }
            catch
            {
                _cachedScrollBarStyle = new Wpf.Style(typeof(WpfP.ScrollBar));
            }
            return _cachedScrollBarStyle;
        }

        public static WpfC.ScrollViewer MakeScrollViewer(Wpf.UIElement content)
        {
            WpfC.ScrollViewer sv = new WpfC.ScrollViewer();
            sv.VerticalScrollBarVisibility = WpfC.ScrollBarVisibility.Auto;
            sv.HorizontalScrollBarVisibility = WpfC.ScrollBarVisibility.Disabled;
            sv.Content = content;
            sv.Resources.Add(typeof(WpfP.ScrollBar), MakeDarkScrollBarStyle());
            return sv;
        }

        public static WpfC.ComboBox MakeDarkComboBox()
        {
            if (_cachedComboTemplate == null)
            {
                const string comboTpl =
@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                   xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                   TargetType='ComboBox'>
  <Grid>
    <ToggleButton x:Name='ToggleButton'
                  Focusable='False'
                  ClickMode='Press'
                  IsChecked='{Binding Path=IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
      <ToggleButton.Template>
        <ControlTemplate TargetType='ToggleButton'>
          <Border x:Name='bd'
                  Background='#222734'
                  BorderBrush='#2A3142'
                  BorderThickness='1'
                  CornerRadius='6'
                  SnapsToDevicePixels='True'>
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width='*'/>
                <ColumnDefinition Width='24'/>
              </Grid.ColumnDefinitions>
              <Path Grid.Column='1'
                    Data='M 0 0 L 4 4 L 8 0'
                    Stroke='#9BA3B8'
                    StrokeThickness='1.5'
                    HorizontalAlignment='Center'
                    VerticalAlignment='Center'
                    StrokeStartLineCap='Round'
                    StrokeEndLineCap='Round'
                    StrokeLineJoin='Round'/>
            </Grid>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='#272D3C'/>
              <Setter TargetName='bd' Property='BorderBrush' Value='#3D475F'/>
            </Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='bd' Property='BorderBrush' Value='#5CA8E6'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter TargetName='bd' Property='Opacity' Value='0.45'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter x:Name='ContentSite'
                      IsHitTestVisible='False'
                      Content='{TemplateBinding SelectionBoxItem}'
                      ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                      ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}'
                      Margin='10,4,26,4'
                      VerticalAlignment='Center'
                      HorizontalAlignment='Left'/>
    <Popup x:Name='Popup'
           Placement='Bottom'
           IsOpen='{TemplateBinding IsDropDownOpen}'
           AllowsTransparency='True'
           Focusable='False'
           PopupAnimation='Fade'>
      <Grid x:Name='DropDown'
            SnapsToDevicePixels='True'
            MinWidth='{TemplateBinding ActualWidth}'
            MaxHeight='{TemplateBinding MaxDropDownHeight}'
            Margin='0,3,0,0'>
        <Border Background='#1A1E28'
                BorderBrush='#363F54'
                BorderThickness='1'
                CornerRadius='7'
                Padding='3'>
          <ScrollViewer Margin='0' SnapsToDevicePixels='True'>
            <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
          </ScrollViewer>
        </Border>
      </Grid>
    </Popup>
  </Grid>
</ControlTemplate>";
                try { _cachedComboTemplate = (WpfC.ControlTemplate)WpfMarkup.XamlReader.Parse(comboTpl); }
                catch { }
            }

            if (_cachedComboItemStyle == null)
            {
                const string itemStyle =
@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
         xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
         TargetType='ComboBoxItem'>
  <Setter Property='Foreground' Value='#F2F4F8'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Padding' Value='9,6'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='ib' Background='{TemplateBinding Background}' CornerRadius='5' Padding='{TemplateBinding Padding}' Margin='1'>
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'>
            <Setter TargetName='ib' Property='Background' Value='#272D3C'/>
          </Trigger>
          <Trigger Property='IsSelected' Value='True'>
            <Setter TargetName='ib' Property='Background' Value='#2D384F'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
                try { _cachedComboItemStyle = (Wpf.Style)WpfMarkup.XamlReader.Parse(itemStyle); }
                catch { }
            }

            WpfC.ComboBox cb = new WpfC.ComboBox();
            cb.Height = 32;
            cb.FontFamily = UiFont;
            cb.FontSize = 12.5;
            cb.Foreground = BrTextPrimary;
            cb.Background = BrBgInput;
            cb.BorderBrush = BrBorderSubtle;
            cb.Cursor = WpfInput.Cursors.Hand;
            if (_cachedComboTemplate != null) cb.Template = _cachedComboTemplate;
            if (_cachedComboItemStyle != null) cb.ItemContainerStyle = _cachedComboItemStyle;
            cb.Resources.Add(typeof(WpfP.ScrollBar), MakeDarkScrollBarStyle());
            return cb;
        }

        public static WpfC.TextBox MakeDarkTextBox(string text, int maxLen)
        {
            if (_cachedTextBoxTemplate == null)
            {
                const string tbTpl =
@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                   xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                   TargetType='TextBox'>
  <Border x:Name='bd'
          Background='{TemplateBinding Background}'
          BorderBrush='{TemplateBinding BorderBrush}'
          BorderThickness='1'
          CornerRadius='6'
          Padding='2,0'
          SnapsToDevicePixels='True'>
    <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center'/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsKeyboardFocused' Value='True'>
      <Setter TargetName='bd' Property='BorderBrush' Value='#5CA8E6'/>
    </Trigger>
    <Trigger Property='IsEnabled' Value='False'>
      <Setter TargetName='bd' Property='Opacity' Value='0.45'/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>";
                try { _cachedTextBoxTemplate = (WpfC.ControlTemplate)WpfMarkup.XamlReader.Parse(tbTpl); }
                catch { }
            }

            WpfC.TextBox tb = new WpfC.TextBox();
            tb.Text = text ?? "";
            tb.MaxLength = maxLen;
            tb.Height = 30;
            tb.FontFamily = MonoFont;
            tb.FontSize = 12.5;
            tb.Foreground = BrTextPrimary;
            tb.CaretBrush = BrTextPrimary;
            tb.SelectionBrush = FreezeBrush(WpfM.Color.FromArgb(140, 0x5C, 0xA8, 0xE6));
            tb.Background = BrBgInput;
            tb.BorderBrush = BrBorderSubtle;
            tb.Padding = new Wpf.Thickness(6, 0, 6, 0);
            tb.VerticalContentAlignment = Wpf.VerticalAlignment.Center;
            if (_cachedTextBoxTemplate != null) tb.Template = _cachedTextBoxTemplate;
            return tb;
        }

        public static WpfC.Slider MakeFluentSlider(double min, double max, double value, WpfM.Brush accentBrush)
        {
            if (_cachedSliderTemplate == null)
            {
                const string slTpl =
@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                   xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                   TargetType='Slider'>
  <Grid VerticalAlignment='Center' Height='22' Background='Transparent'>
    <Border Height='4' CornerRadius='2' Background='#2A3142' VerticalAlignment='Center' Margin='2,0'/>
    <Track x:Name='PART_Track'>
      <Track.DecreaseRepeatButton>
        <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
          <RepeatButton.Template>
            <ControlTemplate TargetType='RepeatButton'>
              <Border Height='4' CornerRadius='2' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}' VerticalAlignment='Center'/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton>
        <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
          <RepeatButton.Template>
            <ControlTemplate TargetType='RepeatButton'>
              <Border Height='4' Background='Transparent' VerticalAlignment='Center'/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.IncreaseRepeatButton>
      <Track.Thumb>
        <Thumb Focusable='False'>
          <Thumb.Template>
            <ControlTemplate TargetType='Thumb'>
              <Border x:Name='knob'
                      Width='14' Height='14'
                      CornerRadius='7'
                      Background='#F2F4F8'
                      BorderBrush='#0E1015'
                      BorderThickness='2'
                      Cursor='Hand'/>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'>
                  <Setter TargetName='knob' Property='Width' Value='16'/>
                  <Setter TargetName='knob' Property='Height' Value='16'/>
                  <Setter TargetName='knob' Property='CornerRadius' Value='8'/>
                </Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
    </Track>
  </Grid>
</ControlTemplate>";
                try { _cachedSliderTemplate = (WpfC.ControlTemplate)WpfMarkup.XamlReader.Parse(slTpl); }
                catch { }
            }

            WpfC.Slider sl = new WpfC.Slider();
            sl.Minimum = min;
            sl.Maximum = max;
            sl.Value = Math.Max(min, Math.Min(max, value));
            sl.Foreground = accentBrush ?? FreezeBrush(FallbackAccent);
            sl.IsMoveToPointEnabled = true;
            sl.Cursor = WpfInput.Cursors.Hand;
            if (_cachedSliderTemplate != null) sl.Template = _cachedSliderTemplate;
            return sl;
        }

        public static WpfC.Button MakeButton(string text, BtnVariant variant, WpfM.Brush accent)
        {
            WpfM.Color bgNorm, bgHover, bgPress, borderCol, fgCol;
            if (variant == BtnVariant.Primary)
            {
                WpfM.Color ac = FallbackAccent;
                WpfM.SolidColorBrush scb = accent as WpfM.SolidColorBrush;
                if (scb != null) ac = scb.Color;
                bgNorm = ac;
                bgHover = WpfM.Color.FromRgb(
                    ClampByte(ac.R + 22), ClampByte(ac.G + 22), ClampByte(ac.B + 22));
                bgPress = WpfM.Color.FromRgb(
                    ClampByte(ac.R - 20), ClampByte(ac.G - 20), ClampByte(ac.B - 20));
                borderCol = bgHover;
                double lum = 0.299 * ac.R + 0.587 * ac.G + 0.114 * ac.B;
                fgCol = lum > 165.0 ? WpfM.Color.FromRgb(0x0E, 0x10, 0x15) : WpfM.Colors.White;
            }
            else if (variant == BtnVariant.Danger)
            {
                bgNorm = WpfM.Color.FromArgb(42, Danger.R, Danger.G, Danger.B);
                bgHover = WpfM.Color.FromArgb(95, Danger.R, Danger.G, Danger.B);
                bgPress = WpfM.Color.FromArgb(145, Danger.R, Danger.G, Danger.B);
                borderCol = WpfM.Color.FromArgb(130, Danger.R, Danger.G, Danger.B);
                fgCol = WpfM.Color.FromRgb(0xFF, 0xA8, 0xB0);
            }
            else if (variant == BtnVariant.Ghost)
            {
                bgNorm = WpfM.Colors.Transparent;
                bgHover = WpfM.Color.FromArgb(48, 255, 255, 255);
                bgPress = WpfM.Color.FromArgb(26, 255, 255, 255);
                borderCol = WpfM.Colors.Transparent;
                fgCol = TextSecondary;
            }
            else
            {
                bgNorm = BgInput;
                bgHover = BgHover;
                bgPress = WpfM.Color.FromRgb(0x1E, 0x22, 0x2E);
                borderCol = BorderSubtle;
                fgCol = TextPrimary;
            }

            string tpl =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' Background='" + bgNorm.ToString() + "' BorderBrush='" + borderCol.ToString() + "' " +
                "BorderThickness='1' CornerRadius='7' Padding='{TemplateBinding Padding}' SnapsToDevicePixels='True'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='" + bgHover.ToString() + "'/>" +
                "</Trigger>" +
                "<Trigger Property='IsPressed' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='" + bgPress.ToString() + "'/>" +
                "</Trigger>" +
                "<Trigger Property='IsEnabled' Value='False'>" +
                "<Setter TargetName='bd' Property='Opacity' Value='0.42'/>" +
                "</Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";

            WpfC.Button btn = new WpfC.Button();
            btn.Content = text;
            btn.FontFamily = UiFont;
            btn.FontSize = 12.2;
            btn.FontWeight = variant == BtnVariant.Primary ? Wpf.FontWeights.SemiBold : Wpf.FontWeights.Normal;
            btn.Foreground = FreezeBrush(fgCol);
            btn.Padding = new Wpf.Thickness(12, 6, 12, 6);
            btn.Cursor = WpfInput.Cursors.Hand;
            btn.Focusable = false;
            try { btn.Template = (WpfC.ControlTemplate)WpfMarkup.XamlReader.Parse(tpl); }
            catch { btn.Background = FreezeBrush(bgNorm); }
            return btn;
        }

        public static WpfC.Border MakeCard(Wpf.UIElement child, Wpf.Thickness? pad)
        {
            WpfC.Border b = new WpfC.Border();
            b.Background = BrBgCard;
            b.BorderBrush = BrBorderSubtle;
            b.BorderThickness = new Wpf.Thickness(1);
            b.CornerRadius = new Wpf.CornerRadius(10);
            b.Padding = pad.HasValue ? pad.Value : new Wpf.Thickness(14);
            b.Child = child;
            return b;
        }

        public static WpfC.TextBlock MakeSectionTitle(string text)
        {
            WpfC.TextBlock tb = new WpfC.TextBlock();
            tb.Text = text;
            tb.FontFamily = UiFont;
            tb.FontSize = 13.5;
            tb.FontWeight = Wpf.FontWeights.SemiBold;
            tb.Foreground = BrTextPrimary;
            return tb;
        }

        public static WpfC.TextBlock MakeSubLabel(string text)
        {
            WpfC.TextBlock tb = new WpfC.TextBlock();
            tb.Text = text;
            tb.FontFamily = UiFont;
            tb.FontSize = 11.8;
            tb.Foreground = BrTextSecondary;
            return tb;
        }

        public static WpfC.Border MakePillBadge(string text, WpfM.Color fg, WpfM.Color bg)
        {
            WpfC.TextBlock txt = new WpfC.TextBlock();
            txt.Text = text;
            txt.FontFamily = MonoFont;
            txt.FontSize = 10.5;
            txt.FontWeight = Wpf.FontWeights.Bold;
            txt.Foreground = FreezeBrush(fg);
            txt.VerticalAlignment = Wpf.VerticalAlignment.Center;

            WpfC.Border bd = new WpfC.Border();
            bd.Background = FreezeBrush(bg);
            bd.CornerRadius = new Wpf.CornerRadius(10);
            bd.Padding = new Wpf.Thickness(9, 3, 9, 3);
            bd.Child = txt;
            return bd;
        }

        public sealed class FluentToggle : WpfC.Border
        {
            private readonly WpfC.Border _track;
            private readonly WpfS.Ellipse _knob;
            private readonly WpfM.TranslateTransform _knobTx;
            private readonly WpfC.TextBlock _label;
            private WpfM.Brush _accent;
            private bool _isChecked;

            public event EventHandler CheckedChanged;

            public bool IsChecked
            {
                get { return _isChecked; }
                set
                {
                    if (_isChecked == value) return;
                    _isChecked = value;
                    UpdateVisual(true);
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }

            public string Text
            {
                get { return _label.Text; }
                set { _label.Text = value ?? ""; }
            }

            public FluentToggle(string text, bool isChecked, WpfM.Brush accent)
            {
                _isChecked = isChecked;
                _accent = accent ?? FreezeBrush(FallbackAccent);
                Background = BrTransparent;
                Cursor = WpfInput.Cursors.Hand;
                Margin = new Wpf.Thickness(0, 2, 0, 2);

                WpfC.StackPanel sp = new WpfC.StackPanel();
                sp.Orientation = WpfC.Orientation.Horizontal;
                sp.VerticalAlignment = Wpf.VerticalAlignment.Center;

                _track = new WpfC.Border();
                _track.Width = 38;
                _track.Height = 20;
                _track.CornerRadius = new Wpf.CornerRadius(10);
                _track.BorderThickness = new Wpf.Thickness(1);
                _track.VerticalAlignment = Wpf.VerticalAlignment.Center;

                _knobTx = new WpfM.TranslateTransform(_isChecked ? 18 : 0, 0);
                _knob = new WpfS.Ellipse();
                _knob.Width = 14;
                _knob.Height = 14;
                _knob.Fill = BrWhite;
                _knob.HorizontalAlignment = Wpf.HorizontalAlignment.Left;
                _knob.VerticalAlignment = Wpf.VerticalAlignment.Center;
                _knob.Margin = new Wpf.Thickness(2, 0, 0, 0);
                _knob.RenderTransform = _knobTx;
                _track.Child = _knob;

                _label = new WpfC.TextBlock();
                _label.Text = text ?? "";
                _label.FontFamily = UiFont;
                _label.FontSize = 12.2;
                _label.Foreground = BrTextPrimary;
                _label.Margin = new Wpf.Thickness(10, 0, 0, 0);
                _label.VerticalAlignment = Wpf.VerticalAlignment.Center;
                _label.TextTrimming = Wpf.TextTrimming.CharacterEllipsis;

                sp.Children.Add(_track);
                sp.Children.Add(_label);
                Child = sp;

                UpdateVisual(false);

                MouseLeftButtonDown += delegate(object s, WpfInput.MouseButtonEventArgs e)
                {
                    if (!IsEnabled) return;
                    IsChecked = !_isChecked;
                    e.Handled = true;
                };
                IsEnabledChanged += delegate { Opacity = IsEnabled ? 1.0 : 0.45; };
            }

            public void SetCheckedSilently(bool value)
            {
                _isChecked = value;
                UpdateVisual(false);
            }

            public void SetAccent(WpfM.Brush accent)
            {
                _accent = accent ?? FreezeBrush(FallbackAccent);
                UpdateVisual(false);
            }

            private void UpdateVisual(bool animate)
            {
                _track.Background = _isChecked ? _accent : FreezeBrush(WpfM.Color.FromRgb(0x2B, 0x31, 0x42));
                _track.BorderBrush = _isChecked ? _accent : FreezeBrush(WpfM.Color.FromRgb(0x41, 0x4B, 0x63));
                double target = _isChecked ? 18.0 : 0.0;
                if (animate)
                {
                    WpfA.DoubleAnimation anim = new WpfA.DoubleAnimation(target, TimeSpan.FromMilliseconds(140));
                    WpfA.CubicEase ease = new WpfA.CubicEase();
                    ease.EasingMode = WpfA.EasingMode.EaseOut;
                    anim.EasingFunction = ease;
                    _knobTx.BeginAnimation(WpfM.TranslateTransform.XProperty, anim);
                }
                else
                {
                    _knobTx.BeginAnimation(WpfM.TranslateTransform.XProperty, null);
                    _knobTx.X = target;
                }
            }
        }

        public sealed class SegmentedControl : WpfC.Border
        {
            private readonly WpfC.Border[] _pills;
            private readonly WpfC.TextBlock[] _labels;
            private readonly Action<int> _onChanged;
            private WpfM.Brush _accent;
            private int _selectedIndex;

            public int SelectedIndex { get { return _selectedIndex; } }

            public SegmentedControl(string[] options, int selectedIdx, WpfM.Brush accent, Action<int> onChanged)
            {
                _onChanged = onChanged;
                _accent = accent ?? FreezeBrush(FallbackAccent);
                _selectedIndex = Math.Max(0, Math.Min((options != null ? options.Length : 1) - 1, selectedIdx));

                Background = BrBgInput;
                BorderBrush = BrBorderSubtle;
                BorderThickness = new Wpf.Thickness(1);
                CornerRadius = new Wpf.CornerRadius(7);
                Padding = new Wpf.Thickness(2);

                WpfP.UniformGrid grid = new WpfP.UniformGrid();
                grid.Rows = 1;
                int count = options != null ? options.Length : 0;
                _pills = new WpfC.Border[count];
                _labels = new WpfC.TextBlock[count];

                for (int i = 0; i < count; i++)
                {
                    int idx = i;
                    WpfC.TextBlock txt = new WpfC.TextBlock();
                    txt.Text = options[i];
                    txt.FontFamily = UiFont;
                    txt.FontSize = 11.6;
                    txt.HorizontalAlignment = Wpf.HorizontalAlignment.Center;
                    txt.VerticalAlignment = Wpf.VerticalAlignment.Center;
                    txt.TextTrimming = Wpf.TextTrimming.CharacterEllipsis;

                    WpfC.Border pill = new WpfC.Border();
                    pill.CornerRadius = new Wpf.CornerRadius(5);
                    pill.Padding = new Wpf.Thickness(8, 5, 8, 5);
                    pill.Cursor = WpfInput.Cursors.Hand;
                    pill.Child = txt;
                    pill.MouseLeftButtonDown += delegate(object s, WpfInput.MouseButtonEventArgs e)
                    {
                        if (!IsEnabled) return;
                        if (_selectedIndex != idx)
                        {
                            _selectedIndex = idx;
                            UpdateVisual();
                            if (_onChanged != null) _onChanged(idx);
                        }
                        e.Handled = true;
                    };

                    _pills[i] = pill;
                    _labels[i] = txt;
                    grid.Children.Add(pill);
                }

                Child = grid;
                UpdateVisual();
                IsEnabledChanged += delegate { Opacity = IsEnabled ? 1.0 : 0.45; };
            }

            public void SetSelectedIndexSilently(int idx)
            {
                if (_pills.Length == 0) return;
                _selectedIndex = Math.Max(0, Math.Min(_pills.Length - 1, idx));
                UpdateVisual();
            }

            public void SetAccent(WpfM.Brush accent)
            {
                _accent = accent ?? FreezeBrush(FallbackAccent);
                UpdateVisual();
            }

            private void UpdateVisual()
            {
                WpfM.Color ac = FallbackAccent;
                WpfM.SolidColorBrush scb = _accent as WpfM.SolidColorBrush;
                if (scb != null) ac = scb.Color;
                WpfM.Brush activeBg = FreezeBrush(WpfM.Color.FromArgb(62, ac.R, ac.G, ac.B));
                WpfM.Brush activeBd = FreezeBrush(WpfM.Color.FromArgb(145, ac.R, ac.G, ac.B));

                for (int i = 0; i < _pills.Length; i++)
                {
                    bool act = (i == _selectedIndex);
                    _pills[i].Background = act ? activeBg : BrTransparent;
                    _pills[i].BorderBrush = act ? activeBd : BrTransparent;
                    _pills[i].BorderThickness = new Wpf.Thickness(1);
                    _labels[i].Foreground = act ? BrTextPrimary : BrTextSecondary;
                    _labels[i].FontWeight = act ? Wpf.FontWeights.SemiBold : Wpf.FontWeights.Normal;
                }
            }
        }

        public static SegmentedControl MakeSegmentedControl(string[] options, int selectedIdx, Action<int> onChanged)
        {
            return new SegmentedControl(options, selectedIdx, FreezeBrush(FallbackAccent), onChanged);
        }

        public static WpfC.Border MakeThemeTile(ColorTheme theme, bool isSelected, WpfM.Brush accent, Action onClick)
        {
            WpfC.StackPanel dots = new WpfC.StackPanel();
            dots.Orientation = WpfC.Orientation.Horizontal;
            dots.Margin = new Wpf.Thickness(0, 0, 8, 0);
            dots.VerticalAlignment = Wpf.VerticalAlignment.Center;

            Gdi.Color[] cols = new Gdi.Color[] { theme.Pupil, theme.Iris, theme.Sclera };
            for (int i = 0; i < 3; i++)
            {
                WpfS.Ellipse dot = new WpfS.Ellipse();
                dot.Width = 10;
                dot.Height = 10;
                dot.Fill = FreezeBrush(ToWpfColor(cols[i]));
                dot.Stroke = FreezeBrush(WpfM.Color.FromArgb(110, 255, 255, 255));
                dot.StrokeThickness = 0.8;
                dot.Margin = new Wpf.Thickness(i == 0 ? 0 : -2, 0, 0, 0);
                dots.Children.Add(dot);
            }

            WpfC.TextBlock lbl = new WpfC.TextBlock();
            lbl.Text = theme.Name;
            lbl.FontFamily = UiFont;
            lbl.FontSize = 11.4;
            lbl.Foreground = isSelected ? BrTextPrimary : FreezeBrush(WpfM.Color.FromRgb(0xD4, 0xDA, 0xE8));
            lbl.VerticalAlignment = Wpf.VerticalAlignment.Center;
            lbl.TextTrimming = Wpf.TextTrimming.CharacterEllipsis;

            WpfC.DockPanel row = new WpfC.DockPanel();
            WpfC.DockPanel.SetDock(dots, WpfC.Dock.Left);
            row.Children.Add(dots);
            row.Children.Add(lbl);

            WpfC.Border bd = new WpfC.Border();
            bd.Background = isSelected ? FreezeBrush(WpfM.Color.FromRgb(0x26, 0x2F, 0x42)) : BrBgInput;
            bd.BorderBrush = isSelected ? (accent ?? FreezeBrush(FallbackAccent)) : BrBorderSubtle;
            bd.BorderThickness = new Wpf.Thickness(1);
            bd.CornerRadius = new Wpf.CornerRadius(7);
            bd.Padding = new Wpf.Thickness(9, 7, 9, 7);
            bd.Cursor = WpfInput.Cursors.Hand;
            bd.ToolTip = theme.Name;
            bd.Child = row;

            bd.MouseEnter += delegate { if (!isSelected) bd.Background = BrBgHover; };
            bd.MouseLeave += delegate { if (!isSelected) bd.Background = BrBgInput; };
            bd.MouseLeftButtonDown += delegate(object s, WpfInput.MouseButtonEventArgs e)
            {
                if (onClick != null) onClick();
                e.Handled = true;
            };
            return bd;
        }

        public sealed class WpfColorRainbowSlider : WpfC.Border
        {
            private bool _hasWhiteZone;
            private double _pos = 0.0;
            private Gdi.Color _selectedColor = Gdi.Color.FromArgb(255, 255, 30, 30);
            private bool _dragging = false;

            private readonly WpfC.Border _track;
            private readonly WpfC.Canvas _overlay;
            private readonly WpfS.Ellipse _knobOuter;
            private readonly WpfS.Ellipse _knobInner;

            public event EventHandler ColorChanged;
            public Gdi.Color SelectedColor { get { return _selectedColor; } }

            public WpfColorRainbowSlider(bool hasWhiteZone)
            {
                _hasWhiteZone = hasWhiteZone;
                _selectedColor = hasWhiteZone ? Gdi.Color.White : Gdi.Color.FromArgb(255, 255, 30, 30);
                Height = 26;
                Background = BrTransparent;
                Cursor = WpfInput.Cursors.Hand;

                WpfC.Grid g = new WpfC.Grid();

                _track = new WpfC.Border();
                _track.Height = 10;
                _track.CornerRadius = new Wpf.CornerRadius(5);
                _track.BorderBrush = FreezeBrush(WpfM.Color.FromArgb(90, 255, 255, 255));
                _track.BorderThickness = new Wpf.Thickness(1);
                _track.Margin = new Wpf.Thickness(8, 0, 8, 0);
                _track.VerticalAlignment = Wpf.VerticalAlignment.Center;
                RebuildGradient();
                g.Children.Add(_track);

                _overlay = new WpfC.Canvas();
                _overlay.IsHitTestVisible = false;

                _knobOuter = new WpfS.Ellipse();
                _knobOuter.Width = 16;
                _knobOuter.Height = 16;
                _knobOuter.Fill = BrWhite;
                _knobOuter.Stroke = FreezeBrush(BgBase);
                _knobOuter.StrokeThickness = 1.6;

                _knobInner = new WpfS.Ellipse();
                _knobInner.Width = 10;
                _knobInner.Height = 10;
                _knobInner.Fill = FreezeBrush(ToWpfColor(_selectedColor));

                _overlay.Children.Add(_knobOuter);
                _overlay.Children.Add(_knobInner);
                g.Children.Add(_overlay);

                Child = g;

                SizeChanged += delegate { PositionKnob(); };
                MouseLeftButtonDown += OnDown;
                MouseMove += OnMove;
                MouseLeftButtonUp += OnUp;
                PositionKnob();
            }

            public void SetWhiteZone(bool hasWhiteZone)
            {
                if (_hasWhiteZone == hasWhiteZone) return;
                _hasWhiteZone = hasWhiteZone;
                RebuildGradient();
                SetColorSilently(_selectedColor);
            }

            private void RebuildGradient()
            {
                WpfM.LinearGradientBrush lg = new WpfM.LinearGradientBrush();
                lg.StartPoint = new Wpf.Point(0, 0.5);
                lg.EndPoint = new Wpf.Point(1, 0.5);
                if (_hasWhiteZone)
                {
                    lg.GradientStops.Add(new WpfM.GradientStop(WpfM.Colors.White, 0.0));
                    lg.GradientStops.Add(new WpfM.GradientStop(WpfM.Colors.White, 0.11));
                    for (int i = 0; i <= 12; i++)
                    {
                        double t = i / 12.0;
                        Gdi.Color c = HsvToColor(t * 360.0, 0.78, 1.0);
                        lg.GradientStops.Add(new WpfM.GradientStop(ToWpfColor(c), 0.12 + t * 0.88));
                    }
                }
                else
                {
                    for (int i = 0; i <= 12; i++)
                    {
                        double t = i / 12.0;
                        Gdi.Color c = HsvToColor(t * 360.0, 0.95, 1.0);
                        lg.GradientStops.Add(new WpfM.GradientStop(ToWpfColor(c), t));
                    }
                }
                lg.Freeze();
                _track.Background = lg;
            }

            public void SetColorSilently(Gdi.Color col)
            {
                _selectedColor = col;
                double h, s, v;
                ColorToHsv(col, out h, out s, out v);
                if (_hasWhiteZone)
                    _pos = (s < 0.12 && v > 0.85) ? 0.05 : 0.14 + (h / 360.0) * 0.86;
                else
                    _pos = h / 360.0;
                PositionKnob();
            }

            private void PositionKnob()
            {
                double w = Math.Max(1.0, ActualWidth - 16.0);
                double cx = 8.0 + _pos * w;
                double cy = (ActualHeight > 0 ? ActualHeight : Height) * 0.5;
                WpfC.Canvas.SetLeft(_knobOuter, cx - 8.0);
                WpfC.Canvas.SetTop(_knobOuter, cy - 8.0);
                WpfC.Canvas.SetLeft(_knobInner, cx - 5.0);
                WpfC.Canvas.SetTop(_knobInner, cy - 5.0);
                _knobInner.Fill = FreezeBrush(ToWpfColor(_selectedColor));
            }

            private void UpdateFromPoint(double x)
            {
                double w = Math.Max(1.0, ActualWidth - 16.0);
                double p = Math.Max(0.0, Math.Min(1.0, (x - 8.0) / w));
                _pos = p;
                if (_hasWhiteZone)
                    _selectedColor = (p < 0.12) ? Gdi.Color.White : HsvToColor(((p - 0.12) / 0.88) * 360.0, 0.72, 1.0);
                else
                    _selectedColor = HsvToColor(p * 360.0, 0.94, 1.0);
                PositionKnob();
                if (ColorChanged != null) ColorChanged(this, EventArgs.Empty);
            }

            private void OnDown(object sender, WpfInput.MouseButtonEventArgs e)
            {
                _dragging = true;
                CaptureMouse();
                UpdateFromPoint(e.GetPosition(this).X);
                e.Handled = true;
            }

            private void OnMove(object sender, WpfInput.MouseEventArgs e)
            {
                if (_dragging) UpdateFromPoint(e.GetPosition(this).X);
            }

            private void OnUp(object sender, WpfInput.MouseButtonEventArgs e)
            {
                if (_dragging)
                {
                    _dragging = false;
                    ReleaseMouseCapture();
                }
            }
        }

        public static WpfI.BitmapImage LoadFrozenBitmapFromFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    WpfI.BitmapImage bi = new WpfI.BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = WpfI.BitmapCacheOption.OnLoad;
                    bi.StreamSource = ms;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            catch { return null; }
        }

        public static WpfI.BitmapSource GdiBitmapToBitmapSource(Gdi.Bitmap bmp)
        {
            if (bmp == null) return null;
            int w = bmp.Width, h = bmp.Height;
            GdiImg.BitmapData bd = bmp.LockBits(
                new Gdi.Rectangle(0, 0, w, h),
                GdiImg.ImageLockMode.ReadOnly,
                GdiImg.PixelFormat.Format32bppArgb);
            try
            {
                int stride = Math.Abs(bd.Stride);
                int byteLen = stride * h;
                byte[] buf = new byte[byteLen];
                Marshal.Copy(bd.Scan0, buf, 0, byteLen);
                WpfI.BitmapSource src = WpfI.BitmapSource.Create(
                    w, h, 96.0, 96.0, WpfM.PixelFormats.Bgra32, null, buf, stride);
                src.Freeze();
                return src;
            }
            finally
            {
                bmp.UnlockBits(bd);
            }
        }
    }
}
