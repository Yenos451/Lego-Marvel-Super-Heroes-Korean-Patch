using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Collections.Generic;

namespace LmshPatcher
{
    public static class EmbeddedAssets
    {
        public const string ResProxyDll = "LMSH.XAPOFX1_5.dll";
        public const string ResFontTtf = "LMSH.NotoSansKR-Black.ttf";
        public const string ResFontLicense = "LMSH.OFL-NotoSansKR.txt";
        public const string ResTranslationLicense = "LMSH.CC-BY-NC-SA-4.0.txt";
        public const string ResAppLicense = "LMSH.LICENSE.txt";
        public const string ResCredits = "LMSH.credits_titles.tsv";
        public const string ResGlossary = "LMSH.glossary.md";
        public const string ResTsvPrefix = "LMSH.tsv.";

        public static bool HasEmbeddedProxyDll()
        {
            var asm = Assembly.GetExecutingAssembly();
            return asm.GetManifestResourceInfo(ResProxyDll) != null;
        }

        public static byte[] GetEmbeddedProxyDll()
        {
            return ReadResourceBytes(ResProxyDll);
        }

        public static bool HasEmbeddedFont()
        {
            var asm = Assembly.GetExecutingAssembly();
            return asm.GetManifestResourceInfo(ResFontTtf) != null;
        }

        public static byte[] GetEmbeddedFontBytes()
        {
            return ReadResourceBytes(ResFontTtf);
        }

        public static string EnsureEmbeddedFontOnDisk(string cacheDir)
        {
            byte[] fontBytes = GetEmbeddedFontBytes();
            if (fontBytes == null || fontBytes.Length == 0) return null;

            string fontDir = Path.Combine(cacheDir, "font");
            Directory.CreateDirectory(fontDir);
            string fontPath = Path.Combine(fontDir, "NotoSansKR-Black.ttf");

            bool needWrite = !File.Exists(fontPath);
            if (!needWrite)
            {
                try { needWrite = new FileInfo(fontPath).Length != fontBytes.Length; }
                catch { needWrite = true; }
            }
            if (needWrite)
                File.WriteAllBytes(fontPath, fontBytes);

            string oflText = GetEmbeddedFontLicense();
            if (!string.IsNullOrEmpty(oflText))
            {
                string oflPath = Path.Combine(fontDir, "OFL-NotoSansKR.txt");
                if (!File.Exists(oflPath))
                    File.WriteAllText(oflPath, oflText, new UTF8Encoding(false));
            }
            return fontPath;
        }

        public static string GetEmbeddedFontLicense()
        {
            return ReadResourceText(ResFontLicense);
        }

        public static string GetEmbeddedTranslationLicense()
        {
            return ReadResourceText(ResTranslationLicense);
        }

        public static string GetEmbeddedAppLicense()
        {
            return ReadResourceText(ResAppLicense);
        }

        static byte[] ReadResourceBytes(string resourceName)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream(resourceName))
            {
                if (s == null) return null;
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        public static string[] ListEmbeddedTsvNames()
        {
            var asm = Assembly.GetExecutingAssembly();
            var list = new List<string>();
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (name.StartsWith(ResTsvPrefix, StringComparison.OrdinalIgnoreCase))
                    list.Add(name.Substring(ResTsvPrefix.Length));
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list.ToArray();
        }

        public static bool HasEmbeddedTranslations()
        {
            return ListEmbeddedTsvNames().Length > 0;
        }

        public static string ReadResourceText(string resourceName)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream(resourceName))
            {
                if (s == null) return null;
                using (var sr = new StreamReader(s, Encoding.UTF8))
                    return sr.ReadToEnd();
            }
        }

        public static Dictionary<string, string> LoadEmbeddedTranslations(Action<string> log = null)
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string fname in ListEmbeddedTsvNames())
            {
                string text = ReadResourceText(ResTsvPrefix + fname);
                if (string.IsNullOrEmpty(text)) continue;
                int before = dict.Count;
                ParseTsvTextInto(text, dict);
                if (log != null)
                    log(string.Format("[Embedded] {0,-26} : +{1}개 번역 항목", fname, dict.Count - before));
            }
            return dict;
        }

        public static Dictionary<string, string> LoadEmbeddedCredits()
        {
            string text = ReadResourceText(ResCredits);
            if (string.IsNullOrEmpty(text)) return null;
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            ParseTsvTextInto(text, dict);
            return dict;
        }

        public static string GetEmbeddedGlossary()
        {
            return ReadResourceText(ResGlossary);
        }

        public static void ExtractEmbeddedDataTo(string targetDataDir)
        {
            string tsvDir = Path.Combine(targetDataDir, "translations");
            Directory.CreateDirectory(tsvDir);

            foreach (string fname in ListEmbeddedTsvNames())
            {
                string dst = Path.Combine(tsvDir, fname);
                if (!File.Exists(dst))
                {
                    string text = ReadResourceText(ResTsvPrefix + fname);
                    if (text != null) File.WriteAllText(dst, text, new UTF8Encoding(false));
                }
            }
            string crDst = Path.Combine(targetDataDir, "credits_titles.tsv");
            if (!File.Exists(crDst))
            {
                string text = ReadResourceText(ResCredits);
                if (text != null) File.WriteAllText(crDst, text, new UTF8Encoding(false));
            }
            string glDst = Path.Combine(targetDataDir, "glossary.md");
            if (!File.Exists(glDst))
            {
                string text = ReadResourceText(ResGlossary);
                if (text != null) File.WriteAllText(glDst, text, new UTF8Encoding(false));
            }
        }

        static void ParseTsvTextInto(string text, Dictionary<string, string> dict)
        {
            string[] lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            foreach (string rawLine in lines)
            {
                if (string.IsNullOrWhiteSpace(rawLine) || rawLine.StartsWith("#")) continue;
                string[] parts = rawLine.Split('\t');
                if (parts.Length == 2)
                {
                    string k = parts[0].Trim();
                    string v = TextPatcher.UnescapeTsv(parts[1]);
                    if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(v))
                        dict[k] = v;
                }
                else if (parts.Length >= 4)
                {
                    string k = parts[0].Trim();
                    string v = TextPatcher.UnescapeTsv(parts[3]);
                    if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(v))
                        dict[k] = v;
                }
            }
        }
    }
}
