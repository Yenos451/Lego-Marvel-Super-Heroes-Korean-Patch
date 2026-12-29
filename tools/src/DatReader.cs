using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LmshPatcher
{
    public static class DatReader
    {
        public static bool TryExtractFile(string datPath, string internalPath, out byte[] data)
        {
            data = null;
            if (!File.Exists(datPath)) return false;

            uint targetHash = DatBuilder.HashTT(internalPath);

            using (var fs = File.OpenRead(datPath))
            using (var br = new BinaryReader(fs))
            {
                if (fs.Length < 32) return false;

                uint rawTocOff = br.ReadUInt32();
                uint tocSize = br.ReadUInt32();
                long tocOff = (rawTocOff >= 0x80000000u)
                    ? ((long)(0x100000000UL - rawTocOff) * 256L)
                    : (long)rawTocOff;
                if (tocOff < 0 || tocOff + tocSize > fs.Length)
                    tocOff = fs.Length - tocSize;
                if (tocOff < 0 || tocOff + 8 > fs.Length) return false;

                fs.Position = tocOff;
                int ver = br.ReadInt32();
                if (ver != -5) return false;
                int fileCount = br.ReadInt32();
                if (fileCount <= 0) return false;

                long entriesPos = fs.Position;
                fs.Position = entriesPos + (long)fileCount * 16L;
                int nodeCount = br.ReadInt32();
                fs.Position += (long)nodeCount * 12L;
                int poolSize = br.ReadInt32();
                fs.Position += poolSize;

                uint[] crcs = new uint[fileCount];
                for (int i = 0; i < fileCount; i++)
                    crcs[i] = br.ReadUInt32();

                int idx = Array.BinarySearch(crcs, targetHash);
                if (idx < 0) return false;

                fs.Position = entriesPos + (long)idx * 16L;
                uint offHi = br.ReadUInt32();
                uint zsize = br.ReadUInt32();
                uint size = br.ReadUInt32();
                byte packed = br.ReadByte();
                br.ReadUInt16(); // dummy
                byte offLo = br.ReadByte();

                if (packed != 0 || zsize != size)
                    throw new NotSupportedException("Compressed DAT entry not supported: " + internalPath + " (packed=" + packed + ")");

                long fileOff = ((long)offHi << 8) | offLo;
                if (fileOff < 0 || fileOff + size > fs.Length)
                    throw new InvalidDataException("Invalid DAT entry offset for " + internalPath);

                fs.Position = fileOff;
                data = br.ReadBytes((int)size);
                return data.Length == (int)size;
            }
        }

        public static byte[] ExtractFromGameDir(string gameDir, string internalPath, out string sourceDatName)
        {
            sourceDatName = null;
            string[] priorityDats = { "GAME.DAT", "GAME2.DAT" };
            foreach (string name in priorityDats)
            {
                string p = Path.Combine(gameDir, name);
                byte[] data;
                if (TryExtractFile(p, internalPath, out data))
                {
                    sourceDatName = name;
                    return data;
                }
            }

            foreach (string p in Directory.GetFiles(gameDir, "GAME*.DAT"))
            {
                string name = Path.GetFileName(p);
                if (name.Equals("GAME.DAT", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("GAME2.DAT", StringComparison.OrdinalIgnoreCase))
                    continue;
                byte[] data;
                if (TryExtractFile(p, internalPath, out data))
                {
                    sourceDatName = name;
                    return data;
                }
            }

            return null;
        }
    }

    public static class SteamLocator
    {
        public static bool IsValidGameDirectory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return false;
            return File.Exists(Path.Combine(dir, "LEGOMARVEL.exe")) &&
                   File.Exists(Path.Combine(dir, "GAME.DAT"));
        }

        public static string FindGameDirectory()
        {
            var candidates = new List<string>();
            var steamRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            TryAddSteamRegRoot(steamRoots, Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
            TryAddSteamRegRoot(steamRoots, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            TryAddSteamRegRoot(steamRoots, Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");

            foreach (string root in steamRoots)
            {
                candidates.Add(Path.Combine(root, @"steamapps\common\LEGO Marvel Super Heroes"));
                string vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        string text = File.ReadAllText(vdf, Encoding.UTF8);
                        foreach (Match m in Regex.Matches(text, @"""path""\s+""([^""]+)"""))
                        {
                            string libPath = m.Groups[1].Value.Replace(@"\\", @"\");
                            candidates.Add(Path.Combine(libPath, @"steamapps\common\LEGO Marvel Super Heroes"));
                        }
                    }
                    catch { }
                }
            }

            foreach (DriveInfo drv in DriveInfo.GetDrives())
            {
                if (!drv.IsReady) continue;
                string r = drv.RootDirectory.FullName;
                candidates.Add(Path.Combine(r, @"SteamLibrary\steamapps\common\LEGO Marvel Super Heroes"));
                candidates.Add(Path.Combine(r, @"Program Files (x86)\Steam\steamapps\common\LEGO Marvel Super Heroes"));
                candidates.Add(Path.Combine(r, @"Steam\steamapps\common\LEGO Marvel Super Heroes"));
                candidates.Add(Path.Combine(r, @"Games\Steam\steamapps\common\LEGO Marvel Super Heroes"));
            }

            foreach (string c in candidates)
            {
                if (IsValidGameDirectory(c)) return c;
            }
            return "";
        }

        static void TryAddSteamRegRoot(HashSet<string> set, RegistryKey root, string subKey, string valueName)
        {
            try
            {
                using (var k = root.OpenSubKey(subKey))
                {
                    if (k == null) return;
                    string v = k.GetValue(valueName) as string;
                    if (!string.IsNullOrWhiteSpace(v))
                        set.Add(v.Replace('/', '\\'));
                }
            }
            catch { }
        }

        public static string FindDataDirectory()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] probes = {
                Path.Combine(baseDir, "data"),
                Path.GetFullPath(Path.Combine(baseDir, @"..\data")),
                Path.GetFullPath(Path.Combine(baseDir, @"..\..\data")),
                Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\data")),
                Path.Combine(Environment.CurrentDirectory, "data")
            };
            foreach (string p in probes)
            {
                if (Directory.Exists(Path.Combine(p, "translations")))
                    return p;
            }
            return "";
        }

        public static string FindProxyDllPath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string cfgFolder =
#if DEBUG
                "debug";
#else
                "release";
#endif
            string[] probes = {
                Path.Combine(baseDir, "XAPOFX1_5.dll"),
                Path.GetFullPath(Path.Combine(baseDir, @"..\..\build\" + cfgFolder + @"\XAPOFX1_5.dll")),
                Path.GetFullPath(Path.Combine(baseDir, @"..\build\" + cfgFolder + @"\XAPOFX1_5.dll")),
                Path.Combine(Environment.CurrentDirectory, @"build\" + cfgFolder + @"\XAPOFX1_5.dll")
            };
            foreach (string p in probes)
            {
                if (File.Exists(p)) return p;
            }
            return "";
        }
    }
}
