using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save
{
    internal sealed class UnityFileSaveStorage :
        ISaveStorage,
        IDisposable
    {
        private const string FileExtension = ".save";
        private const string TemporaryExtension = ".tmp";
        private const string BackupExtension = ".backup";

        private readonly string _directoryPath;
        private readonly SemaphoreSlim _gate;
        private readonly CancellationTokenSource _shutdownSource;

        private volatile bool _disposed;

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
            ValidateKey(key);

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
            ValidateKey(key);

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
            ValidateKey(key);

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
            ValidateKey(key);

            return await ExecuteLockedAsync(
                operationToken => Task.Run(
                    () =>
                    {
                        operationToken.ThrowIfCancellationRequested();

                        return File.Exists(
                            GetFilePath(key));
                    },
                    operationToken),
                cancellationToken);
        }

        public async Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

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
                DeleteIfExists(backupPath);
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
                cancellationToken.ThrowIfCancellationRequested();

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
                key + FileExtension);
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
                       FileExtension,
                       StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(
                       FileExtension + TemporaryExtension,
                       StringComparison.OrdinalIgnoreCase) ||
                   filePath.EndsWith(
                       FileExtension + BackupExtension,
                       StringComparison.OrdinalIgnoreCase);
        }

        private static void DeleteIfExists(
            string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }

        private static void ValidateKey(
            string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Save key cannot be null or whitespace.",
                    nameof(key));
            }

            foreach (char character in key)
            {
                bool isValid =
                    char.IsLetterOrDigit(character) ||
                    character == '-' ||
                    character == '_';

                if (!isValid)
                {
                    throw new ArgumentException(
                        "Save key may only contain letters, numbers, " +
                        "hyphens and underscores.",
                        nameof(key));
                }
            }
        }
    }
}
