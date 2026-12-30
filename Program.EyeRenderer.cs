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
    public struct SparseGlyphPx { public byte X; public byte Y; public byte Alpha; }

    private sealed class GlyphAtlas
    {
        public const int BRIGHTNESS_LEVELS = 36;
        public readonly int CellSize;
        public readonly int MaskStride;
        private volatile byte[][] _masks = new byte[6][];
        private volatile SparseGlyphPx[][] _sparseMasks = new SparseGlyphPx[6][];

        public int CharSetMode { get; private set; }
        public int GlyphCount { get; private set; }
        public bool IsDensityMapped { get; private set; }
        public bool IsSequentialText { get; private set; }

        public readonly int[] PupilPaletteR = new int[BRIGHTNESS_LEVELS];
        public readonly int[] PupilPaletteG = new int[BRIGHTNESS_LEVELS];
        public readonly int[] PupilPaletteB = new int[BRIGHTNESS_LEVELS];
        public readonly int[] IrisPaletteR = new int[BRIGHTNESS_LEVELS];
        public readonly int[] IrisPaletteG = new int[BRIGHTNESS_LEVELS];
        public readonly int[] IrisPaletteB = new int[BRIGHTNESS_LEVELS];
        public readonly int[] ScleraPaletteR = new int[BRIGHTNESS_LEVELS];
        public readonly int[] ScleraPaletteG = new int[BRIGHTNESS_LEVELS];
        public readonly int[] ScleraPaletteB = new int[BRIGHTNESS_LEVELS];
        public readonly int[] EyelidPaletteR = new int[BRIGHTNESS_LEVELS];
        public readonly int[] EyelidPaletteG = new int[BRIGHTNESS_LEVELS];
        public readonly int[] EyelidPaletteB = new int[BRIGHTNESS_LEVELS];
        public double BrightnessFactor = 1.0;

        public GlyphAtlas(int cellSize, Color pupil, Color iris, Color sclera, Color eyelid, int brightnessPct)
        {
            CellSize = Math.Max(8, Math.Min(28, cellSize));
            MaskStride = CellSize * CellSize;
            CharSetMode = -1;
            GlyphCount = 2;
            RebuildGlyphs(0, "01");
            RebuildPalettes(pupil, iris, sclera, eyelid, brightnessPct);
        }

        public byte[] GetMask(int glyphIdx, int level)
        {
            int weight = (level > 25) ? 2 : ((level > 12) ? 1 : 0);
            byte[][] masks = _masks;
            int count = GlyphCount;
            if (count <= 0) return masks[weight];
            int gIdx;
            if (IsDensityMapped)
            {
                int l = level;
                if (l < 0) l = 0; else if (l >= BRIGHTNESS_LEVELS) l = BRIGHTNESS_LEVELS - 1;
                gIdx = (l * (count - 1)) / (BRIGHTNESS_LEVELS - 1);
            }
            else
            {
                gIdx = (glyphIdx >= 0 ? glyphIdx : 0) % count;
            }
            int idx = gIdx * 3 + weight;
            if (idx < 0 || idx >= masks.Length) idx = weight;
            return masks[idx];
        }

        public SparseGlyphPx[] GetSparseMask(int glyphIdx, int level)
        {
            int weight = (level > 25) ? 2 : ((level > 12) ? 1 : 0);
            SparseGlyphPx[][] masks = _sparseMasks;
            int count = GlyphCount;
            if (count <= 0) return masks[weight];
            int gIdx;
            if (IsDensityMapped)
            {
                int l = level;
                if (l < 0) l = 0; else if (l >= BRIGHTNESS_LEVELS) l = BRIGHTNESS_LEVELS - 1;
                gIdx = (l * (count - 1)) / (BRIGHTNESS_LEVELS - 1);
            }
            else
            {
                gIdx = (glyphIdx >= 0 ? glyphIdx : 0) % count;
            }
            int idx = gIdx * 3 + weight;
            if (idx < 0 || idx >= masks.Length) idx = weight;
            return masks[idx];
        }

        private SparseGlyphPx[][] BuildSparseMasks(byte[][] masks)
        {
            SparseGlyphPx[][] sparse = new SparseGlyphPx[masks.Length][];
            int cs = CellSize;
            for (int i = 0; i < masks.Length; i++)
            {
                byte[] m = masks[i];
                if (m == null) { sparse[i] = new SparseGlyphPx[0]; continue; }
                int nonZero = 0;
                for (int k = 0; k < m.Length; k++)
                {
                    if (m[k] > 0) nonZero++;
                }
                SparseGlyphPx[] arr = new SparseGlyphPx[nonZero];
                int p = 0;
                for (int y = 0; y < cs; y++)
                {
                    int row = y * cs;
                    for (int x = 0; x < cs; x++)
                    {
                        byte a = m[row + x];
                        if (a > 0)
                        {
                            arr[p].X = (byte)x;
                            arr[p].Y = (byte)y;
                            arr[p].Alpha = a;
                            p++;
                        }
                    }
                }
                sparse[i] = arr;
            }
            return sparse;
        }

        private string CachePath { get { return Path.Combine(AppDataDir, "atlas_v164_" + CellSize + ".bin"); } }

        public void RebuildGlyphs(int charSetMode, string customText)
        {
            int mode = Math.Max(0, Math.Min(3, charSetMode));
            bool density = false;
            bool sequential = false;
            string chars;

            if (mode == 0)
            {
                chars = "01";
            }
            else if (mode == 1)
            {
                chars = "0123456789ABCDEF";
            }
            else if (mode == 2)
            {
                chars = ".,:;+*#%@";
                density = true;
            }
            else
            {
                string raw = (customText ?? "").Replace("\r", "").Replace("\n", "").Replace("\t", "");
                StringBuilder sb = new StringBuilder(raw.Length);
                for (int i = 0; i < raw.Length; i++)
                {
                    if (raw[i] != ' ') sb.Append(raw[i]);
                }
                string cleaned = sb.ToString();
                if (cleaned.Length > 32) cleaned = cleaned.Substring(0, 32);
                chars = cleaned.Length > 0 ? cleaned : "01";
                sequential = (chars.Length > 1);
            }

            if (mode == 0)
            {
                byte[][] cached = TryLoadBinaryCache();
                if (cached != null)
                {
                    _masks = cached;
                    _sparseMasks = BuildSparseMasks(cached);
                    GlyphCount = 2;
                    CharSetMode = 0;
                    IsDensityMapped = false;
                    IsSequentialText = false;
                    return;
                }
            }

            byte[][] built = BuildGlyphMasks(chars);
            _masks = built;
            _sparseMasks = BuildSparseMasks(built);
            GlyphCount = chars.Length;
            CharSetMode = mode;
            IsDensityMapped = density;
            IsSequentialText = sequential;

            if (mode == 0)
            {
                SaveBinaryCache(built);
            }
        }

        private byte[][] TryLoadBinaryCache()
        {
            try
            {
                string p = CachePath;
                int expectedBytes = 4 + 6 * MaskStride;
                if (File.Exists(p))
                {
                    byte[] raw = File.ReadAllBytes(p);
                    if (raw.Length == expectedBytes && raw[0] == (byte)'B' && raw[1] == (byte)'E' && raw[2] == 164 && raw[3] == (byte)CellSize)
                    {
                        byte[][] masks = new byte[6][];
                        for (int i = 0; i < 6; i++)
                        {
                            masks[i] = new byte[MaskStride];
                            Buffer.BlockCopy(raw, 4 + i * MaskStride, masks[i], 0, MaskStride);
                        }
                        return masks;
                    }
                }
            }
            catch { }
            return null;
        }

        private void SaveBinaryCache(byte[][] masks)
        {
            try
            {
                if (masks == null || masks.Length != 6) return;
                byte[] saveBuf = new byte[4 + 6 * MaskStride];
                saveBuf[0] = (byte)'B'; saveBuf[1] = (byte)'E'; saveBuf[2] = 164; saveBuf[3] = (byte)CellSize;
                for (int i = 0; i < 6; i++) Buffer.BlockCopy(masks[i], 0, saveBuf, 4 + i * MaskStride, MaskStride);
                File.WriteAllBytes(CachePath, saveBuf);
            }
            catch { }
        }

        private byte[][] BuildGlyphMasks(string chars)
        {
            int count = chars.Length;
            byte[][] masks = new byte[count * 3][];
            float[] scales = new float[] { 0.78f, 0.88f, 0.98f };
            FontStyle[] styles = new FontStyle[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Bold };

            using (Bitmap bmp = new Bitmap(CellSize, CellSize, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                for (int gi = 0; gi < count; gi++)
                {
                    char ch = chars[gi];
                    string s = ch.ToString();
                    bool useSymbol = (ch > 0x024F);
                    string fontName = useSymbol ? "Segoe UI Symbol" : "Consolas";
                    float extraScale = useSymbol ? 1.05f : 1.0f;

                    for (int w = 0; w < 3; w++)
                    {
                        g.Clear(Color.Black);
                        float pxSz = Math.Max(6f, CellSize * scales[w] * extraScale);
                        using (Font f = new Font(fontName, pxSz, styles[w], GraphicsUnit.Pixel))
                            g.DrawString(s, f, Brushes.White, new RectangleF(0, 0.5f, CellSize, CellSize), sf);

                        byte[] mask = new byte[MaskStride];
                        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, CellSize, CellSize), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        try
                        {
                            byte[] rowBuf = new byte[Math.Abs(bd.Stride)];
                            for (int y = 0; y < CellSize; y++)
                            {
                                Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + y * bd.Stride), rowBuf, 0, rowBuf.Length);
                                int dstOff = y * CellSize;
                                for (int x = 0; x < CellSize; x++)
                                {
                                    byte raw = rowBuf[x * 4 + 1];
                                    if (raw > 0)
                                        mask[dstOff + x] = ClampByte((int)Math.Round(Math.Pow(raw / 255.0, 0.72) * 255.0));
                                }
                            }
                        }
                        finally { bmp.UnlockBits(bd); }
                        masks[gi * 3 + w] = mask;
                    }
                }
            }
            return masks;
        }

        private static void FillStandardPalette(int[] palR, int[] palG, int[] palB, Color col, double br)
        {
            double cr = col.R / 255.0, cg = col.G / 255.0, cb = col.B / 255.0;
            for (int lvl = 0; lvl < BRIGHTNESS_LEVELS; lvl++)
            {
                double t = lvl / (double)(BRIGHTNESS_LEVELS - 1);
                double lum = Math.Pow(t, 1.12) * br;
                palR[lvl] = ClampByte((int)Math.Round(lum * 255.0 * cr));
                palG[lvl] = ClampByte((int)Math.Round(lum * 255.0 * cg));
                palB[lvl] = ClampByte((int)Math.Round(lum * 255.0 * cb));
            }
        }

        public void RebuildPalettes(Color pupil, Color iris, Color sclera, Color eyelid, int brightnessPct)
        {
            double br = Math.Max(0.30, Math.Min(1.0, brightnessPct / 100.0));
            BrightnessFactor = br;

            FillStandardPalette(IrisPaletteR, IrisPaletteG, IrisPaletteB, iris, br);
            FillStandardPalette(ScleraPaletteR, ScleraPaletteG, ScleraPaletteB, sclera, br);
            FillStandardPalette(EyelidPaletteR, EyelidPaletteG, EyelidPaletteB, eyelid, br);

            double pr = pupil.R / 255.0, pg = pupil.G / 255.0, pb = pupil.B / 255.0;
            double pMax = Math.Max(pr, Math.Max(pg, pb));
            for (int lvl = 0; lvl < BRIGHTNESS_LEVELS; lvl++)
            {
                double t = lvl / (double)(BRIGHTNESS_LEVELS - 1);
                double baseP = (0.16 + Math.Pow(t, 0.74) * 0.84) * br;
                double hotWhite = Math.Pow(t, 2.55) * 0.42 * br * pMax;
                PupilPaletteR[lvl] = ClampByte((int)Math.Round((pr * baseP + (1.0 - pr) * hotWhite) * 255.0));
                PupilPaletteG[lvl] = ClampByte((int)Math.Round((pg * baseP + (1.0 - pg) * hotWhite) * 255.0));
                PupilPaletteB[lvl] = ClampByte((int)Math.Round((pb * baseP + (1.0 - pb) * hotWhite) * 255.0));
            }
        }
    }

    private sealed class MonitorEyeSurface : IDisposable
    {
        private const int PROC_IRIS_ANGLES = 256;
        private const int PROC_IRIS_RADII = 64;
        private const int SIN_LUT_SIZE = 256;
        private const int EXP_LUT_SIZE = 1024;
        private const double EXP_LUT_MAX = 8.0;
        private const double EXP_LUT_SCALE = (EXP_LUT_SIZE - 1) / EXP_LUT_MAX;
        private const double BOUND_X = 1.56;
        private const double BOUND_Y = 0.94;
        private const double MAX_GAZE_X = 0.44;
        private const double MAX_GAZE_Y = 0.27;
        private const double BLINK_CLOSE_SEC = 0.070;
        private const double BLINK_OPEN_SEC = 0.145;
        private const int MAX_LASH_STRANDS = 96;

        private struct LashTemplate
        {
            public bool Upper;
            public double T;
            public double Length;
            public double HalfWidth;
            public double Darkness;
            public double Taper;
            public double Sweep;
            public double ArchBend;
        }

        private struct LashStrand
        {
            public double X0, Y0, X1, Y1, X2, Y2, HalfW, Darkness, Taper;
            public bool Upper;
        }

        private static readonly double[] s_irisLut;
        private static readonly double[] s_sinLut;
        private static readonly double[] s_expLut;
        private static readonly double[] s_absCosIrisLut;
        private static readonly double[] s_absSinIrisLut;
        private static volatile CustomIrisData s_customIris;

        public static CustomIrisData ActiveCustomIris
        {
            get { return s_customIris; }
            set { s_customIris = value; }
        }

        public static bool HasCustomIrisAvailable
        {
            get { return s_customIris != null || File.Exists(CustomIrisData.CacheFilePath); }
        }

        public static void EnsureCustomIrisLoaded()
        {
            if (s_customIris == null) s_customIris = CustomIrisData.TryLoadFromDisk();
        }

        static MonitorEyeSurface()
        {
            s_sinLut = new double[SIN_LUT_SIZE];
            for (int i = 0; i < SIN_LUT_SIZE; i++) s_sinLut[i] = Math.Sin((i / (double)SIN_LUT_SIZE) * Math.PI * 2.0);
            s_expLut = new double[EXP_LUT_SIZE];
            for (int i = 0; i < EXP_LUT_SIZE; i++) s_expLut[i] = Math.Exp(-(i / (double)(EXP_LUT_SIZE - 1)) * EXP_LUT_MAX);
            s_absCosIrisLut = new double[CustomIrisData.ANGLES];
            s_absSinIrisLut = new double[CustomIrisData.ANGLES];
            for (int i = 0; i < CustomIrisData.ANGLES; i++)
            {
                double th = (i / (double)CustomIrisData.ANGLES) * Math.PI * 2.0;
                s_absCosIrisLut[i] = Math.Abs(Math.Cos(th));
                s_absSinIrisLut[i] = Math.Abs(Math.Sin(th));
            }
            s_customIris = CustomIrisData.TryLoadFromDisk();

            s_irisLut = new double[PROC_IRIS_ANGLES * PROC_IRIS_RADII];
            string lutCachePath = Path.Combine(AppDataDir, "iris_lut_v16.bin");
            int lutByteLen = s_irisLut.Length * 8;
            try
            {
                if (File.Exists(lutCachePath))
                {
                    byte[] raw = File.ReadAllBytes(lutCachePath);
                    if (raw.Length == 4 + lutByteLen && raw[0] == (byte)'B' && raw[1] == (byte)'E' && raw[2] == (byte)'I' && raw[3] == 16)
                    {
                        Buffer.BlockCopy(raw, 4, s_irisLut, 0, lutByteLen);
                        return;
                    }
                }
            }
            catch { }

            uint rngState = 0x5F3759DFu;
            Func<double> nextRng = delegate
            {
                rngState += 0x6D2B79F5u;
                uint t = rngState;
                t = (t ^ (t >> 15)) * (1u | t);
                t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            };

            double[] fb = new double[PROC_IRIS_ANGLES], ff = new double[PROC_IRIS_ANGLES], cm = new double[PROC_IRIS_ANGLES];
            for (int a = 0; a < PROC_IRIS_ANGLES; a++) { fb[a] = nextRng(); ff[a] = nextRng(); cm[a] = nextRng(); }

            double[] sf = new double[PROC_IRIS_ANGLES], sc = new double[PROC_IRIS_ANGLES];
            int mask = PROC_IRIS_ANGLES - 1;
            for (int a = 0; a < PROC_IRIS_ANGLES; a++)
            {
                sf[a] = (fb[(a - 1) & mask] + fb[a] * 2.0 + fb[(a + 1) & mask]) * 0.25;
                sc[a] = (cm[(a - 2) & mask] + cm[(a - 1) & mask] * 2.0 + cm[a] * 3.0 + cm[(a + 1) & mask] * 2.0 + cm[(a + 2) & mask]) / 9.0;
            }

            for (int a = 0; a < PROC_IRIS_ANGLES; a++)
            {
                double theta = (a / (double)PROC_IRIS_ANGLES) * Math.PI * 2.0;
                double coll = 0.28 + 0.045 * Math.Sin(theta * 5.0 + 0.7) + 0.030 * Math.Cos(theta * 9.0 - 1.2) + 0.018 * Math.Sin(theta * 14.0 + 2.1);
                double spoke = 0.5 + 0.5 * (0.45 * Math.Sin(theta * 36.0 + sf[a] * 2.5) + 0.32 * Math.Cos(theta * 64.0 - sf[a] * 1.8) + 0.23 * Math.Sin(theta * 19.0 + 1.1));
                int rowOff = a * PROC_IRIS_RADII;
                for (int r = 0; r < PROC_IRIS_RADII; r++)
                {
                    double rn = r / (double)(PROC_IRIS_RADII - 1);
                    double val = 0.34 + 0.28 * Math.Sin(rn * Math.PI * 0.92);
                    double fs = Math.Max(0.0, Math.Min(1.0, 0.42 + 0.58 * (spoke * 0.55 + sf[a] * 0.30 + ff[a] * 0.15 + Math.Sin(rn * 10.0 + theta * 3.0) * 0.14)));
                    val *= (0.62 + 0.65 * fs);
                    double dc = rn - coll;
                    val += Math.Exp(-(dc * dc) / 0.0085) * 0.34;
                    if (rn > 0.24 && rn < 0.78)
                    {
                        double cp = Math.Sin(theta * 12.0 + rn * 7.5 + sc[a] * 4.0);
                        if (cp < -0.35) val *= (1.0 - 0.38 * Math.Sin((rn - 0.24) / 0.54 * Math.PI) * (-cp - 0.35) / 0.65);
                    }
                    if (rn > 0.58 && rn < 0.88 && Math.Sin(rn * 42.0 + Math.Sin(theta * 4.0) * 1.4) < -0.5) val *= 0.82;
                    double limbal = rn > 0.76 ? Math.Pow(Math.Max(0.0, 1.0 - (rn - 0.76) / 0.24), 1.45) : 1.0;
                    val *= (0.14 + 0.86 * limbal);
                    if (rn < 0.08) val *= (0.65 + 0.35 * (rn / 0.08));
                    s_irisLut[rowOff + r] = Math.Max(0.04, Math.Min(1.0, val));
                }
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte[] saveBuf = new byte[4 + lutByteLen];
                    saveBuf[0] = (byte)'B'; saveBuf[1] = (byte)'E'; saveBuf[2] = (byte)'I'; saveBuf[3] = 16;
                    Buffer.BlockCopy(s_irisLut, 0, saveBuf, 4, lutByteLen);
                    File.WriteAllBytes(lutCachePath, saveBuf);
                }
                catch { }
            });
        }

        public readonly Rectangle ScreenBounds;
        public readonly int DestX, DestY, BoxW, BoxH;
        public readonly GlyphAtlas Atlas;
        public volatile bool IsOccluded = false;
        public bool WantsFullRefreshRate { get; private set; }
        public int CellCount { get { return _cellCount; } }

        private readonly int _centerXScreen, _centerYScreen;
        private readonly double _normRadius;
        private readonly double _eyeScale, _halfW, _halfH, _eyeballR;
        private readonly bool _mirroredAnatomy;

        private readonly int _cols;
        private readonly double[] _colLidBase, _colUpperArch, _colLowerArch, _colMeetY, _colCreaseBase, _colCreaseArch;
        private readonly bool[] _colInFissure;
        private readonly double[] _colYUpper, _colYLower, _colCreaseY;

        private readonly int _cellCount;
        private readonly double[] _cx, _cy, _envFade, _nx, _ny, _nz, _sclera, _dome, _noise, _phase, _speed, _fadePhase;
        private readonly int[] _cCol, _px, _py, _seqIndex, _randGlyph;
        private readonly bool[] _allowIris;

        private IntPtr _memDc = IntPtr.Zero, _hBmp = IntPtr.Zero, _oldBmp = IntPtr.Zero, _dibBits = IntPtr.Zero;
        private readonly double[] _catPupilLut = new double[CustomIrisData.ANGLES];

        private readonly LashTemplate[] _lashTemplates = new LashTemplate[MAX_LASH_STRANDS];
        private readonly LashStrand[] _lashStrands = new LashStrand[MAX_LASH_STRANDS];
        private int _lashCount = 0;
        private int _builtLashVariant = -1;
        private bool _hasUpperLashes = false, _hasLowerLashes = false;
        private double _upperLashMinX, _upperLashMaxX, _upperLashMinY, _upperLashMaxY;
        private double _lowerLashMinX, _lowerLashMaxX, _lowerLashMinY, _lowerLashMaxY;

        private double _gazeX = 0, _gazeY = 0, _velX = 0, _velY = 0;
        private double _prevDx = 0, _prevDy = 0, _lastMoveSec = 0;
        private double _microX = 0, _microY = 0, _nextMicroSec = 1.6;
        private double _blinkProg = 0, _blinkTimer = 0, _nextBlinkSec = 3.2;
        private int _blinkState = 0;
        private uint _lcg = 0x2468ACE1u;
        private double _flipAccum = 0;

        private bool _hasPrevCursor = false;
        private int _prevCursorX = 0, _prevCursorY = 0;
        private double _pokeCooldownSec = 0.0;
        private double _squintAmt = 0.0;
        private double _stillFocusSec = 0.0;
        private double _pupilReflexOffset = 0.0;

        public MonitorEyeSurface(Rectangle screenBounds, Rectangle virtualOrigin, GlyphAtlas atlas, int seedOffset, bool mirroredAnatomy, int gridDensity)
        {
            ScreenBounds = screenBounds;
            Atlas = atlas;
            _mirroredAnatomy = mirroredAnatomy;
            _lcg ^= (uint)(seedOffset * 2654435761u);

            double maxScaleW = (screenBounds.Width * 0.44) / BOUND_X;
            double maxScaleH = (screenBounds.Height * 0.45) / BOUND_Y;
            double eyeScale = Math.Max(90.0, Math.Min(maxScaleW, maxScaleH));
            _eyeScale = eyeScale;

            int cellSz = atlas.CellSize;
            int pad = cellSz + 8;
            BoxW = Math.Min(screenBounds.Width, (int)Math.Ceiling(2.0 * BOUND_X * eyeScale) + pad * 2);
            BoxH = Math.Min(screenBounds.Height, (int)Math.Ceiling(2.0 * BOUND_Y * eyeScale) + pad * 2);
            DestX = (screenBounds.Left - virtualOrigin.Left) + (screenBounds.Width - BoxW) / 2;
            DestY = (screenBounds.Top - virtualOrigin.Top) + (screenBounds.Height - BoxH) / 2;
            _centerXScreen = screenBounds.Left + screenBounds.Width / 2;
            _centerYScreen = screenBounds.Top + screenBounds.Height / 2;
            _normRadius = Math.Max(eyeScale * 1.85, Math.Min(screenBounds.Width, screenBounds.Height) * 0.46);
            _halfW = BoxW * 0.5;
            _halfH = BoxH * 0.5;
            _eyeballR = 0.96;

            int rows;
            if (gridDensity <= 0)
            {
                _cols = Math.Max(64, Math.Min(104, (int)(BoxW / (cellSz * 0.88))));
                rows = Math.Max(38, Math.Min(60, (int)(BoxH / (cellSz * 0.90))));
            }
            else if (gridDensity >= 2)
            {
                _cols = Math.Max(108, Math.Min(178, (int)(BoxW / (cellSz * 0.78))));
                rows = Math.Max(62, Math.Min(104, (int)(BoxH / (cellSz * 0.80))));
            }
            else
            {
                _cols = Math.Max(84, Math.Min(140, (int)(BoxW / (cellSz * 0.82))));
                rows = Math.Max(48, Math.Min(82, (int)(BoxH / (cellSz * 0.84))));
            }

            _colLidBase = new double[_cols]; _colUpperArch = new double[_cols]; _colLowerArch = new double[_cols];
            _colMeetY = new double[_cols]; _colCreaseBase = new double[_cols]; _colCreaseArch = new double[_cols];
            _colInFissure = new bool[_cols];
            _colYUpper = new double[_cols]; _colYLower = new double[_cols]; _colCreaseY = new double[_cols];

            double[] colX = new double[_cols];
            for (int c = 0; c < _cols; c++)
            {
                double x = (((c + 0.5) / _cols) * 2.0 - 1.0) * BOUND_X;
                colX[c] = x;
                _colInFissure[c] = (x >= -1.0 && x <= 1.0);
                double ax = _mirroredAnatomy ? -x : x;
                double clx = Math.Max(-1.0, Math.Min(1.0, ax));
                double t = (clx + 1.0) * 0.5;
                double bl = 0.055 * (1.0 - t) - 0.035 * t;
                _colLidBase[c] = bl;
                _colUpperArch[c] = Math.Sin(Math.PI * Math.Pow(t, 0.84));
                _colLowerArch[c] = Math.Sin(Math.PI * Math.Pow(t, 1.16));
                _colMeetY[c] = bl + Math.Sin(Math.PI * t) * 0.145;

                double cxc = Math.Max(-1.12, Math.Min(1.12, ax));
                double tc = Math.Max(0.0, Math.Min(1.0, (cxc + 1.12) / 2.24));
                _colCreaseBase[c] = -0.02 * (1.0 - tc) - 0.07 * tc;
                _colCreaseArch[c] = Math.Sin(Math.PI * Math.Pow(tc, 0.88));
            }

            List<double> lcx = new List<double>(), lcy = new List<double>(), lenv = new List<double>();
            List<double> lnx = new List<double>(), lny = new List<double>(), lnz = new List<double>();
            List<double> lscl = new List<double>(), ldom = new List<double>(), lnoi = new List<double>();
            List<double> lph = new List<double>(), lspd = new List<double>(), lfph = new List<double>();
            List<int> lcol = new List<int>(), lpx = new List<int>(), lpy = new List<int>(), lseq = new List<int>(), lrg = new List<int>();
            List<bool> lair = new List<bool>();

            double halfW = BoxW * 0.5, halfH = BoxH * 0.5;
            double eyeballR = 0.96, eyeballR2 = eyeballR * eyeballR, invR = 1.0 / eyeballR;

            for (int r = 0; r < rows; r++)
            {
                double y = (((r + 0.5) / rows) * 2.0 - 1.0) * BOUND_Y;
                double ey = (y + 0.03) / 0.86;
                double ey2 = ey * ey;
                if (ey2 >= 1.0) continue;
                double rowShift = (r % 2 == 0) ? 0.0 : (0.35 / _cols) * 2.0 * BOUND_X;
                int seqInRow = 0;

                for (int c = 0; c < _cols; c++)
                {
                    double x = colX[c] + rowShift;
                    double ex = x / 1.48;
                    double envR2 = ex * ex + ey2;
                    if (envR2 >= 1.0) continue;

                    int px = (int)Math.Round(halfW + x * eyeScale - cellSz * 0.5);
                    int py = (int)Math.Round(halfH + y * eyeScale - cellSz * 0.5);
                    if (px < 0 || py < 0 || px + cellSz > BoxW || py + cellSz > BoxH) continue;

                    double z = Math.Sqrt(Math.Max(0.02, eyeballR2 - (x * x + y * y)));
                    double nx = x * invR, ny = y * invR, nz = z * invR;
                    double ldot = Math.Max(0.0, nx * -0.25 + ny * -0.22 + nz * 0.94);
                    double sclera = (0.42 + 0.54 * Math.Pow(Math.Max(0.0, ldot), 1.12)) * (1.0 - 0.22 * Math.Pow(Math.Abs(x), 2.1));
                    double ax = _mirroredAnatomy ? -x : x;
                    double caruncle = ax < -0.78 ? Math.Min(1.0, (-0.78 - ax) / 0.22) : 0.0;
                    if (caruncle > 0.0) sclera = sclera * (1.0 - caruncle * 0.35) + 0.30 * caruncle;

                    lcx.Add(x); lcy.Add(y); lcol.Add(c); lpx.Add(px); lpy.Add(py);
                    lenv.Add(Math.Pow(1.0 - envR2, 1.35));
                    lnx.Add(nx); lny.Add(ny); lnz.Add(nz);
                    lscl.Add(sclera);
                    lair.Add(caruncle < 0.5);
                    ldom.Add(Math.Max(0.0, 1.0 - (x * x * 0.7 + y * y * 2.2)) * 0.36);
                    lnoi.Add((NextRand01() - 0.5) * 0.06);
                    lph.Add(NextRand01() * SIN_LUT_SIZE);
                    lspd.Add((0.8 + NextRand01() * 1.6) * (SIN_LUT_SIZE / (Math.PI * 2.0)));
                    lfph.Add(NextRand01() * SIN_LUT_SIZE);
                    lseq.Add(seqInRow++);
                    lrg.Add((int)(NextRand01() * 256.0));
                }
            }

            _cellCount = lcx.Count;
            _cx = lcx.ToArray(); _cy = lcy.ToArray(); _cCol = lcol.ToArray(); _px = lpx.ToArray(); _py = lpy.ToArray();
            _envFade = lenv.ToArray(); _nx = lnx.ToArray(); _ny = lny.ToArray(); _nz = lnz.ToArray();
            _sclera = lscl.ToArray(); _allowIris = lair.ToArray(); _dome = ldom.ToArray();
            _noise = lnoi.ToArray(); _phase = lph.ToArray(); _speed = lspd.ToArray(); _fadePhase = lfph.ToArray();
            _seqIndex = lseq.ToArray(); _randGlyph = lrg.ToArray();

            CreateDib();
        }

        private static double NextLashRng(ref uint s)
        {
            s = s * 1664525u + 1013904223u;
            return (s >> 8) / 16777216.0;
        }

        private void AddLashTemplate(bool upper, double t, double len, double halfW, double darkness, double taper, double sweep, double archBend)
        {
            if (_lashCount >= MAX_LASH_STRANDS) return;
            LashTemplate lt = new LashTemplate();
            lt.Upper = upper;
            lt.T = t;
            lt.Length = len;
            lt.HalfWidth = halfW;
            lt.Darkness = darkness;
            lt.Taper = taper;
            lt.Sweep = sweep;
            lt.ArchBend = archBend;
            _lashTemplates[_lashCount++] = lt;
        }

        private void BuildLashTemplates(int variant)
        {
            int v = Math.Max(0, Math.Min(4, variant));
            _builtLashVariant = v;
            _lashCount = 0;
            uint s = 0x51A7C39Du ^ (uint)(v * 0x9E3779B9u);

            if (v == 0)
            {
                for (int i = 0; i < 16; i++)
                {
                    double t = 0.06 + (i / 15.0) * 0.90 + (NextLashRng(ref s) - 0.5) * 0.015;
                    if (t < 0.04) t = 0.04; else if (t > 0.97) t = 0.97;
                    double env = Math.Sin(Math.PI * Math.Pow(Math.Max(0.0, Math.Min(1.0, t)), 0.78));
                    double outerBoost = 0.72 + 0.42 * t;
                    double baseLen = (0.25 + NextLashRng(ref s) * 0.13) * Math.Max(0.30, env) * outerBoost;
                    double sweep = -0.22 + t * 0.62;
                    for (int k = 0; k < 2; k++)
                    {
                        double tk = t + (k == 0 ? -0.006 : 0.007) + (NextLashRng(ref s) - 0.5) * 0.004;
                        double lk = baseLen * (k == 0 ? 1.0 : (0.82 + NextLashRng(ref s) * 0.16));
                        double hw = 0.024 + NextLashRng(ref s) * 0.010;
                        double dk = 0.90 + NextLashRng(ref s) * 0.06;
                        double tp = 0.78 + NextLashRng(ref s) * 0.02;
                        double sw = sweep + (k == 0 ? -0.06 : 0.09);
                        AddLashTemplate(true, tk, lk, hw, dk, tp, sw, 0.08 + NextLashRng(ref s) * 0.04);
                    }
                }
                for (int i = 0; i < 18; i++)
                {
                    double t = 0.10 + (i / 17.0) * 0.83 + (NextLashRng(ref s) - 0.5) * 0.016;
                    double env = Math.Sin(Math.PI * Math.Pow(Math.Max(0.0, Math.Min(1.0, t)), 0.95));
                    double len = (0.12 + NextLashRng(ref s) * 0.09) * Math.Max(0.28, env) * (0.78 + 0.30 * t);
                    double hw = 0.018 + NextLashRng(ref s) * 0.007;
                    double dk = 0.80 + NextLashRng(ref s) * 0.09;
                    double sw = -0.14 + t * 0.42;
                    AddLashTemplate(false, t, len, hw, dk, 0.76, sw, 0.04 + NextLashRng(ref s) * 0.03);
                }
            }
            else if (v == 1)
            {
                for (int i = 0; i < 14; i++)
                {
                    double t = 0.08 + (i / 13.0) * 0.86 + (NextLashRng(ref s) - 0.5) * 0.014;
                    double env = Math.Sin(Math.PI * Math.Pow(Math.Max(0.0, Math.Min(1.0, t)), 0.82));
                    double len = (0.15 + NextLashRng(ref s) * 0.08) * Math.Max(0.32, env) * (0.75 + 0.35 * t);
                    double hw = 0.019 + NextLashRng(ref s) * 0.006;
                    double dk = 0.72 + NextLashRng(ref s) * 0.08;
                    double sw = -0.18 + t * 0.52;
                    AddLashTemplate(true, t, len, hw, dk, 0.78, sw, 0.06);
                }
                for (int i = 0; i < 14; i++)
                {
                    double t = 0.14 + (i / 13.0) * 0.78 + (NextLashRng(ref s) - 0.5) * 0.014;
                    double env = Math.Sin(Math.PI * Math.Pow(Math.Max(0.0, Math.Min(1.0, t)), 0.95));
                    double len = (0.075 + NextLashRng(ref s) * 0.045) * Math.Max(0.30, env);
                    double hw = 0.015 + NextLashRng(ref s) * 0.005;
                    double dk = 0.64 + NextLashRng(ref s) * 0.10;
                    double sw = -0.10 + t * 0.32;
                    AddLashTemplate(false, t, len, hw, dk, 0.75, sw, 0.03);
                }
            }
            else if (v == 2)
            {
                for (int i = 0; i < 18; i++)
                {
                    double t = 0.05 + (i / 17.0) * 0.91 + (NextLashRng(ref s) - 0.5) * 0.012;
                    double env = Math.Sin(Math.PI * Math.Pow(Math.Max(0.0, Math.Min(1.0, t)), 0.76));
                    double len = (0.31 + NextLashRng(ref s) * 0.14) * Math.Max(0.38, env) * (0.76 + 0.38 * t);
                    double hw = 0.030 + NextLashRng(ref s) * 0.012;
                    double dk = 0.95 + NextLashRng(ref s) * 0.04;
                    double sw = -0.24 + t * 0.66;
                    AddLashTemplate(true, t, len, hw, dk, 0.86, sw, 0.09);
                }
                for (int i = 0; i < 14; i++)
                {
                    double t = 0.12 + (i / 13.0) * 0.82 + (NextLashRng(ref s) - 0.5) * 0.015;
                    double env = Math.Sin(Math.PI * Math.Pow(Math.Max(0.0, Math.Min(1.0, t)), 0.92));
                    double len = (0.16 + NextLashRng(ref s) * 0.10) * Math.Max(0.32, env);
                    double hw = 0.022 + NextLashRng(ref s) * 0.008;
                    double dk = 0.88 + NextLashRng(ref s) * 0.08;
                    double sw = -0.14 + t * 0.44;
                    AddLashTemplate(false, t, len, hw, dk, 0.84, sw, 0.05);
                }
            }
            else if (v == 3)
            {
                for (int i = 0; i < 17; i++)
                {
                    double ct = i / 16.0;
                    double t = 0.08 + ct * 0.90;
                    double wingEnv = 0.36 + 0.86 * Math.Pow(ct, 1.55);
                    double len = (0.20 + NextLashRng(ref s) * 0.11) * wingEnv;
                    double hw = 0.022 + ct * 0.014 + NextLashRng(ref s) * 0.006;
                    double dk = 0.88 + NextLashRng(ref s) * 0.09;
                    double extraWingSweep = 0.58 * Math.Pow(ct, 1.4);
                    double sw = -0.14 + ct * 0.48 + extraWingSweep;
                    AddLashTemplate(true, t, len, hw, dk, 0.84, sw, 0.08 + ct * 0.05);
                }
                for (int i = 0; i < 11; i++)
                {
                    double t = 0.38 + (i / 10.0) * 0.56;
                    double ct = (t - 0.38) / 0.56;
                    double len = (0.10 + NextLashRng(ref s) * 0.07) * (0.55 + 0.65 * ct);
                    double hw = 0.018 + NextLashRng(ref s) * 0.006;
                    double dk = 0.82 + NextLashRng(ref s) * 0.10;
                    double sw = 0.14 + ct * 0.42;
                    AddLashTemplate(false, t, len, hw, dk, 0.80, sw, 0.04);
                }
            }
            else
            {
                for (int i = 0; i < 17; i++)
                {
                    double ct = i / 16.0;
                    double t = 0.06 + ct * 0.90;
                    double env = Math.Sin(Math.PI * Math.Pow(Math.Max(0.0, Math.Min(1.0, t)), 0.80));
                    double len = (0.24 + NextLashRng(ref s) * 0.13) * Math.Max(0.34, env) * (0.78 + 0.40 * ct);
                    double hw = 0.018 + NextLashRng(ref s) * 0.007;
                    double dk = 0.92 + NextLashRng(ref s) * 0.07;
                    double sw = -0.22 + ct * 0.68;
                    AddLashTemplate(true, t, len, hw, dk, 0.84, sw, 0.08);
                }
                for (int i = 0; i < 15; i++)
                {
                    double ct = i / 14.0;
                    double t = 0.10 + ct * 0.84;
                    double env = Math.Sin(Math.PI * Math.Pow(Math.Max(0.0, Math.Min(1.0, t)), 0.94));
                    double len = (0.12 + NextLashRng(ref s) * 0.09) * Math.Max(0.30, env);
                    double hw = 0.015 + NextLashRng(ref s) * 0.006;
                    double dk = 0.84 + NextLashRng(ref s) * 0.10;
                    double sw = -0.14 + ct * 0.46;
                    AddLashTemplate(false, t, len, hw, dk, 0.80, sw, 0.04);
                }
            }
        }

        private double SampleLidY(double tNorm, bool upper)
        {
            double ax = Math.Max(-1.0, Math.Min(1.0, tNorm * 2.0 - 1.0));
            double x = _mirroredAnatomy ? -ax : ax;
            double fCol = ((x / BOUND_X) + 1.0) * 0.5 * _cols - 0.5;
            if (fCol < 0.0) fCol = 0.0;
            else if (fCol > _cols - 1.0) fCol = _cols - 1.0;
            int c0 = (int)fCol;
            int c1 = c0 + 1;
            if (c1 >= _cols) c1 = _cols - 1;
            double frac = fCol - c0;
            double[] arr = upper ? _colYUpper : _colYLower;
            return arr[c0] * (1.0 - frac) + arr[c1] * frac;
        }

        private void UpdateLashStrands(double effBlink)
        {
            _hasUpperLashes = false; _hasLowerLashes = false;
            _upperLashMinX = 99; _upperLashMaxX = -99; _upperLashMinY = 99; _upperLashMaxY = -99;
            _lowerLashMinX = 99; _lowerLashMaxX = -99; _lowerLashMinY = 99; _lowerLashMaxY = -99;

            double signX = _mirroredAnatomy ? -1.0 : 1.0;
            double upperFanY = -1.0 + effBlink * 1.72;
            double lowerFanY = 1.0 - effBlink * 0.45;

            for (int i = 0; i < _lashCount; i++)
            {
                LashTemplate lt = _lashTemplates[i];
                double ax = Math.Max(-1.0, Math.Min(1.0, lt.T * 2.0 - 1.0));
                double x0 = ax * signX;
                double y0 = SampleLidY(lt.T, lt.Upper);

                double dxDir = lt.Sweep * signX;
                double dyDir = lt.Upper ? upperFanY : lowerFanY;
                double dirLen = Math.Sqrt(dxDir * dxDir + dyDir * dyDir);
                if (dirLen < 0.001) dirLen = 1.0;
                dxDir /= dirLen;
                dyDir /= dirLen;

                double len = lt.Length;
                double x2 = x0 + dxDir * len;
                double y2 = y0 + dyDir * len;
                double bend = lt.Upper ? (-lt.ArchBend * (1.0 - effBlink * 0.6)) : (lt.ArchBend * 0.5);
                double x1 = (x0 + x2) * 0.5 + dxDir * len * 0.08;
                double y1 = (y0 + y2) * 0.5 + bend;

                LashStrand st = new LashStrand();
                st.Upper = lt.Upper;
                st.X0 = x0; st.Y0 = y0;
                st.X1 = x1; st.Y1 = y1;
                st.X2 = x2; st.Y2 = y2;
                st.HalfW = lt.HalfWidth;
                st.Darkness = lt.Darkness;
                st.Taper = lt.Taper;
                _lashStrands[i] = st;

                double pad = st.HalfW + 0.012;
                double minX = Math.Min(x0, Math.Min(x1, x2)) - pad;
                double maxX = Math.Max(x0, Math.Max(x1, x2)) + pad;
                double minY = Math.Min(y0, Math.Min(y1, y2)) - pad;
                double maxY = Math.Max(y0, Math.Max(y1, y2)) + pad;

                if (st.Upper)
                {
                    if (!_hasUpperLashes) { _hasUpperLashes = true; _upperLashMinX = minX; _upperLashMaxX = maxX; _upperLashMinY = minY; _upperLashMaxY = maxY; }
                    else { if (minX < _upperLashMinX) _upperLashMinX = minX; if (maxX > _upperLashMaxX) _upperLashMaxX = maxX; if (minY < _upperLashMinY) _upperLashMinY = minY; if (maxY > _upperLashMaxY) _upperLashMaxY = maxY; }
                }
                else
                {
                    if (!_hasLowerLashes) { _hasLowerLashes = true; _lowerLashMinX = minX; _lowerLashMaxX = maxX; _lowerLashMinY = minY; _lowerLashMaxY = maxY; }
                    else { if (minX < _lowerLashMinX) _lowerLashMinX = minX; if (maxX > _lowerLashMaxX) _lowerLashMaxX = maxX; if (minY < _lowerLashMinY) _lowerLashMinY = minY; if (maxY > _lowerLashMaxY) _lowerLashMaxY = maxY; }
                }
            }
        }

        private double EvaluateLashesAt(double x, double y, out double bestRootT)
        {
            bestRootT = 1.0;
            bool inUp = _hasUpperLashes && x >= _upperLashMinX && x <= _upperLashMaxX && y >= _upperLashMinY && y <= _upperLashMaxY;
            bool inLo = _hasLowerLashes && x >= _lowerLashMinX && x <= _lowerLashMaxX && y >= _lowerLashMinY && y <= _lowerLashMaxY;
            if (!inUp && !inLo) return 0.0;

            double maxCov = 0.0;
            for (int i = 0; i < _lashCount; i++)
            {
                LashStrand st = _lashStrands[i];
                if (st.Upper ? !inUp : !inLo) continue;

                double ax = st.X1 - st.X0, ay = st.Y1 - st.Y0;
                double len2 = ax * ax + ay * ay;
                double u1 = len2 > 0.000001 ? ((x - st.X0) * ax + (y - st.Y0) * ay) / len2 : 0.0;
                if (u1 < 0.0) u1 = 0.0; else if (u1 > 1.0) u1 = 1.0;
                double dx1 = x - (st.X0 + ax * u1), dy1 = y - (st.Y0 + ay * u1);
                double d2_1 = dx1 * dx1 + dy1 * dy1;

                double bx = st.X2 - st.X1, by = st.Y2 - st.Y1;
                double len2b = bx * bx + by * by;
                double u2 = len2b > 0.000001 ? ((x - st.X1) * bx + (y - st.Y1) * by) / len2b : 0.0;
                if (u2 < 0.0) u2 = 0.0; else if (u2 > 1.0) u2 = 1.0;
                double dx2 = x - (st.X1 + bx * u2), dy2 = y - (st.Y1 + by * u2);
                double d2_2 = dx2 * dx2 + dy2 * dy2;

                double d2, rootT;
                if (d2_1 <= d2_2) { d2 = d2_1; rootT = u1 * 0.5; }
                else { d2 = d2_2; rootT = 0.5 + u2 * 0.5; }

                double hw = st.HalfW * (1.0 - rootT * st.Taper);
                if (hw < 0.004) hw = 0.004;
                double softR = hw + 0.010;
                if (d2 >= softR * softR) continue;

                double d = Math.Sqrt(d2);
                double cov = d <= hw ? 1.0 : Math.Max(0.0, 1.0 - (d - hw) / 0.010);
                cov *= st.Darkness;
                if (cov > maxCov)
                {
                    maxCov = cov;
                    bestRootT = rootT;
                }
            }
            return maxCov;
        }

        private double NextRand01()
        {
            _lcg = _lcg * 1664525u + 1013904223u;
            return (_lcg >> 8) / 16777216.0;
        }

        private void CreateDib()
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            _memDc = CreateCompatibleDC(screenDc);
            ReleaseDC(IntPtr.Zero, screenDc);

            BITMAPINFO bmi = new BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = BoxW;
            bmi.bmiHeader.biHeight = -BoxH;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0;

            _hBmp = CreateDIBSection(_memDc, ref bmi, DIB_RGB_COLORS, out _dibBits, IntPtr.Zero, 0);
            _oldBmp = SelectObject(_memDc, _hBmp);
        }

        private double SampleLidYArray(double[] arr, double x)
        {
            double fCol = ((x / BOUND_X) + 1.0) * 0.5 * _cols - 0.5;
            if (fCol < 0.0) fCol = 0.0;
            else if (fCol > _cols - 1.0) fCol = _cols - 1.0;
            int c0 = (int)fCol;
            int c1 = c0 + 1;
            if (c1 >= _cols) c1 = _cols - 1;
            double frac = fCol - c0;
            return arr[c0] * (1.0 - frac) + arr[c1] * frac;
        }

        private static double FastAtan2(double y, double x)
        {
            const double PI = Math.PI;
            const double HALF_PI = Math.PI * 0.5;
            double absY = y < 0.0 ? -y : y;
            if (absY < 1e-10) return x < 0.0 ? PI : 0.0;
            double absX = x < 0.0 ? -x : x;
            double r, a;
            if (absX >= absY) { r = absY / absX; }
            else { r = absX / absY; }
            double r2 = r * r;
            a = r * (0.9998660 + r2 * (-0.3302995 + r2 * (0.1801410 + r2 * (-0.0851330 + r2 * 0.0208351))));
            if (absX < absY) a = HALF_PI - a;
            if (x < 0.0) a = PI - a;
            if (y < 0.0) a = -a;
            return a;
        }

        public unsafe void RenderFrame(IntPtr targetDc, double timeSec, double dt, int cursorX, int cursorY, float wakeProgress, bool useCustomIris, bool customTrueColor, bool customDarkPupil, bool catPupil, bool eyelashesEnabled, int lashVariant, bool liveReflexes, int hybridBackdropPct, int limbalRingPct, int catchlightStyle, bool pairSyncActive = false, int pairCenterX = 0, int pairCenterY = 0, bool forceCenterGaze = false)
        {
            if (IsOccluded || _dibBits == IntPtr.Zero) return;

            double distCenter;
            double curSpeedPx = 0.0;
            double tgX, tgY;
            double idle;

            if (forceCenterGaze)
            {
                distCenter = double.MaxValue;
                _prevCursorX = cursorX;
                _prevCursorY = cursorY;
                _hasPrevCursor = true;
                tgX = 0.0;
                tgY = 0.0;
                idle = 2.0;
                double dec = Math.Exp(-14.0 * dt);
                _microX *= dec;
                _microY *= dec;
            }
            else
            {
                double localDx = cursorX - _centerXScreen;
                double localDy = cursorY - _centerYScreen;
                distCenter = Math.Sqrt(localDx * localDx + localDy * localDy);

                double dx = pairSyncActive ? (cursorX - pairCenterX) : localDx;
                double dy = pairSyncActive ? (cursorY - pairCenterY) : localDy;
                double gazeNormRadius = pairSyncActive ? Math.Max(_normRadius * 1.45, 720.0) : _normRadius;

                if (Math.Abs(dx - _prevDx) > 1.5 || Math.Abs(dy - _prevDy) > 1.5)
                {
                    _lastMoveSec = timeSec; _prevDx = dx; _prevDy = dy;
                }

                if (_hasPrevCursor && dt > 0.0005)
                {
                    double cdx = cursorX - _prevCursorX;
                    double cdy = cursorY - _prevCursorY;
                    curSpeedPx = Math.Sqrt(cdx * cdx + cdy * cdy) / dt;
                }
                _prevCursorX = cursorX;
                _prevCursorY = cursorY;
                _hasPrevCursor = true;

                double rawX = Math.Tanh(dx / gazeNormRadius) * MAX_GAZE_X;
                double rawY = Math.Tanh(dy / (gazeNormRadius * 0.85)) * MAX_GAZE_Y;
                double ellip = (rawX * rawX) / (MAX_GAZE_X * MAX_GAZE_X) + (rawY * rawY) / (MAX_GAZE_Y * MAX_GAZE_Y);
                tgX = rawX; tgY = rawY;
                if (ellip > 1.0) { double inv = 1.0 / Math.Sqrt(ellip); tgX *= inv; tgY *= inv; }

                idle = timeSec - _lastMoveSec;
                if (idle > 1.2 && timeSec > _nextMicroSec)
                {
                    _microX = (NextRand01() - 0.5) * 0.038;
                    _microY = (NextRand01() - 0.5) * 0.024;
                    _nextMicroSec = timeSec + 1.1 + NextRand01() * 2.4;
                }
                else if (idle <= 1.2)
                {
                    double dec = Math.Exp(-14.0 * dt);
                    _microX *= dec; _microY *= dec;
                }
            }

            double effX = tgX + _microX, effY = tgY + _microY;
            int sub = dt > 0.01 ? 2 : 1;
            double subDt = dt / sub;
            for (int s = 0; s < sub; s++)
            {
                double ax = (effX - _gazeX) * 360.0 - _velX * 27.5;
                double ay = (effY - _gazeY) * 360.0 - _velY * 27.5;
                _velX += ax * subDt; _velY += ay * subDt;
                _gazeX += _velX * subDt; _gazeY += _velY * subDt;
            }

            if (liveReflexes && !forceCenterGaze && distCenter < _normRadius * 0.34 && curSpeedPx > 1450.0 && timeSec >= _pokeCooldownSec && _blinkState == 0)
            {
                _blinkState = 1;
                _blinkTimer = 0.0;
                _squintAmt = 0.30;
                _pokeCooldownSec = timeSec + 0.65;
            }

            double targetPupilOff = 0.0;
            if (liveReflexes && !forceCenterGaze)
            {
                _squintAmt *= Math.Exp(-6.5 * dt);
                double speedNorm = Math.Min(1.0, curSpeedPx / 2800.0);
                if (curSpeedPx < 28.0) _stillFocusSec = Math.Min(3.0, _stillFocusSec + dt);
                else _stillFocusSec = Math.Max(0.0, _stillFocusSec - dt * 4.5);

                if (speedNorm > 0.32) targetPupilOff = 0.024 * ((speedNorm - 0.32) / 0.68);
                else if (_stillFocusSec > 0.35) targetPupilOff = -0.017 * Math.Min(1.0, (_stillFocusSec - 0.35) / 1.15);

                _pupilReflexOffset += (targetPupilOff - _pupilReflexOffset) * (1.0 - Math.Exp(-8.5 * dt));
            }
            else
            {
                _squintAmt *= Math.Exp(-10.0 * dt);
                _stillFocusSec = 0.0;
                _pupilReflexOffset *= Math.Exp(-10.0 * dt);
            }

            if (_blinkState == 0)
            {
                _blinkProg = 0.0;
                if (timeSec >= _nextBlinkSec) { _blinkState = 1; _blinkTimer = 0.0; }
            }
            else if (_blinkState == 1)
            {
                _blinkTimer += dt;
                double p = _blinkTimer / BLINK_CLOSE_SEC;
                if (p >= 1.0) { _blinkProg = 1.0; _blinkState = 2; _blinkTimer = 0.0; }
                else _blinkProg = p * p;
            }
            else
            {
                _blinkTimer += dt;
                double p = _blinkTimer / BLINK_OPEN_SEC;
                if (p >= 1.0) { _blinkProg = 0.0; _blinkState = 0; _nextBlinkSec = timeSec + 3.4 + NextRand01() * 4.1; }
                else { double inv = 1.0 - p; _blinkProg = inv * inv * inv; }
            }

            double wakeLidClosed = 1.0 - FluentDecelerate(wakeProgress);
            double effBlink = Math.Max(_blinkProg, wakeLidClosed);
            double wakeBrightness = 0.12 + 0.88 * FluentDecelerate(Math.Min(1.0, wakeProgress * 1.25));

            double gz = Math.Sqrt(Math.Max(0.01, 1.0 - _gazeX * _gazeX - _gazeY * _gazeY));
            double uLen = Math.Sqrt(gz * gz + _gazeX * _gazeX);
            double ux = gz / uLen, uz = -_gazeX / uLen;
            double vx = _gazeY * uz, vy = gz * ux - _gazeX * uz, vz = -_gazeY * ux;

            int boxW = BoxW;
            int boxH = BoxH;
            int maxLvl = GlyphAtlas.BRIGHTNESS_LEVELS - 1;
            int[] pR = Atlas.PupilPaletteR, pG = Atlas.PupilPaletteG, pB = Atlas.PupilPaletteB;
            int[] irR = Atlas.IrisPaletteR, irG = Atlas.IrisPaletteG, irB = Atlas.IrisPaletteB;
            int[] scR = Atlas.ScleraPaletteR, scG = Atlas.ScleraPaletteG, scB = Atlas.ScleraPaletteB;
            int[] elR = Atlas.EyelidPaletteR, elG = Atlas.EyelidPaletteG, elB = Atlas.EyelidPaletteB;
            double oledBri = Atlas.BrightnessFactor;

            CustomIrisData custom = useCustomIris ? s_customIris : null;
            bool hasCustom = (custom != null);
            bool trueColor = hasCustom && customTrueColor;
            double[] activeIrisLut = hasCustom ? custom.Lum : s_irisLut;
            bool darkPhotoPupil = (hasCustom && customDarkPupil) || (pR[maxLvl] < 24 && pG[maxLvl] < 24 && pB[maxLvl] < 24);
            bool pupilHasColor = (pR[maxLvl] >= 24 || pG[maxLvl] >= 24 || pB[maxLvl] >= 24);

            double irisR = 0.435, irisR2 = irisR * irisR;
            double basePupilRatio;
            if (darkPhotoPupil && hasCustom)
                basePupilRatio = Math.Max(0.365, Math.Min(0.46, custom.PupilToIrisRatio * 1.12));
            else if (hasCustom && custom.PupilToIrisRatio >= 0.18f)
                basePupilRatio = Math.Max(0.24, Math.Min(0.45, custom.PupilToIrisRatio));
            else
                basePupilRatio = (0.148 / 0.435);

            double pupilR = irisR * basePupilRatio + Math.Sin(timeSec * 1.45) * 0.008 + Math.Sin(timeSec * 3.1) * 0.004 + _pupilReflexOffset;
            double minPR = irisR * 0.20, maxPR = irisR * 0.56;
            if (pupilR < minPR) pupilR = minPR;
            else if (pupilR > maxPR) pupilR = maxPR;
            double pCoreX = -0.024 + _gazeX * 0.085, pCoreY = -0.020 + _gazeY * 0.085;

            if (catPupil)
            {
                double catW = pupilR * 0.46;
                double catH = 0.345;
                for (int a = 0; a < CustomIrisData.ANGLES; a++)
                {
                    _catPupilLut[a] = IrisScannerProcessor.GetCatPupilRadius(s_absCosIrisLut[a], s_absSinIrisLut[a], catW, catH);
                }
            }

            double upperAmp = Math.Max(0.08, 0.435 - _gazeY * 0.24 - _squintAmt * 0.16);
            double lowerAmp = Math.Max(0.06, 0.335 + _gazeY * 0.10 - _squintAmt * 0.10);
            double creaseAmp = 0.61 - _gazeY * 0.18;
            double creaseDrop = effBlink * 0.14;
            for (int c = 0; c < _cols; c++)
            {
                double bl = _colLidBase[c], mt = _colMeetY[c];
                double ou = bl - _colUpperArch[c] * upperAmp;
                double ol = bl + _colLowerArch[c] * lowerAmp;
                _colYUpper[c] = ou + (mt - ou) * effBlink;
                _colYLower[c] = ol + (mt - ol) * effBlink;
                double ca = _colCreaseArch[c];
                _colCreaseY[c] = _colCreaseBase[c] - ca * creaseAmp + creaseDrop * ca;
            }

            int clampedLashVar = Math.Max(0, Math.Min(4, lashVariant));
            bool darkLashes = eyelashesEnabled && clampedLashVar != 4;
            bool neonLashes = eyelashesEnabled && clampedLashVar == 4;
            if (eyelashesEnabled)
            {
                if (_builtLashVariant != clampedLashVar) BuildLashTemplates(clampedLashVar);
                UpdateLashStrands(effBlink);
            }

            if (_cellCount > 0)
            {
                _flipAccum += _cellCount * 0.036 * dt;
                int flips = (int)_flipAccum;
                if (flips > 0)
                {
                    _flipAccum -= flips;
                    for (int f = 0; f < flips; f++)
                    {
                        _lcg = _lcg * 1664525u + 1013904223u;
                        int idx = (int)(_lcg % (uint)_cellCount);
                        _lcg = _lcg * 1664525u + 1013904223u;
                        _randGlyph[idx] = (_randGlyph[idx] + 1 + (int)(_lcg & 6u)) & 0x7FFFFFFF;
                    }
                }
            }

            int totalPx = boxW * boxH;
            uint* dibPtr = (uint*)_dibBits.ToPointer();
            ulong* p64 = (ulong*)dibPtr;
            int pairs = totalPx >> 1;
            for (int p = 0; p < pairs; p++) p64[p] = 0xFF000000FF000000UL;
            if ((totalPx & 1) != 0) dibPtr[totalPx - 1] = 0xFF000000u;

            int sinMask = SIN_LUT_SIZE - 1;
            int customAngleMask = CustomIrisData.ANGLES - 1;
            int customRadiiMax = CustomIrisData.RADII - 1;
            int procRadiiMax = PROC_IRIS_RADII - 1;
            double twoPi = Math.PI * 2.0;
            double customAngleToLut = CustomIrisData.ANGLES / twoPi;
            double fadeT = timeSec * 0.55 * (SIN_LUT_SIZE / twoPi);
            bool openEnough = effBlink < 0.96;
            double cGlowInvW = catPupil ? (1.0 / 0.026) : (1.0 / 0.056);
            double clCenterX = -0.115 + _gazeX * 0.055;
            double clCenterY = -0.105 + _gazeY * 0.055;
            double clInvR = 1.0 / 0.022;
            bool seqText = Atlas.IsSequentialText;
            bool densMap = Atlas.IsDensityMapped;
            double limbalStrength = limbalRingPct > 0 ? (limbalRingPct / 100.0) * 0.62 : 0.0;
            bool drawPixelCatchlight = (catchlightStyle != 2);

            if (openEnough && hasCustom && hybridBackdropPct > 0)
            {
                double backdropFactor = Math.Max(0.0, Math.Min(0.45, hybridBackdropPct / 100.0)) * wakeBrightness * oledBri;
                double projCx = _gazeX * _eyeballR;
                double projCy = _gazeY * _eyeballR;
                double radPx = (irisR * _eyeballR + 0.05) * _eyeScale;
                int xMin = Math.Max(0, (int)Math.Floor(_halfW + projCx * _eyeScale - radPx));
                int xMax = Math.Min(BoxW - 1, (int)Math.Ceiling(_halfW + projCx * _eyeScale + radPx));
                int yMin = Math.Max(0, (int)Math.Floor(_halfH + projCy * _eyeScale - radPx));
                int yMax = Math.Min(BoxH - 1, (int)Math.Ceiling(_halfH + projCy * _eyeScale + radPx));
                double invScale = 1.0 / _eyeScale;
                double eyeballR2 = _eyeballR * _eyeballR;
                double invEyeR = 1.0 / _eyeballR;

                for (int px = xMin; px <= xMax; px += 2)
                {
                    double x = (px - _halfW) * invScale;
                    if (x < -1.0 || x > 1.0) continue;
                    double ax = _mirroredAnatomy ? -x : x;
                    if (ax < -0.89) continue;

                    double yU = SampleLidYArray(_colYUpper, x);
                    double yL = SampleLidYArray(_colYLower, x);
                    if (yL <= yU) continue;

                    double x2 = x * x;
                    double nx = x * invEyeR;
                    bool hasRight = (px + 1 < boxW);

                    for (int py = yMin; py <= yMax; py += 2)
                    {
                        double y = (py - _halfH) * invScale;
                        if (y <= yU || y >= yL) continue;

                        double xy2 = x2 + y * y;
                        if (xy2 >= eyeballR2) continue;
                        double z = Math.Sqrt(eyeballR2 - xy2);
                        double ny = y * invEyeR, nz = z * invEyeR;
                        double wDot = nx * _gazeX + ny * _gazeY + nz * gz;
                        if (wDot <= 0.0) continue;

                        double u = nx * ux + nz * uz;
                        double v = nx * vx + ny * vy + nz * vz;
                        double rDist2 = u * u + v * v;
                        if (rDist2 >= irisR2) continue;

                        double rDist = Math.Sqrt(rDist2);
                        double uSample = _mirroredAnatomy ? -u : u;
                        double ang = FastAtan2(v, uSample);
                        if (ang < 0.0) ang += twoPi;
                        int ai = ((int)(ang * customAngleToLut)) & customAngleMask;
                        double locPupilR = catPupil ? _catPupilLut[ai] : pupilR;
                        if (rDist < locPupilR) continue;

                        double rNorm = (rDist - locPupilR) / Math.Max(0.02, irisR - locPupilR);
                        int ri = (int)(rNorm * customRadiiMax);
                        if (ri < 0) ri = 0; else if (ri > customRadiiMax) ri = customRadiiMax;
                        int lutIdx = ai * CustomIrisData.RADII + ri;

                        double duB = (y - yU) * 14.0;
                        double dlB = (yL - y) * 16.0;
                        double expUB = duB < EXP_LUT_MAX ? s_expLut[(int)(duB * EXP_LUT_SCALE)] : 0.0;
                        double expLB = dlB < EXP_LUT_MAX ? s_expLut[(int)(dlB * EXP_LUT_SCALE)] : 0.0;
                        double lidSh = (1.0 - 0.28 * expUB) * (1.0 - 0.14 * expLB);
                        double limbalMulB = 1.0;
                        if (rNorm > 0.84 && limbalStrength > 0.0)
                        {
                            double lt = (rNorm - 0.84) * (1.0 / 0.16);
                            limbalMulB = 1.0 - limbalStrength * lt * lt;
                        }
                        double gain = backdropFactor * lidSh * limbalMulB;
                        int rr, gg, bb;
                        if (trueColor)
                        {
                            rr = (int)(custom.TrueR[lutIdx] * gain);
                            gg = (int)(custom.TrueG[lutIdx] * gain);
                            bb = (int)(custom.TrueB[lutIdx] * gain);
                        }
                        else
                        {
                            double lv = custom.Lum[lutIdx] * gain;
                            rr = (int)(irR[maxLvl] * lv);
                            gg = (int)(irG[maxLvl] * lv);
                            bb = (int)(irB[maxLvl] * lv);
                        }
                        if (rr > 255) rr = 255; else if (rr < 0) rr = 0;
                        if (gg > 255) gg = 255; else if (gg < 0) gg = 0;
                        if (bb > 255) bb = 255; else if (bb < 0) bb = 0;
                        uint bgPx = 0xFF000000u | ((uint)rr << 16) | ((uint)gg << 8) | (uint)bb;

                        uint* row0 = dibPtr + py * boxW + px;
                        *row0 = bgPx;
                        if (hasRight) *(row0 + 1) = bgPx;
                        if (py + 1 < boxH)
                        {
                            uint* row1 = row0 + boxW;
                            *row1 = bgPx;
                            if (hasRight) *(row1 + 1) = bgPx;
                        }
                    }
                }
            }

            for (int i = 0; i < _cellCount; i++)
            {
                int col = _cCol[i];
                double x = _cx[i];
                double y = _cy[i];
                double yU = _colYUpper[col], yL = _colYLower[col];
                bool inF = _colInFissure[col];
                int colorZone = 0;
                bool isTcIrisCell = false;
                bool isCatchlightCell = false;
                bool inIrisRegion = false;
                int tcR = 0, tcG = 0, tcB = 0;
                double tcDirShade = 1.0, tcLidShadow = 1.0, tcHighlight = 0.0;
                double limbalMul = 1.0;
                double lum;

                if (openEnough && inF && y > yU && y < yL)
                {
                    double nx = _nx[i], ny = _ny[i], nz = _nz[i];
                    double w = nx * _gazeX + ny * _gazeY + nz * gz;
                    double u = 0, v = 0, rDist2 = 9.0;
                    if (w > 0.0 && _allowIris[i])
                    {
                        u = nx * ux + nz * uz;
                        v = nx * vx + ny * vy + nz * vz;
                        rDist2 = u * u + v * v;
                    }

                    if (rDist2 < irisR2)
                    {
                        inIrisRegion = true;
                        double rDist = Math.Sqrt(rDist2);
                        double uSample = _mirroredAnatomy ? -u : u;
                        double ang = FastAtan2(v, uSample);
                        if (ang < 0.0) ang += twoPi;
                        double af = ang * customAngleToLut;
                        int aiFloor = (int)af;
                        int aiCustom = aiFloor & customAngleMask;
                        int aiProc = aiCustom >> 1;
                        double locPupilR = catPupil ? _catPupilLut[aiCustom] : pupilR;

                        if (rDist < locPupilR)
                        {
                            double edgeT = rDist / Math.Max(0.005, locPupilR);
                            if (darkPhotoPupil)
                            {
                                if (drawPixelCatchlight)
                                {
                                    continue;
                                }
                                double clDx = (u - clCenterX) * clInvR;
                                double clDy = (v - clCenterY) * clInvR;
                                double clD2 = clDx * clDx + clDy * clDy;
                                if (clD2 < 1.35)
                                {
                                    double clArg = clD2 * 2.8;
                                    lum = (clArg < EXP_LUT_MAX ? s_expLut[(int)(clArg * EXP_LUT_SCALE)] : 0.0) * 0.98;
                                    isCatchlightCell = true;
                                }
                                else
                                {
                                    continue;
                                }
                            }
                            else
                            {
                                double coreDepth = 0.18 + 0.42 * Math.Pow(edgeT, 1.5);
                                double rimD = (edgeT - 0.88) * (1.0 / 0.17);
                                double rimSq = rimD * rimD;
                                double innerRim = (rimSq < EXP_LUT_MAX ? s_expLut[(int)(rimSq * EXP_LUT_SCALE)] : 0.0) * 0.28;

                                double cdx = (u - pCoreX) * cGlowInvW;
                                double cdy = (v - pCoreY) * (1.0 / 0.048);
                                double cd2 = cdx * cdx + cdy * cdy;
                                double cGlow = 0.0;
                                if (cd2 < 2.8)
                                {
                                    double cArg = cd2 * 2.2;
                                    cGlow = (cArg < EXP_LUT_MAX ? s_expLut[(int)(cArg * EXP_LUT_SCALE)] : 0.0) * 0.92;
                                }
                                lum = coreDepth + innerRim;
                                if (cGlow > lum) lum = cGlow;
                                else lum += cGlow * 0.45;
                                if (lum > 1.0) lum = 1.0;
                                colorZone = 3;
                            }
                        }
                        else
                        {
                            colorZone = 2;
                            double invSpan = 1.0 / Math.Max(0.02, irisR - locPupilR);
                            double rNorm = (rDist - locPupilR) * invSpan;
                            double irisVal;
                            int i00 = 0, i10 = 0, i01 = 0, i11 = 0, wx = 0, wy = 0;

                            if (hasCustom)
                            {
                                int a0 = aiCustom;
                                int a1 = (a0 + 1) & customAngleMask;
                                double ta = af - aiFloor;
                                if (ta < 0.0) ta = 0.0; else if (ta > 1.0) ta = 1.0;

                                double rf = rNorm * customRadiiMax;
                                if (rf < 0.0) rf = 0.0; else if (rf > customRadiiMax) rf = customRadiiMax;
                                int r0 = (int)rf;
                                int r1 = r0 < customRadiiMax ? r0 + 1 : r0;
                                double tr = rf - r0;

                                i00 = a0 * CustomIrisData.RADII + r0;
                                i10 = a1 * CustomIrisData.RADII + r0;
                                i01 = a0 * CustomIrisData.RADII + r1;
                                i11 = a1 * CustomIrisData.RADII + r1;

                                double l0 = custom.Lum[i00] + (custom.Lum[i10] - custom.Lum[i00]) * ta;
                                double l1 = custom.Lum[i01] + (custom.Lum[i11] - custom.Lum[i01]) * ta;
                                irisVal = l0 + (l1 - l0) * tr;

                                wx = (int)(ta * 256.0);
                                wy = (int)(tr * 256.0);
                            }
                            else
                            {
                                int ri = (int)(rNorm * procRadiiMax);
                                if (ri < 0) ri = 0; else if (ri > procRadiiMax) ri = procRadiiMax;
                                irisVal = activeIrisLut[aiProc * PROC_IRIS_RADII + ri];
                            }

                            if (!trueColor && !darkPhotoPupil && rNorm < 0.14)
                            {
                                colorZone = 3;
                                double bleed = 0.45 * (1.0 - rNorm * (1.0 / 0.14));
                                if (bleed > irisVal) irisVal = bleed;
                            }
                            else if (darkPhotoPupil && rNorm < 0.16)
                            {
                                irisVal *= (1.0 + 0.14 * (1.0 - rNorm * (1.0 / 0.16)));
                            }

                            double cbDx = u - 0.16;
                            double cbDy = v - 0.14;
                            double cbArg = (cbDx * cbDx + cbDy * cbDy) * 4.5;
                            double causticBounce = cbArg < EXP_LUT_MAX ? (0.12 * s_expLut[(int)(cbArg * EXP_LUT_SCALE)]) : 0.0;

                            if (rNorm > 0.84 && limbalStrength > 0.0)
                            {
                                double lt = (rNorm - 0.84) * (1.0 / 0.16);
                                limbalMul = 1.0 - limbalStrength * lt * lt;
                            }

                            double scRaw = (u * 0.55 + v * 0.65) * (1.0 / 0.435) + 0.35;
                            double scClamped = scRaw > 0.0 ? scRaw : 0.0;
                            if (hasCustom)
                            {
                                tcDirShade = 0.94 + 0.16 * scClamped + causticBounce;
                                lum = irisVal * tcDirShade * limbalMul;
                            }
                            else
                            {
                                tcDirShade = (0.78 + 0.36 * scClamped) * 0.92 + causticBounce;
                                lum = irisVal * tcDirShade * limbalMul;
                            }

                            if (colorZone != 3 && !darkPhotoPupil && rNorm > 0.24)
                            {
                                double c2dx = (u - 0.245) * (1.0 / 0.054);
                                double c2dy = (v - 0.145) * (1.0 / 0.046);
                                double c2d2 = c2dx * c2dx + c2dy * c2dy;
                                if (c2d2 < 1.8)
                                {
                                    double a2 = c2d2 * 2.8;
                                    double c2 = (a2 < EXP_LUT_MAX ? s_expLut[(int)(a2 * EXP_LUT_SCALE)] : 0.0) * 0.68;
                                    if (c2 > lum) lum = c2;
                                    tcHighlight = c2;
                                }
                            }

                            if (trueColor)
                            {
                                isTcIrisCell = true;
                                int invWx = 256 - wx;
                                int invWy = 256 - wy;
                                int w00 = invWx * invWy;
                                int w10 = wx * invWy;
                                int w01 = invWx * wy;
                                int w11 = wx * wy;
                                tcR = (custom.TrueR[i00] * w00 + custom.TrueR[i10] * w10 + custom.TrueR[i01] * w01 + custom.TrueR[i11] * w11) >> 16;
                                tcG = (custom.TrueG[i00] * w00 + custom.TrueG[i10] * w10 + custom.TrueG[i01] * w01 + custom.TrueG[i11] * w11) >> 16;
                                tcB = (custom.TrueB[i00] * w00 + custom.TrueB[i10] * w10 + custom.TrueB[i01] * w01 + custom.TrueB[i11] * w11) >> 16;
                                if (!darkPhotoPupil && rNorm < 0.055)
                                {
                                    int pMix = (int)((1.0 - rNorm * (1.0 / 0.055)) * 84.0);
                                    tcR = ((tcR * (256 - pMix)) + (pR[maxLvl] * pMix)) >> 8;
                                    tcG = ((tcG * (256 - pMix)) + (pG[maxLvl] * pMix)) >> 8;
                                    tcB = ((tcB * (256 - pMix)) + (pB[maxLvl] * pMix)) >> 8;
                                }
                            }
                        }
                    }
                    else
                    {
                        colorZone = 1;
                        lum = hasCustom ? Math.Min(1.0, _sclera[i] * 1.25) : _sclera[i];
                    }

                    double du = (y - yU) * 9.5;
                    double dl = (yL - y) * 16.0;
                    double lidExpU = du < EXP_LUT_MAX ? s_expLut[(int)(du * EXP_LUT_SCALE)] : 0.0;
                    double lidExpL = dl < EXP_LUT_MAX ? s_expLut[(int)(dl * EXP_LUT_SCALE)] : 0.0;
                    double stdLidShadow = (1.0 - 0.72 * lidExpU) * (1.0 - 0.32 * lidExpL);
                    double tcDu = (y - yU) * 14.0;
                    double tcLidExpU = tcDu < EXP_LUT_MAX ? s_expLut[(int)(tcDu * EXP_LUT_SCALE)] : 0.0;
                    tcLidShadow = (1.0 - 0.28 * tcLidExpU) * (1.0 - 0.14 * lidExpL) * limbalMul;
                    lum *= isTcIrisCell ? tcLidShadow : stdLidShadow;
                }
                else
                {
                    colorZone = 0;
                    if (y <= yU)
                    {
                        double da = yU - y;
                        double cy = _colCreaseY[col];
                        double al = da * 22.0;
                        double lash = 1.0 - 0.85 * (al < EXP_LUT_MAX ? s_expLut[(int)(al * EXP_LUT_SCALE)] : 0.0);
                        double lht = (da - 0.09) * (1.0 / 0.11); double lhSq = lht * lht;
                        double lidHi = (lhSq < EXP_LUT_MAX ? s_expLut[(int)(lhSq * EXP_LUT_SCALE)] : 0.0) * (darkLashes ? 0.56 : 0.42);
                        double crt = (y - cy) * (1.0 / 0.036); double crSq = crt * crt;
                        double crDk = 1.0 - 0.76 * (crSq < EXP_LUT_MAX ? s_expLut[(int)(crSq * EXP_LUT_SCALE)] : 0.0);
                        double brHi = 0.0;
                        if (y < cy)
                        {
                            double brt = (cy - y - 0.14) * (1.0 / 0.20); double brSq = brt * brt;
                            brHi = (brSq < EXP_LUT_MAX ? s_expLut[(int)(brSq * EXP_LUT_SCALE)] : 0.0) * (darkLashes ? 0.48 : 0.34);
                        }
                        double baseUpper = darkLashes ? 0.31 : (hasCustom ? 0.22 : 0.14);
                        lum = (baseUpper + lidHi + brHi + effBlink * _dome[i]) * lash * crDk;
                    }
                    else
                    {
                        double db = y - yL;
                        double wl = 0.0;
                        if (inF)
                        {
                            double wlt = (db - 0.020) * (1.0 / 0.024); double wlSq = wlt * wlt;
                            wl = (wlSq < EXP_LUT_MAX ? s_expLut[(int)(wlSq * EXP_LUT_SCALE)] : 0.0) * (darkLashes ? 0.68 : 0.58);
                        }
                        double lft = (db - 0.11) * (1.0 / 0.075); double lfSq = lft * lft;
                        double lf = 1.0 - 0.48 * (lfSq < EXP_LUT_MAX ? s_expLut[(int)(lfSq * EXP_LUT_SCALE)] : 0.0);
                        double cgt = (db - 0.24) * (1.0 / 0.22); double cgSq = cgt * cgt;
                        double cg = (cgSq < EXP_LUT_MAX ? s_expLut[(int)(cgSq * EXP_LUT_SCALE)] : 0.0) * (darkLashes ? 0.40 : 0.26);
                        double baseLower = darkLashes ? 0.26 : (hasCustom ? 0.18 : 0.11);
                        lum = (baseLower + wl + cg) * lf;
                    }
                    if (hasCustom) lum *= 1.25;
                    double envF = _envFade[i];
                    if (darkLashes) envF = 0.42 * envF + 0.58 * Math.Sqrt(envF);
                    lum *= envF;
                }

                if (eyelashesEnabled)
                {
                    double lashRootT;
                    double maxLashCov = EvaluateLashesAt(x, y, out lashRootT);
                    if (maxLashCov > 0.005)
                    {
                        if (darkLashes)
                        {
                            lum *= (1.0 - maxLashCov * 0.95);
                            if (isTcIrisCell) tcLidShadow *= (1.0 - maxLashCov * 0.88);
                        }
                        else if (neonLashes)
                        {
                            double glowLum = maxLashCov * 0.96 * (0.45 + 0.55 * _envFade[i]);
                            if (glowLum > lum)
                            {
                                lum = glowLum;
                                isTcIrisCell = false;
                                isCatchlightCell = false;
                                colorZone = (lashRootT < 0.34 && pupilHasColor) ? 3 : 0;
                            }
                        }
                    }
                }

                if (lum <= 0.022) continue;

                double shimmer = 1.0 + s_sinLut[((int)(timeSec * _speed[i] + _phase[i])) & sinMask] * 0.075;
                double sFade;
                if (inIrisRegion) sFade = 1.0;
                else if (colorZone == 1) sFade = 0.86;
                else sFade = (s_sinLut[((int)(fadeT + _fadePhase[i])) & sinMask] < -0.82) ? (densMap ? 0.82 : 0.65) : 1.0;
                double finalLum = (_noise[i] + lum) * shimmer * sFade * wakeBrightness;
                if (densMap && hasCustom && inIrisRegion) finalLum = 0.20 + finalLum * 0.74;
                if (finalLum <= 0.01) continue;
                if (finalLum > 1.0) finalLum = 1.0;

                int lvl = (int)(finalLum * maxLvl);
                if (lvl <= 0) continue;

                int cr, cgCol, cb;
                if (isCatchlightCell)
                {
                    int wVal = ClampByte((int)Math.Round(finalLum * oledBri * 255.0));
                    cr = wVal; cgCol = wVal; cb = wVal;
                }
                else if (isTcIrisCell)
                {
                    double tcGain = tcDirShade * tcLidShadow * shimmer * sFade * wakeBrightness * oledBri * 1.15;
                    int gain256 = (int)(tcGain * 256.0);
                    cr = (tcR * gain256) >> 8;
                    cgCol = (tcG * gain256) >> 8;
                    cb = (tcB * gain256) >> 8;
                    if (tcHighlight > 0.06)
                    {
                        int hiAdd = (int)(tcHighlight * oledBri * 175.0);
                        cr += hiAdd;
                        cgCol += hiAdd;
                        cb += hiAdd;
                    }
                    int maxC = cr > cgCol ? (cr > cb ? cr : cb) : (cgCol > cb ? cgCol : cb);
                    if (maxC > 255)
                    {
                        cr = (cr * 255) / maxC;
                        cgCol = (cgCol * 255) / maxC;
                        cb = (cb * 255) / maxC;
                    }
                    else
                    {
                        if (cr < 0) cr = 0; if (cgCol < 0) cgCol = 0; if (cb < 0) cb = 0;
                    }
                }
                else if (colorZone == 3)
                {
                    cr = pR[lvl]; cgCol = pG[lvl]; cb = pB[lvl];
                }
                else if (colorZone == 2)
                {
                    cr = irR[lvl]; cgCol = irG[lvl]; cb = irB[lvl];
                }
                else if (colorZone == 1)
                {
                    cr = scR[lvl]; cgCol = scG[lvl]; cb = scB[lvl];
                }
                else
                {
                    cr = elR[lvl]; cgCol = elG[lvl]; cb = elB[lvl];
                }

                int gIdx = seqText ? _seqIndex[i] : (densMap ? 0 : _randGlyph[i]);
                SparseGlyphPx[] sp = Atlas.GetSparseMask(gIdx, lvl);
                int baseX = _px[i];
                int baseY = _py[i];
                for (int k = 0; k < sp.Length; k++)
                {
                    int a = sp[k].Alpha;
                    int rr = (cr * a) >> 8;
                    int gg = (cgCol * a) >> 8;
                    int bb = (cb * a) >> 8;
                    uint rgb = ((uint)rr << 16) | ((uint)gg << 8) | (uint)bb;
                    uint* dst = dibPtr + (baseY + sp[k].Y) * boxW + (baseX + sp[k].X);
                    if (rgb > (*dst & 0x00FFFFFFu)) *dst = 0xFF000000u | rgb;
                }
            }

            if (openEnough && darkPhotoPupil && drawPixelCatchlight)
            {
                double clX = _gazeX * _eyeballR + clCenterX;
                double clY = _gazeY * _eyeballR + clCenterY;
                double lidYAtCl = SampleLidYArray(_colYUpper, clX);
                if (clX > -0.95 && clX < 0.95 && clY > lidYAtCl + 0.015)
                {
                    int pxC = (int)Math.Round(_halfW + clX * _eyeScale);
                    int pyC = (int)Math.Round(_halfH + clY * _eyeScale);
                    int wVal = ClampByte((int)Math.Round(wakeBrightness * oledBri * 255.0));
                    uint clCol = 0xFF000000u | ((uint)wVal << 16) | ((uint)wVal << 8) | (uint)wVal;

                    if (catchlightStyle == 0)
                    {
                        int rad = Math.Max(3, (int)(irisR * _eyeScale * 0.072));
                        int r2 = rad * rad;
                        for (int dyC = -rad; dyC <= rad; dyC++)
                        {
                            int py = pyC + dyC;
                            if (py < 0 || py >= boxH) continue;
                            int rowOff = py * boxW;
                            for (int dxC = -rad; dxC <= rad; dxC++)
                            {
                                if (dxC * dxC + dyC * dyC > r2) continue;
                                int px = pxC + dxC;
                                if (px >= 0 && px < boxW) dibPtr[rowOff + px] = clCol;
                            }
                        }
                        int sr = Math.Max(2, rad / 3);
                        int sxC = pxC + rad * 2 + 2;
                        int syC = pyC + rad * 2;
                        int sr2 = sr * sr;
                        for (int dyC = -sr; dyC <= sr; dyC++)
                        {
                            int py = syC + dyC;
                            if (py < 0 || py >= boxH) continue;
                            int rowOff = py * boxW;
                            for (int dxC = -sr; dxC <= sr; dxC++)
                            {
                                if (dxC * dxC + dyC * dyC > sr2) continue;
                                int px = sxC + dxC;
                                if (px >= 0 && px < boxW) dibPtr[rowOff + px] = clCol;
                            }
                        }
                    }
                    else
                    {
                        int hw = Math.Max(6, (int)(irisR * _eyeScale * 0.13));
                        int mullion = hw >= 10 ? 2 : 1;
                        int ext = hw + 2;
                        for (int dyC = -ext; dyC <= ext; dyC++)
                        {
                            int py = pyC + dyC;
                            if (py < 0 || py >= boxH) continue;
                            int rowOff = py * boxW;
                            for (int dxC = -ext; dxC <= ext; dxC++)
                            {
                                double rx = dxC * 0.94 + dyC * 0.34;
                                double ry = -dxC * 0.34 + dyC * 0.94;
                                double arx = rx < 0 ? -rx : rx;
                                double ary = ry < 0 ? -ry : ry;
                                if (arx > hw || ary > hw) continue;
                                if (arx < mullion || ary < mullion) continue;
                                if (arx > hw - 2 && ary > hw - 2) continue;
                                int px = pxC + dxC;
                                if (px >= 0 && px < boxW) dibPtr[rowOff + px] = clCol;
                            }
                        }
                    }
                }
            }

            WantsFullRefreshRate = (idle < 1.2) || (_blinkState != 0) || (_squintAmt > 0.004) || (Math.Abs(_velX) + Math.Abs(_velY) > 0.002) || (wakeProgress < 1.0f) || (Math.Abs(targetPupilOff - _pupilReflexOffset) > 0.0008);
            BitBlt(targetDc, DestX, DestY, BoxW, BoxH, _memDc, 0, 0, SRCCOPY);
        }

        public void Dispose()
        {
            if (_memDc != IntPtr.Zero)
            {
                if (_oldBmp != IntPtr.Zero) SelectObject(_memDc, _oldBmp);
                if (_hBmp != IntPtr.Zero) DeleteObject(_hBmp);
                DeleteDC(_memDc);
                _memDc = IntPtr.Zero; _hBmp = IntPtr.Zero; _oldBmp = IntPtr.Zero; _dibBits = IntPtr.Zero;
            }
        }
    }
}
