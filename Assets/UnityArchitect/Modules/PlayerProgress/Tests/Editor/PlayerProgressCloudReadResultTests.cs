using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.PlayerProgress.Tests
{
    public sealed class PlayerProgressCloudReadResultTests
    {
        private const string CandidateId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string SnapshotId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        private const string OperationId = "cccccccccccccccccccccccccccccccc";
        private static readonly PlayerProgressProfile Profile = new PlayerProgressProfile(
            "test", "custom.server", "player", PlayerProgressProfileKind.Player);

        [Test]
        public void Constructor_WhenInputsMutate_PreservesObservedSnapshotAndHistory()
        {
            byte[] bytes = { 1, 2 };
            PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(SnapshotId,
                new[] { new PlayerProgressSection("progress", 1, bytes) });
            List<PlayerProgressCloudReference> parents = new List<PlayerProgressCloudReference>
            {
                Reference("dddddddddddddddddddddddddddddddd")
            };
            PlayerProgressCloudCandidate candidate = new PlayerProgressCloudCandidate(Reference(), OperationId,
                snapshot, parents, Array.Empty<PlayerProgressCloudReference>());
            List<PlayerProgressCloudCandidate> values = new List<PlayerProgressCloudCandidate> { candidate };
            PlayerProgressCloudReadResult result = new PlayerProgressCloudReadResult(Profile,
                PlayerProgressCloudReadStatus.ObservedCandidates, values);
            bytes[0] = 9;
            parents.Clear();
            values.Clear();
            candidate.Snapshot.Sections[0].CopyPayload()[0] = 8;
            Assert.That(result.Candidates.Count, Is.EqualTo(1));
            Assert.That(result.Candidates[0].Parents.Count, Is.EqualTo(1));
            Assert.That(result.Candidates[0].Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 1, 2 }));
            Assert.Throws<NotSupportedException>(() =>
                ((IList<PlayerProgressCloudCandidate>)result.Candidates).Clear());
        }

        [TestCase(PlayerProgressCloudReadStatus.ObservedEmpty)]
        [TestCase(PlayerProgressCloudReadStatus.Incomplete)]
        [TestCase(PlayerProgressCloudReadStatus.InvalidData)]
        [TestCase(PlayerProgressCloudReadStatus.UnsupportedVersion)]
        [TestCase(PlayerProgressCloudReadStatus.IdentityMismatch)]
        [TestCase(PlayerProgressCloudReadStatus.LimitExceeded)]
        [TestCase(PlayerProgressCloudReadStatus.StaleSession)]
        [TestCase(PlayerProgressCloudReadStatus.Canceled)]
        [TestCase(PlayerProgressCloudReadStatus.Timeout)]
        public void Constructor_WhenNotObservedCandidates_RejectsPartialData(PlayerProgressCloudReadStatus status)
        {
            Assert.Throws<ArgumentException>(() => new PlayerProgressCloudReadResult(Profile, status,
                new[] { Candidate() }));
            PlayerProgressCloudReadResult result = new PlayerProgressCloudReadResult(Profile, status,
                Array.Empty<PlayerProgressCloudCandidate>());
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Candidates, Is.Empty);
        }

        [TestCase("empty")]
        [TestCase("null")]
        [TestCase("duplicate")]
        [TestCase("foreign")]
        public void Constructor_WhenCandidateSetIsInvalid_RejectsIt(string kind)
        {
            PlayerProgressCloudCandidate value = Candidate();
            PlayerProgressCloudCandidate[] values = kind == "empty" ? Array.Empty<PlayerProgressCloudCandidate>() :
                kind == "null" ? new PlayerProgressCloudCandidate[] { null } :
                kind == "duplicate" ? new[] { value, value } : new[] { Candidate(OtherProfile()) };
            Assert.Throws<ArgumentException>(() => new PlayerProgressCloudReadResult(Profile,
                PlayerProgressCloudReadStatus.ObservedCandidates, values));
        }

        [Test]
        public void Constructor_WhenProfileOrStatusIsInvalid_RejectsIt()
        {
            Assert.Throws<ArgumentNullException>(() => new PlayerProgressCloudReadResult(null,
                PlayerProgressCloudReadStatus.ObservedEmpty, Array.Empty<PlayerProgressCloudCandidate>()));
            Assert.Throws<ArgumentException>(() => new PlayerProgressCloudReadResult(
                new PlayerProgressProfile("test", "local", "guest", PlayerProgressProfileKind.Guest),
                PlayerProgressCloudReadStatus.ObservedEmpty, Array.Empty<PlayerProgressCloudCandidate>()));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerProgressCloudReadResult(Profile,
                (PlayerProgressCloudReadStatus)999, Array.Empty<PlayerProgressCloudCandidate>()));
            Assert.Throws<ArgumentNullException>(() => new PlayerProgressCloudReadResult(Profile,
                PlayerProgressCloudReadStatus.ObservedEmpty, null));
        }

        [TestCase("self")]
        [TestCase("foreign")]
        [TestCase("duplicate")]
        [TestCase("null")]
        [TestCase("too-many")]
        public void Constructor_WhenHistoryIsInvalid_RejectsIt(string kind)
        {
            List<PlayerProgressCloudReference> parents = new List<PlayerProgressCloudReference>();
            PlayerProgressCloudReference history = Reference("dddddddddddddddddddddddddddddddd");
            parents.Add(kind == "self" ? Reference() : kind == "foreign" ?
                Reference(profile: OtherProfile()) : kind == "null" ? null : history);
            if (kind == "too-many")
            {
                for (int index = 0; index < 32; index++)
                {
                    parents.Add(Reference(Guid.NewGuid().ToString("N")));
                }
            }
            Assert.Throws<ArgumentException>(() => new PlayerProgressCloudCandidate(Reference(), OperationId,
                Snapshot(), parents, kind == "duplicate" ? new[] { history } :
                    Array.Empty<PlayerProgressCloudReference>()));
        }

        [Test]
        public void Constructor_WhenSnapshotOrOperationDoesNotMatch_RejectsIt()
        {
            Assert.Throws<ArgumentException>(() => new PlayerProgressCloudCandidate(Reference(), OperationId,
                new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), Snapshot().Sections),
                Array.Empty<PlayerProgressCloudReference>(), Array.Empty<PlayerProgressCloudReference>()));
            Assert.Throws<ArgumentException>(() => new PlayerProgressCloudCandidate(Reference(), "invalid",
                Snapshot(), Array.Empty<PlayerProgressCloudReference>(), Array.Empty<PlayerProgressCloudReference>()));
        }

        [Test]
        public void Constructor_WhenSameCandidateHasOlderSnapshot_PreservesHistory()
        {
            PlayerProgressCloudReference old = new PlayerProgressCloudReference(Profile.StorageKey, CandidateId,
                "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee", new string('a', 64), "opaque-version");
            PlayerProgressCloudCandidate value = new PlayerProgressCloudCandidate(Reference(), OperationId,
                Snapshot(), new[] { old }, Array.Empty<PlayerProgressCloudReference>());
            Assert.That(value.Parents[0], Is.SameAs(old));
        }

        [TestCase("server.one")]
        [TestCase("server.two")]
        public async Task ReadAsync_WhenAlternativeAdapterIsSelected_ConsumerUsesOnlyDomainContracts(string authority)
        {
            PlayerProgressProfile profile = new PlayerProgressProfile("test", authority, "player",
                PlayerProgressProfileKind.Player);
            IPlayerProgressCloudSession session = new SyntheticSession(Candidate(profile), profile);
            PlayerProgressSnapshot loaded = await ReadForConsumerAsync(session);
            Assert.That(loaded.Id, Is.EqualTo(SnapshotId));
            await session.StopAndDrainAsync();
            session.Resume();
            await session.CloseAsync();
        }

        private static async Task<PlayerProgressSnapshot> ReadForConsumerAsync(IPlayerProgressCloudSession session)
        {
            if (!session.TryCapture(out IPlayerProgressCloudReadOperation operation))
            {
                return null;
            }
            try
            {
                PlayerProgressCloudReadResult result = await operation.ReadAsync();
                return operation.IsCurrent && result.Status == PlayerProgressCloudReadStatus.ObservedCandidates
                    ? result.Candidates[0].Snapshot : null;
            }
            finally
            {
                await operation.CloseAsync();
            }
        }

        private static PlayerProgressProfile OtherProfile() => new PlayerProgressProfile(
            "test", "custom.server", "other", PlayerProgressProfileKind.Player);

        private static PlayerProgressSnapshot Snapshot() => new PlayerProgressSnapshot(SnapshotId,
            new[] { new PlayerProgressSection("progress", 1, new byte[] { 1 }) });

        private static PlayerProgressCloudReference Reference(
            string id = CandidateId, PlayerProgressProfile profile = null)
            => new PlayerProgressCloudReference((profile ?? Profile).StorageKey, id, SnapshotId,
                new string('a', 64), "opaque-version");

        private static PlayerProgressCloudCandidate Candidate(PlayerProgressProfile profile = null)
            => new PlayerProgressCloudCandidate(Reference(profile: profile), OperationId, Snapshot(),
                Array.Empty<PlayerProgressCloudReference>(), Array.Empty<PlayerProgressCloudReference>());

        // A deterministic replacement seam, not an implementation or proof of a network backend.
        private sealed class SyntheticSession : IPlayerProgressCloudSession
        {
            private readonly PlayerProgressCloudCandidate _candidate;
            private readonly PlayerProgressProfile _profile;
            private SyntheticOperation _operation;
            private bool _isStopped;
            private bool _isClosed;

            internal SyntheticSession(PlayerProgressCloudCandidate candidate, PlayerProgressProfile profile)
            {
                _candidate = candidate;
                _profile = profile;
            }

            public bool TryCapture(out IPlayerProgressCloudReadOperation operation)
            {
                operation = null;
                if (_isStopped || _isClosed)
                {
                    return false;
                }
                _operation = new SyntheticOperation(_profile, _candidate);
                operation = _operation;
                return true;
            }

            public Task StopAndDrainAsync()
            {
                _isStopped = true;
                return _operation?.CloseAsync() ?? Task.CompletedTask;
            }

            public void Resume()
            {
                if (_isClosed || !_isStopped)
                {
                    throw new InvalidOperationException();
                }
                _isStopped = false;
            }

            public Task CloseAsync()
            {
                _isClosed = true;
                return StopAndDrainAsync();
            }
        }

        private sealed class SyntheticOperation : IPlayerProgressCloudReadOperation
        {
            private readonly PlayerProgressCloudCandidate _candidate;
            private bool _isRead;

            internal SyntheticOperation(PlayerProgressProfile profile, PlayerProgressCloudCandidate candidate)
            {
                Profile = profile;
                _candidate = candidate;
            }

            public PlayerProgressProfile Profile { get; }
            public bool IsCurrent { get; private set; } = true;

            public Task<PlayerProgressCloudReadResult> ReadAsync(CancellationToken cancellationToken = default)
            {
                if (!IsCurrent || _isRead)
                {
                    throw new InvalidOperationException();
                }
                _isRead = true;
                bool isCanceled = cancellationToken.IsCancellationRequested;
                return Task.FromResult(new PlayerProgressCloudReadResult(Profile, isCanceled ?
                    PlayerProgressCloudReadStatus.Canceled : PlayerProgressCloudReadStatus.ObservedCandidates,
                    isCanceled ? Array.Empty<PlayerProgressCloudCandidate>() : new[] { _candidate }));
            }

            public Task CloseAsync()
            {
                IsCurrent = false;
                return Task.CompletedTask;
            }
        }
    }
}
