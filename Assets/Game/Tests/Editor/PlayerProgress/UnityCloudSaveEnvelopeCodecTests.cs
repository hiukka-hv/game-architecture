using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using Codec = UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveEnvelopeCodec;
using Reader = UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCandidateReader;

namespace Game.PlayerProgress.Tests
{
    public sealed class UnityCloudSaveEnvelopeCodecTests
    {
        private const string CandidateId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string OperationId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        private const string SnapshotId = "cccccccccccccccccccccccccccccccc";
        private static readonly PlayerProgressProfile Profile = new PlayerProgressProfile(
            "test", "ugs", "player", PlayerProgressProfileKind.Player);
        private static readonly PlayerProgressCloudReference[] NoReferences =
            System.Array.Empty<PlayerProgressCloudReference>();
        private readonly Codec _codec = new Codec(100000);

        [TestCase(129 * 1024)]
        [TestCase(1024 * 1024)]
        public void Encode_WhenConfiguredForFullLocalCapacity_RoundTripsAllSectionBytes(int size)
        {
            Codec codec = new Codec(new UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCapacityOptions());
            byte[] payload = new byte[size];
            for (int index = 0; index < payload.Length; index++)
            {
                payload[index] = (byte)(index % 251);
            }
            PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(SnapshotId,
                new[] { new PlayerProgressSection("game.data", 3, payload) });
            Codec.Envelope encoded = Success(codec.Encode(Profile, snapshot, CandidateId, OperationId,
                NoReferences, NoReferences));
            Codec.Envelope restored = Success(codec.Decode(
                Profile, Reader.CandidatePrefix + CandidateId, encoded.Value));
            Assert.That(restored.Snapshot.Sections[0].Id, Is.EqualTo("game.data"));
            Assert.That(restored.Snapshot.Sections[0].SchemaVersion, Is.EqualTo(3));
            Assert.That(restored.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(payload));
            Assert.That(restored.ContentHash, Is.EqualTo(encoded.ContentHash));
        }

        [Test]
        public void Encode_WhenFullPayloadHasMaximumMetadata_DefaultBudgetsContainEscapedEnvelope()
        {
            Codec codec = new Codec(new UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCapacityOptions());
            List<PlayerProgressSection> sections = new List<PlayerProgressSection>();
            for (int index = 0; index < 128; index++)
            {
                sections.Add(new PlayerProgressSection(index.ToString("D3") + new string('界', 125),
                    int.MaxValue, new byte[8192]));
            }
            List<PlayerProgressCloudReference> parents = new List<PlayerProgressCloudReference>();
            for (int index = 1; index <= 32; index++)
            {
                parents.Add(new PlayerProgressCloudReference(Profile.StorageKey, index.ToString("x32"),
                    (index + 32).ToString("x32"), new string('a', 64), new string('\u0001', 4096)));
            }
            Codec.Envelope encoded = Success(codec.Encode(Profile, new PlayerProgressSnapshot(SnapshotId, sections),
                CandidateId, OperationId, parents, NoReferences));
            Assert.That(encoded.Snapshot.Sections.Count, Is.EqualTo(128));
            Assert.That(encoded.Parents.Count, Is.EqualTo(32));
            Assert.That(encoded.EncodedByteCount, Is.LessThanOrEqualTo(3 * 1024 * 1024));
            Assert.That(new UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCandidateWriter(null,
                new UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCapacityOptions()).EncodeRequest(
                    encoded.CopyBytes(), CandidateId, parents[0]).Length, Is.LessThanOrEqualTo(4 * 1024 * 1024));
        }

        [Test]
        public void Encode_WhenPayloadExceedsConfiguredLimit_RejectsBeforeProducingEnvelope()
        {
            Codec codec = new Codec(new UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCapacityOptions());
            Codec.Result result = codec.Encode(Profile, new PlayerProgressSnapshot(SnapshotId,
                new[] { new PlayerProgressSection("game.data", 1, new byte[1024 * 1024 + 1]) }),
                CandidateId, OperationId, NoReferences, NoReferences);
            Assert.That(result.State, Is.EqualTo(Codec.Status.LimitExceeded));
            Assert.That(result.Value, Is.Null);
        }

        [Test]
        public void Encode_WhenInputOrderDiffers_ProducesSameOrderedEnvelope()
        {
            PlayerProgressSection first = new PlayerProgressSection("a", 1, new byte[] { 0, 255, 1 });
            PlayerProgressSection second = new PlayerProgressSection("z", 900, new byte[] { 2 });
            PlayerProgressCloudReference left = Reference(1);
            PlayerProgressCloudReference right = Reference(2);
            Codec.Envelope one = Success(_codec.Encode(Profile,
                new PlayerProgressSnapshot(SnapshotId, new[] { second, first }), CandidateId, OperationId,
                new[] { right, left }, NoReferences));
            Codec.Envelope two = Success(_codec.Encode(Profile,
                new PlayerProgressSnapshot(SnapshotId, new[] { first, second }), CandidateId, OperationId,
                new[] { left, right }, NoReferences));
            Assert.That(one.Value, Is.EqualTo(two.Value));
            Assert.That(one.ContentHash, Is.EqualTo(two.ContentHash));
            Assert.That(one.Parents[0].CandidateId, Is.EqualTo(left.CandidateId));
            Assert.That(one.Value, Does.StartWith("{\"formatVersion\":1,\"profileKey\":"));
            Assert.That(one.Value, Does.EndWith("\"selections\":[]}"));
            Assert.That(Encode().Value, Does.Not.Contain("contentHash"));
        }

        [Test]
        public void Decode_WhenWhitespaceAndUnicodeDiffer_HashesOriginalBytesAndPreservesOpaqueData()
        {
            Codec.Envelope encoded = Encode(new PlayerProgressSection("tiến.độ😀", 999, new byte[] { 0, 255, 4 }));
            string source = " \n" + encoded.Value.Replace(",", ", ") + "\r\n";
            Codec.Envelope decoded = Success(Decode(source));
            Assert.That(decoded.Value, Is.EqualTo(source));
            Assert.That(decoded.CopyBytes(), Is.EqualTo(Encoding.UTF8.GetBytes(source)));
            Assert.That(decoded.ContentHash, Is.EqualTo(Hash(source)));
            Assert.That(decoded.ContentHash, Is.Not.EqualTo(encoded.ContentHash));
            Assert.That(decoded.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 0, 255, 4 }));
            Assert.That(decoded.Snapshot.Sections[0].SchemaVersion, Is.EqualTo(999));
            Assert.That(decoded.Snapshot.Sections[0].Id, Is.EqualTo("tiến.độ😀"));
            byte[] copy = decoded.CopyBytes();
            copy[0] = 0;
            Assert.That(decoded.CopyBytes()[0], Is.EqualTo((byte)' '));
            Assert.Throws<NotSupportedException>(() =>
                ((IList<PlayerProgressCloudReference>)decoded.Parents).Add(Reference(1)));
        }

        [Test]
        public async Task Encode_WhenJournalPreparesUpload_UsesIdenticalHashAndFrozenBytes()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(new MemoryStorage());
            builder.Services.AddSingleton<ISaveSerializer>(new SaveSerializer());
            builder.Modules.Add(new SaveModule());
            using (IApplication application = builder.Build())
            {
                PlayerProgressLocalSession session = new PlayerProgressLocalSession(
                    application.Services.GetRequiredService<IVersionedSaveService>(), Profile, 64);
                await session.OpenAsync();
                PlayerProgressCheckpoint checkpoint = await session.CheckpointAsync(Snapshot());
                Codec.Envelope envelope = Success(_codec.Encode(Profile, checkpoint.Snapshot,
                    CandidateId, OperationId, NoReferences, NoReferences));
                PlayerProgressPendingUpload pending = await session.PrepareUploadAsync(
                    checkpoint, CandidateId, OperationId, envelope.CopyBytes());
                Assert.That(pending.ContentHash, Is.EqualTo(envelope.ContentHash));
                Assert.That(pending.CopyEnvelope(), Is.EqualTo(envelope.CopyBytes()));
                Assert.That(pending.SnapshotId, Is.EqualTo(envelope.Snapshot.Id));
                await session.CloseAsync();
                session = new PlayerProgressLocalSession(
                    application.Services.GetRequiredService<IVersionedSaveService>(), Profile, 64);
                await session.OpenAsync();
                Assert.That(session.Current.PendingUpload.ContentHash, Is.EqualTo(envelope.ContentHash));
                Assert.That(session.Current.PendingUpload.CopyEnvelope(), Is.EqualTo(envelope.CopyBytes()));
                await session.CloseAsync();
            }
        }

        [TestCase("formatVersion", "2", (int)Codec.Status.UnsupportedVersion)]
        [TestCase("formatVersion", "0", (int)Codec.Status.InvalidData)]
        [TestCase("formatVersion", "1.0", (int)Codec.Status.InvalidData)]
        [TestCase("formatVersion", "1e0", (int)Codec.Status.InvalidData)]
        [TestCase("formatVersion", "01", (int)Codec.Status.InvalidData)]
        [TestCase("formatVersion", "0x1", (int)Codec.Status.InvalidData)]
        [TestCase("formatVersion", "2147483648", (int)Codec.Status.InvalidData)]
        [TestCase("formatVersion", "9999999999999999999999999", (int)Codec.Status.InvalidData)]
        [TestCase("formatVersion", "\"1\"", (int)Codec.Status.InvalidData)]
        [TestCase("candidateId", "\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"", (int)Codec.Status.InvalidData)]
        [TestCase("operationId", "\"00000000000000000000000000000000\"", (int)Codec.Status.InvalidData)]
        [TestCase("snapshotId", "null", (int)Codec.Status.InvalidData)]
        [TestCase("sections", "[]", (int)Codec.Status.InvalidData)]
        [TestCase("sections", "{}", (int)Codec.Status.InvalidData)]
        [TestCase("parents", "null", (int)Codec.Status.InvalidData)]
        [TestCase("selections", "false", (int)Codec.Status.InvalidData)]
        public void Decode_WhenRootFieldIsInvalid_RejectsWithoutPartialEnvelope(
            string field, string replacement, int expected)
        {
            string original = Encode().Value;
            Reject(Decode(ReplaceField(original, field, replacement)), (Codec.Status)expected);
        }

        [TestCase("extra")]
        [TestCase("missing")]
        [TestCase("duplicate")]
        [TestCase("escapedDuplicate")]
        [TestCase("comment")]
        [TestCase("singleQuote")]
        [TestCase("trailingComma")]
        [TestCase("trailingValue")]
        [TestCase("missingComma")]
        [TestCase("bom")]
        public void Decode_WhenJsonGrammarOrPropertiesAreInvalid_Rejects(string scenario)
        {
            string value = Encode().Value;
            switch (scenario)
            {
                case "extra": value = value.Insert(1, "\"extra\":1,"); break;
                case "missing": value = value.Replace("\"parents\":[],", ""); break;
                case "duplicate": value = value.Insert(1, "\"formatVersion\":1,"); break;
                case "escapedDuplicate": value = value.Insert(1, "\"formatVersi\\u006fn\":1,"); break;
                case "comment": value = value.Insert(1, "/*comment*/"); break;
                case "singleQuote": value = value.Replace("\"formatVersion\"", "'formatVersion'"); break;
                case "trailingComma": value = value.Insert(value.Length - 1, ","); break;
                case "trailingValue": value += "{}"; break;
                case "missingComma": value = value.Replace("1,\"profileKey\"", "1\"profileKey\""); break;
                case "bom": value = "\ufeff" + value; break;
            }
            Reject(Decode(value), Codec.Status.InvalidData);
        }

        [TestCase("")]
        [TestCase("AQI")]
        [TestCase("AQI===")]
        [TestCase("AQI ")]
        [TestCase("AR==")]
        [TestCase("AQ-_")]
        [TestCase("====")]
        public void Decode_WhenBase64IsNoncanonicalOrEmpty_Rejects(string base64)
        {
            Reject(Decode(ReplaceField(Encode().Value, "payloadBase64", "\"" + base64 + "\"")),
                Codec.Status.InvalidData);
        }

        [TestCase("id", "\"\"")]
        [TestCase("id", "\" padded\"")]
        [TestCase("id", "\"\\uD800\"")]
        [TestCase("id", "\"\\uDC00\"")]
        [TestCase("id", "\"\\uD800a\"")]
        [TestCase("schemaVersion", "0")]
        [TestCase("schemaVersion", "true")]
        [TestCase("payloadBase64", "null")]
        public void Decode_WhenSectionIsInvalid_Rejects(string field, string replacement)
        {
            string value = Encode().Value;
            Reject(Decode(ReplaceField(value, field, replacement)), Codec.Status.InvalidData);
        }

        [Test]
        public void Decode_WhenSurrogatePairIsEscaped_PreservesUnicode()
        {
            string value = Encode().Value.Replace("\"opaque\"", "\"\\ud83d\\ude00\"");
            Assert.That(Success(Decode(value)).Snapshot.Sections[0].Id, Is.EqualTo("😀"));
            Reject(Decode(Encode().Value.Replace("opaque", "\ud800")), Codec.Status.InvalidData);
        }

        [Test]
        public void Decode_WhenSectionPropertiesOrIdentityRepeat_Rejects()
        {
            string value = Encode().Value;
            string section = SectionJson("opaque");
            Reject(Decode(value.Replace(section, section + "," + section)), Codec.Status.InvalidData);
            Reject(Decode(value.Replace(section, section.Insert(1, "\"extra\":1,"))), Codec.Status.InvalidData);
            value = value.Replace("\"id\":", "\"id\":\"other\",\"id\":");
            Reject(Decode(value), Codec.Status.InvalidData);
        }

        [Test]
        public void Decode_WhenProfileOrProviderKeyDiffers_Rejects()
        {
            string value = Encode().Value;
            Reject(_codec.Decode(Profile, Reader.CandidatePrefix + OperationId, value), Codec.Status.IdentityMismatch);
            Reject(_codec.Decode(Profile, CandidateId, value), Codec.Status.IdentityMismatch);
            PlayerProgressProfile other = new PlayerProgressProfile("test", "ugs", "other", Profile.Kind);
            Reject(_codec.Decode(other, Reader.CandidatePrefix + CandidateId, value), Codec.Status.IdentityMismatch);
            PlayerProgressProfile guest = new PlayerProgressProfile("test", "ugs", "player",
                PlayerProgressProfileKind.Guest);
            Reject(_codec.Decode(guest, Reader.CandidatePrefix + CandidateId, value), Codec.Status.IdentityMismatch);
        }

        [Test]
        public void Codec_WhenDecodedPayloadBudgetIsExact_AcceptsAndRejectsOneByteLess()
        {
            Codec.Envelope envelope = Encode(new PlayerProgressSection("opaque", 1, new byte[33]));
            Success(new Codec(33).Decode(Profile, Reader.CandidatePrefix + CandidateId, envelope.Value));
            Reject(new Codec(32).Decode(Profile, Reader.CandidatePrefix + CandidateId, envelope.Value),
                Codec.Status.LimitExceeded);
            Reject(new Codec(32).Encode(Profile, envelope.Snapshot, CandidateId, OperationId,
                NoReferences, NoReferences), Codec.Status.LimitExceeded);
        }

        [Test]
        public void Decode_WhenEncodedStringBudgetIsExact_MatchesReaderBoundary()
        {
            Codec.Envelope envelope = Encode();
            int padding = Codec.MaximumBytes - envelope.EncodedByteCount;
            string exact = envelope.Value + new string(' ', padding);
            Codec.Envelope admitted = Success(Decode(exact));
            Assert.That(admitted.EncodedByteCount, Is.EqualTo(Codec.MaximumBytes));
            Assert.That(admitted.EncodedByteCount, Is.EqualTo(
                Encoding.UTF8.GetByteCount("\"" + exact.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"")));
            Assert.That(admitted.CopyBytes().Length, Is.LessThan(PlayerProgressPendingUpload.MaximumEnvelopeBytes));
            Reject(Decode(exact + " "), Codec.Status.LimitExceeded);
            Reject(Decode(new string(' ', Codec.MaximumBytes + 1)), Codec.Status.LimitExceeded);
            Reject(Decode(new string('界', Codec.MaximumBytes / 2)), Codec.Status.LimitExceeded);
        }

        [Test]
        public void Codec_WhenEscapingPushesValueOverWireBudget_RejectsEvenThoughRawBytesFit()
        {
            Codec.Envelope encoded = Encode();
            string source = encoded.Value + new string('\n', (Codec.MaximumBytes - encoded.EncodedByteCount) / 2 + 1);
            Assert.That(Encoding.UTF8.GetByteCount(source), Is.LessThan(Codec.MaximumBytes));
            Reject(Decode(source), Codec.Status.LimitExceeded);
            PlayerProgressCloudReference[] references = new PlayerProgressCloudReference[16];
            for (int index = 0; index < references.Length; index++)
            {
                references[index] = Reference(index + 1, writeLock: new string('"', 4096));
            }
            Reject(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId, references, NoReferences),
                Codec.Status.LimitExceeded);
        }

        [Test]
        public void Decode_WhenSectionsExceedLimit_RejectsButAccepts128OpaqueSections()
        {
            List<string> sections = new List<string>();
            for (int index = 0; index < 128; index++)
            {
                sections.Add(SectionJson("section." + index.ToString(CultureInfo.InvariantCulture)));
            }
            string value = ReplaceField(Encode().Value, "sections", "[" + string.Join(",", sections) + "]");
            Success(Decode(value));
            sections.Add(SectionJson("excess"));
            value = ReplaceField(Encode().Value, "sections", "[" + string.Join(",", sections) + "]");
            Reject(Decode(value), Codec.Status.LimitExceeded);
        }

        [Test]
        public void Decode_WhenDepthOrTokenBudgetIsExceeded_RejectsBeforeMaterialization()
        {
            Reject(Decode(new string('[', 18) + "0" + new string(']', 18)), Codec.Status.LimitExceeded);
            Reject(Decode("[" + string.Join(",", new string[8193]).Replace(",", "0,") + "0]"),
                Codec.Status.LimitExceeded);
        }

        [Test]
        public void Codec_WhenReferencesAreDuplicateForeignOrSelf_Rejects()
        {
            PlayerProgressCloudReference reference = Reference(1);
            Reject(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                new[] { reference }, new[] { reference }), Codec.Status.InvalidData);
            PlayerProgressCloudReference conflicting = new PlayerProgressCloudReference(Profile.StorageKey,
                reference.CandidateId, reference.SnapshotId, new string('f', 64), "different-lock");
            Reject(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                new[] { reference, conflicting }, NoReferences), Codec.Status.InvalidData);
            PlayerProgressProfile other = new PlayerProgressProfile("test", "ugs", "other", Profile.Kind);
            PlayerProgressCloudReference foreign = new PlayerProgressCloudReference(other.StorageKey,
                reference.CandidateId, reference.SnapshotId, reference.ContentHash, reference.WriteLock);
            Reject(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                new[] { foreign }, NoReferences), Codec.Status.IdentityMismatch);
            PlayerProgressCloudReference self = new PlayerProgressCloudReference(Profile.StorageKey,
                CandidateId, SnapshotId, new string('d', 64), "lock");
            Reject(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                NoReferences, new[] { self }), Codec.Status.InvalidData);
            PlayerProgressCloudReference previous = new PlayerProgressCloudReference(Profile.StorageKey,
                CandidateId, OperationId, new string('d', 64), "lock");
            Success(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                new[] { previous }, NoReferences));
        }

        [TestCase("contentHash", "\"bad\"")]
        [TestCase("candidateId", "null")]
        [TestCase("snapshotId", "\"00000000000000000000000000000000\"")]
        [TestCase("writeLock", "\" \"")]
        [TestCase("profileKey", "\"wrong\"")]
        public void Decode_WhenReferenceFieldIsMalformed_Rejects(string field, string replacement)
        {
            Codec.Envelope encoded = Success(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                new[] { Reference(1) }, NoReferences));
            int start = encoded.Value.IndexOf("\"parents\":[", StringComparison.Ordinal);
            string prefix = encoded.Value.Substring(0, start);
            string references = encoded.Value.Substring(start);
            Reject(Decode(prefix + ReplaceField(references, field, replacement)), Codec.Status.InvalidData);
        }

        [Test]
        public void Decode_WhenReferenceRepeatsOrHasUnknownProperty_Rejects()
        {
            string value = Success(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                new[] { Reference(1) }, NoReferences)).Value;
            string parent = ReferenceJson(Reference(1));
            Reject(Decode(ReplaceField(value, "selections", "[" + parent + "]")), Codec.Status.InvalidData);
            Reject(Decode(value.Replace(parent, parent.Insert(1, "\"extra\":1,"))), Codec.Status.InvalidData);
        }

        [Test]
        public void Codec_WhenCombinedReferenceCountExceeds32_Rejects()
        {
            List<PlayerProgressCloudReference> references = new List<PlayerProgressCloudReference>();
            for (int index = 1; index <= 32; index++)
            {
                references.Add(Reference(index));
            }
            Codec.Envelope admitted = Success(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                references, NoReferences));
            string value = ReplaceField(admitted.Value, "selections", "[" + ReferenceJson(Reference(33)) + "]");
            Reject(Decode(value), Codec.Status.LimitExceeded);
            Reject(_codec.Encode(Profile, Snapshot(), CandidateId, OperationId,
                references, new[] { Reference(33) }), Codec.Status.LimitExceeded);
        }

        private static string SectionJson(string id)
        {
            return "{\"id\":\"" + id + "\",\"schemaVersion\":1,\"payloadBase64\":\"AQI=\"}";
        }

        private static string ReferenceJson(PlayerProgressCloudReference reference)
        {
            return "{\"profileKey\":\"" + reference.ProfileKey + "\",\"candidateId\":\"" + reference.CandidateId +
                "\",\"snapshotId\":\"" + reference.SnapshotId + "\",\"contentHash\":\"" + reference.ContentHash +
                "\",\"writeLock\":\"" + reference.WriteLock + "\"}";
        }

        // Mutate only generated fixture values. This is not a production JSON parser.
        private static string ReplaceField(string value, string field, string replacement)
        {
            string marker = "\"" + field + "\":";
            int start = value.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            Assert.That(start, Is.GreaterThanOrEqualTo(marker.Length));
            int end = start;
            if (value[start] == '"')
            {
                end = value.IndexOf('"', start + 1) + 1;
            }
            else if (value[start] == '[')
            {
                end = value.IndexOf(']', start) + 1;
            }
            else
            {
                while (end < value.Length && value[end] != ',' && value[end] != '}')
                {
                    end++;
                }
            }
            return value.Substring(0, start) + replacement + value.Substring(end);
        }

        private Codec.Envelope Encode(PlayerProgressSection section = null)
        {
            return Success(_codec.Encode(Profile, Snapshot(section), CandidateId, OperationId,
                NoReferences, NoReferences));
        }

        private Codec.Result Decode(string value)
        {
            return _codec.Decode(Profile, Reader.CandidatePrefix + CandidateId, value);
        }

        private static PlayerProgressSnapshot Snapshot(PlayerProgressSection section = null)
        {
            return new PlayerProgressSnapshot(SnapshotId,
                new[] { section ?? new PlayerProgressSection("opaque", 1, new byte[] { 1, 2 }) });
        }

        private static PlayerProgressCloudReference Reference(int number, string writeLock = "lock")
        {
            return new PlayerProgressCloudReference(Profile.StorageKey,
                number.ToString("x32", CultureInfo.InvariantCulture), OperationId, new string('d', 64), writeLock);
        }

        private static Codec.Envelope Success(Codec.Result result)
        {
            Assert.That(result.State, Is.EqualTo(Codec.Status.Succeeded));
            Assert.That(result.Value, Is.Not.Null);
            return result.Value;
        }

        private static void Reject(Codec.Result result, Codec.Status expected)
        {
            Assert.That(result.State, Is.EqualTo(expected));
            Assert.That(result.Value, Is.Null);
        }

        private static string Hash(string value)
        {
            using (SHA256 hash = SHA256.Create())
            {
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value)))
                    .Replace("-", "").ToLowerInvariant();
            }
        }

        private sealed class SaveSerializer : ISaveSerializer
        {
            public byte[] Serialize<TValue>(TValue value)
            {
                return Encoding.UTF8.GetBytes(JsonUtility.ToJson(value));
            }

            public TValue Deserialize<TValue>(byte[] bytes)
            {
                return JsonUtility.FromJson<TValue>(Encoding.UTF8.GetString(bytes));
            }
        }

        private sealed class MemoryStorage : ISaveStorage
        {
            private readonly Dictionary<string, byte[]> _values = new Dictionary<string, byte[]>();

            public Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                _values[key] = (byte[])data.Clone();
                return Task.CompletedTask;
            }

            public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default)
            {
                return TryReadAsync(key, cancellationToken);
            }

            public Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(_values.TryGetValue(key, out byte[] bytes) ? (byte[])bytes.Clone() : null);
            }

            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(_values.ContainsKey(key));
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
