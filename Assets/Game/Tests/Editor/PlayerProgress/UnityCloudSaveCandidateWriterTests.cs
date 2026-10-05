using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;
using Owner = UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveSessionOwner;

namespace Game.PlayerProgress.Tests
{
    public sealed class UnityCloudSaveCandidateWriterTests
    {
        private GamePlayerCloudProgressTests.Fixture _fixture;
        private Owner _owner;
        private Owner.Operation _operation;
        private Transport _transport;
        private UnityCloudSaveCandidateWriter _writer;
        private PlayerProgressUploadSubmission _submission;

        [SetUp]
        public async Task SetUp()
        {
            _fixture = await GamePlayerCloudProgressTests.Fixture.CreateAsync();
            await _fixture.LoadAsync();
            await _fixture.Context.SeedAsync(10);
            PlayerProgressSession session = _fixture.Context.Owner.Session;
            PlayerProgressCheckpoint checkpoint = session.DurableCheckpoint;
            string operationId = Guid.NewGuid().ToString("N");
            byte[] envelope = new UnityCloudSaveEnvelopeCodec(32768).Encode(session.Profile,
                checkpoint.Snapshot, checkpoint.CloudReference.CandidateId, operationId,
                new[] { checkpoint.CloudReference }, Array.Empty<PlayerProgressCloudReference>()).Value.CopyBytes();
            PlayerProgressPendingUpload pending = await session.PrepareUploadAsync(checkpoint,
                checkpoint.CloudReference.CandidateId, operationId, envelope, checkpoint.CloudReference);
            _submission = await session.BeginUploadSubmissionAsync(pending);
            _owner = new Owner(new Identity(), new Dispatcher());
            _owner.TryCapture(out _operation);
            _transport = new Transport();
            _writer = new UnityCloudSaveCandidateWriter(_transport);
        }

        [TearDown]
        public async Task TearDown()
        {
            _operation.Dispose();
            await _owner.CloseAsync();
            await _fixture.DisposeAsync();
        }

        [Test]
        public void EncodeRequest_WhenOuterJsonExceedsBudget_RejectsExactRequestBeforeSend()
        {
            byte[] envelope = _submission.Upload.CopyEnvelope();
            string candidate = _submission.Upload.CandidateId;
            PlayerProgressCloudReference reference = _submission.Upload.ExpectedReference;
            int envelopeBudget = envelope.Length;
            byte[] expected = _writer.EncodeRequest(envelope, candidate, reference);
            UnityCloudSaveCapacityOptions exact = new UnityCloudSaveCapacityOptions(
                32768, envelopeBudget, expected.Length, expected.Length, envelopeBudget);
            Assert.That(new UnityCloudSaveCandidateWriter(_transport, exact).EncodeRequest(envelope,
                candidate, reference), Is.EqualTo(expected));
            UnityCloudSaveCapacityOptions smaller = new UnityCloudSaveCapacityOptions(
                32768, envelopeBudget, expected.Length - 1, expected.Length, envelopeBudget);
            Assert.Throws<PlayerProgressCapacityExceededException>(() =>
                new UnityCloudSaveCandidateWriter(_transport, smaller).EncodeRequest(envelope, candidate, reference));
            Assert.That(_transport.Calls, Is.Zero);
        }

        [Test]
        public async Task Write_WhenSettled_PreservesExactPayloadAndUsesConditionalLock()
        {
            PlayerProgressCloudWriteResult result = await _writer.WriteAsync(_operation, _submission, default);
            Assert.That(result.Status, Is.EqualTo(PlayerProgressCloudWriteStatus.Succeeded));
            Assert.That(result.Reference.ContentHash, Is.EqualTo(_submission.Upload.ContentHash));
            Assert.That(Encoding.UTF8.GetString(_transport.Body), Does.Contain("\"writeLock\""));
            Assert.That(_transport.Uri.AbsolutePath, Is.EqualTo("/v1/data/projects/project/players/A/items"));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Not.Null,
                "The transport cannot acknowledge local durability on behalf of the game owner.");
        }

        [Test]
        public async Task Write_WhenRepeated_RejectsSecondSendCapability()
        {
            await _writer.WriteAsync(_operation, _submission, default);
            Assert.That((await _writer.WriteAsync(_operation, _submission, default)).Status,
                Is.EqualTo(PlayerProgressCloudWriteStatus.Rejected));
            Assert.That(_transport.Calls, Is.EqualTo(1));
        }

        [TestCase(409, "{}", PlayerProgressCloudWriteStatus.Conflict)]
        [TestCase(500, "{}", PlayerProgressCloudWriteStatus.Unknown)]
        [TestCase(200, "{}", PlayerProgressCloudWriteStatus.Unknown)]
        [TestCase(200, "{\"writeLock\":null}", PlayerProgressCloudWriteStatus.Unknown)]
        [TestCase(200, "{\"writeLock\":\"a\",\"writeLock\":\"b\"}", PlayerProgressCloudWriteStatus.Unknown)]
        [TestCase(200, "{\"writeLock\":\"a\"} {}", PlayerProgressCloudWriteStatus.Unknown)]
        public async Task Write_WhenResponseUnusable_PreservesUncertainty(int code, string body,
            PlayerProgressCloudWriteStatus expected)
        {
            _transport.Response = new UnityCloudSaveHttpTransport.Response(UnityCloudSaveHttpTransport.Error.None,
                code, Encoding.UTF8.GetBytes(body));
            Assert.That((await _writer.WriteAsync(_operation, _submission, default)).Status, Is.EqualTo(expected));
            Assert.That(_fixture.Context.Owner.Session.DurableCheckpoint.PendingUpload, Is.Not.Null);
        }

        [Test]
        public async Task Write_WhenCanceledBeforeSubmission_DoesNotAcquireOrSend()
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                Assert.That((await _writer.WriteAsync(_operation, _submission, source.Token)).Status,
                    Is.EqualTo(PlayerProgressCloudWriteStatus.Rejected));
                Assert.That(_transport.Calls, Is.Zero);
            }
        }

        [Test]
        public async Task Write_WhenSessionInvalidated_DoesNotSend()
        {
            Task drain = _owner.StopAndDrainAsync();
            Assert.That((await _writer.WriteAsync(_operation, _submission, default)).Status,
                Is.EqualTo(PlayerProgressCloudWriteStatus.Rejected));
            Assert.That(_transport.Calls, Is.Zero);
            _operation.Dispose();
            await drain;
        }

        private sealed class Identity : Owner.IIdentitySource
        {
            public event Action Invalidated { add { } remove { } }
            public Owner.Identity Capture() => new Owner.Identity("project", "environment", "A", "test-token");
        }

        private sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread => true;
            public bool TryPost(Action action) { action(); return true; }
            public void Post(Action action) => action();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                action();
                return Task.CompletedTask;
            }
            public Task<TResult> InvokeAsync<TResult>(Func<TResult> action,
                CancellationToken cancellationToken = default) => Task.FromResult(action());
        }

        private sealed class Transport : UnityCloudSaveCandidateWriter.ITransport
        {
            internal int Calls;
            internal byte[] Body;
            internal Uri Uri;
            internal UnityCloudSaveHttpTransport.Response Response = new UnityCloudSaveHttpTransport.Response(
                UnityCloudSaveHttpTransport.Error.None, 200, Encoding.UTF8.GetBytes("{\"writeLock\":\"next\"}"));
            public Task<UnityCloudSaveHttpTransport.Response> PostAsync(Uri uri, string accessToken,
                string environmentId, byte[] body, CancellationToken cancellationToken)
            {
                Calls++;
                Uri = uri;
                Body = body;
                return Task.FromResult(Response);
            }
        }
    }
}
