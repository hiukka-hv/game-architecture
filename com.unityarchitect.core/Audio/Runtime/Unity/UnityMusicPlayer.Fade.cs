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
    internal sealed partial class UnityMusicPlayer
    {
        private async Task FadeAsync(float from, float to, float duration, CancellationToken cancellationToken)
        {
            if (duration <= 0f)
            {
                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();
                        ThrowIfSourceDestroyed();
                        _fadeFactor = to;
                        ApplyVolume();
                    },
                    cancellationToken);
                return;
            }

            FadeOperation operation = null;
            try
            {
                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();
                        ThrowIfSourceDestroyed();
                        if (_fade != null)
                        {
                            throw new InvalidOperationException("A music fade is already active.");
                        }

                        _fadeFactor = from;
                        ApplyVolume();
                        operation = new FadeOperation(from, to, duration);
                        _fade = operation;
                    },
                    cancellationToken);

                using (cancellationToken.Register(() => operation.Cancel(cancellationToken)))
                {
                    await operation.Task;
                }
            }
            catch (Exception operationFailure)
            {
                try
                {
                    if (operation != null && !operation.IsDetached)
                    {
                        await _dispatcher.InvokeAsync(() => DetachFade(operation), CancellationToken.None);
                    }
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Music fade and cleanup both failed.", operationFailure, cleanupFailure);
                }

                throw;
            }
        }

        private void DetachFade(FadeOperation operation)
        {
            if (ReferenceEquals(_fade, operation))
            {
                _fade = null;
            }

            operation.MarkDetached();
        }
    }
}
