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
    private enum TaskbarSystemState
    {
        Desktop = 0,
        VisibleWindow = 1,
        MaximizedWindow = 2,
        StartOpened = 3,
        SearchOpened = 4,
        BatterySaver = 5
    }

    private enum TaskbarAccentStyle
    {
        Clear = 0,
        Blur = 1,
        Acrylic = 2,
        SolidTint = 3,
        EyeSyncAcrylic = 4,
        NormalWindows = 5
    }

    private sealed class TaskbarStateRule
    {
        public bool Enabled;
        public TaskbarAccentStyle Style;
        public Color TintColor;
        public byte Alpha;
        public bool HideBorderLine;

        public TaskbarStateRule(bool enabled, TaskbarAccentStyle style, Color tint, byte alpha, bool hideLine)
        {
            Enabled = enabled; Style = style; TintColor = tint; Alpha = alpha; HideBorderLine = hideLine;
        }
    }

    private sealed class ColorTheme
    {
        public string Name;
        public Color Pupil;
        public Color Iris;
        public Color Sclera;
        public Color Eyelid;
        public bool BuiltIn;

        public ColorTheme(string name, Color pupil, Color eye, bool builtIn)
        {
            Name = name; Pupil = pupil; Iris = eye; Sclera = eye; Eyelid = eye; BuiltIn = builtIn;
        }

        public ColorTheme(string name, Color pupil, Color iris, Color sclera, Color eyelid, bool builtIn)
        {
            Name = name; Pupil = pupil; Iris = iris; Sclera = sclera; Eyelid = eyelid; BuiltIn = builtIn;
        }
    }

    private sealed class AppSettings
    {
        public string Language = "auto";
        public int MonitorMode = 0;
        public int TargetFps = 165;
        public bool AdaptiveIdleFps = true;
        public Color PupilColor = Color.FromArgb(255, 255, 30, 30);
        public Color IrisColor = Color.White;
        public Color ScleraColor = Color.White;
        public Color EyelidColor = Color.White;
        public int EyeBrightnessPct = 100;
        public bool PairOfEyes = true;
        public bool HideDesktopIcons = false;
        public int GridDensity = 1;
        public int HybridBackdropPct = 22;
        public int LimbalRingPct = 45;
        public int CatchlightStyle = 1;
        public bool WakeAnimation = true;
        public bool UseCustomIris = false;
        public bool CustomIrisTrueColor = true;
        public bool CustomIrisDarkPupil = true;
        public bool CatPupilMode = false;
        public bool EyelashesEnabled = true;
        public int EyelashVariant = 0;
        public int CharSetMode = 0;
        public string CustomCharText = "01";
        public bool LiveReflexes = true;
        public List<ColorTheme> CustomThemes = new List<ColorTheme>();

        public readonly TaskbarStateRule[] TaskbarRules = new TaskbarStateRule[6];
        public bool TaskbarMacOsDock = false;
        public bool TaskbarMacOsAnim = false;
        public bool TaskbarDockExpandOnMax = true;
        public bool TaskbarHideCompletely = false;
        public bool TaskbarRevealOnHover = true;

        private static string SettingsPath { get { return Path.Combine(AppDataDir, "settings_v16.ini"); } }

        public AppSettings()
        {
            ApplyTaskbarPresetCleanEye();
        }

        public void ApplyTaskbarPresetCleanEye()
        {
            TaskbarRules[(int)TaskbarSystemState.Desktop] = new TaskbarStateRule(true, TaskbarAccentStyle.Clear, Color.Black, 0, true);
            TaskbarRules[(int)TaskbarSystemState.VisibleWindow] = new TaskbarStateRule(false, TaskbarAccentStyle.Blur, Color.FromArgb(255, 20, 24, 34), 140, true);
            TaskbarRules[(int)TaskbarSystemState.MaximizedWindow] = new TaskbarStateRule(true, TaskbarAccentStyle.Acrylic, Color.FromArgb(255, 18, 20, 28), 185, true);
            TaskbarRules[(int)TaskbarSystemState.StartOpened] = new TaskbarStateRule(true, TaskbarAccentStyle.Acrylic, Color.FromArgb(255, 20, 22, 30), 205, false);
            TaskbarRules[(int)TaskbarSystemState.SearchOpened] = new TaskbarStateRule(true, TaskbarAccentStyle.Acrylic, Color.FromArgb(255, 20, 22, 30), 205, false);
            TaskbarRules[(int)TaskbarSystemState.BatterySaver] = new TaskbarStateRule(true, TaskbarAccentStyle.NormalWindows, Color.Black, 255, false);
        }

        public void ApplyTaskbarPresetFullClear()
        {
            for (int i = 0; i < 6; i++)
                TaskbarRules[i] = new TaskbarStateRule(i == 0, TaskbarAccentStyle.Clear, Color.Black, 0, true);
        }

        public void ApplyTaskbarPresetFullTransparent()
        {
            TaskbarRules[(int)TaskbarSystemState.Desktop] = new TaskbarStateRule(true, TaskbarAccentStyle.Clear, Color.Black, 0, true);
            TaskbarRules[(int)TaskbarSystemState.VisibleWindow] = new TaskbarStateRule(true, TaskbarAccentStyle.Clear, Color.Black, 0, true);
            TaskbarRules[(int)TaskbarSystemState.MaximizedWindow] = new TaskbarStateRule(true, TaskbarAccentStyle.Clear, Color.Black, 0, true);
            TaskbarRules[(int)TaskbarSystemState.StartOpened] = new TaskbarStateRule(true, TaskbarAccentStyle.Clear, Color.Black, 0, true);
            TaskbarRules[(int)TaskbarSystemState.SearchOpened] = new TaskbarStateRule(true, TaskbarAccentStyle.Clear, Color.Black, 0, true);
            TaskbarRules[(int)TaskbarSystemState.BatterySaver] = new TaskbarStateRule(true, TaskbarAccentStyle.NormalWindows, Color.Black, 255, true);
            TaskbarMacOsDock = false;
        }

        public void ApplyTaskbarPresetEyeSync()
        {
            TaskbarRules[(int)TaskbarSystemState.Desktop] = new TaskbarStateRule(true, TaskbarAccentStyle.Clear, Color.Black, 0, true);
            TaskbarRules[(int)TaskbarSystemState.VisibleWindow] = new TaskbarStateRule(true, TaskbarAccentStyle.EyeSyncAcrylic, PupilColor, 150, true);
            TaskbarRules[(int)TaskbarSystemState.MaximizedWindow] = new TaskbarStateRule(true, TaskbarAccentStyle.EyeSyncAcrylic, PupilColor, 195, true);
            TaskbarRules[(int)TaskbarSystemState.StartOpened] = new TaskbarStateRule(true, TaskbarAccentStyle.EyeSyncAcrylic, PupilColor, 210, false);
            TaskbarRules[(int)TaskbarSystemState.SearchOpened] = new TaskbarStateRule(true, TaskbarAccentStyle.EyeSyncAcrylic, PupilColor, 210, false);
            TaskbarRules[(int)TaskbarSystemState.BatterySaver] = new TaskbarStateRule(true, TaskbarAccentStyle.NormalWindows, Color.Black, 255, false);
        }

        public static List<ColorTheme> GetBuiltInThemes()
        {
            return new List<ColorTheme>
            {
                new ColorTheme("Klasyczny (Czerwony)", Color.FromArgb(255, 0xFF, 0x1E, 0x1E), Color.FromArgb(255, 0xFF, 0xFF, 0xFF), Color.FromArgb(255, 0xFF, 0xFF, 0xFF), Color.FromArgb(255, 0xFF, 0xFF, 0xFF), true),
                new ColorTheme("Ludzkie - Lodowy Blekit", Color.FromArgb(255, 0x0A, 0x0C, 0x10), Color.FromArgb(255, 0x6A, 0xA8, 0xD8), Color.FromArgb(255, 0xF0, 0xF4, 0xFA), Color.FromArgb(255, 0xC8, 0xCD, 0xD6), true),
                new ColorTheme("Ludzkie - Szmaragdowe", Color.FromArgb(255, 0x08, 0x0C, 0x0A), Color.FromArgb(255, 0x2E, 0xB8, 0x72), Color.FromArgb(255, 0xF2, 0xF6, 0xF4), Color.FromArgb(255, 0xD2, 0xCE, 0xC8), true),
                new ColorTheme("Ludzkie - Piwne / Bursztyn", Color.FromArgb(255, 0x0A, 0x08, 0x06), Color.FromArgb(255, 0xC9, 0x8A, 0x32), Color.FromArgb(255, 0xF4, 0xF0, 0xEA), Color.FromArgb(255, 0xD4, 0xC6, 0xB8), true),
                new ColorTheme("Ludzkie - Gleboki Braz", Color.FromArgb(255, 0x08, 0x06, 0x05), Color.FromArgb(255, 0x7E, 0x4C, 0x28), Color.FromArgb(255, 0xF2, 0xEE, 0xEA), Color.FromArgb(255, 0xCE, 0xBF, 0xA8), true),
                new ColorTheme("Ludzkie - Stalowy Szary", Color.FromArgb(255, 0x09, 0x0B, 0x0E), Color.FromArgb(255, 0x8E, 0xA3, 0xB5), Color.FromArgb(255, 0xF2, 0xF4, 0xF8), Color.FromArgb(255, 0xC8, 0xCC, 0xD4), true),
                new ColorTheme("Cyber Cyjan", Color.FromArgb(255, 0x00, 0xE6, 0xFF), Color.FromArgb(255, 0xD7, 0xF5, 0xFF), Color.FromArgb(255, 0xD7, 0xF5, 0xFF), Color.FromArgb(255, 0xB8, 0xDC, 0xE8), true),
                new ColorTheme("Matrix Zielony", Color.FromArgb(255, 0x28, 0xFF, 0x5A), Color.FromArgb(255, 0xC3, 0xFF, 0xD2), Color.FromArgb(255, 0xB8, 0xF2, 0xC6), Color.FromArgb(255, 0x98, 0xD4, 0xAA), true),
                new ColorTheme("Neon Fiolet", Color.FromArgb(255, 0xC3, 0x41, 0xFF), Color.FromArgb(255, 0xEE, 0xDC, 0xFF), Color.FromArgb(255, 0xE8, 0xDC, 0xFF), Color.FromArgb(255, 0xC4, 0xB2, 0xDE), true),
                new ColorTheme("Zloty Krol", Color.FromArgb(255, 0xFF, 0xBE, 0x19), Color.FromArgb(255, 0xFF, 0xF4, 0xD6), Color.FromArgb(255, 0xFB, 0xF4, 0xE0), Color.FromArgb(255, 0xD8, 0xCC, 0xB0), true),
                new ColorTheme("Karmazyn Full", Color.FromArgb(255, 0xFF, 0x18, 0x34), Color.FromArgb(255, 0xFF, 0xAF, 0xB9), Color.FromArgb(255, 0xFF, 0xE6, 0xEA), Color.FromArgb(255, 0xD8, 0xAA, 0xB4), true),
                new ColorTheme("Anime - Sharingan", Color.FromArgb(255, 0x10, 0x02, 0x04), Color.FromArgb(255, 0xE6, 0x12, 0x24), Color.FromArgb(255, 0xF4, 0xF4, 0xF4), Color.FromArgb(255, 0xB4, 0xBA, 0xC6), true),
                new ColorTheme("Anime - Rinnegan", Color.FromArgb(255, 0x18, 0x10, 0x22), Color.FromArgb(255, 0x9B, 0x78, 0xD8), Color.FromArgb(255, 0xCF, 0xC2, 0xEA), Color.FromArgb(255, 0x9A, 0x8F, 0xB2), true),
                new ColorTheme("Demon - Ogien", Color.FromArgb(255, 0xFF, 0xD0, 0x20), Color.FromArgb(255, 0xFF, 0x3C, 0x10), Color.FromArgb(255, 0x5A, 0x24, 0x18), Color.FromArgb(255, 0x78, 0x68, 0x62), true),
                new ColorTheme("Duch / Aniol", Color.FromArgb(255, 0xFF, 0xFF, 0xFF), Color.FromArgb(255, 0x9E, 0xE8, 0xFF), Color.FromArgb(255, 0xE2, 0xF4, 0xFF), Color.FromArgb(255, 0xBC, 0xCB, 0xD8), true),
                new ColorTheme("Syntetyk / Blade", Color.FromArgb(255, 0x00, 0xFF, 0xD5), Color.FromArgb(255, 0x0A, 0x6C, 0x7A), Color.FromArgb(255, 0x6E, 0x8A, 0x98), Color.FromArgb(255, 0x8E, 0xA0, 0xAA), true)
            };
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(SettingsPath)) return s;
                bool hasLegacyEye = false;
                Color legacyEye = Color.White;
                bool hasIris = false, hasSclera = false, hasEyelid = false;
                string[] lines = File.ReadAllLines(SettingsPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    int iv; Color cv;
                    if (k == "Language" && !string.IsNullOrEmpty(v)) s.Language = v;
                    else if (k == "MonitorMode" && int.TryParse(v, out iv)) s.MonitorMode = Math.Max(0, iv);
                    else if (k == "TargetFps" && int.TryParse(v, out iv)) s.TargetFps = (iv == 30 || iv == 60 || iv == 120 || iv == 165 || iv == 240) ? iv : 165;
                    else if (k == "AdaptiveIdleFps") s.AdaptiveIdleFps = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "PupilColor" && TryParseHexColor(v, out cv)) s.PupilColor = cv;
                    else if (k == "EyeColor" && TryParseHexColor(v, out cv)) { legacyEye = cv; hasLegacyEye = true; }
                    else if (k == "IrisColor" && TryParseHexColor(v, out cv)) { s.IrisColor = cv; hasIris = true; }
                    else if (k == "ScleraColor" && TryParseHexColor(v, out cv)) { s.ScleraColor = cv; hasSclera = true; }
                    else if (k == "EyelidColor" && TryParseHexColor(v, out cv)) { s.EyelidColor = cv; hasEyelid = true; }
                    else if (k == "EyeBrightnessPct" && int.TryParse(v, out iv)) s.EyeBrightnessPct = Math.Max(30, Math.Min(100, iv));
                    else if (k == "PairOfEyes") s.PairOfEyes = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "HideDesktopIcons") s.HideDesktopIcons = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "GridDensity" && int.TryParse(v, out iv)) s.GridDensity = Math.Max(0, Math.Min(2, iv));
                    else if (k == "HybridBackdropPct" && int.TryParse(v, out iv)) s.HybridBackdropPct = Math.Max(0, Math.Min(45, iv));
                    else if (k == "LimbalRingPct" && int.TryParse(v, out iv)) s.LimbalRingPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "CatchlightStyle" && int.TryParse(v, out iv)) s.CatchlightStyle = Math.Max(0, Math.Min(2, iv));
                    else if (k == "WakeAnimation") s.WakeAnimation = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "UseCustomIris") s.UseCustomIris = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "CustomIrisTrueColor") s.CustomIrisTrueColor = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "CustomIrisDarkPupil") s.CustomIrisDarkPupil = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "CatPupilMode") s.CatPupilMode = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "EyelashesEnabled") s.EyelashesEnabled = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "EyelashVariant" && int.TryParse(v, out iv)) s.EyelashVariant = Math.Max(0, Math.Min(4, iv));
                    else if (k == "CharSetMode" && int.TryParse(v, out iv)) s.CharSetMode = Math.Max(0, Math.Min(3, iv));
                    else if (k == "CustomCharText")
                    {
                        string ct = v.Replace("\r", "").Replace("\n", "").Replace("\t", "");
                        if (ct.Length > 32) ct = ct.Substring(0, 32);
                        s.CustomCharText = string.IsNullOrEmpty(ct) ? "01" : ct;
                    }
                    else if (k == "LiveReflexes") s.LiveReflexes = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "TaskbarMacOsDock") s.TaskbarMacOsDock = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "TaskbarMacOsAnim") s.TaskbarMacOsAnim = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "TaskbarDockExpandOnMax") s.TaskbarDockExpandOnMax = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "TaskbarHideCompletely") s.TaskbarHideCompletely = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "TaskbarRevealOnHover") s.TaskbarRevealOnHover = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "CustomTheme")
                    {
                        string[] parts = v.Split('|');
                        Color pCol, iCol, scCol, elCol;
                        if (parts.Length == 5 && parts[0].Length > 0 &&
                            TryParseHexColor(parts[1], out pCol) &&
                            TryParseHexColor(parts[2], out iCol) &&
                            TryParseHexColor(parts[3], out scCol) &&
                            TryParseHexColor(parts[4], out elCol))
                        {
                            s.CustomThemes.Add(new ColorTheme(parts[0], pCol, iCol, scCol, elCol, false));
                        }
                        else if (parts.Length == 3 && parts[0].Length > 0 &&
                            TryParseHexColor(parts[1], out pCol) &&
                            TryParseHexColor(parts[2], out iCol))
                        {
                            s.CustomThemes.Add(new ColorTheme(parts[0], pCol, iCol, false));
                        }
                    }
                    else if (k.StartsWith("TaskbarRule_"))
                    {
                        int idx;
                        if (int.TryParse(k.Substring(12), out idx) && idx >= 0 && idx < 6)
                        {
                            string[] p = v.Split('|');
                            int st, al; Color tc;
                            if (p.Length == 5 && int.TryParse(p[1], out st) && TryParseHexColor(p[2], out tc) && int.TryParse(p[3], out al))
                            {
                                s.TaskbarRules[idx] = new TaskbarStateRule(
                                    idx == 0 || p[0] == "1",
                                    (TaskbarAccentStyle)Math.Max(0, Math.Min(5, st)),
                                    tc,
                                    ClampByte(al),
                                    p[4] == "1");
                            }
                        }
                    }
                }
                if (hasLegacyEye)
                {
                    if (!hasIris) s.IrisColor = legacyEye;
                    if (!hasSclera) s.ScleraColor = legacyEye;
                    if (!hasEyelid) s.EyelidColor = legacyEye;
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Language=" + (string.IsNullOrEmpty(Language) ? "auto" : Language));
                sb.AppendLine("MonitorMode=" + MonitorMode);
                sb.AppendLine("TargetFps=" + TargetFps);
                sb.AppendLine("AdaptiveIdleFps=" + (AdaptiveIdleFps ? "1" : "0"));
                sb.AppendLine("PupilColor=" + ColorToHex(PupilColor));
                sb.AppendLine("IrisColor=" + ColorToHex(IrisColor));
                sb.AppendLine("ScleraColor=" + ColorToHex(ScleraColor));
                sb.AppendLine("EyelidColor=" + ColorToHex(EyelidColor));
                sb.AppendLine("EyeBrightnessPct=" + EyeBrightnessPct);
                sb.AppendLine("PairOfEyes=" + (PairOfEyes ? "1" : "0"));
                sb.AppendLine("HideDesktopIcons=" + (HideDesktopIcons ? "1" : "0"));
                sb.AppendLine("GridDensity=" + Math.Max(0, Math.Min(2, GridDensity)));
                sb.AppendLine("HybridBackdropPct=" + Math.Max(0, Math.Min(45, HybridBackdropPct)));
                sb.AppendLine("LimbalRingPct=" + Math.Max(0, Math.Min(100, LimbalRingPct)));
                sb.AppendLine("CatchlightStyle=" + Math.Max(0, Math.Min(2, CatchlightStyle)));
                sb.AppendLine("WakeAnimation=" + (WakeAnimation ? "1" : "0"));
                sb.AppendLine("UseCustomIris=" + (UseCustomIris ? "1" : "0"));
                sb.AppendLine("CustomIrisTrueColor=" + (CustomIrisTrueColor ? "1" : "0"));
                sb.AppendLine("CustomIrisDarkPupil=" + (CustomIrisDarkPupil ? "1" : "0"));
                sb.AppendLine("CatPupilMode=" + (CatPupilMode ? "1" : "0"));
                sb.AppendLine("EyelashesEnabled=" + (EyelashesEnabled ? "1" : "0"));
                sb.AppendLine("EyelashVariant=" + Math.Max(0, Math.Min(4, EyelashVariant)));
                sb.AppendLine("CharSetMode=" + Math.Max(0, Math.Min(3, CharSetMode)));
                string safeChars = (CustomCharText ?? "01").Replace("\r", "").Replace("\n", "").Replace("\t", "");
                if (safeChars.Length > 32) safeChars = safeChars.Substring(0, 32);
                sb.AppendLine("CustomCharText=" + (safeChars.Length == 0 ? "01" : safeChars));
                sb.AppendLine("LiveReflexes=" + (LiveReflexes ? "1" : "0"));
                sb.AppendLine("TaskbarMacOsDock=" + (TaskbarMacOsDock ? "1" : "0"));
                sb.AppendLine("TaskbarMacOsAnim=" + (TaskbarMacOsAnim ? "1" : "0"));
                sb.AppendLine("TaskbarDockExpandOnMax=" + (TaskbarDockExpandOnMax ? "1" : "0"));
                sb.AppendLine("TaskbarHideCompletely=" + (TaskbarHideCompletely ? "1" : "0"));
                sb.AppendLine("TaskbarRevealOnHover=" + (TaskbarRevealOnHover ? "1" : "0"));

                for (int i = 0; i < 6; i++)
                {
                    TaskbarStateRule r = TaskbarRules[i];
                    sb.AppendLine(string.Format("TaskbarRule_{0}={1}|{2}|{3}|{4}|{5}",
                        i, r.Enabled ? "1" : "0", (int)r.Style, ColorToHex(r.TintColor), r.Alpha, r.HideBorderLine ? "1" : "0"));
                }
                for (int i = 0; i < CustomThemes.Count; i++)
                {
                    ColorTheme t = CustomThemes[i];
                    string safeName = t.Name.Replace("|", "-").Replace("\r", "").Replace("\n", "");
                    sb.AppendLine("CustomTheme=" + safeName + "|" + ColorToHex(t.Pupil) + "|" + ColorToHex(t.Iris) + "|" + ColorToHex(t.Sclera) + "|" + ColorToHex(t.Eyelid));
                }
                File.WriteAllText(SettingsPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}
