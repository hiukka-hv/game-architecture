using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio.Tests
{
    public sealed partial class AudioMusicPlayerTests
    {
        private sealed class EmptyProvider : IServiceProvider
        {
            public object GetService(Type serviceType) => null;
        }

        private sealed class TestResources : IResourceService
        {
            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default)
                => Task.FromResult(false);

            private readonly AudioClip _clip;
            private readonly AudioSource _source;
            public List<TestHandle> Handles { get; } = new List<TestHandle>();
            public bool ReturnNullClip { get; set; }
            public Exception NextLoadFailure { get; set; }
            public Exception NextReleaseFailure { get; set; }
            public Action AfterLoad { get; set; }

            public TestResources(AudioClip clip, AudioSource source)
            {
                _clip = clip;
                _source = source;
            }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (NextLoadFailure != null)
                {
                    Exception failure = NextLoadFailure;
                    NextLoadFailure = null;
                    return Task.FromException<IResourceHandle<TResource>>(failure);
                }

                TestHandle handle = new TestHandle(key, ReturnNullClip ? null : _clip, _source)
                {
                    ReleaseFailure = NextReleaseFailure
                };
                NextReleaseFailure = null;
                ReturnNullClip = false;
                Handles.Add(handle);
                Action afterLoad = AfterLoad;
                AfterLoad = null;
                afterLoad?.Invoke();
                return Task.FromResult((IResourceHandle<TResource>)(object)handle);
            }
        }

        private sealed class TestHandle : IResourceHandle<AudioClip>
        {
            private readonly AudioClip _clip;
            private readonly AudioSource _source;
            public string Key { get; }
            public Type ResourceType => typeof(AudioClip);
            public int ReleaseCount { get; private set; }
            public bool IsReleased => ReleaseCount != 0;
            public bool DetachedAtRelease { get; private set; }
            public Exception ReleaseFailure { get; set; }
            public AudioClip Value => !IsReleased ? _clip : throw new ObjectDisposedException(nameof(TestHandle));
            object IResourceHandle.Value => Value;

            public TestHandle(string key, AudioClip clip, AudioSource source)
            {
                Key = key;
                _clip = clip;
                _source = source;
            }

            public void Release()
            {
                ReleaseCount++;
                DetachedAtRelease = _source == null || _source.clip == null;
                if (ReleaseFailure != null)
                {
                    throw ReleaseFailure;
                }
            }

            public void Dispose() => Release();
        }

        private sealed class TestDispatcher : IMainThreadDispatcher
        {
            private readonly int _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;
            public Exception CommitFailure { get; set; }
            public bool FailAfterCommit { get; set; }
            public int SkipCancelableActions { get; set; }
            public int UncancelableActions { get; private set; }
            public Action BeforeUncancelableAction { get; set; }

            public bool TryPost(Action action)
            {
                Assert.That(IsMainThread, Is.True);
                action();
                return true;
            }

            public void Post(Action action) => TryPost(action);

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                Assert.That(IsMainThread, Is.True);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Exception failure = null;
                    if (!cancellationToken.CanBeCanceled)
                    {
                        UncancelableActions++;
                        Action beforeAction = BeforeUncancelableAction;
                        BeforeUncancelableAction = null;
                        beforeAction?.Invoke();
                    }
                    else if (SkipCancelableActions > 0)
                    {
                        SkipCancelableActions--;
                    }
                    else
                    {
                        failure = CommitFailure;
                    }
                    if (failure != null)
                    {
                        CommitFailure = null;
                        if (!FailAfterCommit)
                        {
                            throw failure;
                        }
                    }

                    action();
                    if (failure != null)
                    {
                        throw failure;
                    }

                    return Task.CompletedTask;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return Task.FromCanceled(cancellationToken);
                }
                catch (Exception exception)
                {
                    return Task.FromException(exception);
                }
            }

            public Task<TResult> InvokeAsync<TResult>(Func<TResult> function, CancellationToken cancellationToken = default)
            {
                Assert.That(IsMainThread, Is.True);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return Task.FromResult(function());
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return Task.FromCanceled<TResult>(cancellationToken);
                }
                catch (Exception exception)
                {
                    return Task.FromException<TResult>(exception);
                }
            }
        }

        private sealed class TestLifecycle : IUnityLifecycle
        {
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;
            public event Action Updated;
            public void RaiseUpdated() => Updated?.Invoke();
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }
        }
    }
}
