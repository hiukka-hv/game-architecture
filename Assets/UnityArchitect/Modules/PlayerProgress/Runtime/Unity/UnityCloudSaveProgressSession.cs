using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>
    /// Unity Cloud Save adapter. Borrows an initialized authentication service and dispatcher, and owns its
    /// subscriptions/operations. Composition supplies exact UGS IDs from its initialization context.
    /// Profiles use the environment ID, authority "ugs/" plus project ID, and the authenticated player ID.
    /// This new binding does not migrate existing local or cloud profiles.
    /// </summary>
    public sealed class UnityCloudSaveProgressSession : IPlayerProgressCloudSession, IPlayerProgressCloudWriter
    {
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly UnityServicesCloudSaveIdentitySource _source;
        private readonly UnityCloudSaveSessionOwner _owner;
        private readonly UnityCloudSaveCandidateReader _reader;
        private readonly UnityCloudSaveEnvelopeCodec _codec;
        private readonly UnityCloudSaveCandidateWriter _writer;
        private Task _closeTask;

        public UnityCloudSaveProgressSession(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, string environmentId, int maximumDecodedBytes)
            : this(authentication, dispatcher, projectId, environmentId,
                UnityCloudSaveCapacityOptions.Legacy(maximumDecodedBytes))
        {
        }

        public UnityCloudSaveProgressSession(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, string environmentId,
            UnityCloudSaveCapacityOptions options)
            : this(authentication, dispatcher, projectId, environmentId, options, new UnityCloudSaveTimingOptions())
        {
        }

        public UnityCloudSaveProgressSession(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, string environmentId,
            UnityCloudSaveCapacityOptions options, UnityCloudSaveTimingOptions timing)
            : this(authentication, dispatcher, projectId, environmentId, options,
                new UnityCloudSaveHttpTransport(dispatcher, options, timing: timing), timing)
        {
        }

        internal UnityCloudSaveProgressSession(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, string environmentId, int maximumDecodedBytes,
            ICloudSaveHttpTransport transport)
            : this(authentication, dispatcher, projectId, environmentId,
                UnityCloudSaveCapacityOptions.Legacy(maximumDecodedBytes), transport)
        {
        }

        internal UnityCloudSaveProgressSession(IAuthenticationService authentication,
            IMainThreadDispatcher dispatcher, string projectId, string environmentId,
            UnityCloudSaveCapacityOptions options, ICloudSaveHttpTransport transport,
            UnityCloudSaveTimingOptions timing = null)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _codec = new UnityCloudSaveEnvelopeCodec(options);
            _reader = new UnityCloudSaveCandidateReader(transport, options, timing);
            _writer = new UnityCloudSaveCandidateWriter(transport as UnityCloudSaveCandidateWriter.ITransport, options);
            _source = new UnityServicesCloudSaveIdentitySource(authentication, dispatcher, projectId, environmentId);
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
                operation = new ReadOperation(captured, profile, _reader, _codec);
                return true;
            }
            catch
            {
                captured.Dispose();
                throw;
            }
        }

        public bool TryCaptureWrite(out IPlayerProgressCloudWriteOperation operation)
        {
            operation = null;
            if (!_owner.TryCapture(out UnityCloudSaveSessionOwner.Operation captured))
            {
                return false;
            }
            PlayerProgressProfile profile = new PlayerProgressProfile(captured.Session.EnvironmentId,
                "ugs/" + captured.Session.ProjectId, captured.Session.Subject, PlayerProgressProfileKind.Player);
            operation = new WriteOperation(captured, profile, _writer, _codec);
            return true;
        }

        public Task StopAndDrainAsync() => _owner.StopAndDrainAsync();

        public void Resume() => _owner.Resume();

        public Task CloseAsync()
        {
            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Cloud session lifecycle requires the Unity main thread.");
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
            await _dispatcher.InvokeAsync(_source.Dispose).ConfigureAwait(false);
        }

        private sealed class WriteOperation : IPlayerProgressCloudWriteOperation, IPlayerProgressCloudCapacitySource
        {
            private readonly UnityCloudSaveSessionOwner.Operation _captured;
            private readonly UnityCloudSaveCandidateWriter _writer;
            private readonly UnityCloudSaveEnvelopeCodec _codec;
            private readonly object _gate = new object();
            private Task<PlayerProgressCloudWriteResult> _write;
            private bool _isClosed;

            internal WriteOperation(UnityCloudSaveSessionOwner.Operation captured, PlayerProgressProfile profile,
                UnityCloudSaveCandidateWriter writer, UnityCloudSaveEnvelopeCodec codec)
            {
                _captured = captured;
                Profile = profile;
                _writer = writer;
                _codec = codec;
            }

            public PlayerProgressProfile Profile { get; }
            public bool IsCurrent => !_isClosed && _captured.IsCurrent;
            public PlayerProgressCloudCapacity Capacity => _codec.Capacity;

            public byte[] Encode(PlayerProgressSnapshot snapshot, string candidateId, string operationId,
                PlayerProgressCloudReference expectedReference)
            {
                if (!IsCurrent || expectedReference != null && expectedReference.ProfileKey != Profile.StorageKey)
                {
                    throw new InvalidOperationException("Expired or foreign cloud profile.");
                }
                Capacity.ValidateSnapshot(snapshot);
                UnityCloudSaveEnvelopeCodec.Result result = _codec.Encode(Profile, snapshot, candidateId, operationId,
                    expectedReference == null ? Array.Empty<PlayerProgressCloudReference>() :
                        new[] { expectedReference }, Array.Empty<PlayerProgressCloudReference>());
                if (result.State == UnityCloudSaveEnvelopeCodec.Status.LimitExceeded)
                {
                    throw new PlayerProgressCapacityExceededException(
                        PlayerProgressCapacityKind.CloudEnvelope, Capacity.MaximumEnvelopeBytes);
                }
                if (result.State != UnityCloudSaveEnvelopeCodec.Status.Succeeded)
                {
                    throw new InvalidOperationException("Cloud envelope is not valid or exceeds the size limit.");
                }
                byte[] envelope = result.Value.CopyBytes();
                _writer.EncodeRequest(envelope, candidateId, expectedReference);
                return envelope;
            }

            public Task<PlayerProgressCloudWriteResult> WriteAsync(PlayerProgressUploadSubmission submission,
                CancellationToken cancellationToken = default)
            {
                lock (_gate)
                {
                    if (!IsCurrent || _write != null)
                    {
                        throw new InvalidOperationException("A cloud write can run once before closing.");
                    }
                    _write = _writer.WriteAsync(_captured, submission, cancellationToken);
                    return _write;
                }
            }

            public async Task CloseAsync()
            {
                Task pending;
                lock (_gate)
                {
                    _isClosed = true;
                    pending = _write;
                }
                if (pending != null)
                {
                    await pending.ConfigureAwait(false);
                }
                _captured.Dispose();
            }
        }

        private sealed class ReadOperation : IPlayerProgressConditionalUpdateRecoveryOperation
        {
            private readonly object _gate = new object();
            private readonly UnityCloudSaveSessionOwner.Operation _captured;
            private readonly UnityCloudSaveCandidateReader _reader;
            private readonly UnityCloudSaveEnvelopeCodec _codec;
            private readonly TaskCompletionSource<bool> _closed = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private PlayerProgressCloudReadResult _observation;
            private bool _isStarted;
            private bool _isReading;
            private bool _isClosing;

            internal ReadOperation(UnityCloudSaveSessionOwner.Operation captured, PlayerProgressProfile profile,
                UnityCloudSaveCandidateReader reader, UnityCloudSaveEnvelopeCodec codec)
            {
                _captured = captured;
                Profile = profile;
                _reader = reader;
                _codec = codec;
            }

            public PlayerProgressProfile Profile { get; }
            public bool IsCurrent
            {
                get
                {
                    lock (_gate)
                    {
                        return !_isClosing && _captured.IsCurrent;
                    }
                }
            }

            public Task<PlayerProgressCloudReadResult> ReadAsync(CancellationToken cancellationToken = default)
            {
                lock (_gate)
                {
                    if (_isClosing || _isStarted)
                    {
                        throw new InvalidOperationException("A captured read may run once before closing.");
                    }
                    _isStarted = true;
                    _isReading = true;
                }
                return ReadCoreAsync(cancellationToken);
            }

            public bool TryVerifyConditionalUpdate(
                PlayerProgressPendingUpload upload,
                PlayerProgressCloudReadResult observation,
                out PlayerProgressConditionalUpdateProof proof)
            {
                lock (_gate)
                {
                    proof = null;
                    if (!IsCurrent || _isReading || observation == null ||
                        !ReferenceEquals(observation, _observation) || upload == null ||
                        upload.State == PlayerProgressUploadState.Prepared || upload.ExpectedReference == null ||
                        upload.ProfileKey != Profile.StorageKey ||
                        observation.Status != PlayerProgressCloudReadStatus.ObservedCandidates ||
                        observation.Candidates.Count != 1)
                    {
                        return false;
                    }
                    PlayerProgressCloudCandidate candidate = observation.Candidates[0];
                    PlayerProgressCloudReference observed = candidate.Reference;
                    if (candidate.OperationId != upload.OperationId || observed.ProfileKey != upload.ProfileKey ||
                        observed.CandidateId != upload.CandidateId || observed.SnapshotId != upload.SnapshotId ||
                        observed.ContentHash != upload.ContentHash ||
                        observed.WriteLock == upload.ExpectedReference.WriteLock ||
                        candidate.Parents.Count != 1 || candidate.Selections.Count != 0 ||
                        !SameReference(candidate.Parents[0], upload.ExpectedReference))
                    {
                        return false;
                    }
                    UnityCloudSaveEnvelopeCodec.Result frozen = _codec.Decode(Profile,
                        UnityCloudSaveCandidateReader.CandidatePrefix + upload.CandidateId,
                        new UTF8Encoding(false, true).GetString(upload.CopyEnvelope()));
                    if (frozen.State != UnityCloudSaveEnvelopeCodec.Status.Succeeded ||
                        frozen.Value.OperationId != upload.OperationId ||
                        frozen.Value.Snapshot.Id != upload.SnapshotId ||
                        frozen.Value.ContentHash != upload.ContentHash ||
                        frozen.Value.Parents.Count != 1 || frozen.Value.Selections.Count != 0 ||
                        !SameReference(frozen.Value.Parents[0], upload.ExpectedReference))
                    {
                        return false;
                    }
                    proof = new PlayerProgressConditionalUpdateProof(
                        upload.OperationId, upload.ExpectedReference, observed);
                    return true;
                }
            }

            private static bool SameReference(PlayerProgressCloudReference left, PlayerProgressCloudReference right)
            {
                return left != null && right != null && left.ProfileKey == right.ProfileKey &&
                    left.CandidateId == right.CandidateId && left.SnapshotId == right.SnapshotId &&
                    left.ContentHash == right.ContentHash && left.WriteLock == right.WriteLock;
            }

            public Task CloseAsync()
            {
                lock (_gate)
                {
                    _isClosing = true;
                    if (!_isReading)
                    {
                        Release();
                    }
                    return _closed.Task;
                }
            }

            private async Task<PlayerProgressCloudReadResult> ReadCoreAsync(CancellationToken cancellationToken)
            {
                try
                {
                    UnityCloudSaveCandidateReader.Observation observation = await _reader.ReadAsync(
                        _captured.Session, CurrentGeneration, cancellationToken).ConfigureAwait(false);
                    if (!IsCurrent)
                    {
                        return Failure(PlayerProgressCloudReadStatus.StaleSession);
                    }
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return Failure(PlayerProgressCloudReadStatus.Canceled);
                    }
                    List<PlayerProgressCloudCandidate> candidates = new List<PlayerProgressCloudCandidate>();
                    foreach (UnityCloudSaveCandidateReader.Candidate item in observation.Candidates)
                    {
                        UnityCloudSaveEnvelopeCodec.Result decoded = _codec.Decode(Profile, item.Key, item.Payload);
                        if (decoded.State != UnityCloudSaveEnvelopeCodec.Status.Succeeded)
                        {
                            return Failure(Map(decoded.State));
                        }
                        UnityCloudSaveEnvelopeCodec.Envelope value = decoded.Value;
                        PlayerProgressCloudReference reference = new PlayerProgressCloudReference(value.ProfileKey,
                            value.CandidateId, value.Snapshot.Id, value.ContentHash, item.WriteLock);
                        candidates.Add(new PlayerProgressCloudCandidate(reference, value.OperationId,
                            value.Snapshot, value.Parents, value.Selections));
                    }
                    if (!IsCurrent)
                    {
                        return Failure(PlayerProgressCloudReadStatus.StaleSession);
                    }
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return Failure(PlayerProgressCloudReadStatus.Canceled);
                    }
                    PlayerProgressCloudReadResult result =
                        new PlayerProgressCloudReadResult(Profile, Map(observation.State), candidates);
                    lock (_gate)
                    {
                        _observation = result;
                    }
                    return result;
                }
                finally
                {
                    lock (_gate)
                    {
                        _isReading = false;
                        if (_isClosing)
                        {
                            Release();
                        }
                    }
                }
            }

            private long CurrentGeneration() => IsCurrent ? _captured.CurrentGeneration() : -1;

            private PlayerProgressCloudReadResult Failure(PlayerProgressCloudReadStatus status)
                => new PlayerProgressCloudReadResult(Profile, status, Array.Empty<PlayerProgressCloudCandidate>());

            private void Release()
            {
                _captured.Dispose();
                _closed.TrySetResult(true);
            }

            private static PlayerProgressCloudReadStatus Map(UnityCloudSaveCandidateReader.Status status)
            {
                switch (status)
                {
                    case UnityCloudSaveCandidateReader.Status.ObservedEmpty:
                        return PlayerProgressCloudReadStatus.ObservedEmpty;
                    case UnityCloudSaveCandidateReader.Status.ObservedCandidates:
                        return PlayerProgressCloudReadStatus.ObservedCandidates;
                    case UnityCloudSaveCandidateReader.Status.Incomplete:
                        return PlayerProgressCloudReadStatus.Incomplete;
                    case UnityCloudSaveCandidateReader.Status.LimitExceeded:
                        return PlayerProgressCloudReadStatus.LimitExceeded;
                    case UnityCloudSaveCandidateReader.Status.StaleSession:
                        return PlayerProgressCloudReadStatus.StaleSession;
                    case UnityCloudSaveCandidateReader.Status.Canceled:
                        return PlayerProgressCloudReadStatus.Canceled;
                    case UnityCloudSaveCandidateReader.Status.Timeout:
                        return PlayerProgressCloudReadStatus.Timeout;
                    default:
                        return PlayerProgressCloudReadStatus.InvalidData;
                }
            }

            private static PlayerProgressCloudReadStatus Map(UnityCloudSaveEnvelopeCodec.Status status)
            {
                switch (status)
                {
                    case UnityCloudSaveEnvelopeCodec.Status.IdentityMismatch:
                        return PlayerProgressCloudReadStatus.IdentityMismatch;
                    case UnityCloudSaveEnvelopeCodec.Status.UnsupportedVersion:
                        return PlayerProgressCloudReadStatus.UnsupportedVersion;
                    case UnityCloudSaveEnvelopeCodec.Status.LimitExceeded:
                        return PlayerProgressCloudReadStatus.LimitExceeded;
                    default:
                        return PlayerProgressCloudReadStatus.InvalidData;
                }
            }
        }
    }
}
