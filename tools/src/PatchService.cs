using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;

namespace LmshPatcher
{
    public class PatchInstallOptions
    {
        public string GameDir;
        public string DataDir;
        public string ProxyDllPath;
        public string CacheDir;
        public string FontFilePath;
        public string FontFamilyName = "Noto Sans KR";
        public int AtlasSize = 4096;
        public bool ReuseCachedFont = true;
        public bool IncludeCredits = true;
        public bool InstallProxyDll = true;
    }

    public class PatchStatusInfo
    {
        public bool ValidGameDir;
        public bool HasGameDat;
        public bool HasGame2Dat;
        public bool HasPatchDat;
        public bool HasXapoFxProxy;
        public bool HasLegacyDInput8;
        public long PatchDatSize;
    }

    public static class PatchService
    {
        public const string AppVersion = "1.0.0.0";
#if DEBUG
        public const string BuildConfigLabel = "Debug";
#else
        public const string BuildConfigLabel = "Release";
#endif

        public static PatchStatusInfo CheckStatus(string gameDir)
        {
            var info = new PatchStatusInfo();
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)) return info;
            info.HasGameDat = File.Exists(Path.Combine(gameDir, "GAME.DAT"));
            info.HasGame2Dat = File.Exists(Path.Combine(gameDir, "GAME2.DAT"));
            info.ValidGameDir = File.Exists(Path.Combine(gameDir, "LEGOMARVEL.exe")) && info.HasGameDat;
            string patchPath = Path.Combine(gameDir, "PATCH.DAT");
            info.HasPatchDat = File.Exists(patchPath);
            if (info.HasPatchDat)
                info.PatchDatSize = new FileInfo(patchPath).Length;
            info.HasXapoFxProxy = File.Exists(Path.Combine(gameDir, "XAPOFX1_5.dll"));
            info.HasLegacyDInput8 = File.Exists(Path.Combine(gameDir, "dinput8.dll"));
            return info;
        }

        public static void Install(PatchInstallOptions opt, Action<int, string> onProgress, Action<string> onLog)
        {
            Action<int, string> prog = onProgress ?? ((p, m) => { });
            Action<string> log = onLog ?? (s => Console.WriteLine(s));

            if (!SteamLocator.IsValidGameDirectory(opt.GameDir))
                throw new Exception("유효한 LEGO Marvel Super Heroes 게임 폴더가 아닙니다.\nLEGOMARVEL.exe와 GAME.DAT가 있는 폴더를 선택해 주세요.");

            string tsvDir = string.IsNullOrWhiteSpace(opt.DataDir) ? "" : Path.Combine(opt.DataDir, "translations");
            bool useDiskTsv = !string.IsNullOrEmpty(tsvDir) && Directory.Exists(tsvDir) && Directory.GetFiles(tsvDir, "*.tsv").Length > 0;

            prog(5, "번역 데이터(TSV) 로드 중...");
            Dictionary<string, string> translations;
            if (useDiskTsv)
            {
                translations = TextPatcher.LoadTranslationsDirectory(tsvDir);
                log(string.Format("[PatchService] 외부 번역 항목 {0:N0}개 로드 완료 ({1})", translations.Count, tsvDir));
            }
            else if (EmbeddedAssets.HasEmbeddedTranslations())
            {
                translations = EmbeddedAssets.LoadEmbeddedTranslations(log);
                log(string.Format("[PatchService] 내장 번역 항목 {0:N0}개 로드 완료 (단일 EXE 내장 데이터)", translations.Count));
            }
            else
            {
                throw new Exception("번역 데이터(data\\translations)를 찾을 수 없습니다.");
            }

            string creditsTsv = string.IsNullOrWhiteSpace(opt.DataDir) ? "" : Path.Combine(opt.DataDir, "credits_titles.tsv");
            Dictionary<string, string> creditsMap = null;
            if (opt.IncludeCredits)
            {
                if (!string.IsNullOrEmpty(creditsTsv) && File.Exists(creditsTsv))
                {
                    creditsMap = TextPatcher.LoadTsvTranslations(creditsTsv);
                    log(string.Format("[PatchService] 외부 크레딧 직책 번역 {0:N0}개 로드 완료", creditsMap.Count));
                }
                else
                {
                    creditsMap = EmbeddedAssets.LoadEmbeddedCredits();
                    if (creditsMap != null)
                        log(string.Format("[PatchService] 내장 크레딧 직책 번역 {0:N0}개 로드 완료", creditsMap.Count));
                }
            }

            // Collect extra non-KSX1001 characters
            var extraSb = new StringBuilder();
            foreach (var v in translations.Values) extraSb.Append(v);
            if (creditsMap != null)
            {
                foreach (var v in creditsMap.Values) extraSb.Append(v);
            }

            prog(15, "정품 GAME.DAT에서 원본 파일 추출 중...");
            string srcDat;
            byte[] origFt2Bytes = DatReader.ExtractFromGameDir(opt.GameDir, "gui\\font\\font_nxg.ft2", out srcDat);
            if (origFt2Bytes == null)
                throw new Exception("GAME.DAT에서 원본 폰트(gui\\font\\font_nxg.ft2)를 찾을 수 없습니다.");
            log(string.Format("[PatchService] 원본 폰트 추출 완료: {0} -> font_nxg.ft2 ({1:N0} bytes)", srcDat, origFt2Bytes.Length));

            byte[] origCsvBytes = DatReader.ExtractFromGameDir(opt.GameDir, "stuff\\text\\text.csv", out srcDat);
            if (origCsvBytes == null)
                throw new Exception("GAME.DAT에서 원본 텍스트(stuff\\text\\text.csv)를 찾을 수 없습니다.");
            log(string.Format("[PatchService] 원본 텍스트 추출 완료: {0} -> text.csv ({1:N0} bytes)", srcDat, origCsvBytes.Length));

            // Determine font cache path (AppData\Local so single-EXE leaves zero clutter next to the executable!)
            float lineH = opt.AtlasSize == 2048 ? 40f : 76f;
            float fontScale = (96.0f / lineH) * 0.60f;
            string cacheDir = string.IsNullOrWhiteSpace(opt.CacheDir)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"LMSH_Korean_Patch\cache")
                : opt.CacheDir;
            Directory.CreateDirectory(cacheDir);

            string safeFontTag = SanitizeFileName(opt.FontFamilyName) + "_" + opt.AtlasSize;
            string cachedFt2Path = Path.Combine(cacheDir, "font_nxg_" + safeFontTag + ".ft2");
            // Also check existing build\debug\font_nxg.ft2 if Noto Sans KR 4096
            string legacyCachePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "font_nxg.ft2");

            byte[] ft2Bytes = null;
            HashSet<char> supportedChars = null;

            if (opt.ReuseCachedFont)
            {
                string pickCache = null;
                if (File.Exists(cachedFt2Path)) pickCache = cachedFt2Path;
                else if (opt.FontFamilyName.Equals("Noto Sans KR", StringComparison.OrdinalIgnoreCase) &&
                         opt.AtlasSize == 4096 && File.Exists(legacyCachePath))
                    pickCache = legacyCachePath;

                if (pickCache != null)
                {
                    byte[] candBytes = File.ReadAllBytes(pickCache);
                    var candChars = Ft2Builder.ReadSupportedChars(candBytes);
                    bool allCovered = true;
                    foreach (var v in translations.Values)
                    {
                        foreach (char c in v)
                        {
                            if (c > 0x20 && c != '\r' && c != '\n' && !candChars.Contains(c))
                            {
                                allCovered = false;
                                break;
                            }
                        }
                        if (!allCovered) break;
                    }
                    if (allCovered && creditsMap != null)
                    {
                        foreach (var v in creditsMap.Values)
                        {
                            foreach (char c in v)
                            {
                                if (c > 0x20 && c != '\r' && c != '\n' && !candChars.Contains(c))
                                {
                                    allCovered = false;
                                    break;
                                }
                            }
                            if (!allCovered) break;
                        }
                    }

                    if (allCovered)
                    {
                        ft2Bytes = candBytes;
                        supportedChars = candChars;
                        log(string.Format("[PatchService] 캐시된 한글 폰트 재사용 ({0}, 글리프 {1:N0}개)", Path.GetFileName(pickCache), supportedChars.Count));
                    }
                    else
                    {
                        log("[PatchService] 번역에 새 글자가 추가되어 한글 폰트를 다시 생성합니다...");
                    }
                }
            }

            if (ft2Bytes == null)
            {
                string resolvedFontPath = opt.FontFilePath;
                if (string.IsNullOrWhiteSpace(resolvedFontPath) || !File.Exists(resolvedFontPath))
                {
                    resolvedFontPath = EmbeddedAssets.EnsureEmbeddedFontOnDisk(cacheDir);
                }
                if (string.IsNullOrWhiteSpace(resolvedFontPath) || !File.Exists(resolvedFontPath))
                {
                    string repoFont = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\tools\assets\fonts\NotoSansKR-Black.ttf"));
                    if (File.Exists(repoFont)) resolvedFontPath = repoFont;
                }

                prog(30, string.Format("한글 폰트 아틀라스 생성 중 ({0} Black, {1}x{1})...", opt.FontFamilyName, opt.AtlasSize));
                log(string.Format("[PatchService] 폰트 렌더링 시작: {0} Black ({1}x{1} DXT5, {2}) - 약 10~20초 소요",
                    opt.FontFamilyName, opt.AtlasSize,
                    !string.IsNullOrEmpty(resolvedFontPath) ? "단일 내장 폰트 · SIL OFL 1.1" : "시스템 폰트"));
                supportedChars = Ft2Builder.Build(new Ft2BuildOptions
                {
                    OriginalFt2Bytes = origFt2Bytes,
                    OutputFt2Path = cachedFt2Path,
                    FontFilePath = resolvedFontPath,
                    FontFamilyName = opt.FontFamilyName,
                    AtlasSize = opt.AtlasSize,
                    LineHeight = lineH,
                    IncludeFullKsx1001 = true,
                    ExtraChars = extraSb.ToString(),
                    Log = log
                });
                ft2Bytes = File.ReadAllBytes(cachedFt2Path);
                log(string.Format("[PatchService] 한글 폰트 생성 완료 ({0:N0} bytes, 글리프 {1:N0}개)", ft2Bytes.Length, supportedChars.Count));
            }

            prog(65, "텍스트(text.csv) 한글 패치 및 태그 검증 중...");
            byte[] patchedCsvBytes = TextPatcher.PatchTextCsv(origCsvBytes, translations, supportedChars, true, log);

            string fontCfg = string.Format(CultureInfo.InvariantCulture,
                "default FONT {0:F2}\r\nKorean FONT {0:F2}\r\nRussian FONT_RUS 0.6\r\nPolish FONT_POL 0.66\r\n",
                fontScale);
            byte[] fontCfgBytes = Encoding.ASCII.GetBytes(fontCfg);

            var datEntries = new List<DatFileEntry>
            {
                new DatFileEntry { InternalPath = "gui\\font\\font_config.txt", Data = fontCfgBytes },
                new DatFileEntry { InternalPath = "gui\\font\\font_nxg.ft2", Data = ft2Bytes },
                new DatFileEntry { InternalPath = "stuff\\text\\text.csv", Data = patchedCsvBytes }
            };

            if (opt.IncludeCredits && creditsMap != null)
            {
                prog(75, "크레딧 직책명 번역 적용 중...");
                string[] creditInternalPaths = {
                    "stuff\\text\\english_credits.txt",
                    "stuff\\text\\english_credits2.txt",
                    "stuff\\text\\american_credits.txt"
                };
                foreach (string cPath in creditInternalPaths)
                {
                    string cDat;
                    byte[] origCredit = DatReader.ExtractFromGameDir(opt.GameDir, cPath, out cDat);
                    if (origCredit != null)
                    {
                        int rep;
                        byte[] patchedCredit = TextPatcher.PatchCreditsFile(origCredit, creditsMap, supportedChars, out rep);
                        datEntries.Add(new DatFileEntry { InternalPath = cPath, Data = patchedCredit });
                        log(string.Format("[PatchService] 크레딧 패치 완료: {0} ({1}개 직책 번역)", cPath, rep));
                    }
                }
            }

            prog(85, "PATCH.DAT 아카이브 생성 및 무결성 검증 중...");
            string outPatchDat = Path.Combine(opt.GameDir, "PATCH.DAT");
            DatBuilder.Build(outPatchDat, datEntries);
            log(string.Format("[PatchService] PATCH.DAT 생성 완료 -> {0} ({1:N0} bytes)", outPatchDat, new FileInfo(outPatchDat).Length));

            if (opt.InstallProxyDll)
            {
                prog(95, "프록시 로더(XAPOFX1_5.dll) 설치 중...");
                string dstDll = Path.Combine(opt.GameDir, "XAPOFX1_5.dll");
                if (!string.IsNullOrWhiteSpace(opt.ProxyDllPath) && File.Exists(opt.ProxyDllPath))
                {
                    File.Copy(opt.ProxyDllPath, dstDll, true);
                    log("[PatchService] 외부 프록시 로더 설치 완료 -> " + dstDll);
                }
                else
                {
                    byte[] embDll = EmbeddedAssets.GetEmbeddedProxyDll();
                    if (embDll == null || embDll.Length == 0)
                        throw new Exception("프록시 로더(XAPOFX1_5.dll)를 찾을 수 없습니다.");
                    File.WriteAllBytes(dstDll, embDll);
                    log(string.Format("[PatchService] 내장 프록시 로더 설치 완료 -> {0} ({1:N0} bytes)", dstDll, embDll.Length));
                }

                // Clean up legacy dinput8.dll if present (prevents Discord overlay conflict)
                string oldDInput = Path.Combine(opt.GameDir, "dinput8.dll");
                if (File.Exists(oldDInput))
                {
                    File.Delete(oldDInput);
                    log("[PatchService] 구버전 dinput8.dll 제거 완료 (디스코드 오버레이 충돌 방지)");
                }
            }

            prog(100, "한글 패치 설치 완료!");
            log("[PatchService] === 모든 작업이 성공적으로 완료되었습니다 ===");
        }

        public static void Uninstall(string gameDir, Action<string> onLog)
        {
            Action<string> log = onLog ?? (s => Console.WriteLine(s));
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir))
                throw new Exception("유효한 게임 폴더가 아닙니다.");

            string[] patchFiles = { "PATCH.DAT", "XAPOFX1_5.dll", "dinput8.dll", "lmsh_kor_debug.log" };
            int removed = 0;
            foreach (string name in patchFiles)
            {
                string p = Path.Combine(gameDir, name);
                if (File.Exists(p))
                {
                    File.Delete(p);
                    log("[Uninstall] 삭제됨: " + p);
                    removed++;
                }
            }
            if (removed == 0)
                log("[Uninstall] 제거할 한글 패치 파일이 없습니다 (이미 원본 상태).");
            else
                log(string.Format("[Uninstall] 총 {0}개 패치 파일 제거 완료. 게임 원본 파일은 100% 보존되었습니다.", removed));
        }

        static string SanitizeFileName(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
                else sb.Append('_');
            }
            return sb.ToString();
        }
    }
}
