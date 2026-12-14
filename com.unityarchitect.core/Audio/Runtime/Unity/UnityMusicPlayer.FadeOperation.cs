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
        private sealed class FadeOperation
        {
            private readonly TaskCompletionSource<bool> _completion;
            private volatile bool _detached;

            public float From { get; }

            public float To { get; }

            public float Duration { get; }

            public float Elapsed { get; set; }

            public Task Task => _completion.Task;
            public bool IsDetached => _detached;

            public FadeOperation(float from, float to, float duration)
            {
                From = from;
                To = to;
                Duration = duration;
                _completion =
                    new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }

            public void MarkDetached() => _detached = true;

            public void Cancel(CancellationToken cancellationToken) => _completion.TrySetCanceled(cancellationToken);

            public void Fail(Exception exception) => _completion.TrySetException(exception);

            public void FailForDisposal() => Fail(new ObjectDisposedException(nameof(UnityMusicPlayer)));
        }
    }
}
