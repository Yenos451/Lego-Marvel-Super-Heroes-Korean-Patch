using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LmshPatcher
{
    public class Ft2BuildOptions
    {
        public string OriginalFt2Path;
        public byte[] OriginalFt2Bytes;
        public string OutputFt2Path;
        public string PreviewPngPath;
        public string FontFilePath;
        public string FontFamilyName = "Noto Sans KR";
        public int AtlasSize = 4096;          // 4096 or 2048
        public float LineHeight = 76f;        // 76 (multiple of 4) for 4096, 40 for 2048
        public float HorizontalScale = 0.90f; // Match slightly condensed LEGO superhero look
        public float SkewDegrees = -10.0f;    // Forward oblique slant matching original LEGO font
        public float OutlineRatio = 0.105f;   // Crisp outer stroke (pen width = 2 * outer thickness)
        public bool IncludeFullKsx1001 = true;
        public string ExtraChars = "";
        public Action<string> Log;
    }

    public static class Ft2Builder
    {
        struct GlyphMetric
        {
            public float X;
            public float Y;
            public float Width;
        }

        static uint ReadU32BE(byte[] b, int o)
        {
            return ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];
        }

        static ushort ReadU16BE(byte[] b, int o)
        {
            return (ushort)((b[o] << 8) | b[o + 1]);
        }

        static float ReadF32BE(byte[] b, int o)
        {
            byte[] t = { b[o + 3], b[o + 2], b[o + 1], b[o] };
            return BitConverter.ToSingle(t, 0);
        }

        static void WriteU32BE(BinaryWriter bw, uint v)
        {
            bw.Write((byte)(v >> 24));
            bw.Write((byte)(v >> 16));
            bw.Write((byte)(v >> 8));
            bw.Write((byte)v);
        }

        static void WriteU16BE(BinaryWriter bw, ushort v)
        {
            bw.Write((byte)(v >> 8));
            bw.Write((byte)v);
        }

        static void WriteF32BE(BinaryWriter bw, float v)
        {
            byte[] t = BitConverter.GetBytes(v);
            bw.Write(t[3]);
            bw.Write(t[2]);
            bw.Write(t[1]);
            bw.Write(t[0]);
        }

        static int Align4(int v)
        {
            return (v + 3) & ~3;
        }

        public static HashSet<char> ReadSupportedChars(byte[] b)
        {
            var set = new HashSet<char>();
            if (b == null || b.Length < 0x46) return set;
            int glyphCnt = (int)ReadU32BE(b, 0x3A);
            int r1Pos = 0x3E + glyphCnt * 12;
            if (r1Pos + 8 > b.Length) return set;
            int mapCnt = (int)ReadU32BE(b, r1Pos + 4);
            for (int i = 0; i < mapCnt; i++)
            {
                int o = r1Pos + 8 + i * 4;
                if (o + 4 > b.Length) break;
                ushort code = ReadU16BE(b, o);
                if (code != 0xFFFF) set.Add((char)code);
            }
            return set;
        }

        public static HashSet<char> Build(Ft2BuildOptions opt)
        {
            byte[] origBytes = opt.OriginalFt2Bytes ?? File.ReadAllBytes(opt.OriginalFt2Path);
            int origDdsOff = (int)ReadU32BE(origBytes, 0) + 4;
            int origGlyphCnt = (int)ReadU32BE(origBytes, 0x3A);
            float origLineH = ReadF32BE(origBytes, 0x22);
            float origAscent = ReadF32BE(origBytes, 0x26);
            float origSpaceW = ReadF32BE(origBytes, 0x2A);

            var origGlyphs = new GlyphMetric[origGlyphCnt];
            for (int i = 0; i < origGlyphCnt; i++)
            {
                int o = 0x3E + i * 12;
                origGlyphs[i] = new GlyphMetric
                {
                    X = ReadF32BE(origBytes, o),
                    Y = ReadF32BE(origBytes, o + 4),
                    Width = ReadF32BE(origBytes, o + 8)
                };
            }

            int r1Pos = 0x3E + origGlyphCnt * 12;
            int origMapCnt = (int)ReadU32BE(origBytes, r1Pos + 4);
            var charMap = new Dictionary<ushort, ushort>();
            for (int i = 0; i < origMapCnt; i++)
            {
                ushort code = ReadU16BE(origBytes, r1Pos + 8 + i * 4);
                ushort gidx = ReadU16BE(origBytes, r1Pos + 8 + i * 4 + 2);
                if (code == 0xFFFF) continue;
                if (!charMap.ContainsKey(code)) charMap[code] = gidx;
            }

            // Decode original 1024x1024 DXT5 DDS to ARGB Bitmap
            Bitmap origBmp = DecodeDxt5ToBitmap(origBytes, origDdsOff);

            float scale = opt.LineHeight / origLineH;
            int cellH = Align4((int)Math.Ceiling(opt.LineHeight));
            int atlasSize = opt.AtlasSize;

            var finalGlyphs = new List<GlyphMetric>(3000);
            var supportedChars = new HashSet<char>();

            // Straight-alpha BGRA buffer for the entire atlas (w * h * 4 bytes)
            byte[] atlasPx = new byte[atlasSize * atlasSize * 4];

            // 1. Copy original atlas scaled cleanly into top-left region (0..origScaledW, 0..origScaledH)
            int origScaledW = Align4((int)Math.Ceiling(origBmp.Width * scale));
            int origScaledH = Align4((int)Math.Ceiling(origBmp.Height * scale));
            using (var scaledOrig = new Bitmap(origScaledW, origScaledH, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(scaledOrig))
                {
                    g.Clear(System.Drawing.Color.FromArgb(0, 0, 0, 0));
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(origBmp, new Rectangle(0, 0, origScaledW, origScaledH),
                        new Rectangle(0, 0, origBmp.Width, origBmp.Height), GraphicsUnit.Pixel);
                }
                var bd = scaledOrig.LockBits(new Rectangle(0, 0, origScaledW, origScaledH), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                byte[] tmp = new byte[origScaledW * origScaledH * 4];
                Marshal.Copy(bd.Scan0, tmp, 0, tmp.Length);
                scaledOrig.UnlockBits(bd);

                for (int y = 0; y < origScaledH; y++)
                {
                    Buffer.BlockCopy(tmp, y * origScaledW * 4, atlasPx, y * atlasSize * 4, origScaledW * 4);
                }
            }
            origBmp.Dispose();

            for (int i = 0; i < origGlyphCnt; i++)
            {
                finalGlyphs.Add(new GlyphMetric
                {
                    X = origGlyphs[i].X * scale,
                    Y = origGlyphs[i].Y * scale,
                    Width = origGlyphs[i].Width * scale
                });
            }
            foreach (var kv in charMap) supportedChars.Add((char)kv.Key);

            // 2. Collect Korean characters (KS X 1001 2,350 Hangul + Compatibility Jamo + punctuation + ExtraChars)
            var koreanChars = CollectKoreanChars(opt.IncludeFullKsx1001, opt.ExtraChars, charMap);

            // 3. Render every Korean glyph via WPF DirectWrite (accurate OpenType/Variable outlines, zero GDI+ corruption!)
            //    Pack each glyph into 4px-aligned slots with generous gutter (>=8px) so DXT5 4x4 blocks never bleed across neighbors!
            int gutter = Math.Max(4, Align4((int)Math.Round(8 * scale)));
            int curY = 0;
            int curX = Align4(origScaledW + gutter);
            double emSize = opt.LineHeight * 0.64;
            double strokeWidth = opt.LineHeight * opt.OutlineRatio; // half goes outside, half covered by white fill
            double topMargin = opt.LineHeight * 0.14;

            System.Windows.Media.FontFamily wpfFontFamily;
            if (!string.IsNullOrWhiteSpace(opt.FontFilePath) && File.Exists(opt.FontFilePath))
            {
                string fullFontPath = Path.GetFullPath(opt.FontFilePath);
                string fontDir = Path.GetDirectoryName(fullFontPath);
                if (!fontDir.EndsWith("\\")) fontDir += "\\";
                var baseUri = new Uri(fontDir, UriKind.Absolute);
                wpfFontFamily = new System.Windows.Media.FontFamily(baseUri, "./#" + opt.FontFamilyName);
                if (opt.Log != null)
                    opt.Log("[Ft2Builder] 내장 폰트 파일 로드: " + Path.GetFileName(fullFontPath));
            }
            else
            {
                wpfFontFamily = new System.Windows.Media.FontFamily(opt.FontFamilyName);
            }

            var typeface = new Typeface(
                wpfFontFamily,
                FontStyles.Normal,
                FontWeights.Black,
                FontStretches.Normal
            );

            GlyphTypeface verifyGt;
            if (!typeface.TryGetGlyphTypeface(out verifyGt))
                throw new Exception("폰트 로드에 실패했습니다: " + (opt.FontFilePath ?? opt.FontFamilyName));
            if (opt.Log != null)
                opt.Log(string.Format("[Ft2Builder] 활성 폰트 확인: {0} ({1})", verifyGt.Weight, verifyGt.FontUri.LocalPath));

            var blackPen = new System.Windows.Media.Pen(System.Windows.Media.Brushes.Black, strokeWidth);
            blackPen.LineJoin = PenLineJoin.Round;
            blackPen.StartLineCap = PenLineCap.Round;
            blackPen.EndLineCap = PenLineCap.Round;
            blackPen.Freeze();

            int cellWMax = Align4((int)Math.Ceiling(opt.LineHeight * 1.25));
            byte[] cellBuf = new byte[cellWMax * cellH * 4];

            int renderedCount = 0;
            int overflowCount = 0;

            foreach (char ch in koreanChars)
            {
                var ft = new FormattedText(
                    ch.ToString(),
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    emSize,
                    System.Windows.Media.Brushes.White,
                    1.0
                );

                Geometry geo = ft.BuildGeometry(new System.Windows.Point(0, 0));
                if (geo == null || geo.IsEmpty()) continue;

                var tg = new TransformGroup();
                tg.Children.Add(new ScaleTransform(opt.HorizontalScale, 1.0));
                tg.Children.Add(new SkewTransform(opt.SkewDegrees, 0.0));
                geo.Transform = tg;

                Rect bounds = geo.GetRenderBounds(blackPen);
                if (bounds.IsEmpty || bounds.Width < 1.0 || bounds.Height < 1.0) continue;

                // Position cleanly inside cell [0..cellWMax) x [0..cellH)
                double dx = 4.0 - bounds.Left;
                double targetH = opt.LineHeight * 0.72;
                double dy = topMargin + (targetH - bounds.Height) * 0.5 - bounds.Top;
                if (bounds.Top + dy < 2.0) dy = 2.0 - bounds.Top;
                if (bounds.Bottom + dy > cellH - 2.0) dy = (cellH - 2.0) - bounds.Bottom;

                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.PushTransform(new TranslateTransform(dx, dy));
                    dc.DrawGeometry(null, blackPen, geo);
                    dc.DrawGeometry(System.Windows.Media.Brushes.White, null, geo);
                    dc.Pop();
                }

                var rtb = new RenderTargetBitmap(cellWMax, cellH, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.CopyPixels(cellBuf, cellWMax * 4, 0);

                // Measure exact tight non-transparent horizontal bounds (un-premultiplied alpha > 8)
                int minX = cellWMax, maxX = -1;
                for (int y = 0; y < cellH; y++)
                {
                    int rowOff = y * cellWMax * 4;
                    for (int x = 0; x < cellWMax; x++)
                    {
                        byte a = cellBuf[rowOff + x * 4 + 3];
                        if (a > 8)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                        }
                    }
                }
                if (maxX < minX) continue;

                int tightW = maxX - minX + 1;
                // Exact glyph width matching original font_nxg.ft2 (LeftPad = 0, RightPad = 1px)
                // NEVER truncate outline; leave generous spacing between glyphs on the atlas!
                int rotvW = tightW + 1;
                int slotAdvance = Align4(rotvW + gutter);

                if (curX + slotAdvance > atlasSize - 4)
                {
                    curY += cellH;
                    curX = (curY < origScaledH) ? Align4(origScaledW + gutter) : gutter;
                }
                if (curY + cellH > atlasSize)
                {
                    overflowCount++;
                    continue;
                }

                // Blit un-premultiplied BGRA pixels into atlas at (curX, curY)
                for (int y = 0; y < cellH; y++)
                {
                    int srcRow = y * cellWMax * 4;
                    int dstRow = ((curY + y) * atlasSize + curX) * 4;
                    for (int x = 0; x < tightW; x++)
                    {
                        int so = srcRow + (minX + x) * 4;
                        byte a = cellBuf[so + 3];
                        if (a == 0) continue;

                        int bVal, gVal, rVal;
                        if (a == 255)
                        {
                            bVal = cellBuf[so + 0];
                            gVal = cellBuf[so + 1];
                            rVal = cellBuf[so + 2];
                        }
                        else
                        {
                            // Un-premultiply Pbgra32 -> straight ARGB
                            bVal = Math.Min(255, (cellBuf[so + 0] * 255 + (a >> 1)) / a);
                            gVal = Math.Min(255, (cellBuf[so + 1] * 255 + (a >> 1)) / a);
                            rVal = Math.Min(255, (cellBuf[so + 2] * 255 + (a >> 1)) / a);
                        }

                        int doff = dstRow + x * 4;
                        atlasPx[doff + 0] = (byte)bVal;
                        atlasPx[doff + 1] = (byte)gVal;
                        atlasPx[doff + 2] = (byte)rVal;
                        atlasPx[doff + 3] = a;
                    }
                }

                ushort newIdx = (ushort)finalGlyphs.Count;
                finalGlyphs.Add(new GlyphMetric
                {
                    X = curX,
                    Y = curY,
                    Width = rotvW
                });
                charMap[(ushort)ch] = newIdx;
                supportedChars.Add(ch);

                curX += slotAdvance;
                renderedCount++;
            }

            Console.WriteLine(string.Format("[Ft2Builder] WPF DirectWrite Atlas {0}x{0}, lineH={1}, origGlyphs={2}, koreanGlyphs={3}, overflow={4}, totalGlyphs={5}",
                atlasSize, cellH, origGlyphCnt, renderedCount, overflowCount, finalGlyphs.Count));
            if (overflowCount > 0)
                throw new InvalidOperationException("Atlas overflowed by " + overflowCount + " glyphs! Reduce lineHeight or increase atlasSize.");

            // Optional visual debug preview
            if (!string.IsNullOrEmpty(opt.PreviewPngPath))
            {
                SavePreviewFromBuffer(atlasPx, atlasSize, atlasSize, opt.PreviewPngPath, 1400, 1400);
            }

            // 4. Compress straight-alpha BGRA atlas to DXT5 DDS
            byte[] ddsBytes = EncodeBufferToDxt5Dds(atlasPx, atlasSize, atlasSize);

            // 5. Write .ft2 (TNFN v3 + ROTV[0] + ROTV[1] sorted + ROTV[2] + DDS)
            var sortedMap = new List<KeyValuePair<ushort, ushort>>(charMap);
            sortedMap.Sort((a, b) => a.Key.CompareTo(b.Key));
            sortedMap.Add(new KeyValuePair<ushort, ushort>(0xFFFF, 0xFFFF));

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(opt.OutputFt2Path)));
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                uint metaBlockLen = (uint)(50 + 8 + finalGlyphs.Count * 12 + 8 + sortedMap.Count * 4 + 8);
                uint metaAllocSize = (uint)(((metaBlockLen + 4 + 31) / 16) * 16);

                WriteU32BE(bw, metaBlockLen);                 // 0x00: offset from 0x04 to DDS
                WriteU32BE(bw, 1);                            // 0x04: texture count = 1
                bw.Write(Encoding.ASCII.GetBytes("TNFN"));    // 0x08: magic
                WriteU32BE(bw, 3);                            // 0x0C: version = 3
                WriteU32BE(bw, 0);                            // 0x10: reserved
                WriteU16BE(bw, 0);                            // 0x14: reserved
                WriteU32BE(bw, metaAllocSize);                // 0x16: runtime alloc size
                WriteU32BE(bw, (uint)finalGlyphs.Count);      // 0x1A: glyph count
                WriteU32BE(bw, (uint)sortedMap.Count);        // 0x1E: map count
                WriteF32BE(bw, (float)cellH);                 // 0x22: line height
                WriteF32BE(bw, origAscent * scale);           // 0x26: ascent
                WriteF32BE(bw, origSpaceW * scale);           // 0x2A: space width
                WriteF32BE(bw, 0f);                           // 0x2E: unk
                WriteF32BE(bw, 0f);                           // 0x32: unk

                // ROTV[0]: glyph metrics
                bw.Write(Encoding.ASCII.GetBytes("ROTV"));
                WriteU32BE(bw, (uint)finalGlyphs.Count);
                foreach (var gm in finalGlyphs)
                {
                    WriteF32BE(bw, gm.X);
                    WriteF32BE(bw, gm.Y);
                    WriteF32BE(bw, gm.Width);
                }

                // ROTV[1]: sorted uint16 unicode -> uint16 glyphIndex
                bw.Write(Encoding.ASCII.GetBytes("ROTV"));
                WriteU32BE(bw, (uint)sortedMap.Count);
                foreach (var kv in sortedMap)
                {
                    WriteU16BE(bw, kv.Key);
                    WriteU16BE(bw, kv.Value);
                }

                // ROTV[2]: empty kerning table
                bw.Write(Encoding.ASCII.GetBytes("ROTV"));
                WriteU32BE(bw, 0);

                if (ms.Position != metaBlockLen + 4)
                    throw new Exception("Internal FT2 offset mismatch!");

                bw.Write(ddsBytes);
                File.WriteAllBytes(opt.OutputFt2Path, ms.ToArray());
                Console.WriteLine(string.Format("[Ft2Builder] Wrote {0} ({1:N0} bytes, DDS={2:N0} bytes)",
                    opt.OutputFt2Path, ms.Length, ddsBytes.Length));
            }

            return supportedChars;
        }

        static List<char> CollectKoreanChars(bool includeKsx1001, string extraChars, Dictionary<ushort, ushort> existing)
        {
            var set = new HashSet<char>();
            var list = new List<char>(2500);

            Action<char> add = (c) => {
                if (!existing.ContainsKey((ushort)c) && set.Add(c))
                    list.Add(c);
            };

            if (includeKsx1001)
            {
                Encoding cp949 = Encoding.GetEncoding(949);
                byte[] pair = new byte[2];
                for (int hi = 0xB0; hi <= 0xC8; hi++)
                {
                    for (int lo = 0xA1; lo <= 0xFE; lo++)
                    {
                        pair[0] = (byte)hi;
                        pair[1] = (byte)lo;
                        string s = cp949.GetString(pair);
                        if (s.Length == 1 && s[0] >= 0xAC00 && s[0] <= 0xD7A3)
                            add(s[0]);
                    }
                }
                for (int u = 0x3131; u <= 0x3163; u++) add((char)u);
            }

            foreach (char c in "~·—–「」『』〈〉《》※★☆♥♡→←↑↓")
                add(c);

            if (!string.IsNullOrEmpty(extraChars))
            {
                foreach (char c in extraChars)
                {
                    if (c >= 0x20 && c < 0xFFFF) add(c);
                }
            }

            list.Sort();
            return list;
        }

        static void SavePreviewFromBuffer(byte[] src, int w, int h, string path, int pw, int ph)
        {
            int cw = Math.Min(pw, w);
            int ch = Math.Min(ph, h);
            using (var prev = new Bitmap(cw, ch, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                var bd = prev.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                byte[] dst = new byte[cw * ch * 4];
                for (int y = 0; y < ch; y++)
                {
                    for (int x = 0; x < cw; x++)
                    {
                        int so = (y * w + x) * 4;
                        int doff = (y * cw + x) * 4;
                        int a = src[so + 3];
                        int bVal = src[so + 0], gVal = src[so + 1], rVal = src[so + 2];
                        dst[doff + 0] = (byte)((bVal * a + 90 * (255 - a)) / 255);
                        dst[doff + 1] = (byte)((gVal * a + 60 * (255 - a)) / 255);
                        dst[doff + 2] = (byte)((rVal * a + 40 * (255 - a)) / 255);
                        dst[doff + 3] = 255;
                    }
                }
                Marshal.Copy(dst, 0, bd.Scan0, dst.Length);
                prev.UnlockBits(bd);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                prev.Save(path, ImageFormat.Png);
            }
        }

        static Bitmap DecodeDxt5ToBitmap(byte[] b, int ddsOff)
        {
            int h = BitConverter.ToInt32(b, ddsOff + 12);
            int w = BitConverter.ToInt32(b, ddsOff + 16);
            int p = ddsOff + 128;

            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            byte[] pxBuf = new byte[w * h * 4];

            int bw = w / 4, bh = h / 4;
            byte[] aLUT = new byte[8];
            int[,] cLUT = new int[4, 3];

            for (int by = 0; by < bh; by++)
            {
                for (int bx = 0; bx < bw; bx++)
                {
                    byte a0 = b[p], a1 = b[p + 1];
                    ulong aBits = 0;
                    for (int k = 0; k < 6; k++) aBits |= ((ulong)b[p + 2 + k]) << (8 * k);
                    aLUT[0] = a0; aLUT[1] = a1;
                    if (a0 > a1)
                    {
                        for (int k = 1; k <= 6; k++) aLUT[k + 1] = (byte)(((7 - k) * a0 + k * a1) / 7);
                    }
                    else
                    {
                        for (int k = 1; k <= 4; k++) aLUT[k + 1] = (byte)(((5 - k) * a0 + k * a1) / 5);
                        aLUT[6] = 0; aLUT[7] = 255;
                    }

                    ushort c0 = BitConverter.ToUInt16(b, p + 8);
                    ushort c1 = BitConverter.ToUInt16(b, p + 10);
                    uint cBits = BitConverter.ToUInt32(b, p + 12);
                    p += 16;

                    cLUT[0, 0] = ((c0 >> 11) & 31) * 255 / 31;
                    cLUT[0, 1] = ((c0 >> 5) & 63) * 255 / 63;
                    cLUT[0, 2] = (c0 & 31) * 255 / 31;
                    cLUT[1, 0] = ((c1 >> 11) & 31) * 255 / 31;
                    cLUT[1, 1] = ((c1 >> 5) & 63) * 255 / 63;
                    cLUT[1, 2] = (c1 & 31) * 255 / 31;
                    for (int ch = 0; ch < 3; ch++)
                    {
                        cLUT[2, ch] = (2 * cLUT[0, ch] + cLUT[1, ch]) / 3;
                        cLUT[3, ch] = (cLUT[0, ch] + 2 * cLUT[1, ch]) / 3;
                    }

                    for (int py = 0; py < 4; py++)
                    {
                        int rowOff = ((by * 4 + py) * w + bx * 4) * 4;
                        for (int px = 0; px < 4; px++)
                        {
                            int idx = py * 4 + px;
                            int ci = (int)((cBits >> (2 * idx)) & 3);
                            int ai = (int)((aBits >> (3 * idx)) & 7);
                            int o = rowOff + px * 4;
                            pxBuf[o + 0] = (byte)cLUT[ci, 2];
                            pxBuf[o + 1] = (byte)cLUT[ci, 1];
                            pxBuf[o + 2] = (byte)cLUT[ci, 0];
                            pxBuf[o + 3] = aLUT[ai];
                        }
                    }
                }
            }

            Marshal.Copy(pxBuf, 0, bd.Scan0, pxBuf.Length);
            bmp.UnlockBits(bd);
            return bmp;
        }

        static byte[] EncodeBufferToDxt5Dds(byte[] src, int w, int h)
        {
            int dxtSize = (w / 4) * (h / 4) * 16;
            byte[] dds = new byte[128 + dxtSize];

            dds[0] = (byte)'D'; dds[1] = (byte)'D'; dds[2] = (byte)'S'; dds[3] = (byte)' ';
            WriteU32LE(dds, 4, 124);
            WriteU32LE(dds, 8, 0x00081007u);
            WriteU32LE(dds, 12, (uint)h);
            WriteU32LE(dds, 16, (uint)w);
            WriteU32LE(dds, 20, (uint)dxtSize);
            WriteU32LE(dds, 24, 0);
            WriteU32LE(dds, 28, 0);
            WriteU32LE(dds, 76, 32);
            WriteU32LE(dds, 80, 0x4u);
            dds[84] = (byte)'D'; dds[85] = (byte)'X'; dds[86] = (byte)'T'; dds[87] = (byte)'5';
            WriteU32LE(dds, 108, 0x1000u);

            int outPos = 128;
            int bw = w / 4, bh = h / 4;
            int[] br = new int[16], bg = new int[16], bb = new int[16], ba = new int[16];
            int[] palR = new int[4], palG = new int[4], palB = new int[4];

            for (int by = 0; by < bh; by++)
            {
                for (int bx = 0; bx < bw; bx++)
                {
                    int minA = 255, maxA = 0;
                    int minLum = 255, maxLum = 0;
                    int minIdx = -1, maxIdx = -1;

                    for (int py = 0; py < 4; py++)
                    {
                        int rowOff = ((by * 4 + py) * w + bx * 4) * 4;
                        for (int px = 0; px < 4; px++)
                        {
                            int k = py * 4 + px;
                            int o = rowOff + px * 4;
                            int bVal = src[o + 0];
                            int gVal = src[o + 1];
                            int rVal = src[o + 2];
                            int aVal = src[o + 3];
                            ba[k] = aVal;
                            if (aVal < minA) minA = aVal;
                            if (aVal > maxA) maxA = aVal;

                            if (aVal == 0)
                            {
                                br[k] = 0; bg[k] = 0; bb[k] = 0;
                            }
                            else
                            {
                                br[k] = rVal; bg[k] = gVal; bb[k] = bVal;
                                int lum = (rVal * 77 + gVal * 150 + bVal * 29) >> 8;
                                if (lum < minLum || minIdx < 0) { minLum = lum; minIdx = k; }
                                if (lum > maxLum || maxIdx < 0) { maxLum = lum; maxIdx = k; }
                            }
                        }
                    }

                    if (maxA == 0)
                    {
                        outPos += 16;
                        continue;
                    }

                    // DXT5 Alpha block
                    dds[outPos + 0] = (byte)maxA;
                    dds[outPos + 1] = (byte)minA;
                    ulong aBits = 0;
                    if (maxA > minA)
                    {
                        int span = maxA - minA;
                        for (int k = 0; k < 16; k++)
                        {
                            int step = ((maxA - ba[k]) * 7 + (span >> 1)) / span;
                            int code;
                            if (step <= 0) code = 0;
                            else if (step >= 7) code = 1;
                            else code = step + 1;
                            aBits |= ((ulong)code) << (3 * k);
                        }
                    }
                    for (int k = 0; k < 6; k++) dds[outPos + 2 + k] = (byte)(aBits >> (8 * k));

                    // DXT5 Color block
                    ushort c0 = Pack565(br[maxIdx], bg[maxIdx], bb[maxIdx]);
                    ushort c1 = Pack565(br[minIdx], bg[minIdx], bb[minIdx]);
                    if (c0 < c1) { ushort tmp = c0; c0 = c1; c1 = tmp; }
                    dds[outPos + 8] = (byte)(c0 & 0xFF);
                    dds[outPos + 9] = (byte)(c0 >> 8);
                    dds[outPos + 10] = (byte)(c1 & 0xFF);
                    dds[outPos + 11] = (byte)(c1 >> 8);

                    if (c0 != c1)
                    {
                        palR[0] = ((c0 >> 11) & 31) * 255 / 31;
                        palG[0] = ((c0 >> 5) & 63) * 255 / 63;
                        palB[0] = (c0 & 31) * 255 / 31;
                        palR[1] = ((c1 >> 11) & 31) * 255 / 31;
                        palG[1] = ((c1 >> 5) & 63) * 255 / 63;
                        palB[1] = (c1 & 31) * 255 / 31;
                        palR[2] = (2 * palR[0] + palR[1]) / 3;
                        palG[2] = (2 * palG[0] + palG[1]) / 3;
                        palB[2] = (2 * palB[0] + palB[1]) / 3;
                        palR[3] = (palR[0] + 2 * palR[1]) / 3;
                        palG[3] = (palG[0] + 2 * palG[1]) / 3;
                        palB[3] = (palB[0] + 2 * palB[1]) / 3;

                        uint cBits = 0;
                        for (int k = 0; k < 16; k++)
                        {
                            int bestCode = 0;
                            int bestErr = int.MaxValue;
                            int rk = br[k], gk = bg[k], bk = bb[k];
                            for (int ci = 0; ci < 4; ci++)
                            {
                                int dr = rk - palR[ci];
                                int dg = gk - palG[ci];
                                int db = bk - palB[ci];
                                int err = dr * dr + dg * dg + db * db;
                                if (err < bestErr) { bestErr = err; bestCode = ci; }
                            }
                            cBits |= ((uint)bestCode) << (2 * k);
                        }
                        WriteU32LE(dds, outPos + 12, cBits);
                    }

                    outPos += 16;
                }
            }

            return dds;
        }

        static ushort Pack565(int r, int g, int b)
        {
            return (ushort)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3));
        }

        static void WriteU32LE(byte[] buf, int off, uint v)
        {
            buf[off + 0] = (byte)(v & 0xFF);
            buf[off + 1] = (byte)((v >> 8) & 0xFF);
            buf[off + 2] = (byte)((v >> 16) & 0xFF);
            buf[off + 3] = (byte)((v >> 24) & 0xFF);
        }
    }
}
