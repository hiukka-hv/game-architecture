using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save
{
    internal sealed class UnityFileSaveStorage :
        ISaveStorage,
        ISaveInspection,
        IDisposable
    {
        private readonly string _directoryPath;
        private readonly SemaphoreSlim _gate;
        private readonly CancellationTokenSource _shutdownSource;

        private int _disposed;

        public Task<string[]> ListKeysAsync(CancellationToken cancellationToken = default)
        {
            return ExecuteLockedAsync(token => Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                if (!Directory.Exists(_directoryPath))
                {
                    return Array.Empty<string>();
                }
                SortedSet<string> keys = new SortedSet<string>(StringComparer.Ordinal);
                foreach (string file in Directory.GetFiles(_directoryPath, "*" + SaveConfig.FileExtension))
                {
                    token.ThrowIfCancellationRequested();
                    keys.Add(Path.GetFileNameWithoutExtension(file));
                }
                string backupSuffix = SaveConfig.FileExtension + SaveConfig.BackupExtension;
                foreach (string file in Directory.GetFiles(_directoryPath, "*" + backupSuffix))
                {
                    token.ThrowIfCancellationRequested();
                    string name = Path.GetFileName(file);
                    keys.Add(name.Substring(0, name.Length - backupSuffix.Length));
                }
                token.ThrowIfCancellationRequested();
                string[] result = new string[keys.Count];
                keys.CopyTo(result);
                return result;
            }, token), cancellationToken);
        }

        public UnityFileSaveStorage(
            string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new ArgumentException(
                    "Save directory cannot be null or whitespace.",
                    nameof(directoryPath));
            }

            _directoryPath =
                Path.GetFullPath(directoryPath);

            _gate = new SemaphoreSlim(1, 1);
            _shutdownSource = new CancellationTokenSource();
        }

        public async Task WriteAsync(
            string key,
            byte[] data,
            CancellationToken cancellationToken = default)
        {
            SaveKeyValidator.Validate(key);

            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (data.Length == 0)
            {
                throw new ArgumentException(
                    "Save data cannot be empty.",
                    nameof(data));
            }

            await ExecuteLockedAsync(
                operationToken => Task.Run(
                    () => WriteFile(
                        key,
                        data,
                        operationToken),
                    operationToken),
                cancellationToken);
        }

        public async Task<byte[]> ReadAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            SaveKeyValidator.Validate(key);

            return await ExecuteLockedAsync(
                operationToken => Task.Run(
                    () => ReadFile(
                        key,
                        false,
                        operationToken),
                    operationToken),
                cancellationToken);
        }

        public async Task<byte[]> TryReadAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            SaveKeyValidator.Validate(key);

            return await ExecuteLockedAsync(
                operationToken => Task.Run(
                    () => ReadFile(
                        key,
                        true,
                        operationToken),
                    operationToken),
                cancellationToken);
        }

        public async Task<bool> ExistsAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            SaveKeyValidator.Validate(key);

            return await ExecuteLockedAsync(
                operationToken => Task.Run(
                    () =>
                    {
                        operationToken.ThrowIfCancellationRequested();

                        string filePath =
                            GetFilePath(key);

                        RecoverInterruptedWrite(filePath);

                        return File.Exists(
                            filePath);
                    },
                    operationToken),
                cancellationToken);
        }

        public async Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            SaveKeyValidator.Validate(key);

            await ExecuteLockedAsync(
                operationToken => Task.Run(
                    () => DeleteFile(
                        key,
                        operationToken),
                    operationToken),
                cancellationToken);
        }

        public async Task DeleteAllAsync(
            CancellationToken cancellationToken = default)
        {
            await ExecuteLockedAsync(
                operationToken => Task.Run(
                    () => DeleteAllFiles(
                        operationToken),
                    operationToken),
                cancellationToken);
        }

        private async Task ExecuteLockedAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate.WaitAsync(operationToken);

                try
                {
                    ThrowIfDisposed();
                    await operation(operationToken);
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        private async Task<TResult> ExecuteLockedAsync<TResult>(
            Func<CancellationToken, Task<TResult>> operation,
            CancellationToken cancellationToken)
        {
            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate.WaitAsync(operationToken);

                try
                {
                    ThrowIfDisposed();
                    return await operation(operationToken);
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        private CancellationTokenSource CreateOperationSource(
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            return CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                _shutdownSource.Token);
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                throw new ObjectDisposedException(
                    nameof(UnityFileSaveStorage));
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            try
            {
                _shutdownSource.Cancel();
            }
            finally
            {
                _shutdownSource.Dispose();
            }
        }

        private void WriteFile(
            string key,
            byte[] data,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Directory.CreateDirectory(
                _directoryPath);

            string filePath =
                GetFilePath(key);

            string temporaryPath =
                filePath + SaveConfig.TemporaryExtension;

            string backupPath =
                filePath + SaveConfig.BackupExtension;

            RecoverInterruptedWrite(filePath);
            DeleteIfExists(temporaryPath);

            try
            {
                WriteDurably(
                    temporaryPath,
                    data);

                cancellationToken.ThrowIfCancellationRequested();

                ReplaceFile(
                    temporaryPath,
                    filePath,
                    backupPath);
            }
            finally
            {
                DeleteIfExists(temporaryPath);

                if (File.Exists(filePath))
                {
                    DeleteIfExists(backupPath);
                }
            }
        }

        private byte[] ReadFile(
            string key,
            bool returnNullWhenMissing,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string filePath =
                GetFilePath(key);

            RecoverInterruptedWrite(filePath);
            cancellationToken.ThrowIfCancellationRequested();

            if (!File.Exists(filePath))
            {
                if (returnNullWhenMissing)
                {
                    return null;
                }

                throw new FileNotFoundException(
                    $"Save '{key}' does not exist.",
                    filePath);
            }

            byte[] data =
                File.ReadAllBytes(filePath);

            cancellationToken.ThrowIfCancellationRequested();

            return data;
        }

        private void DeleteFile(
            string key,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string filePath =
                GetFilePath(key);

            DeleteIfExists(filePath);
            DeleteIfExists(filePath + SaveConfig.TemporaryExtension);
            DeleteIfExists(filePath + SaveConfig.BackupExtension);
        }

        private void DeleteAllFiles(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!Directory.Exists(_directoryPath))
            {
                return;
            }

            string[] files =
                Directory.GetFiles(_directoryPath);

            foreach (string filePath in files)
            {
                if (IsSaveFile(filePath))
                {
                    File.Delete(filePath);
                }
            }
        }

        private string GetFilePath(
            string key)
        {
            return Path.Combine(
                _directoryPath,
                key + SaveConfig.FileExtension);
        }

        // The rename must not become durable before the content it points to;
        // otherwise a power loss can leave an empty save with no backup.
        private static void WriteDurably(
            string path,
            byte[] data)
        {
            using (FileStream stream = new FileStream(
                       path,
                       FileMode.Create,
                       FileAccess.Write,
                       FileShare.None))
            {
                stream.Write(
                    data,
                    0,
                    data.Length);
                stream.Flush(true);
            }
        }

        private static void ReplaceFile(
            string temporaryPath,
            string destinationPath,
            string backupPath)
        {
            if (!File.Exists(destinationPath))
            {
                File.Move(
                    temporaryPath,
                    destinationPath);

                return;
            }

            try
            {
                File.Replace(
                    temporaryPath,
                    destinationPath,
                    backupPath);
            }
            catch (PlatformNotSupportedException)
            {
                ReplaceFileFallback(
                    temporaryPath,
                    destinationPath,
                    backupPath);
            }
        }

        private static void ReplaceFileFallback(
            string temporaryPath,
            string destinationPath,
            string backupPath)
        {
            DeleteIfExists(backupPath);

            File.Move(
                destinationPath,
                backupPath);

            try
            {
                File.Move(
                    temporaryPath,
                    destinationPath);

                DeleteIfExists(backupPath);
            }
            catch
            {
                DeleteIfExists(destinationPath);

                if (File.Exists(backupPath))
                {
                    File.Move(
                        backupPath,
                        destinationPath);
                }

                throw;
            }
        }

        private static bool IsSaveFile(
            string filePath)
        {
            return filePath.EndsWith(
                       SaveConfig.FileExtension,
                       StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(
                       SaveConfig.FileExtension + SaveConfig.TemporaryExtension,
                       StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(
                       SaveConfig.FileExtension + SaveConfig.BackupExtension,
                       StringComparison.OrdinalIgnoreCase);
        }

        private static void RecoverInterruptedWrite(
            string destinationPath)
        {
            string temporaryPath =
                destinationPath + SaveConfig.TemporaryExtension;

            string backupPath =
                destinationPath + SaveConfig.BackupExtension;

            if (File.Exists(destinationPath))
            {
                DeleteIfExists(temporaryPath);
                DeleteIfExists(backupPath);
                return;
            }

            if (File.Exists(backupPath))
            {
                DeleteIfExists(temporaryPath);
                File.Move(backupPath, destinationPath);
                return;
            }

            DeleteIfExists(temporaryPath);
        }

        private static void DeleteIfExists(
            string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }

    }
}
