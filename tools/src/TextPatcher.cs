using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace LmshPatcher
{
    public class OriginalCsvEntry
    {
        public string Key;
        public string Type;
        public string English;
    }

    public static class TextPatcher
    {
        public static Dictionary<string, OriginalCsvEntry> ParseOriginalCsvEntries(byte[] origCsvBytes)
        {
            var result = new Dictionary<string, OriginalCsvEntry>(StringComparer.Ordinal);
            if (origCsvBytes == null || origCsvBytes.Length == 0) return result;
            string content = Encoding.UTF8.GetString(origCsvBytes);
            var rows = ParseCsv(content);
            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.Count < 4) continue;
                string label = row[0];
                string plat = row[1];
                string type = row[2];
                string eng = row[3];
                if (string.IsNullOrEmpty(label) || string.IsNullOrEmpty(eng)) continue;
                string key = label + "|" + plat;
                if (!result.ContainsKey(key))
                {
                    result[key] = new OriginalCsvEntry { Key = key, Type = type, English = eng };
                }
            }
            return result;
        }
        public static void ExtractCategorizedTsvs(string origCsvPath, string outDir)
        {
            Directory.CreateDirectory(outDir);
            string content = File.ReadAllText(origCsvPath, Encoding.UTF8);
            var rows = ParseCsv(content);
            if (rows.Count == 0) throw new Exception("Empty text.csv!");

            var buckets = new Dictionary<string, List<string[]>>
            {
                { "01_ui_menu.tsv", new List<string[]>() },
                { "02_characters.tsv", new List<string[]>() },
                { "03_hints.tsv", new List<string[]>() },
                { "04_subtitles.tsv", new List<string[]>() }
            };

            int skippedConsole = 0;
            int totalKept = 0;

            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.Count < 5) continue;
                string label = row[0];
                string plat = row[1];
                string type = row[2];
                string eng = row[3];

                if (string.IsNullOrEmpty(label) || string.IsNullOrEmpty(eng)) continue;
                if (!plat.Equals("PC", StringComparison.OrdinalIgnoreCase) &&
                    !plat.Equals("All", StringComparison.OrdinalIgnoreCase))
                {
                    skippedConsole++;
                    continue;
                }

                string key = label + "|" + plat;
                string escapedEng = EscapeTsv(eng);

                string bucket;
                if (type.Equals("Char", StringComparison.OrdinalIgnoreCase))
                    bucket = "02_characters.tsv";
                else if (type.Equals("Hint", StringComparison.OrdinalIgnoreCase))
                    bucket = "03_hints.tsv";
                else if (type.Equals("Subtitle", StringComparison.OrdinalIgnoreCase))
                    bucket = "04_subtitles.tsv";
                else
                    bucket = "01_ui_menu.tsv";

                buckets[bucket].Add(new[] { key, type, escapedEng, "" });
                totalKept++;
            }

            foreach (var kv in buckets)
            {
                string path = Path.Combine(outDir, kv.Key);
                using (var sw = new StreamWriter(path, false, new UTF8Encoding(false)))
                {
                    sw.WriteLine("# KEY(LABEL|PLATFORM)\tTYPE\tORIGINAL_EN\tKOREAN");
                    foreach (var rec in kv.Value)
                    {
                        sw.WriteLine(string.Join("\t", rec));
                    }
                }
                Console.WriteLine(string.Format("[Extract] {0,-22} : {1,4} rows", kv.Key, kv.Value.Count));
            }
            Console.WriteLine(string.Format("[Extract] Total PC/All rows: {0} (skipped console-only: {1})", totalKept, skippedConsole));
        }

        public static Dictionary<string, string> LoadTsvTranslations(string tsvPath)
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            LoadInto(tsvPath, dict);
            return dict;
        }

        public static Dictionary<string, string> LoadTranslationsDirectory(string dirPath)
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] files = Directory.GetFiles(dirPath, "*.tsv");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string f in files)
            {
                int before = dict.Count;
                LoadInto(f, dict);
                Console.WriteLine(string.Format("[LoadTsv] {0,-26} : +{1} translated entries", Path.GetFileName(f), dict.Count - before));
            }
            return dict;
        }

        static void LoadInto(string tsvPath, Dictionary<string, string> dict)
        {
            foreach (string rawLine in File.ReadAllLines(tsvPath, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(rawLine) || rawLine.StartsWith("#")) continue;
                string[] parts = rawLine.Split('\t');
                if (parts.Length == 2)
                {
                    // Legacy 2-column format: KEY \t KOREAN
                    string k = parts[0].Trim();
                    string v = UnescapeTsv(parts[1]);
                    if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(v))
                        dict[k] = v;
                }
                else if (parts.Length >= 4)
                {
                    // Standard 4-column format: KEY \t TYPE \t ORIGINAL_EN \t KOREAN
                    string k = parts[0].Trim();
                    string v = UnescapeTsv(parts[3]);
                    if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(v))
                        dict[k] = v;
                }
            }
        }

        public static byte[] PatchTextCsv(string origCsvPath, Dictionary<string, string> translations, HashSet<char> supportedFontChars, bool strictValidation)
        {
            return PatchTextCsv(File.ReadAllBytes(origCsvPath), translations, supportedFontChars, strictValidation, null);
        }

        public static byte[] PatchTextCsv(byte[] origCsvBytes, Dictionary<string, string> translations, HashSet<char> supportedFontChars, bool strictValidation, Action<string> log)
        {
            Action<string> writeLog = log ?? (s => Console.WriteLine(s));
            string content = Encoding.UTF8.GetString(origCsvBytes);
            var rows = ParseCsv(content);
            if (rows.Count == 0) throw new Exception("Empty text.csv!");

            int replaced = 0;
            int totalPcAll = 0;
            int warnings = 0;
            var missingCharSet = new HashSet<char>();

            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.Count < 5) continue;
                string label = row[0];
                string plat = row[1];

                bool isPcOrAll = plat.Equals("PC", StringComparison.OrdinalIgnoreCase) ||
                                 plat.Equals("All", StringComparison.OrdinalIgnoreCase);
                if (isPcOrAll && !string.IsNullOrEmpty(row[3])) totalPcAll++;

                string kor;
                if (!translations.TryGetValue(label + "|" + plat, out kor))
                {
                    if (!isPcOrAll) continue;
                    if (!translations.TryGetValue(label, out kor)) continue;
                }

                string warnMsg = ValidateTagsDetail(row[3], kor);
                if (!string.IsNullOrEmpty(warnMsg))
                {
                    writeLog(string.Format("[Validate] WARNING on '{0}|{1}': {2}", label, plat, warnMsg));
                    warnings++;
                }
                if (supportedFontChars != null)
                {
                    foreach (char c in kor)
                    {
                        if (c > 0x20 && c != '\r' && c != '\n' && !supportedFontChars.Contains(c))
                            missingCharSet.Add(c);
                    }
                }

                // Replace BOTH ENGLISH and AMERICAN columns so Steam English/US/Korean fallback all show Korean!
                row[3] = kor;
                row[4] = kor;
                replaced++;
            }

            writeLog(string.Format("[TextPatcher] Patched {0}/{1} PC/All rows ({2:F1}%), tag warnings={3}, missing font glyphs={4}",
                replaced, totalPcAll, totalPcAll > 0 ? (100.0 * replaced / totalPcAll) : 0.0, warnings, missingCharSet.Count));

            if (missingCharSet.Count > 0)
            {
                string missingStr = new string(new List<char>(missingCharSet).ToArray());
                writeLog("[TextPatcher] MISSING GLYPHS: " + missingStr);
                if (strictValidation)
                    throw new Exception("Missing glyphs in font: " + missingStr);
            }

            var sb = new StringBuilder(content.Length + 131072);
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                for (int c = 0; c < row.Count; c++)
                {
                    if (c > 0) sb.Append(',');
                    sb.Append('"');
                    sb.Append(row[c].Replace("\"", "\"\""));
                    sb.Append('"');
                }
                sb.Append("\r\n");
            }

            return new UTF8Encoding(false).GetBytes(sb.ToString());
        }

        public static byte[] PatchCreditsFile(string origCreditsPath, Dictionary<string, string> titleMap, HashSet<char> supportedFontChars, out int replacedCount)
        {
            return PatchCreditsFile(File.ReadAllBytes(origCreditsPath), titleMap, supportedFontChars, out replacedCount);
        }

        public static byte[] PatchCreditsFile(byte[] origCreditsBytes, Dictionary<string, string> titleMap, HashSet<char> supportedFontChars, out int replacedCount)
        {
            string text = Encoding.UTF8.GetString(origCreditsBytes);
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            string[] lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            if (lines.Length > 0 && lines[lines.Length - 1].Length == 0)
            {
                var trimmed = new string[lines.Length - 1];
                Array.Copy(lines, trimmed, trimmed.Length);
                lines = trimmed;
            }
            var outLines = new List<string>(lines.Length);
            replacedCount = 0;
            var rx = new Regex(@"^(\s*(?:heading|title|company)\s+"")([^""]+)("")(.*)$", RegexOptions.IgnoreCase);

            foreach (string line in lines)
            {
                Match m = rx.Match(line);
                if (m.Success)
                {
                    string key = m.Groups[2].Value;
                    string kor;
                    if (titleMap.TryGetValue(key, out kor))
                    {
                        if (supportedFontChars != null)
                        {
                            foreach (char c in kor)
                            {
                                if (c > 0x20 && !supportedFontChars.Contains(c))
                                    throw new Exception("Missing glyph in credits translation: '" + c + "' in " + kor);
                            }
                        }
                        outLines.Add(m.Groups[1].Value + kor + m.Groups[3].Value + m.Groups[4].Value);
                        replacedCount++;
                        continue;
                    }
                }
                outLines.Add(line);
            }

            // Original credits files use UTF-8 with BOM and CRLF
            return new UTF8Encoding(true).GetBytes(string.Join("\r\n", outLines) + "\r\n");
        }

        public static string ValidateTagsDetail(string orig, string trans)
        {
            if (string.IsNullOrEmpty(orig) || string.IsNullOrEmpty(trans)) return "";
            var issues = new List<string>();
            var origBtns = Regex.Matches(orig, @"\[\[[^\]]+\]\]");
            var transBtns = Regex.Matches(trans, @"\[\[[^\]]+\]\]");
            if (origBtns.Count != transBtns.Count)
                issues.Add(string.Format("버튼 태그([[...]]) 개수 불일치 (원문={0}, 번역={1})", origBtns.Count, transBtns.Count));

            var origColor = Regex.Matches(orig, @"~[0-9A-Za-z]");
            var transColor = Regex.Matches(trans, @"~[0-9A-Za-z]");
            if (origColor.Count != transColor.Count)
                issues.Add(string.Format("색상 시작 태그(~0~9) 개수 불일치 (원문={0}, 번역={1})", origColor.Count, transColor.Count));

            int origTilde = Regex.Matches(orig, @"~~").Count;
            int transTilde = Regex.Matches(trans, @"~~").Count;
            if (origTilde != transTilde)
                issues.Add(string.Format("색상 닫기 태그(~~) 개수 불일치 (원문={0}, 번역={1})", origTilde, transTilde));

            var origFmt = Regex.Matches(orig, @"%[0-9]*[sdif]");
            var transFmt = Regex.Matches(trans, @"%[0-9]*[sdif]");
            if (origFmt.Count != transFmt.Count)
                issues.Add(string.Format("포맷(%s/%d) 개수 불일치 (원문={0}, 번역={1})", origFmt.Count, transFmt.Count));

            return string.Join(" / ", issues);
        }

        public static string EscapeTsv(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n");
        }

        public static string UnescapeTsv(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[i + 1];
                    if (n == 'n') { sb.Append('\n'); i++; continue; }
                    if (n == 't') { sb.Append('\t'); i++; continue; }
                    if (n == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        static List<List<string>> ParseCsv(string s)
        {
            var rows = new List<List<string>>(4000);
            var row = new List<string>(16);
            var sb = new StringBuilder();
            bool inQ = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (inQ)
                {
                    if (c == '"')
                    {
                        if (i + 1 < s.Length && s[i + 1] == '"') { sb.Append('"'); i++; }
                        else inQ = false;
                    }
                    else sb.Append(c);
                }
                else
                {
                    if (c == '"') inQ = true;
                    else if (c == ',') { row.Add(sb.ToString()); sb.Clear(); }
                    else if (c == '\r') { }
                    else if (c == '\n')
                    {
                        row.Add(sb.ToString()); sb.Clear();
                        if (row.Count > 1 || (row.Count == 1 && row[0].Length > 0)) rows.Add(row);
                        row = new List<string>(16);
                    }
                    else sb.Append(c);
                }
            }
            if (sb.Length > 0 || row.Count > 0) { row.Add(sb.ToString()); rows.Add(row); }
            return rows;
        }
    }
}
