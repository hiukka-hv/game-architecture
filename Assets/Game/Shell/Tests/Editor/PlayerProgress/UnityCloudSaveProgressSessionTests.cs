using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;
using Proxy = Game.PlayerProgress.Tests.UnityCloudSaveSessionOwnerTests.AuthenticationProxy;
using Status = UnityArchitect.Systems.PlayerProgress.PlayerProgressCloudReadStatus;

namespace Game.PlayerProgress.Tests
{
    public sealed class UnityCloudSaveProgressSessionTests
    {
        private const string CandidateId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string SnapshotId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        private const string OperationId = "cccccccccccccccccccccccccccccccc";
        private const string Key = "player_progress_candidate_v1_" + CandidateId;
        private IAuthenticationService _authentication;
        private Proxy _proxy;
        private Dispatcher _dispatcher;
        private ScriptedTransport _transport;

        [SetUp]
        public void SetUp()
        {
            _authentication = DispatchProxy.Create<IAuthenticationService, Proxy>();
            _proxy = (Proxy)(object)_authentication;
            _dispatcher = new Dispatcher();
            _transport = new ScriptedTransport();
        }

        [TestCase("valid")]
        [TestCase("create")]
        [TestCase("same-lock")]
        [TestCase("operation")]
        [TestCase("hash")]
        [TestCase("parent")]
        [TestCase("selections")]
        [TestCase("partial")]
        [TestCase("stale")]
        [TestCase("canceled")]
        [TestCase("foreign-observation")]
        public async Task TryVerifyConditionalUpdate_WhenEvidenceVaries_OnlyCertifiesExactOwnedUpdate(string scenario)
        {
            GamePlayerCloudProgressTests.Fixture fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            UnityCloudSaveProgressSession cloud = Create(maximumDecodedBytes: 32768);
            PlayerProgressLocalSession journal = new PlayerProgressLocalSession(fixture.Context.Save, fixture.Profile, 32768);
            IPlayerProgressCloudReadOperation operation = null;
            try
            {
                await journal.OpenAsync();
                PlayerProgressCloudReference baseline = scenario == "create"
                    ? null : fixture.Remote.Result.Candidates[0].Reference;
                if (baseline != null)
                {
                    await journal.ImportAsync(fixture.CloudSnapshot, baseline);
                }
                PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                    new[] { new PlayerProgressSection("recovery", 1, new byte[] { 1, 2 }) });
                await journal.CheckpointAsync(snapshot);
                string candidateId = baseline?.CandidateId ?? Guid.NewGuid().ToString("N");
                string operationId = Guid.NewGuid().ToString("N");
                PlayerProgressCloudReference parent = baseline;
                if (scenario == "parent")
                {
                    parent = new PlayerProgressCloudReference(baseline.ProfileKey, baseline.CandidateId,
                        baseline.SnapshotId, baseline.ContentHash, "other-base-lock");
                }
                UnityCloudSaveEnvelopeCodec codec = new UnityCloudSaveEnvelopeCodec(32768);
                PlayerProgressCloudReference[] parents = parent == null || scenario == "selections"
                    ? Array.Empty<PlayerProgressCloudReference>() : new[] { parent };
                PlayerProgressCloudReference[] selections = scenario == "selections"
                    ? new[] { parent } : Array.Empty<PlayerProgressCloudReference>();
                UnityCloudSaveEnvelopeCodec.Envelope frozen = codec.Encode(fixture.Profile, snapshot,
                    candidateId, operationId, parents, selections).Value;
                PlayerProgressPendingUpload prepared = await journal.PrepareUploadAsync(journal.Current,
                    candidateId, operationId, frozen.CopyBytes(), baseline);
                PlayerProgressUploadSubmission submission = await journal.BeginUploadSubmissionAsync(prepared);
                submission.TryAcquireSend(out _);
                PlayerProgressPendingUpload pending = journal.Current.PendingUpload;
                string payload = frozen.Value;
                if (scenario == "operation")
                {
                    payload = codec.Encode(fixture.Profile, snapshot, candidateId,
                        Guid.NewGuid().ToString("N"), parents, selections).Value.Value;
                }
                else if (scenario == "hash")
                {
                    payload = codec.Encode(fixture.Profile,
                        new PlayerProgressSnapshot(snapshot.Id,
                            new[] { new PlayerProgressSection("other", 1, new byte[] { 7 }) }),
                        candidateId, operationId, parents, selections).Value.Value;
                }
                string key = "player_progress_candidate_v1_" + candidateId;
                QueueCandidate(payload, scenario == "partial", key,
                    scenario == "same-lock" ? baseline.WriteLock : "recovered-version");
                Assert.That(cloud.TryCapture(out operation), Is.True);
                PlayerProgressCloudReadResult observed;
                using (CancellationTokenSource source = new CancellationTokenSource())
                {
                    if (scenario == "canceled")
                    {
                        source.Cancel();
                    }
                    observed = await operation.ReadAsync(source.Token);
                }
                if (scenario == "stale")
                {
                    _proxy.Raise("SignedOut");
                }
                else if (scenario == "foreign-observation")
                {
                    observed = new PlayerProgressCloudReadResult(observed.Profile, observed.Status, observed.Candidates);
                }
                IPlayerProgressConditionalUpdateRecoveryOperation recovery =
                    (IPlayerProgressConditionalUpdateRecoveryOperation)operation;
                bool verified = recovery.TryVerifyConditionalUpdate(pending, observed,
                    out PlayerProgressConditionalUpdateProof proof);
                Assert.That(verified, Is.EqualTo(scenario == "valid"));
                Assert.That(proof != null, Is.EqualTo(verified));
                if (verified)
                {
                    Assert.That(proof.OperationId, Is.EqualTo(pending.OperationId));
                    await journal.ReconcileConditionalUploadAsync(proof);
                    Assert.That(journal.Current.PendingUpload, Is.Null);
                    Assert.That(journal.Current.CloudSnapshotId, Is.EqualTo(snapshot.Id));
                }
                else
                {
                    Assert.That(journal.Current.PendingUpload, Is.SameAs(pending));
                }
                await operation.CloseAsync();
                Assert.That(recovery.TryVerifyConditionalUpdate(pending, observed, out _), Is.False);
            }
            finally
            {
                if (operation != null)
                {
                    await operation.CloseAsync();
                }
                await cloud.CloseAsync();
                await journal.CloseAsync();
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task ReadAsync_WhenTimingProvided_SessionPassesCapturedDeadline()
        {
            UnityCloudSaveProgressSession session = new UnityCloudSaveProgressSession(
                _authentication, _dispatcher, "project", "environment", new UnityCloudSaveCapacityOptions(),
                _transport, new UnityCloudSaveTimingOptions(90, 120, 250));
            try
            {
                _transport.Enqueue(Empty());
                _transport.Enqueue(Empty());
                Assert.That(session.TryCapture(out IPlayerProgressCloudReadOperation operation), Is.True);
                try
                {
                    Assert.That((await operation.ReadAsync()).Status, Is.EqualTo(Status.ObservedEmpty));
                    Assert.That(_transport.LastTimeout.TotalSeconds, Is.GreaterThan(60).And.LessThanOrEqualTo(90));
                }
                finally
                {
                    await operation.CloseAsync();
                }
            }
            finally
            {
                await session.CloseAsync();
            }
            Assert.That(_proxy.Subscribers, Is.Zero);
        }

        [Test]
        public async Task ReadAsync_WhenOptionsAcceptOneMiB_DecodesCompleteSnapshot()
        {
            UnityCloudSaveCapacityOptions options = new UnityCloudSaveCapacityOptions();
            UnityCloudSaveProgressSession session = new UnityCloudSaveProgressSession(
                _authentication, _dispatcher, "project", "environment", options, _transport);
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            byte[] payload = new byte[1024 * 1024];
            payload[payload.Length - 1] = 91;
            UnityCloudSaveEnvelopeCodec.Envelope encoded = new UnityCloudSaveEnvelopeCodec(options).Encode(
                operation.Profile, new PlayerProgressSnapshot(SnapshotId,
                    new[] { new PlayerProgressSection("game.data", 7, payload) }), CandidateId, OperationId,
                Array.Empty<PlayerProgressCloudReference>(), Array.Empty<PlayerProgressCloudReference>()).Value;
            QueueCandidate(encoded.Value);
            PlayerProgressCloudReadResult result = await operation.ReadAsync();
            Assert.That(result.Status, Is.EqualTo(Status.ObservedCandidates));
            Assert.That(result.Candidates[0].Snapshot.Sections[0].CopyPayload(), Is.EqualTo(payload));
            await operation.CloseAsync();
            session.TryCaptureWrite(out IPlayerProgressCloudWriteOperation write);
            Assert.That(((IPlayerProgressCloudCapacitySource)write).Capacity, Is.SameAs(options.Capacity));
            Assert.That(write.Encode(result.Candidates[0].Snapshot, CandidateId, OperationId, null),
                Is.EqualTo(encoded.CopyBytes()));
            await write.CloseAsync();
            await session.CloseAsync();
            Assert.That(_proxy.Subscribers, Is.Zero);
        }

        [Test]
        public async Task ReadAsync_WhenValidCandidate_ReturnsDomainSnapshotAndExactReference()
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            UnityCloudSaveEnvelopeCodec.Envelope encoded = Encode(operation.Profile);
            QueueCandidate(encoded.Value);
            PlayerProgressCloudReadResult result = await operation.ReadAsync();
            Assert.That(result.Status, Is.EqualTo(Status.ObservedCandidates));
            Assert.That(result.Profile.StorageKey, Is.EqualTo(operation.Profile.StorageKey));
            PlayerProgressCloudCandidate candidate = result.Candidates[0];
            Assert.That(candidate.Reference.ContentHash, Is.EqualTo(encoded.ContentHash));
            Assert.That(candidate.Reference.WriteLock, Is.EqualTo("version"));
            Assert.That(candidate.OperationId, Is.EqualTo(OperationId));
            Assert.That(candidate.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 1, 2 }));
            Assert.That(operation.IsCurrent, Is.True);
            Assert.Throws<InvalidOperationException>(() => operation.ReadAsync());
            await operation.CloseAsync();
            await session.CloseAsync();
            Assert.That(_proxy.Subscribers, Is.Zero);
        }

        [TestCase("subject")]
        [TestCase("project")]
        [TestCase("environment")]
        public async Task TryCapture_WhenIdentityScopeDiffers_UsesSeparateProfile(string field)
        {
            IPlayerProgressCloudSession first = Create();
            first.TryCapture(out IPlayerProgressCloudReadOperation one);
            if (field == "subject")
            {
                _proxy.Values["PlayerId"] = "B";
            }
            IPlayerProgressCloudSession second = Create(field == "project" ? "other" : "project",
                field == "environment" ? "other" : "environment");
            second.TryCapture(out IPlayerProgressCloudReadOperation two);
            Assert.That(one.Profile.StorageKey, Is.Not.EqualTo(two.Profile.StorageKey));
            Assert.That(one.Profile.Authority, Is.EqualTo("ugs/project"));
            Assert.That(one.Profile.SubjectId, Is.EqualTo("A"));
            await one.CloseAsync();
            await two.CloseAsync();
            await first.CloseAsync();
            await second.CloseAsync();
        }

        [TestCase("IsSignedIn", false)]
        [TestCase("IsAuthorized", false)]
        [TestCase("IsExpired", true)]
        public async Task TryCapture_WhenUnauthorized_DoesNotStartNetwork(string property, bool value)
        {
            _proxy.Values[property] = value;
            IPlayerProgressCloudSession session = Create();
            Assert.That(session.TryCapture(out IPlayerProgressCloudReadOperation operation), Is.False);
            Assert.That(operation, Is.Null);
            Assert.That(_transport.Calls, Is.Zero);
            await session.CloseAsync();
        }

        [TestCase("invalid", Status.InvalidData)]
        [TestCase("foreign", Status.IdentityMismatch)]
        [TestCase("version", Status.UnsupportedVersion)]
        [TestCase("limit", Status.LimitExceeded)]
        public async Task ReadAsync_WhenEnvelopeRejected_ReturnsNoPartialData(string kind, Status expected)
        {
            IPlayerProgressCloudSession session = Create(maximumDecodedBytes: kind == "limit" ? 1 : 1000);
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            PlayerProgressProfile profile = kind == "foreign" ? new PlayerProgressProfile("environment",
                "ugs/project", "B", PlayerProgressProfileKind.Player) : operation.Profile;
            string payload = Encode(profile).Value;
            if (kind == "invalid")
            {
                payload = "broken";
            }
            if (kind == "version")
            {
                payload = payload.Replace("\"formatVersion\":1", "\"formatVersion\":2");
            }
            QueueCandidate(payload);
            PlayerProgressCloudReadResult result = await operation.ReadAsync();
            Assert.That(result.Status, Is.EqualTo(expected));
            Assert.That(result.Candidates, Is.Empty);
            await operation.CloseAsync();
            await session.CloseAsync();
        }

        [Test]
        public async Task ReadAsync_WhenCloudEmpty_DistinguishesSuccessfulEmptyObservation()
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            _transport.Enqueue(Empty());
            _transport.Enqueue(Empty());
            Assert.That((await operation.ReadAsync()).Status, Is.EqualTo(Status.ObservedEmpty));
            await operation.CloseAsync();
            await session.CloseAsync();
        }

        [Test]
        public async Task ReadAsync_WhenDiscoveryChanges_ReportsIncomplete()
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            QueueCandidate(Encode(operation.Profile).Value, true);
            PlayerProgressCloudReadResult result = await operation.ReadAsync();
            Assert.That(result.Status, Is.EqualTo(Status.Incomplete));
            Assert.That(result.Candidates, Is.Empty);
            await operation.CloseAsync();
            await session.CloseAsync();
        }

        [TestCase((int)UnityCloudSaveHttpTransport.Error.Timeout, Status.Timeout)]
        [TestCase((int)UnityCloudSaveHttpTransport.Error.TooLarge, Status.LimitExceeded)]
        [TestCase((int)UnityCloudSaveHttpTransport.Error.Transport, Status.Incomplete)]
        public async Task ReadAsync_WhenTransportFails_DoesNotReportEmpty(
            int error, Status expected)
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            _transport.Enqueue(new UnityCloudSaveHttpTransport.Response((UnityCloudSaveHttpTransport.Error)error));
            PlayerProgressCloudReadResult result = await operation.ReadAsync();
            Assert.That(result.Status, Is.EqualTo(expected));
            Assert.That(result.Candidates, Is.Empty);
            await operation.CloseAsync();
            await session.CloseAsync();
        }

        [Test]
        public async Task ReadAsync_WhenCanceledBeforeStart_SkipsTransport()
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            Assert.That((await operation.ReadAsync(new CancellationToken(true))).Status, Is.EqualTo(Status.Canceled));
            Assert.That(_transport.Calls, Is.Zero);
            await operation.CloseAsync();
            await session.CloseAsync();
        }

        [TestCase("close")]
        [TestCase("cancel")]
        [TestCase("account")]
        public async Task CloseAsync_WhenTransportHasNotSettled_RetainsOwnership(string trigger)
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            TaskCompletionSource<UnityCloudSaveHttpTransport.Response> gate = _transport.EnqueueGate();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task<PlayerProgressCloudReadResult> read = operation.ReadAsync(cancellation.Token);
                if (trigger == "cancel")
                {
                    cancellation.Cancel();
                }
                if (trigger == "account")
                {
                    _proxy.Values["PlayerId"] = "B";
                    _proxy.Raise("PlayerIdChanged");
                }
                Task close = operation.CloseAsync();
                Task drain = session.StopAndDrainAsync();
                Assert.That(close.IsCompleted, Is.False);
                Assert.That(drain.IsCompleted, Is.False);
                Assert.That(read.IsCompleted, Is.False);
                Assert.That(operation.IsCurrent, Is.False);
                Assert.That(session.TryCapture(out _), Is.False);
                Assert.Throws<InvalidOperationException>(() => session.Resume());
                Assert.That(operation.CloseAsync(), Is.SameAs(close));
                gate.SetResult(Empty());
                Assert.That((await read).Status, Is.EqualTo(Status.StaleSession));
                await close;
                await drain;
                session.Resume();
                Assert.That(session.TryCapture(out IPlayerProgressCloudReadOperation next), Is.True);
                Assert.That(next.Profile.SubjectId, Is.EqualTo(trigger == "account" ? "B" : "A"));
                await next.CloseAsync();
                await session.CloseAsync();
            }
        }

        [Test]
        public async Task ReadAsync_WhenCanceledDuringTransport_WaitsForSettlement()
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            TaskCompletionSource<UnityCloudSaveHttpTransport.Response> gate = _transport.EnqueueGate();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task<PlayerProgressCloudReadResult> read = operation.ReadAsync(cancellation.Token);
                cancellation.Cancel();
                Assert.That(read.IsCompleted, Is.False);
                gate.SetResult(Empty());
                Assert.That((await read).Status, Is.EqualTo(Status.Canceled));
            }
            await operation.CloseAsync();
            await session.CloseAsync();
        }

        [TestCase("SignedOut")]
        [TestCase("SignedIn")]
        [TestCase("Expired")]
        [TestCase("PlayerIdChanged")]
        public async Task ReadAsync_WhenAccountInvalidatesAfterRead_ResultCannotBeCommitted(string eventName)
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            _transport.Enqueue(Empty());
            _transport.Enqueue(Empty());
            Assert.That((await operation.ReadAsync()).Status, Is.EqualTo(Status.ObservedEmpty));
            _proxy.Raise(eventName);
            Assert.That(operation.IsCurrent, Is.False);
            await operation.CloseAsync();
            await session.CloseAsync();
        }

        [Test]
        public async Task CloseAsync_WhenSessionClosesWithActiveRead_WaitsThenUnsubscribesOnce()
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            TaskCompletionSource<UnityCloudSaveHttpTransport.Response> gate = _transport.EnqueueGate();
            Task<PlayerProgressCloudReadResult> read = operation.ReadAsync();
            Task closingOperation = operation.CloseAsync();
            Task close = session.CloseAsync();
            Assert.That(close.IsCompleted, Is.False);
            Assert.That(_proxy.Subscribers, Is.EqualTo(4));
            Assert.That(session.CloseAsync(), Is.SameAs(close));
            gate.SetResult(Empty());
            await read;
            await closingOperation;
            await close;
            Assert.That(_proxy.Subscribers, Is.Zero);
            Assert.That(_dispatcher.Invocations, Is.EqualTo(1));
            Assert.That(session.TryCapture(out _), Is.False);
            Assert.Throws<ObjectDisposedException>(() => session.Resume());
        }

        [Test]
        public async Task CloseAsync_WhenNeverRead_ReleasesImmediatelyAndPreventsRead()
        {
            IPlayerProgressCloudSession session = Create();
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            await operation.CloseAsync();
            await operation.CloseAsync();
            Assert.Throws<InvalidOperationException>(() => operation.ReadAsync());
            await session.CloseAsync();
            Assert.That(_transport.Calls, Is.Zero);
            Assert.That(_proxy.Subscribers, Is.Zero);
        }

        [Test]
        public async Task Lifecycle_WhenOffOwnerThread_RejectsAccessBeforeMutation()
        {
            IPlayerProgressCloudSession session = Create();
            _dispatcher.IsMainThread = false;
            Assert.Throws<InvalidOperationException>(() => session.TryCapture(out _));
            Assert.Throws<InvalidOperationException>(() => session.StopAndDrainAsync());
            Assert.Throws<InvalidOperationException>(() => session.Resume());
            Assert.Throws<InvalidOperationException>(() => session.CloseAsync());
            Assert.Throws<InvalidOperationException>(() => Create());
            _dispatcher.IsMainThread = true;
            await session.CloseAsync();
            Assert.That(_proxy.Subscribers, Is.Zero);
        }

        [Test]
        public async Task Constructor_WhenConfigurationInvalid_DoesNotSubscribe()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(maximumDecodedBytes: 0));
            Assert.Throws<ArgumentException>(() => Create(project: "bad/project"));
            Assert.Throws<ArgumentNullException>(() => new UnityCloudSaveProgressSession(
                _authentication, _dispatcher, "project", "environment", 100, null));
            Assert.That(_proxy.Subscribers, Is.Zero);
            // Public composition path constructs the real transport but never performs a request here.
            IPlayerProgressCloudSession session = new UnityCloudSaveProgressSession(
                _authentication, _dispatcher, "project", "environment", 100);
            await session.CloseAsync();
            Assert.That(_proxy.Subscribers, Is.Zero);
        }

        [Test]
        public async Task Lookup_WhenAuthorizedForAnotherPlayer_ReadsWholeSnapshotWithoutAuthenticationOrWriter()
        {
            IPlayerProgressCloudSession session = new UnityCloudSaveProgressLookupSession(_dispatcher,
                "project", "environment", "other-player", "controlled-bearer",
                new UnityCloudSaveCapacityOptions(), new UnityCloudSaveTimingOptions(), _transport);
            try
            {
                Assert.That(session is IPlayerProgressCloudWriter, Is.False);
                Assert.That(session.TryCapture(out IPlayerProgressCloudReadOperation operation), Is.True);
                try
                {
                    Assert.That(operation.Profile.SubjectId, Is.EqualTo("other-player"));
                    UnityCloudSaveEnvelopeCodec.Envelope encoded = Encode(operation.Profile);
                    QueueCandidate(encoded.Value);
                    PlayerProgressCloudReadResult result = await operation.ReadAsync();
                    Assert.That(result.Status, Is.EqualTo(Status.ObservedCandidates));
                    Assert.That(result.Candidates[0].Snapshot.Sections[0].CopyPayload(),
                        Is.EqualTo(new byte[] { 1, 2 }));
                    Assert.That(_transport.LastPlayerPath, Does.Contain("/players/other-player/"));
                    Assert.That(_transport.LastToken, Is.EqualTo("controlled-bearer"));
                    Assert.That(_proxy.Subscribers, Is.Zero);
                }
                finally
                {
                    await operation.CloseAsync();
                }
            }
            finally
            {
                await session.CloseAsync();
            }
            await session.CloseAsync();
            Assert.That(session.TryCapture(out _), Is.False);
        }

        [Test]
        public async Task Lookup_WhenStopped_DrainsCapturedOperationsAndResumesExplicitly()
        {
            IPlayerProgressCloudSession session = new UnityCloudSaveProgressLookupSession(_dispatcher,
                "project", "environment", "other-player", "controlled-bearer",
                new UnityCloudSaveCapacityOptions(), new UnityCloudSaveTimingOptions(), _transport);
            session.TryCapture(out IPlayerProgressCloudReadOperation operation);
            Task stopping = session.StopAndDrainAsync();
            Assert.That(stopping.IsCompleted, Is.False);
            Assert.That(session.TryCapture(out _), Is.False);
            await operation.CloseAsync();
            await stopping;
            session.Resume();
            Assert.That(session.TryCapture(out operation), Is.True);
            await operation.CloseAsync();
            await session.CloseAsync();
        }

        private UnityCloudSaveProgressSession Create(string project = "project", string environment = "environment",
            int maximumDecodedBytes = 1000) => new UnityCloudSaveProgressSession(
                _authentication, _dispatcher, project, environment, maximumDecodedBytes, _transport);

        private static UnityCloudSaveEnvelopeCodec.Envelope Encode(PlayerProgressProfile profile)
        {
            return new UnityCloudSaveEnvelopeCodec(1000).Encode(profile,
                new PlayerProgressSnapshot(SnapshotId,
                    new[] { new PlayerProgressSection("progress", 1, new byte[] { 1, 2 }) }),
                CandidateId, OperationId, Array.Empty<PlayerProgressCloudReference>(),
                Array.Empty<PlayerProgressCloudReference>()).Value;
        }

        private void QueueCandidate(string payload, bool disappear = false,
            string key = Key, string writeLock = "version")
        {
            string metadata = "{\"results\":[{\"key\":" + Quote(key) +
                ",\"writeLock\":" + Quote(writeLock) + "}],\"links\":{}}";
            _transport.Enqueue(Response(metadata));
            _transport.Enqueue(Response("{\"results\":[{\"key\":" + Quote(key) +
                ",\"writeLock\":" + Quote(writeLock) + ",\"value\":" + Quote(payload) + "}],\"links\":{}}"));
            _transport.Enqueue(disappear ? Empty() : Response(metadata));
        }

        private static string Quote(string value)
        {
            StringBuilder result = new StringBuilder();
            result.Append((char)34);
            foreach (char character in value)
            {
                if (character == (char)34 || character == (char)92)
                {
                    result.Append((char)92);
                }
                result.Append(character);
            }
            return result.Append((char)34).ToString();
        }

        private static UnityCloudSaveHttpTransport.Response Empty() => Response("{\"results\":[],\"links\":{}}");

        private static UnityCloudSaveHttpTransport.Response Response(string json)
            => new UnityCloudSaveHttpTransport.Response(
            UnityCloudSaveHttpTransport.Error.None, 200, Encoding.UTF8.GetBytes(json));

        private sealed class ScriptedTransport : ICloudSaveHttpTransport
        {
            private readonly Queue<Task<UnityCloudSaveHttpTransport.Response>> _responses =
                new Queue<Task<UnityCloudSaveHttpTransport.Response>>();
            internal int Calls { get; private set; }
            internal TimeSpan LastTimeout { get; private set; }
            internal string LastPlayerPath { get; private set; }
            internal string LastToken { get; private set; }

            internal void Enqueue(UnityCloudSaveHttpTransport.Response response)
                => _responses.Enqueue(Task.FromResult(response));

            internal TaskCompletionSource<UnityCloudSaveHttpTransport.Response> EnqueueGate()
            {
                TaskCompletionSource<UnityCloudSaveHttpTransport.Response> gate =
                    new TaskCompletionSource<UnityCloudSaveHttpTransport.Response>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                _responses.Enqueue(gate.Task);
                return gate;
            }

            public Task<UnityCloudSaveHttpTransport.Response> GetAsync(Uri uri, string accessToken,
                string environmentId, int maximumBytes, TimeSpan timeout, CancellationToken cancellationToken)
            {
                Calls++;
                LastPlayerPath = uri.AbsolutePath;
                LastToken = accessToken;
                LastTimeout = timeout;
                return _responses.Dequeue();
            }
        }

        private sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread { get; set; } = true;
            internal int Invocations { get; private set; }
            public bool TryPost(Action action) => throw new NotSupportedException();
            public void Post(Action action) => throw new NotSupportedException();

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                Invocations++;
                action();
                return Task.CompletedTask;
            }

            public Task<TResult> InvokeAsync<TResult>(Func<TResult> action,
                CancellationToken cancellationToken = default) => Task.FromResult(action());
        }
    }
}
