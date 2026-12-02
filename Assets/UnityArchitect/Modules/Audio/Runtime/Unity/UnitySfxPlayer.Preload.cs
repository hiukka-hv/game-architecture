using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed partial class UnitySfxPlayer
    {
        public async Task PreloadAsync(string key, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateKey(key);

            bool alreadyResident = await _dispatcher.InvokeAsync(
                () =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                    return _resident.ContainsKey(key);
                },
                cancellationToken);
            if (alreadyResident)
            {
                return;
            }

            IResourceHandle<AudioClip> handle = await _resources.LoadAsync<AudioClip>(key, cancellationToken);
            bool kept = false;
            Exception operationFailure = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _dispatcher.InvokeAsync(
                    () => { kept = CommitResident(key, handle, cancellationToken); },
                    cancellationToken);
            }
            catch (Exception exception)
            {
                operationFailure = exception;
                throw;
            }
            finally
            {
                if (!kept)
                {
                    await ReleaseUncommittedAsync(handle, operationFailure);
                }
            }
        }

        /// <summary>Adds the clip to the resident bank on the dispatcher thread; true when the bank took ownership.</summary>
        private bool CommitResident(string key, IResourceHandle<AudioClip> handle, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            if (_resident.ContainsKey(key))
            {
                return false;
            }

            if (handle.Value == null)
            {
                throw new InvalidOperationException($"Audio resource '{key}' returned a null clip.");
            }

            // The bank owns the handle once the entry has been committed.
            _resident.Add(key, new ResidentSfxClip(handle));
            return true;
        }

        private async Task ReleaseUncommittedAsync(IResourceHandle<AudioClip> handle, Exception operationFailure)
        {
            try
            {
                await _dispatcher.InvokeAsync(handle.Release, CancellationToken.None);
            }
            catch (Exception cleanupFailure) when (operationFailure != null)
            {
                throw new AggregateException("SFX preload and cleanup both failed.", operationFailure, cleanupFailure);
            }
        }

        public void ReleasePreloaded(string key)
        {
            ValidateKey(key);
            _dispatcher.Post(
                () =>
                {
                    if (_resident.TryGetValue(key, out ResidentSfxClip resident))
                    {
                        _resident.Remove(key);
                        resident.ReleaseBankOwnership();
                    }
                });
        }

        private Task<IResourceHandle<AudioClip>> TryBorrowResidentAsync(string key, CancellationToken cancellationToken)
        {
            return _dispatcher.InvokeAsync<IResourceHandle<AudioClip>>(
                () =>
                {
                    ThrowIfDisposed();
                    return _resident.TryGetValue(key, out ResidentSfxClip resident) ? resident.Borrow() : null;
                },
                cancellationToken);
        }
    }
}
