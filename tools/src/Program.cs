using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

namespace LmshPatcher
{
    class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if (args.Length == 0)
                {
                    PrintUsage();
                    return 1;
                }

                string cmd = args[0].ToLowerInvariant();
                var opts = ParseArgs(args, 1);

                if (cmd == "extract")
                {
                    TextPatcher.ExtractCategorizedTsvs(Require(opts, "orig-csv"), Require(opts, "out-dir"));
                    return 0;
                }
                else if (cmd == "build")
                {
                    RunBuild(opts);
                    return 0;
                }
                else if (cmd == "build-poc")
                {
                    RunBuildPoc(opts);
                    return 0;
                }
                else if (cmd == "build-ft2")
                {
                    var fopt = new Ft2BuildOptions
                    {
                        OriginalFt2Path = Require(opts, "orig-ft2"),
                        OutputFt2Path = Require(opts, "out-ft2"),
                        PreviewPngPath = Get(opts, "preview", null),
                        FontFamilyName = Get(opts, "font", "Noto Sans KR"),
                        AtlasSize = int.Parse(Get(opts, "atlas-size", "4096")),
                        LineHeight = float.Parse(Get(opts, "line-height", "76"))
                    };
                    Ft2Builder.Build(fopt);
                    return 0;
                }
                else
                {
                    PrintUsage();
                    return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[ERROR] " + ex.Message);
                Console.Error.WriteLine(ex.StackTrace);
                return 1;
            }
        }

        static void RunBuild(Dictionary<string, string> opts)
        {
            string origFt2 = Require(opts, "orig-ft2");
            string origCsv = Require(opts, "orig-csv");
            string tsvDir = Require(opts, "tsv-dir");
            string outDir = Require(opts, "out-dir");
            string fontName = Get(opts, "font", "Noto Sans KR");
            int atlasSize = int.Parse(Get(opts, "atlas-size", "4096"));
            float lineH = float.Parse(Get(opts, "line-height", atlasSize == 2048 ? "40" : "76"));
            bool rebuildFont = Get(opts, "rebuild-font", "false").Equals("true", StringComparison.OrdinalIgnoreCase);
            float fontScale = (96.0f / lineH) * 0.60f;

            Directory.CreateDirectory(outDir);

            // 1. Load all categorized TSV translations
            var translations = TextPatcher.LoadTranslationsDirectory(tsvDir);
            var extraSb = new StringBuilder();
            foreach (var v in translations.Values) extraSb.Append(v);

            // 2. Build or reuse cached Korean font_nxg.ft2
            string ft2Out = Path.Combine(outDir, "font_nxg.ft2");
            string previewOut = Path.Combine(outDir, "font_kor_preview.png");
            HashSet<char> supportedChars;

            if (rebuildFont || !File.Exists(ft2Out))
            {
                supportedChars = Ft2Builder.Build(new Ft2BuildOptions
                {
                    OriginalFt2Path = origFt2,
                    OutputFt2Path = ft2Out,
                    PreviewPngPath = previewOut,
                    FontFamilyName = fontName,
                    AtlasSize = atlasSize,
                    LineHeight = lineH,
                    IncludeFullKsx1001 = true,
                    ExtraChars = extraSb.ToString()
                });
            }
            else
            {
                supportedChars = ReadSupportedCharsFromFt2(ft2Out);
                // If any new Korean char (outside KS X 1001) appeared in translations, rebuild font automatically!
                bool needRebuild = false;
                foreach (var v in translations.Values)
                {
                    foreach (char c in v)
                    {
                        if (c > 0x20 && c != '\r' && c != '\n' && !supportedChars.Contains(c))
                        {
                            needRebuild = true;
                            break;
                        }
                    }
                    if (needRebuild) break;
                }
                if (needRebuild)
                {
                    Console.WriteLine("[Build] New non-KSX1001 characters detected in translations; rebuilding font_nxg.ft2...");
                    supportedChars = Ft2Builder.Build(new Ft2BuildOptions
                    {
                        OriginalFt2Path = origFt2,
                        OutputFt2Path = ft2Out,
                        PreviewPngPath = previewOut,
                        FontFamilyName = fontName,
                        AtlasSize = atlasSize,
                        LineHeight = lineH,
                        IncludeFullKsx1001 = true,
                        ExtraChars = extraSb.ToString()
                    });
                }
                else
                {
                    Console.WriteLine("[Build] Reusing cached font_nxg.ft2 (" + supportedChars.Count + " glyphs)");
                }
            }

            // 3. Build font_config.txt
            string fontCfg = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "default FONT {0:F2}\r\nKorean FONT {0:F2}\r\nRussian FONT_RUS 0.6\r\nPolish FONT_POL 0.66\r\n",
                fontScale);
            byte[] fontCfgBytes = Encoding.ASCII.GetBytes(fontCfg);
            File.WriteAllBytes(Path.Combine(outDir, "font_config.txt"), fontCfgBytes);

            // 4. Patch stuff\text\text.csv with strict missing-glyph check
            byte[] patchedCsvBytes = TextPatcher.PatchTextCsv(origCsv, translations, supportedChars, true);
            File.WriteAllBytes(Path.Combine(outDir, "text.csv"), patchedCsvBytes);

            // 5. Pack into PATCH.DAT (single font_nxg.ft2 + font_config.txt + text.csv + optional credits!)
            byte[] ft2Bytes = File.ReadAllBytes(ft2Out);
            var datEntries = new List<DatFileEntry>
            {
                new DatFileEntry { InternalPath = "gui\\font\\font_config.txt", Data = fontCfgBytes },
                new DatFileEntry { InternalPath = "gui\\font\\font_nxg.ft2", Data = ft2Bytes },
                new DatFileEntry { InternalPath = "stuff\\text\\text.csv", Data = patchedCsvBytes }
            };

            string creditsOrigDir = Get(opts, "credits-orig-dir", null);
            string creditsTsv = Get(opts, "credits-tsv", null);
            if (!string.IsNullOrEmpty(creditsOrigDir) && !string.IsNullOrEmpty(creditsTsv) && File.Exists(creditsTsv))
            {
                var cMap = TextPatcher.LoadTsvTranslations(creditsTsv);
                string[,] cFiles = {
                    { "GAME2.DAT_english_credits.txt",  "stuff\\text\\english_credits.txt" },
                    { "GAME2.DAT_english_credits2.txt", "stuff\\text\\english_credits2.txt" },
                    { "GAME2.DAT_american_credits.txt", "stuff\\text\\american_credits.txt" }
                };
                for (int i = 0; i < cFiles.GetLength(0); i++)
                {
                    string srcP = Path.Combine(creditsOrigDir, cFiles[i, 0]);
                    if (File.Exists(srcP))
                    {
                        int rep;
                        byte[] cb = TextPatcher.PatchCreditsFile(srcP, cMap, supportedChars, out rep);
                        datEntries.Add(new DatFileEntry { InternalPath = cFiles[i, 1], Data = cb });
                        Console.WriteLine(string.Format("[CreditsPatcher] Patched {0} ({1} titles/headings translated)", cFiles[i, 1], rep));
                    }
                }
            }

            string patchDatPath = Path.Combine(outDir, "PATCH.DAT");
            DatBuilder.Build(patchDatPath, datEntries);
            Console.WriteLine("[DONE] Built PATCH.DAT: " + patchDatPath);
        }

        static HashSet<char> ReadSupportedCharsFromFt2(string ft2Path)
        {
            byte[] b = File.ReadAllBytes(ft2Path);
            int gCnt = (int)(((uint)b[0x3A] << 24) | ((uint)b[0x3B] << 16) | ((uint)b[0x3C] << 8) | b[0x3D]);
            int r1 = 0x3E + gCnt * 12;
            int mCnt = (int)(((uint)b[r1 + 4] << 24) | ((uint)b[r1 + 5] << 16) | ((uint)b[r1 + 6] << 8) | b[r1 + 7]);
            var set = new HashSet<char>();
            for (int i = 0; i < mCnt; i++)
            {
                ushort code = (ushort)((b[r1 + 8 + i * 4] << 8) | b[r1 + 8 + i * 4 + 1]);
                if (code != 0xFFFF) set.Add((char)code);
            }
            return set;
        }

        static void RunBuildPoc(Dictionary<string, string> opts)
        {
            string origFt2 = Require(opts, "orig-ft2");
            string origCsv = Require(opts, "orig-csv");
            string tsvPath = Require(opts, "tsv");
            string outDir = Require(opts, "out-dir");
            string fontName = Get(opts, "font", "Noto Sans KR");
            int atlasSize = int.Parse(Get(opts, "atlas-size", "4096"));
            float lineH = float.Parse(Get(opts, "line-height", atlasSize == 2048 ? "40" : "76"));
            float fontScale = (96.0f / lineH) * 0.60f;

            Directory.CreateDirectory(outDir);

            var translations = TextPatcher.LoadTsvTranslations(tsvPath);
            var extraSb = new StringBuilder();
            foreach (var v in translations.Values) extraSb.Append(v);

            string ft2Out = Path.Combine(outDir, "font_nxg.ft2");
            string previewOut = Path.Combine(outDir, "font_kor_preview.png");
            var supportedChars = Ft2Builder.Build(new Ft2BuildOptions
            {
                OriginalFt2Path = origFt2,
                OutputFt2Path = ft2Out,
                PreviewPngPath = previewOut,
                FontFamilyName = fontName,
                AtlasSize = atlasSize,
                LineHeight = lineH,
                IncludeFullKsx1001 = true,
                ExtraChars = extraSb.ToString()
            });

            string fontCfg = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "default FONT {0:F2}\r\nKorean FONT {0:F2}\r\nRussian FONT_RUS 0.6\r\nPolish FONT_POL 0.66\r\n",
                fontScale);
            byte[] fontCfgBytes = Encoding.ASCII.GetBytes(fontCfg);
            File.WriteAllBytes(Path.Combine(outDir, "font_config.txt"), fontCfgBytes);

            byte[] patchedCsvBytes = TextPatcher.PatchTextCsv(origCsv, translations, supportedChars, true);
            File.WriteAllBytes(Path.Combine(outDir, "text.csv"), patchedCsvBytes);

            byte[] ft2Bytes = File.ReadAllBytes(ft2Out);
            var datEntries = new List<DatFileEntry>
            {
                new DatFileEntry { InternalPath = "gui\\font\\font_config.txt", Data = fontCfgBytes },
                new DatFileEntry { InternalPath = "gui\\font\\font_nxg.ft2", Data = ft2Bytes },
                new DatFileEntry { InternalPath = "stuff\\text\\text.csv", Data = patchedCsvBytes }
            };

            string patchDatPath = Path.Combine(outDir, "PATCH.DAT");
            DatBuilder.Build(patchDatPath, datEntries);
            Console.WriteLine("[DONE] Debug PoC override archive ready: " + patchDatPath);
        }

        static Dictionary<string, string> ParseArgs(string[] args, int start)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = start; i < args.Length; i++)
            {
                if (args[i].StartsWith("--"))
                {
                    string k = args[i].Substring(2);
                    string v = (i + 1 < args.Length && !args[i + 1].StartsWith("--")) ? args[++i] : "true";
                    d[k] = v;
                }
            }
            return d;
        }

        static string Require(Dictionary<string, string> d, string k)
        {
            string v;
            if (!d.TryGetValue(k, out v) || string.IsNullOrEmpty(v))
                throw new ArgumentException("Missing required argument: --" + k);
            return v;
        }

        static string Get(Dictionary<string, string> d, string k, string defVal)
        {
            string v;
            return (d.TryGetValue(k, out v) && !string.IsNullOrEmpty(v)) ? v : defVal;
        }

        static void PrintUsage()
        {
            Console.WriteLine("LMSH Korean Patch Toolchain");
            Console.WriteLine("Usage:");
            Console.WriteLine("  lmsh-patcher.exe extract   --orig-csv <path> --out-dir <dir>");
            Console.WriteLine("  lmsh-patcher.exe build     --orig-ft2 <path> --orig-csv <path> --tsv-dir <dir> --out-dir <dir> [--rebuild-font true]");
            Console.WriteLine("  lmsh-patcher.exe build-poc --orig-ft2 <path> --orig-csv <path> --tsv <path> --out-dir <dir>");
            Console.WriteLine("  lmsh-patcher.exe build-ft2 --orig-ft2 <path> --out-ft2 <path> [--preview <png>]");
        }
    }
}
