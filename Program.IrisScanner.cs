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
    private sealed class CustomIrisData
    {
        public const int ANGLES = 512;
        public const int RADII = 96;
        public const int TOTAL = ANGLES * RADII;
        private const int HEADER_SIZE = 16;
        private const int EXPECTED_BYTES = HEADER_SIZE + TOTAL * 8 + TOTAL * 3;

        public readonly double[] Lum = new double[TOTAL];
        public readonly byte[] TrueR = new byte[TOTAL];
        public readonly byte[] TrueG = new byte[TOTAL];
        public readonly byte[] TrueB = new byte[TOTAL];
        public Color DominantColor = Color.FromArgb(255, 0, 210, 255);
        public bool SuggestedCatPupil = false;
        public float PupilToIrisRatio = 0.34f;

        public static string CacheFilePath
        {
            get { return Path.Combine(AppDataDir, "custom_iris.bin"); }
        }

        public static CustomIrisData TryLoadFromDisk()
        {
            try
            {
                string path = CacheFilePath;
                if (!File.Exists(path)) return null;
                byte[] raw = File.ReadAllBytes(path);
                if (raw.Length != EXPECTED_BYTES) return null;
                if (raw[0] != (byte)'B' || raw[1] != (byte)'E' || raw[2] != (byte)'C' || raw[3] != (byte)'I') return null;
                if (raw[4] != 2) return null;

                int ang = raw[6] | (raw[7] << 8);
                int rad = raw[8] | (raw[9] << 8);
                if (ang != ANGLES || rad != RADII) return null;

                CustomIrisData d = new CustomIrisData();
                d.SuggestedCatPupil = (raw[5] & 1) != 0;
                d.DominantColor = Color.FromArgb(255, raw[10], raw[11], raw[12]);
                if (raw[13] >= 45 && raw[13] <= 140)
                    d.PupilToIrisRatio = raw[13] / 255.0f;

                int off = HEADER_SIZE;
                int lumBytes = TOTAL * 8;
                Buffer.BlockCopy(raw, off, d.Lum, 0, lumBytes); off += lumBytes;
                Buffer.BlockCopy(raw, off, d.TrueR, 0, TOTAL); off += TOTAL;
                Buffer.BlockCopy(raw, off, d.TrueG, 0, TOTAL); off += TOTAL;
                Buffer.BlockCopy(raw, off, d.TrueB, 0, TOTAL);
                return d;
            }
            catch { return null; }
        }

        public bool SaveToDisk()
        {
            try
            {
                byte[] buf = new byte[EXPECTED_BYTES];
                buf[0] = (byte)'B'; buf[1] = (byte)'E'; buf[2] = (byte)'C'; buf[3] = (byte)'I';
                buf[4] = 2;
                buf[5] = (byte)(SuggestedCatPupil ? 1 : 0);
                buf[6] = (byte)(ANGLES & 0xFF); buf[7] = (byte)((ANGLES >> 8) & 0xFF);
                buf[8] = (byte)(RADII & 0xFF); buf[9] = (byte)((RADII >> 8) & 0xFF);
                buf[10] = DominantColor.R; buf[11] = DominantColor.G; buf[12] = DominantColor.B;
                buf[13] = ClampByte((int)Math.Round(Math.Max(0.22f, Math.Min(0.48f, PupilToIrisRatio)) * 255.0f));

                int off = HEADER_SIZE;
                int lumBytes = TOTAL * 8;
                Buffer.BlockCopy(Lum, 0, buf, off, lumBytes); off += lumBytes;
                Buffer.BlockCopy(TrueR, 0, buf, off, TOTAL); off += TOTAL;
                Buffer.BlockCopy(TrueG, 0, buf, off, TOTAL); off += TOTAL;
                Buffer.BlockCopy(TrueB, 0, buf, off, TOTAL);

                File.WriteAllBytes(CacheFilePath, buf);
                return true;
            }
            catch { return false; }
        }
    }

    private static class IrisScannerProcessor
    {
        public static double GetCatPupilRadius(double absCos, double absSin, double catW, double catH)
        {
            if (catH <= 0.0001) return catW;
            double ratio = (2.0 * catW * absSin) / catH;
            double denom = absCos + Math.Sqrt(absCos * absCos + ratio * ratio);
            if (denom <= 0.00001) return catH;
            return (2.0 * catW) / denom;
        }

        public static void GetCatAxesFromSelection(float irisR, float pupilR, out float catW, out float catH)
        {
            catW = Math.Max(irisR * 0.045f, Math.Min(irisR * 0.68f, pupilR * 0.56f));
            catH = Math.Max(catW * 1.15f, Math.Min(irisR * 0.86f, irisR * 0.76f + (pupilR - irisR * 0.32f) * 0.24f));
        }

        private static void ApplyExifOrientation(Bitmap bmp)
        {
            const int ExifOrientationId = 0x0112;
            try
            {
                int[] ids = bmp.PropertyIdList;
                if (ids == null || Array.IndexOf(ids, ExifOrientationId) < 0) return;
                PropertyItem prop = bmp.GetPropertyItem(ExifOrientationId);
                if (prop == null || prop.Value == null || prop.Value.Length < 2) return;
                int val = prop.Value[0] | (prop.Value[1] << 8);
                RotateFlipType rft = RotateFlipType.RotateNoneFlipNone;
                if (val == 2) rft = RotateFlipType.RotateNoneFlipX;
                else if (val == 3) rft = RotateFlipType.Rotate180FlipNone;
                else if (val == 4) rft = RotateFlipType.Rotate180FlipX;
                else if (val == 5) rft = RotateFlipType.Rotate90FlipX;
                else if (val == 6) rft = RotateFlipType.Rotate90FlipNone;
                else if (val == 7) rft = RotateFlipType.Rotate270FlipX;
                else if (val == 8) rft = RotateFlipType.Rotate270FlipNone;
                if (rft != RotateFlipType.RotateNoneFlipNone)
                {
                    bmp.RotateFlip(rft);
                    try { bmp.RemovePropertyItem(ExifOrientationId); } catch { }
                }
            }
            catch { }
        }

        public static Bitmap LoadBitmapUnlocked(string filePath)
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            using (MemoryStream ms = new MemoryStream(bytes))
            using (Bitmap raw = new Bitmap(ms))
            {
                ApplyExifOrientation(raw);
                int srcW = raw.Width, srcH = raw.Height;
                int maxDim = 2200;
                int dstW = srcW, dstH = srcH;
                if (srcW > maxDim || srcH > maxDim)
                {
                    double sc = maxDim / (double)Math.Max(srcW, srcH);
                    dstW = Math.Max(32, (int)Math.Round(srcW * sc));
                    dstH = Math.Max(32, (int)Math.Round(srcH * sc));
                }

                Bitmap clean = new Bitmap(dstW, dstH, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(clean))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Black);
                    g.DrawImage(raw, new Rectangle(0, 0, dstW, dstH));
                }
                return clean;
            }
        }

        private static void BoxStatsNonGlare(
            double[] intL, double[] intS, int[] intC, int sw1, int sw, int sh,
            int x0, int y0, int x1, int y1,
            out double meanL, out double meanS, out int validCount)
        {
            if (x0 < 0) x0 = 0; if (y0 < 0) y0 = 0;
            if (x1 > sw) x1 = sw; if (y1 > sh) y1 = sh;
            if (x1 <= x0 || y1 <= y0) { meanL = 0.5; meanS = 0.0; validCount = 0; return; }

            int i00 = y0 * sw1 + x0, i10 = y0 * sw1 + x1;
            int i01 = y1 * sw1 + x0, i11 = y1 * sw1 + x1;
            validCount = intC[i11] - intC[i10] - intC[i01] + intC[i00];
            if (validCount <= 0) { meanL = 0.9; meanS = 0.0; return; }
            double sumL = intL[i11] - intL[i10] - intL[i01] + intL[i00];
            double sumS = intS[i11] - intS[i10] - intS[i01] + intS[i00];
            meanL = sumL / validCount;
            meanS = sumS / validCount;
        }

        private struct EyeCandidate
        {
            public int Cx, Cy, Rp;
            public double Score, InL, AvgIrisL;
        }

        private static double ClampDouble(double v, double lo, double hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        private static double ComputeMedian(List<double> values)
        {
            if (values == null || values.Count == 0) return 0.0;
            values.Sort();
            int n = values.Count;
            if ((n & 1) == 1) return values[n / 2];
            return 0.5 * (values[n / 2 - 1] + values[n / 2]);
        }

        public static bool AutoDetectEyeCircles(
            Bitmap bmp,
            out float irisCx, out float irisCy, out float irisR,
            out float pupilCx, out float pupilCy, out float pupilR)
        {
            irisCx = 0f; irisCy = 0f; irisR = 100f;
            pupilCx = 0f; pupilCy = 0f; pupilR = 34f;
            if (bmp == null || bmp.Width < 16 || bmp.Height < 16) return false;

            int srcW = bmp.Width, srcH = bmp.Height;
            irisCx = srcW * 0.5f; irisCy = srcH * 0.5f;
            pupilCx = irisCx; pupilCy = irisCy;
            irisR = Math.Min(srcW, srcH) * 0.34f;
            pupilR = irisR * 0.34f;

            try
            {
                int maxSmall = 320;
                double scale = Math.Min(1.0, maxSmall / (double)Math.Max(srcW, srcH));
                int sw = Math.Max(24, (int)Math.Round(srcW * scale));
                int sh = Math.Max(24, (int)Math.Round(srcH * scale));

                double[] lum = new double[sw * sh];
                double[] sat = new double[sw * sh];
                bool[] glare = new bool[sw * sh];

                using (Bitmap small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(small))
                    {
                        g.InterpolationMode = InterpolationMode.Bilinear;
                        g.DrawImage(bmp, new Rectangle(0, 0, sw, sh));
                    }

                    BitmapData bd = small.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        int st = Math.Abs(bd.Stride);
                        byte[] buf = new byte[st * sh];
                        Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                        for (int y = 0; y < sh; y++)
                        {
                            int row = y * st;
                            int dOff = y * sw;
                            for (int x = 0; x < sw; x++)
                            {
                                double b = buf[row + x * 4] / 255.0;
                                double gg = buf[row + x * 4 + 1] / 255.0;
                                double r = buf[row + x * 4 + 2] / 255.0;
                                double lv = 0.299 * r + 0.587 * gg + 0.114 * b;
                                double mx = Math.Max(r, Math.Max(gg, b));
                                double mn = Math.Min(r, Math.Min(gg, b));
                                double sv = mx > 0.01 ? (mx - mn) / mx : 0.0;
                                lum[dOff + x] = lv;
                                sat[dOff + x] = sv;
                                glare[dOff + x] = (lv > 0.85 && sv < 0.16) || (lv > 0.93);
                            }
                        }
                    }
                    finally { small.UnlockBits(bd); }
                }

                int sw1 = sw + 1;
                double[] intL = new double[sw1 * (sh + 1)];
                double[] intS = new double[sw1 * (sh + 1)];
                int[] intC = new int[sw1 * (sh + 1)];
                int[] intGlare = new int[sw1 * (sh + 1)];

                for (int y = 1; y <= sh; y++)
                {
                    double rSumL = 0.0, rSumS = 0.0;
                    int rSumC = 0, rSumG = 0;
                    int prevRow = (y - 1) * sw1;
                    int curRow = y * sw1;
                    int srcRow = (y - 1) * sw;
                    for (int x = 1; x <= sw; x++)
                    {
                        int si = srcRow + (x - 1);
                        if (!glare[si])
                        {
                            rSumL += lum[si];
                            rSumS += sat[si];
                            rSumC += 1;
                        }
                        else
                        {
                            rSumG += 1;
                        }
                        intL[curRow + x] = intL[prevRow + x] + rSumL;
                        intS[curRow + x] = intS[prevRow + x] + rSumS;
                        intC[curRow + x] = intC[prevRow + x] + rSumC;
                        intGlare[curRow + x] = intGlare[prevRow + x] + rSumG;
                    }
                }

                int minDim = Math.Min(sw, sh);
                int minRp = Math.Max(4, (int)Math.Round(minDim * 0.022));
                int maxRp = Math.Max(minRp + 6, (int)Math.Round(minDim * 0.22));
                int marginX = Math.Max(4, (int)(sw * 0.08));
                int marginY = Math.Max(4, (int)(sh * 0.08));

                const int MAX_CANDIDATES = 12;
                EyeCandidate[] cands = new EyeCandidate[MAX_CANDIDATES];
                int candCount = 0;

                for (int pass = 0; pass < 2; pass++)
                {
                    bool requireHorizontalSides = (pass == 0);
                    candCount = 0;

                    for (int rp = minRp; rp <= maxRp; rp = Math.Max(rp + 2, (int)Math.Round(rp * 1.20)))
                    {
                        int areaBox = (2 * rp) * (2 * rp);
                        int irIn = Math.Max(rp + 2, (int)Math.Round(rp * 1.22));
                        int irOut = Math.Max(irIn + 2, (int)Math.Round(rp * 2.55));
                        int irY0 = -Math.Max(1, (int)Math.Round(rp * 0.15));
                        int irY1 = Math.Max(3, (int)Math.Round(rp * 1.25));
                        int irHalfW = Math.Max(2, (int)Math.Round(rp * 0.85));
                        int hHalf = Math.Max(1, rp / 2);
                        int scIn = Math.Max(irOut + 1, (int)Math.Round(rp * 2.80));
                        int scOut = Math.Max(scIn + 2, (int)Math.Round(rp * 4.40));

                        for (int cy = marginY; cy < sh - marginY; cy += 2)
                        {
                            for (int cx = marginX; cx < sw - marginX; cx += 2)
                            {
                                double inL, inS; int inCnt;
                                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx - rp, cy - rp, cx + rp, cy + rp, out inL, out inS, out inCnt);
                                if (inCnt < Math.Max(4, areaBox / 4) || inL > 0.26 || inS > 0.44) continue;

                                double lL, lS, rL, rS; int lCnt, rCnt;
                                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx - irOut, cy + irY0, cx - irIn, cy + irY1, out lL, out lS, out lCnt);
                                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx + irIn, cy + irY0, cx + irOut, cy + irY1, out rL, out rS, out rCnt);
                                if (lCnt < 4 || rCnt < 4) continue;

                                double bL, bS; int bCnt;
                                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx - irHalfW, cy + irIn, cx + irHalfW, cy + (int)Math.Round(rp * 2.45), out bL, out bS, out bCnt);
                                if (bCnt < 4) continue;

                                double minSideL = Math.Min(lL, Math.Min(rL, bL));
                                double avgIrisL = (lL + rL + bL) / 3.0;
                                if (minSideL < inL + 0.045 || avgIrisL < inL + 0.075) continue;

                                if (requireHorizontalSides)
                                {
                                    double hLL, hLS, hRL, hRS; int hLC, hRC;
                                    BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx - irOut, cy - hHalf, cx - irIn, cy + hHalf, out hLL, out hLS, out hLC);
                                    BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx + irIn, cy - hHalf, cx + irOut, cy + hHalf, out hRL, out hRS, out hRC);
                                    if (hLC < 2 || hRC < 2 || hLL < 0.15 || hRL < 0.15 || hLL < inL + 0.06 || hRL < inL + 0.06)
                                        continue;
                                }

                                double uL, uLS, uR, uRS; int uLC, uRC;
                                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx - irOut, cy - rp, cx - irIn, cy, out uL, out uLS, out uLC);
                                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx + irIn, cy - rp, cx + irOut, cy, out uR, out uRS, out uRC);
                                double lashPenalty = (uLC >= 3 && uRC >= 3 && uL < 0.16 && uR < 0.16) ? 0.38 : 1.0;

                                double slL, slS, srL, srS; int slCnt, srCnt;
                                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx - scOut, cy + irY0, cx - scIn, cy + irY1 + rp / 2, out slL, out slS, out slCnt);
                                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, cx + scIn, cy + irY0, cx + scOut, cy + irY1 + rp / 2, out srL, out srS, out srCnt);
                                double scleraBonus = 0.0;
                                if (slCnt >= 3 && slL > lL + 0.05 && slS < 0.34) scleraBonus += 0.55;
                                if (srCnt >= 3 && srL > rL + 0.05 && srS < 0.34) scleraBonus += 0.55;

                                int gx0 = Math.Max(0, cx - rp - 1), gy0 = Math.Max(0, cy - rp - 2);
                                int gx1 = Math.Min(sw, cx + rp + 1), gy1 = Math.Min(sh, cy + rp);
                                int gCnt = intGlare[gy1 * sw1 + gx1] - intGlare[gy0 * sw1 + gx1] - intGlare[gy1 * sw1 + gx0] + intGlare[gy0 * sw1 + gx0];
                                double catchlightBonus = (gCnt >= 1 && gCnt <= (areaBox * 2) / 3 && inL < 0.22) ? 0.52 : 0.0;

                                double contrast = (minSideL - inL) + 0.55 * (avgIrisL - inL);
                                double darkness = Math.Pow(Math.Max(0.02, 0.36 - inL), 1.25) * (1.0 - inS * 0.70);
                                double sym = 1.0 / (1.0 + Math.Abs(lL - rL) * 3.8 + Math.Abs(bL - 0.5 * (lL + rL)) * 2.4);
                                double dxN = (cx - sw * 0.5) / (sw * 0.5);
                                double dyN = (cy - sh * 0.5) / (sh * 0.5);
                                double centerBias = Math.Max(0.55, 1.0 - 0.20 * Math.Sqrt(dxN * dxN + dyN * dyN));

                                double score = contrast * darkness * sym * lashPenalty * (1.0 + 0.45 * scleraBonus + catchlightBonus) * centerBias;
                                if (score <= 0.0) continue;

                                int nearIdx = -1;
                                for (int k = 0; k < candCount; k++)
                                {
                                    double sep = Math.Max(6.0, Math.Min(rp, cands[k].Rp) * 0.9);
                                    double ddx = cx - cands[k].Cx;
                                    double ddy = cy - cands[k].Cy;
                                    if (ddx * ddx + ddy * ddy <= sep * sep)
                                    {
                                        nearIdx = k;
                                        break;
                                    }
                                }

                                if (nearIdx >= 0)
                                {
                                    if (score > cands[nearIdx].Score)
                                    {
                                        cands[nearIdx].Cx = cx; cands[nearIdx].Cy = cy; cands[nearIdx].Rp = rp;
                                        cands[nearIdx].Score = score; cands[nearIdx].InL = inL; cands[nearIdx].AvgIrisL = avgIrisL;
                                    }
                                }
                                else if (candCount < MAX_CANDIDATES)
                                {
                                    cands[candCount].Cx = cx; cands[candCount].Cy = cy; cands[candCount].Rp = rp;
                                    cands[candCount].Score = score; cands[candCount].InL = inL; cands[candCount].AvgIrisL = avgIrisL;
                                    candCount++;
                                }
                                else
                                {
                                    int worstIdx = 0;
                                    double worstScore = cands[0].Score;
                                    for (int k = 1; k < candCount; k++)
                                    {
                                        if (cands[k].Score < worstScore)
                                        {
                                            worstScore = cands[k].Score;
                                            worstIdx = k;
                                        }
                                    }
                                    if (score > worstScore)
                                    {
                                        cands[worstIdx].Cx = cx; cands[worstIdx].Cy = cy; cands[worstIdx].Rp = rp;
                                        cands[worstIdx].Score = score; cands[worstIdx].InL = inL; cands[worstIdx].AvgIrisL = avgIrisL;
                                    }
                                }
                            }
                        }
                    }

                    if (candCount > 0) break;
                }

                if (candCount == 0) return false;

                double bestScore = -1.0;
                int bestX = sw / 2, bestY = sh / 2, bestRp = Math.Max(5, minDim / 10);
                double[] rayRadii = new double[12];
                double[] rayWeights = new double[12];

                for (int ci = 0; ci < candCount; ci++)
                {
                    EyeCandidate cand = cands[ci];
                    double midCut = cand.InL + Math.Max(0.06, (cand.AvgIrisL - cand.InL) * 0.40);
                    double minRayR = 9999.0, maxRayR = 0.0;
                    double wSum = 0.0, rwSum = 0.0;
                    int validRays = 0, lowerLatRays = 0;
                    double rStart = Math.Max(1.5, cand.Rp * 0.30);
                    double rEnd = Math.Min(minDim * 0.30, cand.Rp * 2.15);

                    for (int k = 0; k < 12; k++)
                    {
                        int deg = k * 30;
                        double th = deg * (Math.PI / 180.0);
                        double ct = Math.Cos(th), st = Math.Sin(th);
                        double wRay = (deg == 0 || deg == 30 || deg == 60 || deg == 120 || deg == 150 || deg == 180)
                            ? 1.6
                            : (deg == 90 ? 1.3 : 0.6);

                        double foundR = -1.0;
                        for (double r = rStart; r <= rEnd; r += 0.5)
                        {
                            int rx = (int)Math.Round(cand.Cx + ct * r);
                            int ry = (int)Math.Round(cand.Cy + st * r);
                            if (rx < 0 || rx >= sw || ry < 0 || ry >= sh) break;
                            int si = ry * sw + rx;
                            if (glare[si]) continue;
                            if (lum[si] >= midCut)
                            {
                                foundR = r;
                                break;
                            }
                        }

                        if (foundR > 0.0)
                        {
                            rayRadii[validRays] = foundR;
                            rayWeights[validRays] = wRay;
                            validRays++;
                            if (deg <= 180) lowerLatRays++;
                            if (foundR < minRayR) minRayR = foundR;
                            if (foundR > maxRayR) maxRayR = foundR;
                            wSum += wRay;
                            rwSum += foundR * wRay;
                        }
                    }

                    if (validRays < 5 || lowerLatRays < 3 || maxRayR <= 0.1 || (minRayR / maxRayR) < 0.42)
                        continue;

                    double meanRayR = rwSum / Math.Max(0.001, wSum);
                    double varSum = 0.0;
                    for (int k = 0; k < validRays; k++)
                    {
                        double diff = rayRadii[k] - meanRayR;
                        varSum += diff * diff * rayWeights[k];
                    }
                    double stdRayR = Math.Sqrt(varSum / Math.Max(0.001, wSum));
                    double roundness = (minRayR / maxRayR) * Math.Exp(-(stdRayR / Math.Max(1.0, meanRayR)) * 1.5);
                    double finalScore = cand.Score * (0.35 + 0.65 * roundness) * (0.5 + 0.5 * (validRays / 12.0));

                    if (finalScore > bestScore)
                    {
                        bestScore = finalScore;
                        bestX = cand.Cx; bestY = cand.Cy; bestRp = cand.Rp;
                    }
                }

                if (bestScore <= 0.0) return false;

                double pInL, pInS; int pInC;
                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, bestX - bestRp, bestY - bestRp, bestX + bestRp, bestY + bestRp, out pInL, out pInS, out pInC);
                double pBotL, pBotS; int pBotC;
                BoxStatsNonGlare(intL, intS, intC, sw1, sw, sh, bestX - bestRp / 2, bestY + bestRp + 1, bestX + bestRp / 2 + 1, bestY + bestRp * 2 + 2, out pBotL, out pBotS, out pBotC);
                double darkCut = pInL + Math.Max(0.035, (pBotL - pInL) * 0.36);

                int searchR = (int)Math.Ceiling(bestRp * 1.35);
                double sumWx = 0.0, sumWy = 0.0, sumW = 0.0;
                for (int y = Math.Max(0, bestY - searchR); y <= Math.Min(sh - 1, bestY + searchR); y++)
                {
                    for (int x = Math.Max(0, bestX - searchR); x <= Math.Min(sw - 1, bestX + searchR); x++)
                    {
                        int ddx = x - bestX, ddy = y - bestY;
                        if (ddx * ddx + ddy * ddy > searchR * searchR) continue;
                        int si = y * sw + x;
                        if (glare[si] || lum[si] >= darkCut) continue;
                        double wgt = (darkCut - lum[si]) * (1.0 - sat[si] * 0.6);
                        sumWx += x * wgt; sumWy += y * wgt; sumW += wgt;
                    }
                }

                double refPx = sumW > 0.001 ? (sumWx / sumW) : bestX;
                double refPy = sumW > 0.001 ? (sumWy / sumW) : bestY;

                double bestPGrad = -1.0;
                double refPr = bestRp;
                double minTestPr = Math.Max(2.5, bestRp * 0.58);
                double maxTestPr = Math.Min(minDim * 0.26, bestRp * 1.55);
                for (double testR = minTestPr; testR <= maxTestPr; testR += 0.40)
                {
                    double inAcc = 0.0, outAcc = 0.0;
                    int cnt = 0;
                    for (int k = 0; k <= 24; k++)
                    {
                        double th = (-15.0 + (k / 24.0) * 210.0) * (Math.PI / 180.0);
                        double ct = Math.Cos(th), st = Math.Sin(th);
                        int ix = (int)Math.Round(refPx + ct * (testR * 0.78));
                        int iy = (int)Math.Round(refPy + st * (testR * 0.78));
                        int ox = (int)Math.Round(refPx + ct * (testR * 1.25 + 0.8));
                        int oy = (int)Math.Round(refPy + st * (testR * 1.25 + 0.8));
                        if (ix < 0 || ix >= sw || iy < 0 || iy >= sh || ox < 0 || ox >= sw || oy < 0 || oy >= sh) continue;
                        int ii = iy * sw + ix, oi = oy * sw + ox;
                        if (glare[ii] || glare[oi]) continue;
                        inAcc += lum[ii]; outAcc += lum[oi];
                        cnt++;
                    }
                    if (cnt >= 8)
                    {
                        double grad = (outAcc - inAcc) / cnt;
                        if (grad > bestPGrad) { bestPGrad = grad; refPr = testR; }
                    }
                }

                double refIx = refPx, refIy = refPy, refIr = refPr * 3.15;
                double bestLimbus = -999.0;
                double minIr = Math.Max(refPr * 2.0, 7.0);
                double maxIr = Math.Min(minDim * 0.49, refPr * 4.5);
                double offStep = Math.Max(0.8, refPr * 0.16);

                for (int oyIdx = -2; oyIdx <= 1; oyIdx++)
                {
                    for (int oxIdx = -1; oxIdx <= 1; oxIdx++)
                    {
                        double tCx = refPx + oxIdx * offStep;
                        double tCy = refPy + oyIdx * offStep;
                        for (double tIr = minIr; tIr <= maxIr; tIr += 0.70)
                        {
                            double lInL = 0, lOutL = 0, lInS = 0, lOutS = 0, lRingSum = 0; int lN = 0, lRingN = 0;
                            double rInL = 0, rOutL = 0, rInS = 0, rOutS = 0, rRingSum = 0; int rN = 0, rRingN = 0;

                            for (int k = 0; k <= 10; k++)
                            {
                                double angR = (6.0 + (k / 10.0) * 48.0) * (Math.PI / 180.0);
                                double cr = Math.Cos(angR), sr = Math.Sin(angR);
                                int rix = (int)Math.Round(tCx + cr * (tIr * 0.88));
                                int riy = (int)Math.Round(tCy + sr * (tIr * 0.88));
                                int rox = (int)Math.Round(tCx + cr * (tIr * 1.12 + 1.0));
                                int roy = (int)Math.Round(tCy + sr * (tIr * 1.12 + 1.0));
                                if (rix >= 0 && rix < sw && riy >= 0 && riy < sh && rox >= 0 && rox < sw && roy >= 0 && roy < sh)
                                {
                                    int ii = riy * sw + rix, oi = roy * sw + rox;
                                    if (!glare[ii] && !glare[oi])
                                    {
                                        rInL += lum[ii]; rOutL += lum[oi]; rInS += sat[ii]; rOutS += sat[oi]; rN++;
                                    }
                                }
                                int rx72 = (int)Math.Round(tCx + cr * (tIr * 0.72));
                                int ry72 = (int)Math.Round(tCy + sr * (tIr * 0.72));
                                int rx97 = (int)Math.Round(tCx + cr * (tIr * 0.97));
                                int ry97 = (int)Math.Round(tCy + sr * (tIr * 0.97));
                                int rx116 = (int)Math.Round(tCx + cr * (tIr * 1.16));
                                int ry116 = (int)Math.Round(tCy + sr * (tIr * 1.16));
                                if (rx72 >= 0 && rx72 < sw && ry72 >= 0 && ry72 < sh &&
                                    rx97 >= 0 && rx97 < sw && ry97 >= 0 && ry97 < sh &&
                                    rx116 >= 0 && rx116 < sw && ry116 >= 0 && ry116 < sh)
                                {
                                    int i72 = ry72 * sw + rx72, i97 = ry97 * sw + rx97, i116 = ry116 * sw + rx116;
                                    if (!glare[i72] && !glare[i97] && !glare[i116])
                                    {
                                        double ring = 0.5 * (lum[i72] + lum[i116]) - lum[i97];
                                        if (ring > 0.0) rRingSum += ring;
                                        rRingN++;
                                    }
                                }

                                double angL = (126.0 + (k / 10.0) * 48.0) * (Math.PI / 180.0);
                                double cl = Math.Cos(angL), sl = Math.Sin(angL);
                                int lix = (int)Math.Round(tCx + cl * (tIr * 0.88));
                                int liy = (int)Math.Round(tCy + sl * (tIr * 0.88));
                                int lox = (int)Math.Round(tCx + cl * (tIr * 1.12 + 1.0));
                                int loy = (int)Math.Round(tCy + sl * (tIr * 1.12 + 1.0));
                                if (lix >= 0 && lix < sw && liy >= 0 && liy < sh && lox >= 0 && lox < sw && loy >= 0 && loy < sh)
                                {
                                    int ii = liy * sw + lix, oi = loy * sw + lox;
                                    if (!glare[ii] && !glare[oi])
                                    {
                                        lInL += lum[ii]; lOutL += lum[oi]; lInS += sat[ii]; lOutS += sat[oi]; lN++;
                                    }
                                }
                                int lx72 = (int)Math.Round(tCx + cl * (tIr * 0.72));
                                int ly72 = (int)Math.Round(tCy + sl * (tIr * 0.72));
                                int lx97 = (int)Math.Round(tCx + cl * (tIr * 0.97));
                                int ly97 = (int)Math.Round(tCy + sl * (tIr * 0.97));
                                int lx116 = (int)Math.Round(tCx + cl * (tIr * 1.16));
                                int ly116 = (int)Math.Round(tCy + sl * (tIr * 1.16));
                                if (lx72 >= 0 && lx72 < sw && ly72 >= 0 && ly72 < sh &&
                                    lx97 >= 0 && lx97 < sw && ly97 >= 0 && ly97 < sh &&
                                    lx116 >= 0 && lx116 < sw && ly116 >= 0 && ly116 < sh)
                                {
                                    int i72 = ly72 * sw + lx72, i97 = ly97 * sw + lx97, i116 = ly116 * sw + lx116;
                                    if (!glare[i72] && !glare[i97] && !glare[i116])
                                    {
                                        double ring = 0.5 * (lum[i72] + lum[i116]) - lum[i97];
                                        if (ring > 0.0) lRingSum += ring;
                                        lRingN++;
                                    }
                                }
                            }

                            if (lN >= 5 && rN >= 5)
                            {
                                double lRing = lRingN > 0 ? (lRingSum / lRingN) : 0.0;
                                double rRing = rRingN > 0 ? (rRingSum / rRingN) : 0.0;
                                double eL = ((lOutL - lInL) / lN) + 0.24 * ((lInS - lOutS) / lN) + 0.45 * lRing;
                                double eR = ((rOutL - rInL) / rN) + 0.24 * ((rInS - rOutS) / rN) + 0.45 * rRing;
                                double ratioPenalty = Math.Abs((tIr / refPr) - 3.15) * 0.025;
                                double limbScore = Math.Min(eL, eR) * 1.40 + 0.5 * (eL + eR) - ratioPenalty;
                                if (limbScore > bestLimbus)
                                {
                                    bestLimbus = limbScore;
                                    refIx = tCx; refIy = tCy; refIr = tIr;
                                }
                            }
                        }
                    }
                }

                if (bestLimbus < 0.025)
                {
                    refIx = refPx; refIy = refPy;
                    refIr = Math.Min(minDim * 0.46, refPr * 3.10);
                }

                float invScale = (float)(1.0 / scale);
                pupilCx = (float)(refPx * invScale);
                pupilCy = (float)(refPy * invScale);
                pupilR = (float)(refPr * invScale);
                irisCx = (float)(refIx * invScale);
                irisCy = (float)(refIy * invScale);
                irisR = (float)(refIr * invScale);

                if (float.IsNaN(pupilCx) || float.IsInfinity(pupilCx) ||
                    float.IsNaN(pupilCy) || float.IsInfinity(pupilCy) ||
                    float.IsNaN(pupilR) || float.IsInfinity(pupilR) ||
                    float.IsNaN(irisCx) || float.IsInfinity(irisCx) ||
                    float.IsNaN(irisCy) || float.IsInfinity(irisCy) ||
                    float.IsNaN(irisR) || float.IsInfinity(irisR))
                    return false;

                float srcMinDim = Math.Min(srcW, srcH);
                if (pupilR < 4f || irisR < pupilR * 1.75f || irisR > srcMinDim * 0.49f)
                    return false;
                if (irisCx < srcW * 0.06f || irisCx > srcW * 0.94f ||
                    irisCy < srcH * 0.06f || irisCy > srcH * 0.94f ||
                    pupilCx < srcW * 0.06f || pupilCx > srcW * 0.94f ||
                    pupilCy < srcH * 0.06f || pupilCy > srcH * 0.94f)
                    return false;

                return true;
            }
            catch { return false; }
        }

        private static void SampleBilinear(byte[] bgra, int stride, int w, int h, double fx, double fy, out double r, out double g, out double b)
        {
            if (fx < 0.0) fx = 0.0; else if (fx > w - 1.001) fx = w - 1.001;
            if (fy < 0.0) fy = 0.0; else if (fy > h - 1.001) fy = h - 1.001;
            int x0 = (int)fx, y0 = (int)fy;
            int x1 = x0 + 1; if (x1 >= w) x1 = w - 1;
            int y1 = y0 + 1; if (y1 >= h) y1 = h - 1;
            double tx = fx - x0, ty = fy - y0;
            double invTx = 1.0 - tx, invTy = 1.0 - ty;

            int o00 = y0 * stride + x0 * 4;
            int o10 = y0 * stride + x1 * 4;
            int o01 = y1 * stride + x0 * 4;
            int o11 = y1 * stride + x1 * 4;

            double w00 = invTx * invTy, w10 = tx * invTy, w01 = invTx * ty, w11 = tx * ty;
            b = bgra[o00] * w00 + bgra[o10] * w10 + bgra[o01] * w01 + bgra[o11] * w11;
            g = bgra[o00 + 1] * w00 + bgra[o10 + 1] * w10 + bgra[o01 + 1] * w01 + bgra[o11 + 1] * w11;
            r = bgra[o00 + 2] * w00 + bgra[o10 + 2] * w10 + bgra[o01 + 2] * w01 + bgra[o11 + 2] * w11;
        }

        private static bool IsLateralCleanSector(int a)
        {
            int A = CustomIrisData.ANGLES;
            int q1 = (int)(A * 0.10);
            int q2 = (int)(A * 0.40);
            int q3 = (int)(A * 0.60);
            int q4 = (int)(A * 0.90);
            return (a <= q1 || a >= q4) || (a >= q2 && a <= q3);
        }

        private static bool IsRightHalfAngle(int a)
        {
            int A = CustomIrisData.ANGLES;
            return (a < (A / 4) || a >= (A * 3) / 4);
        }

        public static CustomIrisData ScanBitmapToCustomIris(
            Bitmap bmp,
            float irisCx, float irisCy, float irisR,
            float pupilCx, float pupilCy, float pupilR,
            bool catPupil, bool autoCleanArtifacts, float vividness,
            byte[] manualGlareMask = null, int maskW = 0, int maskH = 0)
        {
            if (bmp == null) return null;
            int w = bmp.Width, h = bmp.Height;
            if (w < 4 || h < 4) return null;

            int A = CustomIrisData.ANGLES;
            int R = CustomIrisData.RADII;
            int N = CustomIrisData.TOTAL;
            int angMask = A - 1;

            byte[] srcBytes;
            int stride;
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                stride = Math.Abs(bd.Stride);
                srcBytes = new byte[stride * h];
                Marshal.Copy(bd.Scan0, srcBytes, 0, srcBytes.Length);
            }
            finally { bmp.UnlockBits(bd); }

            double[] pR = new double[N];
            double[] pG = new double[N];
            double[] pB = new double[N];
            bool hasManualMask = (manualGlareMask != null && maskW > 0 && maskH > 0 && manualGlareMask.Length >= maskW * maskH);
            bool[] manualBad = hasManualMask ? new bool[N] : null;
            bool anyManualBad = false;

            float safeIrisR = Math.Max(4f, irisR);
            float safePupilR = Math.Max(1.5f, Math.Min(safeIrisR * 0.82f, pupilR));
            float catW, catH;
            GetCatAxesFromSelection(safeIrisR, safePupilR, out catW, out catH);

            double twoPi = Math.PI * 2.0;
            float effOuterR = safeIrisR * 0.98f;
            for (int a = 0; a < A; a++)
            {
                int rowOff = a * R;
                for (int ri = 0; ri < R; ri++)
                {
                    double accR = 0.0, accG = 0.0, accB = 0.0;
                    bool hitManual = false;
                    for (int sa = 0; sa < 2; sa++)
                    {
                        double theta = ((a + (sa == 0 ? 0.25 : 0.75)) / (double)A) * twoPi;
                        double cosT = Math.Cos(theta);
                        double sinT = Math.Sin(theta);
                        double pRad = (catPupil
                            ? GetCatPupilRadius(Math.Abs(cosT), Math.Abs(sinT), catW, catH)
                            : (double)safePupilR) * 1.06;
                        if (pRad > effOuterR * 0.88) pRad = effOuterR * 0.88;

                        double inX = pupilCx + cosT * pRad;
                        double inY = pupilCy + sinT * pRad;
                        double outX = irisCx + cosT * effOuterR;
                        double outY = irisCy + sinT * effOuterR;

                        for (int sr = 0; sr < 2; sr++)
                        {
                            double rn = (ri + (sr == 0 ? 0.25 : 0.75)) / (double)R;
                            double sx = inX + (outX - inX) * rn;
                            double sy = inY + (outY - inY) * rn;
                            if (hasManualMask)
                            {
                                int mx = (int)(sx * maskW / w);
                                int my = (int)(sy * maskH / h);
                                if (mx < 0) mx = 0; else if (mx >= maskW) mx = maskW - 1;
                                if (my < 0) my = 0; else if (my >= maskH) my = maskH - 1;
                                if (manualGlareMask[my * maskW + mx] > 0) hitManual = true;
                            }
                            double cr, cg, cb;
                            SampleBilinear(srcBytes, stride, w, h, sx, sy, out cr, out cg, out cb);
                            accR += cr; accG += cg; accB += cb;
                        }
                    }
                    int idx = rowOff + ri;
                    pR[idx] = accR * 0.25;
                    pG[idx] = accG * 0.25;
                    pB[idx] = accB * 0.25;
                    if (hitManual)
                    {
                        manualBad[idx] = true;
                        anyManualBad = true;
                    }
                }
            }

            {
                List<double> wbRList = new List<double>(160);
                List<double> wbGList = new List<double>(160);
                List<double> wbBList = new List<double>(160);
                double[] rMults = new double[] { 1.10, 1.15, 1.20, 1.25, 1.30 };
                for (int ri = 0; ri < rMults.Length; ri++)
                {
                    double sr = safeIrisR * rMults[ri];
                    for (int side = 0; side < 2; side++)
                    {
                        int degStart = side == 0 ? -22 : 158;
                        int degEnd = side == 0 ? 22 : 202;
                        for (int deg = degStart; deg <= degEnd; deg += 2)
                        {
                            double th = deg * (Math.PI / 180.0);
                            double sx = irisCx + Math.Cos(th) * sr;
                            double sy = irisCy + Math.Sin(th) * sr;
                            if (sx < 0.0 || sx >= w - 1.0 || sy < 0.0 || sy >= h - 1.0) continue;
                            double cr, cg, cb;
                            SampleBilinear(srcBytes, stride, w, h, sx, sy, out cr, out cg, out cb);
                            double r01 = cr / 255.0, g01 = cg / 255.0, b01 = cb / 255.0;
                            double lv = 0.299 * r01 + 0.587 * g01 + 0.114 * b01;
                            double mx = Math.Max(r01, Math.Max(g01, b01));
                            double mn = Math.Min(r01, Math.Min(g01, b01));
                            double sv = mx > 0.006 ? (mx - mn) / mx : 0.0;
                            if (lv >= 0.42 && lv <= 0.94 && sv <= 0.24)
                            {
                                wbRList.Add(r01);
                                wbGList.Add(g01);
                                wbBList.Add(b01);
                            }
                        }
                    }
                }

                if (wbRList.Count >= 24)
                {
                    double medR = ComputeMedian(wbRList);
                    double medG = ComputeMedian(wbGList);
                    double medB = ComputeMedian(wbBList);
                    double avgW = (medR + medG + medB) / 3.0;
                    double wbR = ClampDouble(1.0 + ((avgW / Math.Max(0.05, medR)) - 1.0) * 0.65, 0.78, 1.28);
                    double wbG = ClampDouble(1.0 + ((avgW / Math.Max(0.05, medG)) - 1.0) * 0.65, 0.78, 1.28);
                    double wbB = ClampDouble(1.0 + ((avgW / Math.Max(0.05, medB)) - 1.0) * 0.65, 0.78, 1.28);
                    for (int i = 0; i < N; i++)
                    {
                        pR[i] = ClampDouble(pR[i] * wbR, 0.0, 255.0);
                        pG[i] = ClampDouble(pG[i] * wbG, 0.0, 255.0);
                        pB[i] = ClampDouble(pB[i] * wbB, 0.0, 255.0);
                    }
                }
            }

            double[] bad = null;
            int riZoneStart = R / 8;
            int riZoneEnd = (R * 3) / 4;
            int riScleraStart = (int)(R * 0.69);
            int riOutStart = (int)(R * 0.75);
            int riRefOut = Math.Min(R - 1, (int)(R * 0.60));
            if (autoCleanArtifacts)
            {
                double[] rawL = new double[N];
                double[] rawS = new double[N];
                double[] normCr = new double[N];
                double[] normCg = new double[N];
                double[] normCb = new double[N];

                for (int i = 0; i < N; i++)
                {
                    double rr = pR[i] / 255.0, gg = pG[i] / 255.0, bb = pB[i] / 255.0;
                    rawL[i] = 0.299 * rr + 0.587 * gg + 0.114 * bb;
                    double mx = Math.Max(rr, Math.Max(gg, bb));
                    double mn = Math.Min(rr, Math.Min(gg, bb));
                    rawS[i] = mx > 0.006 ? (mx - mn) / mx : 0.0;
                    double sumC = pR[i] + pG[i] + pB[i] + 18.0;
                    normCr[i] = pR[i] / sumC;
                    normCg[i] = pG[i] / sumC;
                    normCb[i] = pB[i] / sumC;
                }

                double sideRefL = 0.0, sideRefRg = 0.0, sideRefGb = 0.0;
                int sideRefN = 0;
                for (int a = 0; a < A; a++)
                {
                    if (!IsLateralCleanSector(a)) continue;
                    int off = a * R;
                    for (int ri = riZoneStart; ri <= riZoneEnd; ri++)
                    {
                        int idx = off + ri;
                        if (manualBad != null && manualBad[idx]) continue;
                        double lv = rawL[idx], sv = rawS[idx];
                        if ((lv > 0.88 && sv < 0.14) || lv > 0.94 || lv < 0.04) continue;
                        sideRefL += lv;
                        sideRefRg += (pR[idx] - pG[idx]) / 255.0;
                        sideRefGb += (pG[idx] - pB[idx]) / 255.0;
                        sideRefN++;
                    }
                }
                if (sideRefN > 0)
                {
                    sideRefL /= sideRefN;
                    sideRefRg /= sideRefN;
                    sideRefGb /= sideRefN;
                }
                else
                {
                    sideRefL = 0.35;
                }

                bool[] isCleanRef = new bool[A];
                double[] angleQual = new double[A];
                List<double> qualSorted = new List<double>(A);

                for (int a = 0; a < A; a++)
                {
                    double theta = (a / (double)A) * twoPi;
                    double sinT = Math.Sin(theta);

                    double midL = 0.0, outL = 0.0, midRg = 0.0, midGb = 0.0;
                    int midN = 0, outN = 0, glareCnt = 0;
                    int off = a * R;
                    for (int ri = riZoneStart; ri <= riZoneEnd; ri++)
                    {
                        int idx = off + ri;
                        if (manualBad != null && manualBad[idx]) { glareCnt++; continue; }
                        double lv = rawL[idx], sv = rawS[idx];
                        if ((lv > 0.88 && sv < 0.14) || lv > 0.94) { glareCnt++; continue; }
                        midL += lv;
                        midRg += (pR[idx] - pG[idx]) / 255.0;
                        midGb += (pG[idx] - pB[idx]) / 255.0;
                        midN++;
                    }
                    for (int ri = riOutStart; ri < R; ri++)
                    {
                        int idx = off + ri;
                        if (manualBad != null && manualBad[idx]) continue;
                        double lv = rawL[idx], sv = rawS[idx];
                        if ((lv > 0.88 && sv < 0.14) || lv > 0.94) continue;
                        outL += lv;
                        outN++;
                    }

                    if (midN < Math.Max(8, (riZoneEnd - riZoneStart) / 3)) { angleQual[a] = -999.0; continue; }
                    midL /= midN; midRg /= midN; midGb /= midN;
                    outL = outN > 0 ? (outL / outN) : midL;

                    if (sinT < -0.18)
                    {
                        double lumDiff = Math.Abs(midL - sideRefL);
                        double chromaDiff = Math.Abs(midRg - sideRefRg) + Math.Abs(midGb - sideRefGb);
                        if (midL < sideRefL * 0.62 || lumDiff > 0.22 || chromaDiff > 0.16)
                        {
                            angleQual[a] = -999.0;
                            continue;
                        }
                    }

                    double overOutPenalty = outL > midL + 0.05 ? (outL - (midL + 0.05)) * 2.4 : 0.0;
                    double pinkSkinPenalty = (midRg > 0.11 && midGb < 0.06 && outL > midL) ? 0.35 : 0.0;
                    double glarePen = (glareCnt / (double)Math.Max(1, riZoneEnd - riZoneStart + 1)) * 0.9;
                    double sideBonus = Math.Abs(Math.Cos(theta)) * 0.04;

                    double q = midL + sideBonus - overOutPenalty - pinkSkinPenalty - glarePen;
                    angleQual[a] = q;
                    qualSorted.Add(q);
                }

                if (qualSorted.Count >= 48)
                {
                    qualSorted.Sort();
                    double qCut = qualSorted[(int)(qualSorted.Count * 0.45)];
                    int selectedCnt = 0;
                    for (int a = 0; a < A; a++)
                    {
                        if (angleQual[a] >= qCut && angleQual[a] > -100.0)
                        {
                            isCleanRef[a] = true;
                            selectedCnt++;
                        }
                    }
                    if (selectedCnt < 40)
                    {
                        for (int a = 0; a < A; a++) if (IsLateralCleanSector(a)) isCleanRef[a] = true;
                    }
                }
                else
                {
                    for (int a = 0; a < A; a++) if (IsLateralCleanSector(a)) isCleanRef[a] = true;
                }

                double[] refMedL = new double[R];
                double[] refQ20L = new double[R];
                double[] refQ80L = new double[R];
                double[] refMedS = new double[R];
                double[] refCr = new double[R];
                double[] refCg = new double[R];
                double[] refCb = new double[R];
                double[] refChromaMad = new double[R];

                List<double> tmpL = new List<double>(256);
                List<double> tmpS = new List<double>(256);
                List<double> tmpCr = new List<double>(256);
                List<double> tmpCg = new List<double>(256);
                List<double> tmpCb = new List<double>(256);
                List<double> tmpDist = new List<double>(256);

                for (int ri = 0; ri < R; ri++)
                {
                    tmpL.Clear(); tmpS.Clear(); tmpCr.Clear(); tmpCg.Clear(); tmpCb.Clear();
                    for (int a = 0; a < A; a++)
                    {
                        if (!isCleanRef[a]) continue;
                        int idx = a * R + ri;
                        if (manualBad != null && manualBad[idx]) continue;
                        double lv = rawL[idx], sv = rawS[idx];
                        if ((lv > 0.88 && sv < 0.14) || lv > 0.94 || lv < 0.035) continue;
                        tmpL.Add(lv); tmpS.Add(sv);
                        tmpCr.Add(normCr[idx]); tmpCg.Add(normCg[idx]); tmpCb.Add(normCb[idx]);
                    }

                    if (tmpL.Count < 8)
                    {
                        for (int a = 0; a < A; a++)
                        {
                            if (!isCleanRef[a]) continue;
                            int idx = a * R + ri;
                            if (manualBad != null && manualBad[idx]) continue;
                            tmpL.Add(rawL[idx]); tmpS.Add(rawS[idx]);
                            tmpCr.Add(normCr[idx]); tmpCg.Add(normCg[idx]); tmpCb.Add(normCb[idx]);
                        }
                    }

                    if (tmpL.Count == 0)
                    {
                        for (int a = 0; a < A; a++)
                        {
                            int idx = a * R + ri;
                            tmpL.Add(rawL[idx]); tmpS.Add(rawS[idx]);
                            tmpCr.Add(normCr[idx]); tmpCg.Add(normCg[idx]); tmpCb.Add(normCb[idx]);
                        }
                    }

                    tmpL.Sort(); tmpS.Sort(); tmpCr.Sort(); tmpCg.Sort(); tmpCb.Sort();
                    int cnt = tmpL.Count;
                    refMedL[ri] = tmpL[cnt / 2];
                    refQ20L[ri] = tmpL[(int)(cnt * 0.20)];
                    refQ80L[ri] = tmpL[(int)(cnt * 0.80)];
                    refMedS[ri] = tmpS[cnt / 2];
                    refCr[ri] = tmpCr[cnt / 2];
                    refCg[ri] = tmpCg[cnt / 2];
                    refCb[ri] = tmpCb[cnt / 2];

                    tmpDist.Clear();
                    for (int a = 0; a < A; a++)
                    {
                        if (!isCleanRef[a]) continue;
                        int idx = a * R + ri;
                        if (manualBad != null && manualBad[idx]) continue;
                        double lv = rawL[idx], sv = rawS[idx];
                        if ((lv > 0.88 && sv < 0.14) || lv > 0.94 || lv < 0.035) continue;
                        double dcr = normCr[idx] - refCr[ri];
                        double dcg = normCg[idx] - refCg[ri];
                        double dcb = normCb[idx] - refCb[ri];
                        tmpDist.Add(Math.Sqrt(dcr * dcr + dcg * dcg + dcb * dcb));
                    }
                    if (tmpDist.Count > 0)
                    {
                        tmpDist.Sort();
                        refChromaMad[ri] = Math.Max(0.011, tmpDist[(int)(tmpDist.Count * 0.65)]);
                    }
                    else refChromaMad[ri] = 0.024;
                }

                double[] localAngL = new double[N];
                for (int a = 0; a < A; a++)
                {
                    for (int ri = 0; ri < R; ri++)
                    {
                        double s = 0.0;
                        for (int da = -14; da <= 14; da += 2) s += rawL[((a + da) & angMask) * R + ri];
                        localAngL[a * R + ri] = s / 15.0;
                    }
                }

                bad = new double[N];
                double refQ80OutL = refQ80L[riRefOut];
                double refMidOutS = refMedS[riRefOut];

                for (int a = 0; a < A; a++)
                {
                    double theta = (a / (double)A) * twoPi;
                    double sinT = Math.Sin(theta);
                    double upperShadowZone = Math.Max(0.0, Math.Min(1.0, (0.10 - sinT) / 0.75));
                    double lowerW = Math.Max(0.0, sinT);
                    double lidW = Math.Max(upperShadowZone, lowerW * 0.75);

                    for (int ri = 0; ri < R; ri++)
                    {
                        int idx = a * R + ri;
                        if (manualBad != null && manualBad[idx])
                        {
                            bad[idx] = 1.0;
                            continue;
                        }

                        double lv = rawL[idx];
                        double sv = rawS[idx];
                        double dcr = normCr[idx] - refCr[ri];
                        double dcg = normCg[idx] - refCg[ri];
                        double dcb = normCb[idx] - refCb[ri];
                        double cDist = Math.Sqrt(dcr * dcr + dcg * dcg + dcb * dcb);

                        double m = 0.0;

                        double relGlareThr = refQ80L[ri] + 0.19;
                        double relMaxGlareS = Math.Max(0.09, refMedS[ri] * 0.50);
                        if ((lv > 0.88 && sv < 0.14) || lv > 0.94)
                        {
                            double gEx = lv > 0.94 ? (0.85 + (lv - 0.94) * 2.5) : Math.Max(0.45, (lv - 0.88) / 0.06);
                            if (gEx > m) m = Math.Min(1.0, gEx);
                        }
                        if (lv > relGlareThr && sv < relMaxGlareS)
                        {
                            double gEx = (lv - relGlareThr) / 0.10;
                            if (gEx > m) m = Math.Min(1.0, gEx);
                        }

                        double darkThr = refQ20L[ri] * (0.50 + 0.40 * upperShadowZone);
                        if (lv < darkThr)
                        {
                            double dEx = (darkThr - lv) / Math.Max(0.035, darkThr * 0.28);
                            if (dEx > m) m = Math.Min(1.0, dEx);
                        }
                        if (lidW > 0.15 && lv < localAngL[idx] * (0.74 + 0.12 * lidW))
                        {
                            double lashEx = (localAngL[idx] * (0.74 + 0.12 * lidW) - lv) / 0.08;
                            if (lashEx > m) m = Math.Min(1.0, lashEx);
                        }

                        double cThr = Math.Max(0.030, refChromaMad[ri] * (3.4 - 1.45 * upperShadowZone));
                        if ((!isCleanRef[a] || lidW > 0.25) && cDist > cThr)
                        {
                            double cEx = (cDist - cThr) / 0.032;
                            if (cEx > m) m = Math.Min(1.0, cEx);
                        }
                        if (lidW > 0.28 && ri >= (int)(R * 0.47) && lv > refQ80L[ri] + 0.06)
                        {
                            double lidSkinEx = (lv - (refQ80L[ri] + 0.06)) / 0.085;
                            if (lidSkinEx > m) m = Math.Min(1.0, lidSkinEx);
                        }

                        if (ri >= riScleraStart)
                        {
                            double sclThrL = Math.Max(refQ80OutL + 0.11, refMedL[ri] + 0.12);
                            if (lv > sclThrL && (sv < Math.Max(0.08, refMidOutS * 0.48) || cDist > cThr * 1.15))
                            {
                                double sEx = (lv - sclThrL) / 0.075;
                                if (sEx > m) m = Math.Min(1.0, sEx);
                            }
                        }

                        bad[idx] = m;
                    }

                    if (upperShadowZone > 0.25 || lowerW > 0.45)
                    {
                        int rCut = -1;
                        int rStart = R / 8;
                        for (int ri = rStart; ri <= R - 3; ri++)
                        {
                            if (bad[a * R + ri] >= 0.40 && bad[a * R + ri + 1] >= 0.40 && bad[a * R + ri + 2] >= 0.36)
                            {
                                rCut = Math.Max(rStart - 2, ri - 1);
                                break;
                            }
                        }
                        if (rCut >= 0)
                        {
                            for (int ri = rCut; ri < R; ri++) bad[a * R + ri] = 1.0;
                        }
                    }
                }

                double[] dilated = new double[N];
                for (int a = 0; a < A; a++)
                {
                    for (int ri = 0; ri < R; ri++)
                    {
                        double mx = 0.0;
                        for (int da = -8; da <= 8; da += 2)
                        {
                            int na = (a + da) & angMask;
                            for (int dr = -4; dr <= 4; dr++)
                            {
                                int nr = ri + dr;
                                if (nr < 0) nr = 0; else if (nr >= R) nr = R - 1;
                                double v = bad[na * R + nr];
                                if (v > mx) mx = v;
                            }
                        }
                        dilated[a * R + ri] = mx;
                    }
                }

                double[] mask = new double[N];
                for (int a = 0; a < A; a++)
                {
                    for (int ri = 0; ri < R; ri++)
                    {
                        double sum = 0.0;
                        int cnt = 0;
                        for (int da = -8; da <= 8; da += 2)
                        {
                            int na = (a + da) & angMask;
                            for (int dr = -3; dr <= 3; dr++)
                            {
                                int nr = ri + dr;
                                if (nr < 0) nr = 0; else if (nr >= R) nr = R - 1;
                                sum += dilated[na * R + nr];
                                cnt++;
                            }
                        }
                        mask[a * R + ri] = Math.Min(1.0, sum / cnt);
                    }
                }

                int cleanPixelCnt = 0;
                for (int i = 0; i < N; i++)
                {
                    if (bad[i] <= 0.35) cleanPixelCnt++;
                }
                double cleanRatio = cleanPixelCnt / (double)N;

                double[] latCleanR = (double[])pR.Clone();
                double[] latCleanG = (double[])pG.Clone();
                double[] latCleanB = (double[])pB.Clone();

                int maxLocalSpan = cleanRatio >= 0.72 ? 128 : 80;
                for (int ri = 0; ri < R; ri++)
                {
                    for (int a = 0; a < A; a++)
                    {
                        int idx = a * R + ri;
                        double m = mask[idx];
                        if (m <= 0.02) continue;

                        int stepL = 1;
                        while (stepL < (A / 2) && mask[((a - stepL) & angMask) * R + ri] > 0.12) stepL++;
                        int stepR = 1;
                        while (stepR < (A / 2) && mask[((a + stepR) & angMask) * R + ri] > 0.12) stepR++;

                        if (stepL + stepR <= maxLocalSpan)
                        {
                            int idxL = ((a - stepL) & angMask) * R + ri;
                            int idxR = ((a + stepR) & angMask) * R + ri;
                            double wL = 1.0 / stepL, wR = 1.0 / stepR, wS = wL + wR;
                            double bR = (pR[idxL] * wL + pR[idxR] * wR) / wS;
                            double bG = (pG[idxL] * wL + pG[idxR] * wR) / wS;
                            double bB = (pB[idxL] * wL + pB[idxR] * wR) / wS;

                            latCleanR[idx] = pR[idx] * (1.0 - m) + Math.Max(0.0, Math.Min(255.0, bR)) * m;
                            latCleanG[idx] = pG[idx] * (1.0 - m) + Math.Max(0.0, Math.Min(255.0, bG)) * m;
                            latCleanB[idx] = pB[idx] * (1.0 - m) + Math.Max(0.0, Math.Min(255.0, bB)) * m;
                        }
                    }
                }

                if (cleanRatio >= 0.72)
                {
                    for (int i = 0; i < N; i++)
                    {
                        pR[i] = latCleanR[i];
                        pG[i] = latCleanG[i];
                        pB[i] = latCleanB[i];
                    }
                }
                else
                {
                    List<int> rightDonors = new List<int>(128);
                    List<int> leftDonors = new List<int>(128);
                    for (int a = 0; a < A; a++)
                    {
                        if (!isCleanRef[a]) continue;
                        double avgM = 0.0;
                        for (int ri = 9; ri < R - 9; ri++) avgM += bad[a * R + ri];
                        avgM /= Math.Max(1, R - 18);
                        if (avgM < 0.28)
                        {
                            if (IsRightHalfAngle(a)) rightDonors.Add(a);
                            else leftDonors.Add(a);
                        }
                    }

                    if (rightDonors.Count < 12 && leftDonors.Count >= 12) rightDonors.AddRange(leftDonors);
                    else if (leftDonors.Count < 12 && rightDonors.Count >= 12) leftDonors.AddRange(rightDonors);
                    if (rightDonors.Count < 8 || leftDonors.Count < 8)
                    {
                        for (int a = 0; a < A; a++)
                        {
                            if (!isCleanRef[a]) continue;
                            if (IsRightHalfAngle(a)) rightDonors.Add(a); else leftDonors.Add(a);
                        }
                    }
                    if (rightDonors.Count == 0) { for (int a = 24; a <= 104; a++) rightDonors.Add(a); }
                    if (leftDonors.Count == 0) { for (int a = 152; a <= 232; a++) leftDonors.Add(a); }

                    double rightBankL = 0.0, leftBankL = 0.0;
                    int rightBankN = 0, leftBankN = 0;
                    for (int i = 0; i < rightDonors.Count; i++)
                    {
                        int off = rightDonors[i] * R;
                        for (int ri = riZoneStart; ri <= riZoneEnd; ri++)
                        {
                            int idx = off + ri;
                            rightBankL += (0.299 * latCleanR[idx] + 0.587 * latCleanG[idx] + 0.114 * latCleanB[idx]) / 255.0;
                            rightBankN++;
                        }
                    }
                    for (int i = 0; i < leftDonors.Count; i++)
                    {
                        int off = leftDonors[i] * R;
                        for (int ri = riZoneStart; ri <= riZoneEnd; ri++)
                        {
                            int idx = off + ri;
                            leftBankL += (0.299 * latCleanR[idx] + 0.587 * latCleanG[idx] + 0.114 * latCleanB[idx]) / 255.0;
                            leftBankN++;
                        }
                    }
                    bool needRightFallback = (rightDonors.Count == 0 || rightBankN == 0 || (rightBankL / rightBankN) < 0.09);
                    bool needLeftFallback = (leftDonors.Count == 0 || leftBankN == 0 || (leftBankL / leftBankN) < 0.09);
                    if (needRightFallback || needLeftFallback)
                    {
                        List<int> fallbackDonors = new List<int>(A);
                        int zoneSpan = Math.Max(1, riZoneEnd - riZoneStart + 1);
                        for (int a = 0; a < A; a++)
                        {
                            int off = a * R;
                            double sumA = 0.0;
                            for (int ri = riZoneStart; ri <= riZoneEnd; ri++)
                            {
                                int idx = off + ri;
                                sumA += (0.299 * latCleanR[idx] + 0.587 * latCleanG[idx] + 0.114 * latCleanB[idx]) / 255.0;
                            }
                            double avgA = sumA / zoneSpan;
                            if (avgA >= 0.10 && avgA <= 0.88) fallbackDonors.Add(a);
                        }
                        if (fallbackDonors.Count > 0)
                        {
                            if (needRightFallback) rightDonors.AddRange(fallbackDonors);
                            if (needLeftFallback) leftDonors.AddRange(fallbackDonors);
                        }
                    }

                    double[] synthR = new double[N];
                    double[] synthG = new double[N];
                    double[] synthB = new double[N];
                    double[] synthW = new double[A];

                    const int STRIP_W = 32;
                    const int STRIP_STEP = 16;
                    int numStrips = A / STRIP_STEP;
                    uint seed = 0x9E3779B9u;

                    for (int s = 0; s < numStrips; s++)
                    {
                        int startA = s * STRIP_STEP;
                        int centerA = (startA + STRIP_W / 2) & angMask;

                        seed = seed * 1664525u + 1013904223u;
                        bool useRightBank;
                        double cCos = Math.Cos((centerA / (double)A) * twoPi);
                        if (cCos > 0.25) useRightBank = true;
                        else if (cCos < -0.25) useRightBank = false;
                        else useRightBank = ((seed >> 16) & 1u) == 0u;

                        List<int> bank = useRightBank ? rightDonors : leftDonors;
                        seed = seed * 1664525u + 1013904223u;
                        int bankBase = (int)((seed >> 8) % (uint)bank.Count);
                        bool reverseDir = ((seed >> 24) & 1u) != 0u;
                        int radJitter = (int)((seed >> 19) % 3u) - 1;

                        for (int k = 0; k < STRIP_W; k++)
                        {
                            int dstA = (startA + k) & angMask;
                            double phase = ((k + 0.5) / (double)STRIP_W) * twoPi;
                            double wHann = 0.5 - 0.5 * Math.Cos(phase);

                            int bankIdx = reverseDir
                                ? (bankBase + (STRIP_W - 1 - k)) % bank.Count
                                : (bankBase + k) % bank.Count;
                            int donorA = bank[bankIdx];
                            int donorOff = donorA * R;
                            int dstOff = dstA * R;

                            for (int ri = 0; ri < R; ri++)
                            {
                                int dri = ri + radJitter;
                                if (dri < 0) dri = 0; else if (dri >= R) dri = R - 1;
                                synthR[dstOff + ri] += latCleanR[donorOff + dri] * wHann;
                                synthG[dstOff + ri] += latCleanG[donorOff + dri] * wHann;
                                synthB[dstOff + ri] += latCleanB[donorOff + dri] * wHann;
                            }
                            synthW[dstA] += wHann;
                        }
                    }

                    for (int a = 0; a < A; a++)
                    {
                        double invW = synthW[a] > 0.001 ? (1.0 / synthW[a]) : 1.0;
                        int off = a * R;
                        for (int ri = 0; ri < R; ri++)
                        {
                            synthR[off + ri] *= invW;
                            synthG[off + ri] *= invW;
                            synthB[off + ri] *= invW;
                        }
                    }

                    for (int ri = 0; ri < R; ri++)
                    {
                        for (int a = 0; a < A; a++)
                        {
                            int idx = a * R + ri;
                            double m = mask[idx];
                            if (m <= 0.015) continue;

                            pR[idx] = latCleanR[idx] * (1.0 - m) + synthR[idx] * m;
                            pG[idx] = latCleanG[idx] * (1.0 - m) + synthG[idx] * m;
                            pB[idx] = latCleanB[idx] * (1.0 - m) + synthB[idx] * m;
                        }
                    }
                }

                int innerRim = Math.Max(4, R / 12);
                for (int a = 0; a < A; a++)
                {
                    int off = a * R;
                    double refInnerL = (0.299 * pR[off + innerRim + 5] + 0.587 * pG[off + innerRim + 5] + 0.114 * pB[off + innerRim + 5]) / 255.0;
                    for (int ri = innerRim; ri >= 0; ri--)
                    {
                        double curInnerL = (0.299 * pR[off + ri] + 0.587 * pG[off + ri] + 0.114 * pB[off + ri]) / 255.0;
                        if (curInnerL < refInnerL * 0.56)
                        {
                            int srcRi = Math.Min(R - 1, ri + 6);
                            pR[off + ri] = pR[off + ri] * 0.20 + pR[off + srcRi] * 0.80;
                            pG[off + ri] = pG[off + ri] * 0.20 + pG[off + srcRi] * 0.80;
                            pB[off + ri] = pB[off + ri] * 0.20 + pB[off + srcRi] * 0.80;
                        }
                    }
                }
            }

            if (anyManualBad)
            {
                if (bad == null) bad = new double[N];
                for (int i = 0; i < N; i++)
                {
                    if (manualBad[i]) bad[i] = 1.0;
                }

                double[] tmpR = (double[])pR.Clone();
                double[] tmpG = (double[])pG.Clone();
                double[] tmpB = (double[])pB.Clone();

                for (int ri = 0; ri < R; ri++)
                {
                    for (int a = 0; a < A; a++)
                    {
                        int idx = a * R + ri;
                        if (!manualBad[idx]) continue;

                        int stepL = 1;
                        while (stepL < (A / 2) && (manualBad[((a - stepL) & angMask) * R + ri] || (bad[((a - stepL) & angMask) * R + ri] > 0.65)))
                            stepL++;
                        int stepR = 1;
                        while (stepR < (A / 2) && (manualBad[((a + stepR) & angMask) * R + ri] || (bad[((a + stepR) & angMask) * R + ri] > 0.65)))
                            stepR++;

                        int idxL = ((a - stepL) & angMask) * R + ri;
                        int idxR = ((a + stepR) & angMask) * R + ri;
                        bool okL = stepL < (A / 2) && !manualBad[idxL];
                        bool okR = stepR < (A / 2) && !manualBad[idxR];

                        if (okL && okR)
                        {
                            double wL = 1.0 / stepL;
                            double wR = 1.0 / stepR;
                            double wS = wL + wR;
                            tmpR[idx] = (pR[idxL] * wL + pR[idxR] * wR) / wS;
                            tmpG[idx] = (pG[idxL] * wL + pG[idxR] * wR) / wS;
                            tmpB[idx] = (pB[idxL] * wL + pB[idxR] * wR) / wS;
                        }
                        else if (okL)
                        {
                            tmpR[idx] = pR[idxL]; tmpG[idx] = pG[idxL]; tmpB[idx] = pB[idxL];
                        }
                        else if (okR)
                        {
                            tmpR[idx] = pR[idxR]; tmpG[idx] = pG[idxR]; tmpB[idx] = pB[idxR];
                        }
                    }
                }

                for (int a = 0; a < A; a++)
                {
                    int off = a * R;
                    for (int ri = 0; ri < R; ri++)
                    {
                        int idx = off + ri;
                        if (!manualBad[idx]) continue;
                        int rM2 = ri - 2; if (rM2 < 0) rM2 = 0;
                        int rM1 = ri - 1; if (rM1 < 0) rM1 = 0;
                        int rP1 = ri + 1; if (rP1 >= R) rP1 = R - 1;
                        int rP2 = ri + 2; if (rP2 >= R) rP2 = R - 1;
                        pR[idx] = (tmpR[off + rM2] + tmpR[off + rM1] * 2.0 + tmpR[idx] * 3.0 + tmpR[off + rP1] * 2.0 + tmpR[off + rP2]) / 9.0;
                        pG[idx] = (tmpG[off + rM2] + tmpG[off + rM1] * 2.0 + tmpG[idx] * 3.0 + tmpG[off + rP1] * 2.0 + tmpG[off + rP2]) / 9.0;
                        pB[idx] = (tmpB[off + rM2] + tmpB[off + rM1] * 2.0 + tmpB[idx] * 3.0 + tmpB[off + rP1] * 2.0 + tmpB[off + rP2]) / 9.0;
                    }
                }
            }

            double[] cleanL = new double[N];
            for (int i = 0; i < N; i++)
            {
                cleanL[i] = (0.299 * pR[i] + 0.587 * pG[i] + 0.114 * pB[i]) / 255.0;
            }

            double[] rawAngL = new double[A];
            int angZoneSpan = Math.Max(1, riZoneEnd - riZoneStart + 1);
            for (int a = 0; a < A; a++)
            {
                int off = a * R;
                double sumA = 0.0;
                for (int ri = riZoneStart; ri <= riZoneEnd; ri++) sumA += cleanL[off + ri];
                rawAngL[a] = sumA / angZoneSpan;
            }

            double[] smoothAngL = new double[A];
            List<double> smoothAngList = new List<double>(A);
            for (int a = 0; a < A; a++)
            {
                double sumS = 0.0;
                for (int da = -48; da <= 48; da += 2) sumS += rawAngL[(a + da) & angMask];
                double sm = sumS / 49.0;
                smoothAngL[a] = sm;
                smoothAngList.Add(sm);
            }

            double globL = Math.Max(0.10, ComputeMedian(smoothAngList));
            for (int a = 0; a < A; a++)
            {
                double eqGain = ClampDouble(Math.Pow(globL / Math.Max(0.08, smoothAngL[a]), 0.52), 0.78, 1.32);
                int off = a * R;
                for (int ri = 0; ri < R; ri++)
                {
                    cleanL[off + ri] = ClampDouble(cleanL[off + ri] * eqGain, 0.0, 1.0);
                }
            }

            double[] radSmooth = new double[N];
            for (int a = 0; a < A; a++)
            {
                int off = a * R;
                for (int ri = 0; ri < R; ri++)
                {
                    int rM3 = ri - 3; if (rM3 < 0) rM3 = 0;
                    int rM2 = ri - 2; if (rM2 < 0) rM2 = 0;
                    int rM1 = ri - 1; if (rM1 < 0) rM1 = 0;
                    int rP1 = ri + 1; if (rP1 >= R) rP1 = R - 1;
                    int rP2 = ri + 2; if (rP2 >= R) rP2 = R - 1;
                    int rP3 = ri + 3; if (rP3 >= R) rP3 = R - 1;
                    radSmooth[off + ri] = (
                        cleanL[off + rM3] * 1.0 +
                        cleanL[off + rM2] * 2.0 +
                        cleanL[off + rM1] * 3.0 +
                        cleanL[off + ri] * 4.0 +
                        cleanL[off + rP1] * 3.0 +
                        cleanL[off + rP2] * 2.0 +
                        cleanL[off + rP3] * 1.0) / 16.0;
                }
            }

            double[] angBlur = new double[N];
            for (int a = 0; a < A; a++)
            {
                for (int ri = 0; ri < R; ri++)
                {
                    double sum = 0.0;
                    for (int da = -8; da <= 8; da += 2)
                        sum += radSmooth[((a + da) & angMask) * R + ri];
                    angBlur[a * R + ri] = sum / 9.0;
                }
            }

            double[] blurBroad = new double[N];
            for (int a = 0; a < A; a++)
            {
                for (int ri = 0; ri < R; ri++)
                {
                    double sum = 0.0; int cnt = 0;
                    for (int da = -20; da <= 20; da += 4)
                    {
                        int na = (a + da) & angMask;
                        for (int dr = -6; dr <= 6; dr += 2)
                        {
                            int nr = ri + dr;
                            if (nr < 0) nr = 0; else if (nr >= R) nr = R - 1;
                            sum += angBlur[na * R + nr]; cnt++;
                        }
                    }
                    blurBroad[a * R + ri] = sum / cnt;
                }
            }

            int pctMinR = Math.Max(2, R / 16);
            int pctMaxR = Math.Min(R - 2, (int)(R * 0.84));
            List<double> midSamples = new List<double>(A * Math.Max(16, pctMaxR - pctMinR));
            for (int a = 0; a < A; a++)
            {
                int off = a * R;
                for (int ri = pctMinR; ri <= pctMaxR; ri++)
                {
                    int idx = off + ri;
                    if (manualBad != null && manualBad[idx]) continue;
                    double lv = cleanL[idx];
                    if ((bad == null || bad[idx] <= 0.35) && lv >= 0.05 && lv <= 0.90)
                        midSamples.Add(lv);
                }
            }
            if (midSamples.Count < 64)
            {
                midSamples.Clear();
                for (int a = 0; a < A; a++)
                {
                    int off = a * R;
                    for (int ri = pctMinR; ri <= pctMaxR; ri++)
                    {
                        int idx = off + ri;
                        if (manualBad != null && manualBad[idx]) continue;
                        double lv = cleanL[idx];
                        if (lv >= 0.04) midSamples.Add(lv);
                    }
                }
            }

            midSamples.Sort();
            double p05 = midSamples.Count > 0 ? midSamples[(int)(midSamples.Count * 0.05)] : 0.08;
            double p50 = midSamples.Count > 0 ? midSamples[(int)(midSamples.Count * 0.50)] : 0.42;
            double p95 = midSamples.Count > 0 ? midSamples[(int)(midSamples.Count * 0.95)] : 0.86;
            if (double.IsNaN(p05) || double.IsInfinity(p05)) p05 = 0.08;
            if (double.IsNaN(p95) || double.IsInfinity(p95)) p95 = 0.86;
            p05 = Math.Max(0.06, p05);
            double spanL = Math.Max(0.09, p95 - p05);

            float viv = Math.Max(0f, Math.Min(1f, vividness));
            double briBoost = 0.90 + viv * 0.16;
            double lowSatBoost = 1.45 + viv * 0.65;
            double hiSatBoost = 1.06 + viv * 0.12;

            CustomIrisData res = new CustomIrisData();
            res.SuggestedCatPupil = catPupil;
            res.PupilToIrisRatio = Math.Max(0.24f, Math.Min(0.45f, safePupilR / safeIrisR));

            double domAccR = 0.0, domAccG = 0.0, domAccB = 0.0, domWeight = 0.0;

            for (int a = 0; a < A; a++)
            {
                int prevA = ((a - 1) & angMask) * R;
                int curA = a * R;
                int nextA = ((a + 1) & angMask) * R;

                for (int ri = 0; ri < R; ri++)
                {
                    int idx = curA + ri;
                    double rn = ri / (double)(R - 1);

                    double lv = cleanL[idx];
                    double fineDelta = radSmooth[idx] - angBlur[idx];
                    double collDelta = angBlur[idx] - blurBroad[idx];

                    double norm01 = ClampDouble((lv - p05) / spanL, 0.0, 1.0);
                    double baseLum = 0.28 + Math.Pow(norm01, 0.72) * 0.66;
                    double enhL = (baseLum + fineDelta * (1.85 + viv * 2.55) + (collDelta * 1.15) * (0.85 + viv * 1.15)) * briBoost;

                    double edgeFactor = 1.0;
                    if (rn > 0.90)
                        edgeFactor = 0.62 + 0.38 * Math.Max(0.0, 1.0 - (rn - 0.90) / 0.10);

                    double finalIrisLum = enhL * edgeFactor;
                    if (double.IsNaN(finalIrisLum) || double.IsInfinity(finalIrisLum))
                        finalIrisLum = Math.Max(0.24, Math.Min(0.92, p50));
                    bool isCleanPix = (bad == null || bad[idx] <= 0.35);
                    double minLum = isCleanPix ? 0.14 : 0.10;
                    if (finalIrisLum < minLum) finalIrisLum = minLum;
                    else if (finalIrisLum > 1.0) finalIrisLum = 1.0;
                    res.Lum[idx] = finalIrisLum;

                    double sR = (pR[prevA + ri] * 0.2 + pR[idx] * 0.6 + pR[nextA + ri] * 0.2) / 255.0;
                    double sG = (pG[prevA + ri] * 0.2 + pG[idx] * 0.6 + pG[nextA + ri] * 0.2) / 255.0;
                    double sB = (pB[prevA + ri] * 0.2 + pB[idx] * 0.6 + pB[nextA + ri] * 0.2) / 255.0;

                    double maxRGB = Math.Max(sR, Math.Max(sG, sB));
                    double minRGB = Math.Min(sR, Math.Min(sG, sB));
                    double srcSat = (maxRGB - minRGB) / Math.Max(maxRGB, 0.001);

                    double chromaBoost;
                    if (srcSat < 0.30) chromaBoost = lowSatBoost;
                    else if (srcSat >= 0.48) chromaBoost = hiSatBoost;
                    else
                    {
                        double tSat = (srcSat - 0.30) / (0.48 - 0.30);
                        chromaBoost = lowSatBoost + (hiSatBoost - lowSatBoost) * tSat;
                    }

                    double srcL = 0.2126 * sR + 0.7152 * sG + 0.0722 * sB;
                    double safeL = Math.Max(srcL, 0.045);
                    double chR = sR / safeL;
                    double chG = sG / safeL;
                    double chB = sB / safeL;

                    chR = Math.Max(0.0, 1.0 + (chR - 1.0) * chromaBoost);
                    chG = Math.Max(0.0, 1.0 + (chG - 1.0) * chromaBoost);
                    chB = Math.Max(0.0, 1.0 + (chB - 1.0) * chromaBoost);

                    double outR = chR * finalIrisLum;
                    double outG = chG * finalIrisLum;
                    double outB = chB * finalIrisLum;

                    double maxM = Math.Max(outR, Math.Max(outG, outB));
                    if (maxM > 1.0)
                    {
                        double invM = 1.0 / maxM;
                        outR *= invM;
                        outG *= invM;
                        outB *= invM;
                    }

                    byte bR = ClampByte((int)Math.Round(outR * 255.0));
                    byte bG = ClampByte((int)Math.Round(outG * 255.0));
                    byte bB = ClampByte((int)Math.Round(outB * 255.0));
                    res.TrueR[idx] = bR;
                    res.TrueG[idx] = bG;
                    res.TrueB[idx] = bB;

                    if (ri >= (R / 8) && ri <= (int)(R * 0.72))
                    {
                        double mxC = Math.Max(outR, Math.Max(outG, outB));
                        double mnC = Math.Min(outR, Math.Min(outG, outB));
                        double satEst = mxC > 0.01 ? (mxC - mnC) / mxC : 0.0;
                        double wDom = (0.18 + satEst * 1.65) * (0.35 + finalIrisLum * 0.65);
                        domAccR += bR * wDom;
                        domAccG += bG * wDom;
                        domAccB += bB * wDom;
                        domWeight += wDom;
                    }
                }
            }

            if (domWeight > 0.001)
            {
                Color avg = Color.FromArgb(255,
                    ClampByte((int)Math.Round(domAccR / domWeight)),
                    ClampByte((int)Math.Round(domAccG / domWeight)),
                    ClampByte((int)Math.Round(domAccB / domWeight)));
                double dh, ds, dv;
                ColorToHsv(avg, out dh, out ds, out dv);
                res.DominantColor = HsvToColor(dh, Math.Min(1.0, Math.Max(0.38, ds * 1.15)), Math.Max(0.90, dv));
            }

            return res;
        }
    }

    private static class IrisPhotoHistory
    {
        public const int MAX_ENTRIES = 12;
        public const int MAX_CACHED_DIM = 1600;
        public const int THUMB_SIZE = 54;

        public sealed class HistoryEntry
        {
            public string Id = "";
            public string DisplayName = "";
            public string CachedImageFile = "";
            public string ThumbFile = "";
            public int Rot90Steps = 0;
            public bool HasSavedGeo = false;
            public float IrisCx = 0f;
            public float IrisCy = 0f;
            public float IrisR = 100f;
            public float PupilCx = 0f;
            public float PupilCy = 0f;
            public float PupilR = 34f;
        }

        public static string HistoryDir
        {
            get { return Path.Combine(AppDataDir, "iris_history"); }
        }

        private static string IndexPath
        {
            get { return Path.Combine(HistoryDir, "history.ini"); }
        }

        private static void EnsureDir()
        {
            try
            {
                if (!Directory.Exists(HistoryDir))
                    Directory.CreateDirectory(HistoryDir);
            }
            catch { }
        }

        public static string GetFullImagePath(HistoryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.CachedImageFile)) return "";
            return Path.Combine(HistoryDir, entry.CachedImageFile);
        }

        public static string GetFullThumbPath(HistoryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.ThumbFile)) return "";
            return Path.Combine(HistoryDir, entry.ThumbFile);
        }

        public static List<HistoryEntry> Load()
        {
            List<HistoryEntry> list = new List<HistoryEntry>();
            try
            {
                string path = IndexPath;
                if (!File.Exists(path)) return list;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                CultureInfo inv = CultureInfo.InvariantCulture;

                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    string[] p = line.Split('|');
                    if (p.Length < 12) continue;

                    HistoryEntry e = new HistoryEntry();
                    e.Id = p[0];
                    e.DisplayName = p[1];
                    e.CachedImageFile = p[2];
                    e.ThumbFile = p[3];
                    int rot;
                    if (int.TryParse(p[4], NumberStyles.Integer, inv, out rot))
                        e.Rot90Steps = ((rot % 4) + 4) % 4;
                    e.HasSavedGeo = (p[5] == "1" || p[5].Equals("true", StringComparison.OrdinalIgnoreCase));
                    float f;
                    if (float.TryParse(p[6], NumberStyles.Float, inv, out f)) e.IrisCx = f;
                    if (float.TryParse(p[7], NumberStyles.Float, inv, out f)) e.IrisCy = f;
                    if (float.TryParse(p[8], NumberStyles.Float, inv, out f)) e.IrisR = Math.Max(4f, f);
                    if (float.TryParse(p[9], NumberStyles.Float, inv, out f)) e.PupilCx = f;
                    if (float.TryParse(p[10], NumberStyles.Float, inv, out f)) e.PupilCy = f;
                    if (float.TryParse(p[11], NumberStyles.Float, inv, out f)) e.PupilR = Math.Max(2f, f);

                    if (File.Exists(GetFullImagePath(e)))
                        list.Add(e);
                }
            }
            catch { }
            return list;
        }

        public static void Save(List<HistoryEntry> entries)
        {
            try
            {
                EnsureDir();
                CultureInfo inv = CultureInfo.InvariantCulture;
                StringBuilder sb = new StringBuilder();
                int count = Math.Min(MAX_ENTRIES, entries != null ? entries.Count : 0);
                for (int i = 0; i < count; i++)
                {
                    HistoryEntry e = entries[i];
                    if (e == null || string.IsNullOrEmpty(e.Id)) continue;
                    string safeName = (e.DisplayName ?? "").Replace("|", "-").Replace("\r", "").Replace("\n", "");
                    sb.AppendLine(string.Format(inv, "{0}|{1}|{2}|{3}|{4}|{5}|{6:0.###}|{7:0.###}|{8:0.###}|{9:0.###}|{10:0.###}|{11:0.###}",
                        e.Id, safeName, e.CachedImageFile ?? "", e.ThumbFile ?? "",
                        ((e.Rot90Steps % 4) + 4) % 4,
                        e.HasSavedGeo ? "1" : "0",
                        e.IrisCx, e.IrisCy, e.IrisR,
                        e.PupilCx, e.PupilCy, e.PupilR));
                }
                File.WriteAllText(IndexPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static string ComputeDedupId(string sourcePath, string displayName)
        {
            string key = string.IsNullOrEmpty(sourcePath) ? (displayName ?? "photo") : sourcePath.ToLowerInvariant();
            uint h1 = 2166136261u;
            uint h2 = 0x9E3779B9u;
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                h1 = (h1 ^ c) * 16777619u;
                h2 = (h2 ^ (uint)(c + i * 31)) * 2246822519u;
            }
            return string.Format(CultureInfo.InvariantCulture, "{0:X8}{1:X8}", h1, h2);
        }

        private static bool SaveResizedBitmap(Bitmap src, string fullPath, int maxDim, ImageFormat fmt)
        {
            int sw = src.Width, sh = src.Height;
            int dw = sw, dh = sh;
            if (sw > maxDim || sh > maxDim)
            {
                double sc = maxDim / (double)Math.Max(sw, sh);
                dw = Math.Max(16, (int)Math.Round(sw * sc));
                dh = Math.Max(16, (int)Math.Round(sh * sc));
            }
            using (Bitmap copy = new Bitmap(dw, dh, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(copy))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Black);
                    g.DrawImage(src, new Rectangle(0, 0, dw, dh));
                }
                copy.Save(fullPath, fmt);
            }
            FileInfo fi = new FileInfo(fullPath);
            return fi.Exists && fi.Length > 0;
        }

        private static void SaveThumbBitmap(Bitmap src, string fullPath)
        {
            using (Bitmap thumb = new Bitmap(THUMB_SIZE, THUMB_SIZE, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(thumb))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.FromArgb(255, 16, 19, 26));
                    int sw = src.Width, sh = src.Height;
                    if (sw > 0 && sh > 0)
                    {
                        float sc = Math.Max(THUMB_SIZE / (float)sw, THUMB_SIZE / (float)sh);
                        float dw = sw * sc, dh = sh * sc;
                        float dx = (THUMB_SIZE - dw) * 0.5f;
                        float dy = (THUMB_SIZE - dh) * 0.5f;
                        g.DrawImage(src, new RectangleF(dx, dy, dw, dh));
                    }
                }
                thumb.Save(fullPath, ImageFormat.Png);
            }
        }

        private static void SafeDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch { }
        }

        public static HistoryEntry AddOrUpdate(
            string sourceFilePath,
            Bitmap sourceBmp,
            int rot90Steps,
            bool hasSavedGeo,
            float irisCx, float irisCy, float irisR,
            float pupilCx, float pupilCy, float pupilR)
        {
            if (sourceBmp == null) return null;
            EnsureDir();
            List<HistoryEntry> list = Load();
            string displayName = string.IsNullOrEmpty(sourceFilePath)
                ? "Zdjecie"
                : Path.GetFileName(sourceFilePath);
            string id = ComputeDedupId(sourceFilePath, displayName);

            HistoryEntry existing = null;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i].Id, id, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(list[i].DisplayName, displayName, StringComparison.OrdinalIgnoreCase))
                {
                    if (existing == null) existing = list[i];
                    list.RemoveAt(i);
                }
            }

            HistoryEntry entry = existing ?? new HistoryEntry();
            entry.Id = id;
            entry.DisplayName = displayName;
            entry.CachedImageFile = "img_" + id + ".png";
            entry.ThumbFile = "thumb_" + id + ".png";
            entry.Rot90Steps = ((rot90Steps % 4) + 4) % 4;
            entry.HasSavedGeo = hasSavedGeo;
            entry.IrisCx = irisCx; entry.IrisCy = irisCy; entry.IrisR = irisR;
            entry.PupilCx = pupilCx; entry.PupilCy = pupilCy; entry.PupilR = pupilR;

            try
            {
                bool ok = SaveResizedBitmap(sourceBmp, GetFullImagePath(entry), MAX_CACHED_DIM, ImageFormat.Png);
                if (!ok) return null;
                SaveThumbBitmap(sourceBmp, GetFullThumbPath(entry));
            }
            catch { return null; }

            list.Insert(0, entry);
            while (list.Count > MAX_ENTRIES)
            {
                HistoryEntry old = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);
                SafeDeleteFile(GetFullImagePath(old));
                SafeDeleteFile(GetFullThumbPath(old));
            }

            Save(list);
            return entry;
        }

        public static void UpdateEntryGeometry(
            string id,
            int rot90Steps,
            float irisCx, float irisCy, float irisR,
            float pupilCx, float pupilCy, float pupilR)
        {
            if (string.IsNullOrEmpty(id)) return;
            List<HistoryEntry> list = Load();
            bool found = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    list[i].Rot90Steps = ((rot90Steps % 4) + 4) % 4;
                    list[i].HasSavedGeo = true;
                    list[i].IrisCx = irisCx; list[i].IrisCy = irisCy; list[i].IrisR = irisR;
                    list[i].PupilCx = pupilCx; list[i].PupilCy = pupilCy; list[i].PupilR = pupilR;
                    found = true;
                    break;
                }
            }
            if (found) Save(list);
        }

        public static void DeleteEntry(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            List<HistoryEntry> list = Load();
            bool changed = false;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    SafeDeleteFile(GetFullImagePath(list[i]));
                    SafeDeleteFile(GetFullThumbPath(list[i]));
                    list.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed) Save(list);
        }

        public static void ClearAll()
        {
            try
            {
                List<HistoryEntry> list = Load();
                for (int i = 0; i < list.Count; i++)
                {
                    SafeDeleteFile(GetFullImagePath(list[i]));
                    SafeDeleteFile(GetFullThumbPath(list[i]));
                }
                SafeDeleteFile(IndexPath);
            }
            catch { }
        }
    }
}
