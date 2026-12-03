using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress.Tests
{
    public sealed partial class PlayerProgressLocalSessionTests
    {
        [Test]
        public async Task PrepareUploadAsync_WhenCanceledWhileQueued_DoesNotReplacePendingOrWrite()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint captured = await session.CheckpointAsync(Snapshot(1));
            _storage.WriteGate = NewGate();
            Task saving = session.CheckpointAsync(Snapshot(2));
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task pending = session.PrepareUploadAsync(captured, Guid.NewGuid().ToString("N"),
                    Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("old"), cancellationToken: source.Token);
                source.Cancel();
                await ExpectFailure<OperationCanceledException>(pending);
            }
            _storage.WriteGate.SetResult(true);
            await saving;
            Assert.That(session.Current.PendingUpload, Is.Null);
            Assert.That(_storage.Writes, Is.EqualTo(2));
        }

        [Test]
        public async Task ObserveUploadAsync_WhenPersistenceFails_KeepsSubmissionUnresolved()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload upload = await PrepareAsync(session);
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(upload);
            submission.TryAcquireSend(out _);
            _storage.FailWrite = true;
            await ExpectFailure<InvalidOperationException>(session.ObserveUploadAsync(upload.OperationId, Reference(upload)));
            Assert.That(session.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.MayHaveSubmitted));
            Assert.That(session.Current.AcknowledgedRevision, Is.Zero);
            _storage.FailWrite = false;
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            await reopened.ObserveUploadAsync(upload.OperationId, Reference(upload));
            Assert.That(reopened.Current.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.PayloadObserved));
            await ExpectFailure<InvalidOperationException>(reopened.AcknowledgeUploadAsync(submission,
                upload.OperationId, Reference(upload)));
        }

        [Test]
        public async Task PrepareUploadAsync_WhenUpdateReferenceIsStale_RejectsAndPreservesEstablishedBaseline()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            await session.CheckpointAsync(Snapshot(1));
            PlayerProgressPendingUpload first = await PrepareAsync(session);
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(first);
            submission.TryAcquireSend(out _);
            await session.AcknowledgeUploadAsync(submission, first.OperationId, Reference(first));
            await session.CheckpointAsync(Snapshot(2));
            PlayerProgressCheckpoint current = session.Current;
            await ExpectFailure<InvalidOperationException>(PrepareAsync(session));
            await ExpectFailure<InvalidOperationException>(session.PrepareUploadAsync(current, first.CandidateId,
                Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("new"), Reference(first, "stale-lock")));
            Assert.That(session.Current, Is.SameAs(current));
            PlayerProgressPendingUpload update = await session.PrepareUploadAsync(current, first.CandidateId,
                Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("new"), Reference(first));
            await session.BeginUploadSubmissionAsync(update);
            await session.CloseAsync();
            PlayerProgressLocalSession reopened = await OpenAsync();
            Assert.That(reopened.Current.PendingUpload.ExpectedReference.WriteLock, Is.EqualTo("lock-1"));
            Assert.That(reopened.Current.CloudReference.ContentHash, Is.EqualTo(first.ContentHash));
            await ExpectFailure<InvalidOperationException>(reopened.BeginUploadSubmissionAsync(reopened.Current.PendingUpload));
        }

        [Test]
        public async Task CheckpointAsync_WhenChangedContentReusesPendingSnapshotId_RejectsIt()
        {
            PlayerProgressLocalSession session = await OpenAsync();
            PlayerProgressCheckpoint captured = await session.CheckpointAsync(Snapshot(1));
            await PrepareAsync(session);
            await session.CheckpointAsync(Snapshot(2));
            await ExpectFailure<ArgumentException>(session.CheckpointAsync(new PlayerProgressSnapshot(captured.Snapshot.Id,
                new[] { new PlayerProgressSection("wallet", 1, new byte[] { 3 }) })));
            Assert.That(session.Current.Revision, Is.EqualTo(2));
        }

        private static Task<PlayerProgressPendingUpload> PrepareAsync(PlayerProgressLocalSession session,
            byte[] envelope = null)
        {
            return session.PrepareUploadAsync(session.Current, Guid.NewGuid().ToString("N"),
                Guid.NewGuid().ToString("N"), envelope ?? Encoding.UTF8.GetBytes("opaque-envelope"));
        }

        private static PlayerProgressCloudReference Reference(PlayerProgressPendingUpload upload, string writeLock = "lock-1")
        {
            return new PlayerProgressCloudReference(upload.ProfileKey, upload.CandidateId, upload.SnapshotId,
                upload.ContentHash, writeLock);
        }

        private JObject ReadEnvelope()
        {
            return JObject.Parse(Encoding.UTF8.GetString(_storage.Values[Profile("a").StorageKey]));
        }

        private JObject ReadDocument()
        {
            return JObject.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(ReadEnvelope()["Payload"].Value<string>())));
        }

        private void StoreDocument(JObject document, int schema)
        {
            byte[] payload = Encoding.UTF8.GetBytes(document.ToString(Formatting.None));
            using (SHA256 hash = SHA256.Create())
            {
                JObject envelope = new JObject
                {
                    ["FormatVersion"] = 2, ["SchemaVersion"] = schema,
                    ["Payload"] = Convert.ToBase64String(payload),
                    ["PayloadChecksum"] = Convert.ToBase64String(hash.ComputeHash(payload))
                };
                _storage.Values[Profile("a").StorageKey] = Encoding.UTF8.GetBytes(envelope.ToString(Formatting.None));
            }
        }

        private PlayerProgressLocalSession Session(PlayerProgressProfile profile = null, int maximumPayloadBytes = 64)
        {
            return new PlayerProgressLocalSession(_save, profile ?? Profile("a"), maximumPayloadBytes);
        }

        private async Task<PlayerProgressLocalSession> OpenAsync()
        {
            PlayerProgressLocalSession session = Session();
            await session.OpenAsync();
            return session;
        }

        private static PlayerProgressSnapshot Snapshot(byte value)
        {
            return new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                new[] { new PlayerProgressSection("wallet", 1, new[] { value }) });
        }

        private static PlayerProgressProfile Profile(
            string subject, string environment = "test",
            PlayerProgressProfileKind kind = PlayerProgressProfileKind.Player)
        {
            return new PlayerProgressProfile(environment, "authority", subject, kind);
        }

        private static TaskCompletionSource<bool> NewGate()
        {
            return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task ExpectFailure<TException>(Task task) where TException : Exception
        {
            try
            {
                await task;
            }
            catch (TException)
            {
                return;
            }
            Assert.Fail("Expected " + typeof(TException).Name);
        }

        private sealed class JsonSerializer : ISaveSerializer
        {
            public byte[] Serialize<TValue>(TValue value)
            {
                return Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value));
            }

            public TValue Deserialize<TValue>(byte[] data)
            {
                try
                {
                    return JsonConvert.DeserializeObject<TValue>(Encoding.UTF8.GetString(data));
                }
                catch (JsonException exception)
                {
                    throw new InvalidOperationException("Invalid test JSON.", exception);
                }
            }
        }

        private sealed class MemoryStorage : ISaveStorage
        {
            public Dictionary<string, byte[]> Values { get; } = new Dictionary<string, byte[]>();
            public TaskCompletionSource<bool> WriteGate { get; set; }
            public TaskCompletionSource<bool> ReadGate { get; set; }
            public bool FailWrite { get; set; }
            public int Writes { get; private set; }

            public async Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                if (WriteGate != null)
                {
                    await WriteGate.Task;
                }
                if (FailWrite)
                {
                    throw new InvalidOperationException("Injected storage failure before commit.");
                }
                Values[key] = data;
                Writes++;
            }

            public async Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default)
            {
                if (ReadGate != null)
                {
                    await ReadGate.Task;
                }
                return Values.TryGetValue(key, out byte[] value) ? value : null;
            }

            public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default)
            {
                return TryReadAsync(key, cancellationToken);
            }

            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(Values.ContainsKey(key));
            }

            public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task DeleteAllAsync(CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }
        }
    }
}
