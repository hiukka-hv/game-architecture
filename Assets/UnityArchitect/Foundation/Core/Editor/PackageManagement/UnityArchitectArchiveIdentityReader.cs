using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    internal static class UnityArchitectArchiveIdentityReader
    {
        private const int TarBlockSize = 512;
        private const int MaximumManifestBytes = 1024 * 1024;

        internal static bool TryReadPackageIdentity(string archivePath, out string packageName, out string packageVersion, out string error)
        {
            packageName = string.Empty;
            packageVersion = string.Empty;

            try
            {
                using (var file = File.OpenRead(archivePath))
                using (var gzip = new GZipStream(file, CompressionMode.Decompress))
                {
                    var header = new byte[TarBlockSize];
                    while (TryReadBlock(gzip, header))
                    {
                        if (IsEmptyBlock(header))
                        {
                            break;
                        }

                        string entryName = ReadTarText(header, 0, 100);
                        string prefix = ReadTarText(header, 345, 155);
                        if (!string.IsNullOrEmpty(prefix))
                        {
                            entryName = prefix + "/" + entryName;
                        }

                        long size = ReadTarSize(header, 124, 12);
                        if (string.Equals(entryName.Replace('\\', '/'), "package/package.json", StringComparison.Ordinal))
                        {
                            if (size <= 0 || size > MaximumManifestBytes)
                            {
                                throw new InvalidDataException("package/package.json has an invalid " + "size.");
                            }

                            var manifestBytes = new byte[(int)size];
                            ReadExactly(gzip, manifestBytes, 0, (int)size);
                            SkipExactly(gzip, PaddingFor(size));
                            string json = Encoding.UTF8.GetString(manifestBytes);
                            PackageManifest manifest = JsonUtility.FromJson<PackageManifest>(json);
                            if (manifest == null || string.IsNullOrWhiteSpace(manifest.name) || string.IsNullOrWhiteSpace(manifest.version))
                            {
                                throw new InvalidDataException("package/package.json does not declare " + "name and version.");
                            }

                            packageName = manifest.name.Trim();
                            packageVersion = manifest.version.Trim();
                            error = string.Empty;
                            return true;
                        }

                        SkipExactly(gzip, size + PaddingFor(size));
                    }
                }

                error = "package/package.json was not found.";
                return false;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static bool TryReadBlock(Stream stream, byte[] buffer)
        {
            int read = 0;
            while (read < buffer.Length)
            {
                int count = stream.Read(buffer, read, buffer.Length - read);
                if (count == 0)
                {
                    if (read == 0)
                    {
                        return false;
                    }

                    throw new EndOfStreamException("The tar header is incomplete.");
                }

                read += count;
            }

            return true;
        }

        private static void ReadExactly(Stream stream, byte[] buffer, int offset, int count)
        {
            int read = 0;
            while (read < count)
            {
                int current = stream.Read(buffer, offset + read, count - read);
                if (current == 0)
                {
                    throw new EndOfStreamException("The tar entry is incomplete.");
                }

                read += current;
            }
        }

        private static void SkipExactly(Stream stream, long count)
        {
            var buffer = new byte[8192];
            long remaining = count;
            while (remaining > 0)
            {
                int requested = (int)Math.Min(buffer.Length, remaining);
                int read = stream.Read(buffer, 0, requested);
                if (read == 0)
                {
                    throw new EndOfStreamException("The tar entry is incomplete.");
                }

                remaining -= read;
            }
        }

        private static bool IsEmptyBlock(byte[] buffer)
        {
            for (int index = 0; index < buffer.Length; index++)
            {
                if (buffer[index] != 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static string ReadTarText(byte[] buffer, int offset, int count)
        {
            int length = 0;
            while (length < count && buffer[offset + length] != 0)
            {
                length++;
            }

            return Encoding.UTF8.GetString(buffer, offset, length).Trim();
        }

        private static long ReadTarSize(byte[] buffer, int offset, int count)
        {
            long value = 0;
            bool foundDigit = false;
            for (int index = 0; index < count; index++)
            {
                byte current = buffer[offset + index];
                if (current == 0 || current == (byte)' ')
                {
                    continue;
                }

                if (current < (byte)'0' || current > (byte)'7')
                {
                    throw new InvalidDataException("The tar entry size is invalid.");
                }

                foundDigit = true;
                checked
                {
                    value = value * 8 + current - (byte)'0';
                }
            }

            return foundDigit ? value : 0;
        }

        private static long PaddingFor(long size)
        {
            long remainder = size % TarBlockSize;
            return remainder == 0 ? 0 : TarBlockSize - remainder;
        }

        [Serializable]
        private sealed class PackageManifest
        {
            public string name = string.Empty;
            public string version = string.Empty;
        }
    }
}
