using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>Owns local operation lifetimes; a canceled wait never settles an operation.</summary>
    internal sealed class UnityCloudSaveSessionOwner
    {
        private readonly object _gate = new object();
        private readonly IIdentitySource _source;
        private readonly IMainThreadDispatcher _dispatcher;
        private long _generation;
        private int _activeCount;
        private bool _isPaused;
        private bool _isClosed;
        private Identity _identity;
        private TaskCompletionSource<bool> _drain;

        internal UnityCloudSaveSessionOwner(IIdentitySource source, IMainThreadDispatcher dispatcher)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            RequireMainThread();
            _source.Invalidated += Invalidate;
        }

        internal long Generation
        {
            get
            {
                lock (_gate)
                {
                    return _generation;
                }
            }
        }

        internal bool TryCapture(out Operation operation)
        {
            RequireMainThread();
            lock (_gate)
            {
                operation = null;
                if (_isPaused || _isClosed)
                {
                    return false;
                }
                Identity identity;
                try
                {
                    identity = _source.Capture();
                }
                catch
                {
                    Invalidate();
                    throw;
                }
                if (identity == null)
                {
                    Invalidate();
                    return false;
                }
                if (_identity == null || !_identity.SameAccount(identity))
                {
                    Invalidate();
                }
                _identity = identity;
                UnityCloudSaveCandidateReader.Session captured = new UnityCloudSaveCandidateReader.Session(
                    identity.ProjectId, identity.EnvironmentId, identity.Subject, identity.AccessToken, _generation);
                _activeCount++;
                operation = new Operation(this, captured);
                return true;
            }
        }

        /// <summary>
        /// Stops acquisition immediately. Await this task before changing SDK identity, then explicitly resume.
        /// Existing operations must remain owned until their underlying work settles, even after cancellation.
        /// </summary>
        internal Task StopAndDrainAsync()
        {
            RequireMainThread();
            lock (_gate)
            {
                if (!_isPaused)
                {
                    _isPaused = true;
                    Invalidate();
                }
                if (_activeCount == 0)
                {
                    return Task.CompletedTask;
                }
                if (_drain == null)
                {
                    _drain = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                }
                return _drain.Task;
            }
        }

        internal void Resume()
        {
            RequireMainThread();
            lock (_gate)
            {
                if (_isClosed)
                {
                    throw new ObjectDisposedException(nameof(UnityCloudSaveSessionOwner));
                }
                if (!_isPaused || _activeCount != 0)
                {
                    throw new InvalidOperationException("Pause and fully drain before resuming cloud operations.");
                }
                _isPaused = false;
                _drain = null;
            }
        }

        internal Task CloseAsync()
        {
            RequireMainThread();
            lock (_gate)
            {
                if (!_isClosed)
                {
                    _isClosed = true;
                    _source.Invalidated -= Invalidate;
                }
                return StopAndDrainAsync();
            }
        }

        private void Invalidate()
        {
            lock (_gate)
            {
                _generation = checked(_generation + 1);
                _identity = null;
            }
        }

        private void Release()
        {
            lock (_gate)
            {
                _activeCount--;
                if (_activeCount == 0)
                {
                    _drain?.TrySetResult(true);
                }
            }
        }

        private void RequireMainThread()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Cloud identity lifecycle must run on the Unity main thread.");
            }
        }

        internal interface IIdentitySource
        {
            event Action Invalidated;
            Identity Capture();
        }

        internal sealed class Identity
        {
            internal Identity(string projectId, string environmentId, string subject, string accessToken)
            {
                // Reuse the reader's route/token admission rules before any owner state is changed.
                UnityCloudSaveCandidateReader.Session validated = new UnityCloudSaveCandidateReader.Session(
                    projectId, environmentId, subject, accessToken, 0);
                ProjectId = validated.ProjectId;
                EnvironmentId = validated.EnvironmentId;
                Subject = validated.Subject;
                AccessToken = validated.AccessToken;
            }

            internal string ProjectId { get; }
            internal string EnvironmentId { get; }
            internal string Subject { get; }
            internal string AccessToken { get; }

            internal bool SameAccount(Identity other)
            {
                return ProjectId == other.ProjectId && EnvironmentId == other.EnvironmentId && Subject == other.Subject;
            }
        }

        internal sealed class Operation : IDisposable
        {
            private readonly UnityCloudSaveSessionOwner _owner;
            private int _isReleased;

            internal Operation(UnityCloudSaveSessionOwner owner, UnityCloudSaveCandidateReader.Session session)
            {
                _owner = owner;
                Session = session;
            }

            internal UnityCloudSaveCandidateReader.Session Session { get; }
            internal bool IsCurrent => Volatile.Read(ref _isReleased) == 0 && CurrentGeneration() == Session.Generation;

            // Safe on reader worker continuations; never reaches into the SDK from this callback.
            internal long CurrentGeneration()
            {
                return Volatile.Read(ref _isReleased) == 0 ? _owner.Generation : -1;
            }

            /// <summary>Release only after the underlying operation has settled, not when a waiter gives up.</summary>
            public void Dispose()
            {
                if (Interlocked.Exchange(ref _isReleased, 1) == 0)
                {
                    _owner.Release();
                }
            }
        }
    }
}
