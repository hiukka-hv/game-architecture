using System;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>
    /// Read-only authorized lookup. The caller supplies a project-scoped bearer token and owns permission
    /// provisioning. This session never signs in as its subject and cannot upload progress.
    /// </summary>
    public sealed class UnityCloudSaveProgressLookupSession : IPlayerProgressCloudSession
    {
        private readonly FixedIdentitySource _source;
        private readonly UnityCloudSaveSessionOwner _owner;
        private readonly UnityCloudSaveCandidateReader _reader;
        private readonly UnityCloudSaveEnvelopeCodec _codec;
        private Task _closeTask;
        private readonly IMainThreadDispatcher _dispatcher;

        public UnityCloudSaveProgressLookupSession(IMainThreadDispatcher dispatcher, string projectId,
            string environmentId, string playerId, string accessToken, UnityCloudSaveCapacityOptions capacity,
            UnityCloudSaveTimingOptions timing)
            : this(dispatcher, projectId, environmentId, playerId, accessToken, capacity, timing,
                new UnityCloudSaveHttpTransport(dispatcher, capacity, timing: timing))
        {
        }

        internal UnityCloudSaveProgressLookupSession(IMainThreadDispatcher dispatcher, string projectId,
            string environmentId, string playerId, string accessToken, UnityCloudSaveCapacityOptions capacity,
            UnityCloudSaveTimingOptions timing, ICloudSaveHttpTransport transport)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _codec = new UnityCloudSaveEnvelopeCodec(capacity);
            _reader = new UnityCloudSaveCandidateReader(transport, capacity, timing);
            _source = new FixedIdentitySource(new UnityCloudSaveSessionOwner.Identity(
                projectId, environmentId, playerId, accessToken));
            _owner = new UnityCloudSaveSessionOwner(_source, dispatcher);
        }

        public bool TryCapture(out IPlayerProgressCloudReadOperation operation)
        {
            operation = null;
            if (!_owner.TryCapture(out UnityCloudSaveSessionOwner.Operation captured))
            {
                return false;
            }
            try
            {
                PlayerProgressProfile profile = new PlayerProgressProfile(captured.Session.EnvironmentId,
                    "ugs/" + captured.Session.ProjectId, captured.Session.Subject, PlayerProgressProfileKind.Player);
                operation = new UnityCloudSaveProgressSession.ReadOperation(captured, profile, _reader, _codec);
                return true;
            }
            catch
            {
                captured.Dispose();
                throw;
            }
        }

        public Task StopAndDrainAsync() => _owner.StopAndDrainAsync();
        public void Resume() => _owner.Resume();

        public Task CloseAsync()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Lookup lifecycle requires the owning main thread.");
            }
            if (_closeTask == null)
            {
                _closeTask = CloseCoreAsync(_owner.CloseAsync());
            }
            return _closeTask;
        }

        private async Task CloseCoreAsync(Task drain)
        {
            await drain.ConfigureAwait(false);
            _source.Clear();
        }

        private sealed class FixedIdentitySource : UnityCloudSaveSessionOwner.IIdentitySource
        {
            private UnityCloudSaveSessionOwner.Identity _identity;

            public FixedIdentitySource(UnityCloudSaveSessionOwner.Identity identity)
            {
                _identity = identity;
            }

            public event Action Invalidated;
            public UnityCloudSaveSessionOwner.Identity Capture() => _identity;

            public void Clear()
            {
                _identity = null;
                Invalidated?.Invoke();
                Invalidated = null;
            }
        }
    }
}
