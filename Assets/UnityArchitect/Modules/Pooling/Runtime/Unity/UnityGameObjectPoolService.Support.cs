using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    internal sealed partial class UnityGameObjectPoolService
    {
        private static void ReleaseEntries(PoolEntry[] entries)
        {
            List<Exception> exceptions = null;

            for (int index = 0; index < entries.Length; index++)
            {
                try
                {
                    entries[index].Handle.Release();
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException("One or more pooled instances failed during release.", exceptions);
            }
        }

        private Task ReleaseEntriesAsync(PoolEntry[] entries)
        {
            if (entries.Length == 0)
            {
                return Task.CompletedTask;
            }

            if (_dispatcher.IsMainThread)
            {
                ReleaseEntries(entries);
                return Task.CompletedTask;
            }

            return _dispatcher.InvokeAsync(() => ReleaseEntries(entries), CancellationToken.None);
        }

        private Task ReleaseHandleAsync(IUnityResourceInstanceHandle handle)
        {
            if (handle == null)
            {
                return Task.CompletedTask;
            }

            if (_dispatcher.IsMainThread)
            {
                handle.Release();
                return Task.CompletedTask;
            }

            return _dispatcher.InvokeAsync(handle.Release, CancellationToken.None);
        }

        private void DestroyPoolRoot()
        {
            if (_dispatcher.IsMainThread)
            {
                DestroyPoolRootOnMainThread();
                return;
            }

            _dispatcher.Post(DestroyPoolRootOnMainThread);
        }

        private void DestroyPoolRootOnMainThread()
        {
            if (_poolRoot == null)
            {
                return;
            }

            if (UnityEngine.Application.isPlaying)
            {
                UnityEngine.Object.Destroy(_poolRoot.gameObject);
            }
            else
            {
                // Composition validation also creates this owned transient root in Edit Mode.
                UnityEngine.Object.DestroyImmediate(_poolRoot.gameObject);
            }
        }

        private void ThrowIfUnavailable()
        {
            ThrowIfDisposed();

            if (Volatile.Read(ref _shutdownState) != 0)
            {
                throw new InvalidOperationException("GameObject pool is shutting down.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposeState) != 0)
            {
                throw new ObjectDisposedException(nameof(UnityGameObjectPoolService));
            }
        }

        private void RequireMainThread(string operation)
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException(
                    $"{operation} must run on the Unity main thread.");
            }
        }

        private static string RequireKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Pool key cannot be empty.", nameof(key));
            }

            return key.Trim();
        }

        private static void ValidateMaximumRetained(int maximumRetained)
        {
            if (maximumRetained <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumRetained));
            }
        }

        private static void AddException(ref List<Exception> exceptions, Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }
    }
}
