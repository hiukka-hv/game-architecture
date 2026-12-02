using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace UnityArchitect.Editor.PackageManagement.Tests
{
    internal sealed class PackageFileFixture : IDisposable
    {
        private const int TarBlockSize = 512;
        public string Root { get; }

        public PackageFileFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), "UnityArchitectPackageTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string FilePath(string relativePath)
        {
            string path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            return path;
        }

        public string WriteText(string relativePath, string content)
        {
            string path = FilePath(relativePath);
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return path;
        }

        public string Archive(
            string relativePath,
            string manifest,
            bool includePrecedingEntry = false,
            string entryName = "package/package.json")
        {
            string path = FilePath(relativePath);
            using (var file = File.Create(path))
            using (var gzip = new GZipStream(file, CompressionMode.Compress))
            {
                if (includePrecedingEntry)
                {
                    WriteTarEntry(gzip, "package/README.md", Encoding.UTF8.GetBytes("fixture"));
                }

                WriteTarEntry(gzip, entryName, Encoding.UTF8.GetBytes(manifest));
                gzip.Write(new byte[TarBlockSize * 2], 0, TarBlockSize * 2);
            }

            return path;
        }

        public string TruncatedTar(string relativePath)
        {
            string path = FilePath(relativePath);
            using (var file = File.Create(path))
            using (var gzip = new GZipStream(file, CompressionMode.Compress))
            {
                gzip.Write(new byte[17], 0, 17);
            }

            return path;
        }

        private static void WriteTarEntry(Stream stream, string name, byte[] data)
        {
            var header = new byte[TarBlockSize];
            WriteAscii(header, 0, name);
            WriteAscii(header, 100, "0000644");
            WriteAscii(header, 108, "0000000");
            WriteAscii(header, 116, "0000000");
            WriteAscii(header, 124, Convert.ToString(data.Length, 8).PadLeft(11, '0'));
            WriteAscii(header, 136, "00000000000");
            WriteAscii(header, 148, "        ");
            header[156] = (byte)'0';
            WriteAscii(header, 257, "ustar");
            WriteAscii(header, 263, "00");
            int checksum = 0;
            foreach (byte value in header)
            {
                checksum += value;
            }

            WriteAscii(header, 148, Convert.ToString(checksum, 8).PadLeft(6, '0') + "\0 ");
            stream.Write(header, 0, header.Length);
            stream.Write(data, 0, data.Length);
            int padding = (TarBlockSize - data.Length % TarBlockSize) % TarBlockSize;
            if (padding > 0)
            {
                stream.Write(new byte[padding], 0, padding);
            }
        }

        private static void WriteAscii(byte[] buffer, int offset, string value)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(value);
            Array.Copy(bytes, 0, buffer, offset, bytes.Length);
        }

        public void Dispose()
        {
            Directory.Delete(Root, true);
        }
    }
}
