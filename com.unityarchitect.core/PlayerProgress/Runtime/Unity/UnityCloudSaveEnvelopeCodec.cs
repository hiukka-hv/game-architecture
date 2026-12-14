using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityArchitect.Systems.PlayerProgress;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>Bounded wire conversion only; authentication and gameplay validation belong to the caller.</summary>
    internal sealed partial class UnityCloudSaveEnvelopeCodec
    {
        internal const int MaximumBytes = 128 * 1024;
        private const int MaximumReferences = 32;
        private const int MaximumSections = 128;
        private const int MaximumJsonDepth = 16;
        private const int MaximumJsonTokens = 8192;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private readonly int _maximumDecodedBytes;
        private readonly int _maximumEnvelopeBytes;

        internal UnityCloudSaveEnvelopeCodec(int maximumDecodedBytes)
            : this(UnityCloudSaveCapacityOptions.Legacy(maximumDecodedBytes))
        {
        }

        internal UnityCloudSaveEnvelopeCodec(UnityCloudSaveCapacityOptions options)
        {
            Capacity = (options ?? throw new ArgumentNullException(nameof(options))).Capacity;
            _maximumDecodedBytes = Capacity.MaximumPayloadBytes;
            _maximumEnvelopeBytes = Capacity.MaximumEnvelopeBytes;
        }

        internal PlayerProgressCloudCapacity Capacity { get; }

        internal Result Encode(PlayerProgressProfile profile, PlayerProgressSnapshot snapshot,
            string candidateId, string operationId, IReadOnlyList<PlayerProgressCloudReference> parents,
            IReadOnlyList<PlayerProgressCloudReference> selections)
        {
            return Capture(() =>
            {
                RequirePlayer(profile);
                Require(snapshot != null && parents != null && selections != null);
                RequireId(candidateId);
                RequireId(operationId);
                RequireLimit((long)parents.Count + selections.Count <= MaximumReferences);
                long decodedBytes = 0;
                foreach (PlayerProgressSection section in snapshot.Sections)
                {
                    decodedBytes += section.PayloadSize;
                }
                RequireLimit(decodedBytes <= _maximumDecodedBytes);
                HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
                JArray parentValues = EncodeReferences(parents, profile.StorageKey,
                    candidateId, snapshot.Id, identities);
                JArray selectionValues = EncodeReferences(selections, profile.StorageKey,
                    candidateId, snapshot.Id, identities);
                JArray sections = new JArray();
                foreach (PlayerProgressSection section in snapshot.Sections)
                {
                    StrictUtf8.GetByteCount(section.Id);
                    sections.Add(new JObject
                    {
                        ["id"] = section.Id,
                        ["schemaVersion"] = section.SchemaVersion,
                        ["payloadBase64"] = Convert.ToBase64String(section.CopyPayload())
                    });
                }
                JObject root = new JObject
                {
                    ["formatVersion"] = 1,
                    ["profileKey"] = profile.StorageKey,
                    ["candidateId"] = candidateId,
                    ["operationId"] = operationId,
                    ["snapshotId"] = snapshot.Id,
                    ["sections"] = sections,
                    ["parents"] = parentValues,
                    ["selections"] = selectionValues
                };
                // Inputs are count/size bounded before creating this bounded intermediate JSON tree.
                string value = root.ToString(Formatting.None);
                return DecodeCore(profile, UnityCloudSaveCandidateReader.CandidatePrefix + candidateId, value);
            });
        }

        internal Result Decode(PlayerProgressProfile expectedProfile, string providerKey, string value)
        {
            return Capture(() => DecodeCore(expectedProfile, providerKey, value));
        }

        private Envelope DecodeCore(PlayerProgressProfile profile, string providerKey, string value)
        {
            RequirePlayer(profile);
            Require(value != null);
            RequireLimit(value.Length <= _maximumEnvelopeBytes);
            int byteCount = StrictUtf8.GetByteCount(value);
            RequireLimit(byteCount <= _maximumEnvelopeBytes);
            // Match the reader's budget on the REST string value, not only the inner JSON bytes.
            int encodedCount = StrictUtf8.GetByteCount(new JValue(value).ToString(Formatting.None));
            RequireLimit(encodedCount <= _maximumEnvelopeBytes);
            new SyntaxGuard(value).Validate();
            JObject root;
            using (JsonTextReader reader = new JsonTextReader(new StringReader(value)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.MaxDepth = MaximumJsonDepth;
                root = JObject.Load(reader, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
            }
            Fields(root, "formatVersion", "profileKey", "candidateId", "operationId",
                "snapshotId", "sections", "parents", "selections");
            int version = Integer(root, "formatVersion");
            if (version > 1)
            {
                throw new Rejection(Status.UnsupportedVersion);
            }
            Require(version == 1);
            string profileKey = Text(root, "profileKey");
            string candidateId = Text(root, "candidateId");
            string operationId = Text(root, "operationId");
            string snapshotId = Text(root, "snapshotId");
            RequireId(candidateId);
            RequireId(operationId);
            RequireId(snapshotId);
            if (profileKey != profile.StorageKey ||
                providerKey != UnityCloudSaveCandidateReader.CandidatePrefix + candidateId)
            {
                throw new Rejection(Status.IdentityMismatch);
            }
            JArray sections = Array(root, "sections");
            Require(sections.Count > 0);
            RequireLimit(sections.Count <= MaximumSections);
            JArray parents = Array(root, "parents");
            JArray selections = Array(root, "selections");
            RequireLimit((long)parents.Count + selections.Count <= MaximumReferences);
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            PlayerProgressCloudReference[] parentValues = DecodeReferences(
                parents, profileKey, candidateId, snapshotId, identities);
            PlayerProgressCloudReference[] selectionValues = DecodeReferences(
                selections, profileKey, candidateId, snapshotId, identities);
            List<PlayerProgressSection> sectionValues = DecodeSections(sections);
            return new Envelope(value, StrictUtf8.GetBytes(value), encodedCount, profileKey,
                candidateId, operationId, new PlayerProgressSnapshot(snapshotId, sectionValues),
                parentValues, selectionValues);
        }

        private List<PlayerProgressSection> DecodeSections(JArray sections)
        {
            List<PlayerProgressSection> sectionValues = new List<PlayerProgressSection>();
            HashSet<string> sectionIds = new HashSet<string>(StringComparer.Ordinal);
            long decodedBytes = 0;
            foreach (JToken token in sections)
            {
                JObject section = Object(token);
                Fields(section, "id", "schemaVersion", "payloadBase64");
                string id = Text(section, "id");
                Require(sectionIds.Add(id));
                string base64 = Text(section, "payloadBase64");
                Require(base64.Length > 0 && base64.Length % 4 == 0);
                int padding = base64.EndsWith("==", StringComparison.Ordinal) ? 2 :
                    base64.EndsWith("=", StringComparison.Ordinal) ? 1 : 0;
                decodedBytes += (long)base64.Length / 4 * 3 - padding;
                RequireLimit(decodedBytes <= _maximumDecodedBytes);
                byte[] payload = Convert.FromBase64String(base64);
                Require(Convert.ToBase64String(payload) == base64);
                sectionValues.Add(new PlayerProgressSection(id, Integer(section, "schemaVersion"), payload));
            }
            return sectionValues;
        }

        private static JArray EncodeReferences(IReadOnlyList<PlayerProgressCloudReference> references,
            string profileKey, string candidateId, string snapshotId, HashSet<string> identities)
        {
            List<PlayerProgressCloudReference> ordered = new List<PlayerProgressCloudReference>(references);
            foreach (PlayerProgressCloudReference reference in ordered)
            {
                ValidateReference(reference, profileKey, candidateId, snapshotId, identities);
            }
            ordered.Sort((left, right) =>
            {
                int comparison = string.CompareOrdinal(left.CandidateId, right.CandidateId);
                return comparison != 0 ? comparison : string.CompareOrdinal(left.SnapshotId, right.SnapshotId);
            });
            JArray result = new JArray();
            foreach (PlayerProgressCloudReference reference in ordered)
            {
                result.Add(new JObject
                {
                    ["profileKey"] = reference.ProfileKey,
                    ["candidateId"] = reference.CandidateId,
                    ["snapshotId"] = reference.SnapshotId,
                    ["contentHash"] = reference.ContentHash,
                    ["writeLock"] = reference.WriteLock
                });
            }
            return result;
        }

        private static PlayerProgressCloudReference[] DecodeReferences(JArray values, string profileKey,
            string candidateId, string snapshotId, HashSet<string> identities)
        {
            PlayerProgressCloudReference[] result = new PlayerProgressCloudReference[values.Count];
            for (int index = 0; index < values.Count; index++)
            {
                JObject value = Object(values[index]);
                Fields(value, "profileKey", "candidateId", "snapshotId", "contentHash", "writeLock");
                result[index] = new PlayerProgressCloudReference(Text(value, "profileKey"),
                    Text(value, "candidateId"), Text(value, "snapshotId"),
                    Text(value, "contentHash"), Text(value, "writeLock"));
                ValidateReference(result[index], profileKey, candidateId, snapshotId, identities);
            }
            return result;
        }

        private static void ValidateReference(PlayerProgressCloudReference reference, string profileKey,
            string candidateId, string snapshotId, HashSet<string> identities)
        {
            Require(reference != null);
            if (reference.ProfileKey != profileKey)
            {
                throw new Rejection(Status.IdentityMismatch);
            }
            StrictUtf8.GetByteCount(reference.WriteLock);
            Require(reference.CandidateId != candidateId || reference.SnapshotId != snapshotId);
            // One historical identity cannot appear twice, even with a conflicting hash or lock.
            Require(identities.Add(reference.CandidateId + reference.SnapshotId));
        }
    }
}
