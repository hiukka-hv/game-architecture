using System;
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
        private const string TemporaryExtension = ".tmp";
        private const string BackupExtension = ".backup";

        private readonly string _directoryPath;
        private readonly SemaphoreSlim _gate;
        private readonly CancellationTokenSource _shutdownSource;

        private volatile bool _disposed;

        public Task<string[]> ListKeysAsync(CancellationToken cancellationToken = default)
        {
            return ExecuteLockedAsync(token => Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                if (!Directory.Exists(_directoryPath))
                {
                    return Array.Empty<string>();
                }
                string[] files = Directory.GetFiles(_directoryPath, "*" + SaveConfig.FileExtension);
                for (int index = 0; index < files.Length; index++)
                {
                    files[index] = Path.GetFileNameWithoutExtension(files[index]);
                }
                Array.Sort(files, StringComparer.Ordinal);
                return files;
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
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityFileSaveStorage));
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _shutdownSource.Cancel();
            _shutdownSource.Dispose();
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
                filePath + TemporaryExtension;

            string backupPath =
                filePath + BackupExtension;

            RecoverInterruptedWrite(filePath);
            DeleteIfExists(temporaryPath);

            try
            {
                File.WriteAllBytes(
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
            DeleteIfExists(filePath + TemporaryExtension);
            DeleteIfExists(filePath + BackupExtension);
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
                       SaveConfig.FileExtension + TemporaryExtension,
                       StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(
                       SaveConfig.FileExtension + BackupExtension,
                       StringComparison.OrdinalIgnoreCase);
        }

        private static void RecoverInterruptedWrite(
            string destinationPath)
        {
            string temporaryPath =
                destinationPath + TemporaryExtension;

            string backupPath =
                destinationPath + BackupExtension;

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
