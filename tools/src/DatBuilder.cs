using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

namespace LmshPatcher
{
    public class DatFileEntry
    {
        public string InternalPath; // e.g. "gui\\font\\font_nxg.ft2"
        public byte[] Data;
        public uint Hash;
        public ulong Offset;
    }

    public static class DatBuilder
    {
        class TreeNode
        {
            public short Next; // >0: last child node index (for folders), <=0: -fileId (for files)
            public short Prev; // previous sibling node index (0 if first child)
            public int NameOff;
            public string Name;
            public Dictionary<string, int> Children = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        public static uint HashTT(string path)
        {
            string norm = path.Replace('/', '\\').TrimStart('\\').ToUpperInvariant();
            uint h = 0x811C9DC5u;
            for (int i = 0; i < norm.Length; i++)
            {
                h ^= (byte)norm[i];
                h *= 0x00199933u; // TT Games Version -5 FNV-1a prime (verified 2528/2528 against GAME2.DAT)
            }
            return h;
        }

        public static void Build(string outputDatPath, List<DatFileEntry> inputFiles)
        {
            if (inputFiles == null || inputFiles.Count == 0)
                throw new ArgumentException("At least one file is required to build a .DAT archive.");

            var files = new List<DatFileEntry>(inputFiles.Count);
            foreach (var f in inputFiles)
            {
                string norm = f.InternalPath.Replace('/', '\\').TrimStart('\\').ToLowerInvariant();
                files.Add(new DatFileEntry
                {
                    InternalPath = norm,
                    Data = f.Data,
                    Hash = HashTT(norm)
                });
            }

            // TT Games Version -5 requires file table & CRC table sorted strictly ascending by HashTT!
            files.Sort((a, b) => a.Hash.CompareTo(b.Hash));
            for (int i = 1; i < files.Count; i++)
            {
                if (files[i].Hash == files[i - 1].Hash)
                    throw new InvalidOperationException("Duplicate path/hash in archive: " + files[i].InternalPath);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputDatPath)));
            using (var fs = new FileStream(outputDatPath, FileMode.Create, FileAccess.ReadWrite))
            using (var bw = new BinaryWriter(fs))
            {
                // 1. Write 0x200-byte PakDat v1.01 header (placeholder tocOffset / tocSize at 0x00..0x07)
                byte[] header = new byte[0x200];
                byte[] sig = Encoding.ASCII.GetBytes("BEGIN_APP_ID_STRINGPakDat v1.01END_APP_ID_STRING");
                Buffer.BlockCopy(sig, 0, header, 8, sig.Length);
                bw.Write(header);

                // 2. Write uncompressed file payloads aligned to 0x200 bytes
                for (int i = 0; i < files.Count; i++)
                {
                    long pos = fs.Position;
                    long aligned = (pos + 0x1FFL) & ~0x1FFL;
                    if (aligned > pos) bw.Write(new byte[aligned - pos]);
                    files[i].Offset = (ulong)fs.Position;
                    bw.Write(files[i].Data);
                }

                // Align TOC start to 0x10
                long tocStart = (fs.Position + 0xFL) & ~0xFL;
                if (tocStart > fs.Position) bw.Write(new byte[tocStart - fs.Position]);

                // 3. Build Version -5 TOC in memory
                byte[] toc = BuildTocV5(files);
                bw.Write(toc);

                // 4. Patch header [0x00] tocOffset, [0x04] tocSize
                fs.Seek(0, SeekOrigin.Begin);
                bw.Write((uint)tocStart);
                bw.Write((uint)toc.Length);
            }

            // 5. Self-verify generated .DAT!
            VerifyDatV5(outputDatPath, files.Count);
            Console.WriteLine(string.Format("[DatBuilder] Built & verified {0} ({1} files, {2:N0} bytes)",
                outputDatPath, files.Count, new FileInfo(outputDatPath).Length));
        }

        static byte[] BuildTocV5(List<DatFileEntry> files)
        {
            var strPool = new MemoryStream();
            strPool.WriteByte(0); // Offset 0 = "" (root node name)

            Func<string, int> addString = (s) => {
                int off = (int)strPool.Position;
                byte[] bytes = Encoding.ASCII.GetBytes(s);
                strPool.Write(bytes, 0, bytes.Length);
                strPool.WriteByte(0);
                return off;
            };

            var nodes = new List<TreeNode>();
            nodes.Add(new TreeNode { Next = 0, Prev = 0, NameOff = 0, Name = "" }); // node 0 = root

            // Insert each file in fileId = 0..N-1 order, creating folder nodes on demand
            for (int fid = 0; fid < files.Count; fid++)
            {
                string[] parts = files[fid].InternalPath.Split('\\');
                int curDir = 0;
                for (int d = 0; d < parts.Length - 1; d++)
                {
                    string dirName = parts[d];
                    int childIdx;
                    if (!nodes[curDir].Children.TryGetValue(dirName, out childIdx))
                    {
                        childIdx = nodes.Count;
                        var dirNode = new TreeNode
                        {
                            Next = 0,
                            Prev = nodes[curDir].Next, // previous sibling in curDir
                            NameOff = addString(dirName),
                            Name = dirName
                        };
                        nodes.Add(dirNode);
                        nodes[curDir].Next = (short)childIdx; // curDir's new last child
                        nodes[curDir].Children[dirName] = childIdx;
                    }
                    curDir = childIdx;
                }

                string fileName = parts[parts.Length - 1];
                int leafIdx = nodes.Count;
                var leafNode = new TreeNode
                {
                    Next = (short)(-fid),
                    Prev = nodes[curDir].Next,
                    NameOff = addString(fileName),
                    Name = fileName
                };
                nodes.Add(leafNode);
                nodes[curDir].Next = (short)leafIdx;
                nodes[curDir].Children[fileName] = leafIdx;
            }

            byte[] strPoolBytes = strPool.ToArray();

            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(-5);               // Version = -5
                bw.Write(files.Count);      // FileCount

                // File entries (16B each)
                for (int i = 0; i < files.Count; i++)
                {
                    uint offHi = (uint)(files[i].Offset >> 8);
                    byte offLo = (byte)(files[i].Offset & 0xFF);
                    uint sz = (uint)files[i].Data.Length;
                    bw.Write(offHi);
                    bw.Write(sz);           // zsize
                    bw.Write(sz);           // size
                    bw.Write((byte)0);      // packed = 0 (uncompressed)
                    bw.Write((ushort)0);    // dummy
                    bw.Write(offLo);        // offset low byte
                }

                // Tree nodes (12B each)
                bw.Write(nodes.Count);
                for (int i = 0; i < nodes.Count; i++)
                {
                    bw.Write(nodes[i].Next);
                    bw.Write(nodes[i].Prev);
                    bw.Write(nodes[i].NameOff);
                    bw.Write(0); // extra = 0
                }

                // String pool
                bw.Write(strPoolBytes.Length);
                bw.Write(strPoolBytes);

                // Sorted CRC table (FNV-1a 0x00199933)
                for (int i = 0; i < files.Count; i++)
                    bw.Write(files[i].Hash);

                // 8 trailing zero bytes (matches GAME2.DAT exact trailer)
                bw.Write(0u);
                bw.Write(0u);

                return ms.ToArray();
            }
        }

        public static void VerifyDatV5(string datPath, int expectedFiles)
        {
            using (var fs = File.OpenRead(datPath))
            using (var br = new BinaryReader(fs))
            {
                uint tocOff = br.ReadUInt32();
                uint tocSize = br.ReadUInt32();
                fs.Seek(tocOff, SeekOrigin.Begin);
                byte[] toc = br.ReadBytes((int)tocSize);

                int ver = BitConverter.ToInt32(toc, 0);
                int fileCount = BitConverter.ToInt32(toc, 4);
                if (ver != -5 || fileCount != expectedFiles)
                    throw new Exception("DAT verify failed: bad version or file count.");

                int p = 8 + fileCount * 16;
                int nodeCount = BitConverter.ToInt32(toc, p);
                int nodeOff = p + 4;
                int strPoolLen = BitConverter.ToInt32(toc, nodeOff + nodeCount * 12);
                int strPoolOff = nodeOff + nodeCount * 12 + 4;
                int crcOff = strPoolOff + strPoolLen;

                short[] next = new short[nodeCount];
                short[] prev = new short[nodeCount];
                string[] name = new string[nodeCount];
                for (int i = 0; i < nodeCount; i++)
                {
                    int o = nodeOff + i * 12;
                    next[i] = BitConverter.ToInt16(toc, o);
                    prev[i] = BitConverter.ToInt16(toc, o + 2);
                    int no = BitConverter.ToInt32(toc, o + 4);
                    int end = strPoolOff + no;
                    while (end < toc.Length && toc[end] != 0) end++;
                    name[i] = Encoding.ASCII.GetString(toc, strPoolOff + no, end - (strPoolOff + no));
                }

                int visited = 0;
                Action<int, string> walk = null;
                walk = (dirNode, prefix) => {
                    int child = next[dirNode];
                    while (child > 0)
                    {
                        string full = string.IsNullOrEmpty(prefix) ? name[child] : (prefix + "\\" + name[child]);
                        if (next[child] <= 0)
                        {
                            visited++;
                            int fid = -next[child];
                            uint h = HashTT(full);
                            uint exp = BitConverter.ToUInt32(toc, crcOff + fid * 4);
                            if (h != exp)
                                throw new Exception("CRC mismatch for " + full);
                        }
                        else
                        {
                            walk(child, full);
                        }
                        child = prev[child];
                    }
                };
                walk(0, "");
                if (visited != fileCount)
                    throw new Exception(string.Format("Tree walk visited {0}/{1} files!", visited, fileCount));
            }
        }
    }
}
