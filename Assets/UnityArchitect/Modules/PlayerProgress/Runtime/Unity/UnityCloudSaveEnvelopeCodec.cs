using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityArchitect.Systems.PlayerProgress;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>Bounded wire conversion only; authentication and gameplay validation belong to the caller.</summary>
    internal sealed class UnityCloudSaveEnvelopeCodec
    {
        internal const int MaximumBytes = 128 * 1024;
        private const int MaximumReferences = 32;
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
                reader.MaxDepth = 16;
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
            RequireLimit(sections.Count <= 128);
            JArray parents = Array(root, "parents");
            JArray selections = Array(root, "selections");
            RequireLimit((long)parents.Count + selections.Count <= MaximumReferences);
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            PlayerProgressCloudReference[] parentValues = DecodeReferences(
                parents, profileKey, candidateId, snapshotId, identities);
            PlayerProgressCloudReference[] selectionValues = DecodeReferences(
                selections, profileKey, candidateId, snapshotId, identities);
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
            return new Envelope(value, StrictUtf8.GetBytes(value), encodedCount, profileKey,
                candidateId, operationId, new PlayerProgressSnapshot(snapshotId, sectionValues),
                parentValues, selectionValues);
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

        private static void RequirePlayer(PlayerProgressProfile profile)
        {
            if (profile == null || profile.Kind != PlayerProgressProfileKind.Player)
            {
                throw new Rejection(Status.IdentityMismatch);
            }
        }

        private static void RequireId(string value)
        {
            Require(value != null && value.Length == 32 && value == value.ToLowerInvariant() &&
                Guid.TryParseExact(value, "N", out Guid id) && id != Guid.Empty);
        }

        private static JObject Object(JToken token)
        {
            Require(token is JObject);
            return (JObject)token;
        }

        private static JArray Array(JObject value, string name)
        {
            Require(value[name] is JArray);
            return (JArray)value[name];
        }

        private static string Text(JObject value, string name)
        {
            Require(value[name]?.Type == JTokenType.String);
            string text = (string)value[name];
            StrictUtf8.GetByteCount(text);
            return text;
        }

        private static int Integer(JObject value, string name)
        {
            Require(value[name]?.Type == JTokenType.Integer);
            long number = (long)value[name];
            Require(number >= int.MinValue && number <= int.MaxValue);
            return (int)number;
        }

        private static void Fields(JObject value, params string[] names)
        {
            Require(value.Count == names.Length);
            foreach (string name in names)
            {
                Require(value.Property(name, StringComparison.Ordinal) != null);
            }
        }

        private static Result Capture(Func<Envelope> action)
        {
            try
            {
                return new Result(Status.Succeeded, action());
            }
            catch (Rejection exception)
            {
                return new Result(exception.State, null);
            }
            catch (Exception exception) when (exception is JsonException || exception is ArgumentException ||
                exception is FormatException || exception is OverflowException)
            {
                return new Result(Status.InvalidData, null);
            }
        }

        private static void Require(bool condition)
        {
            if (!condition)
            {
                throw new Rejection(Status.InvalidData);
            }
        }

        private static void RequireLimit(bool condition)
        {
            if (!condition)
            {
                throw new Rejection(Status.LimitExceeded);
            }
        }

        internal enum Status
        {
            Succeeded,
            InvalidData,
            UnsupportedVersion,
            IdentityMismatch,
            LimitExceeded
        }

        internal sealed class Result
        {
            internal Result(Status state, Envelope envelope)
            {
                State = state;
                Value = envelope;
            }

            internal Status State { get; }
            internal Envelope Value { get; }
        }

        internal sealed class Envelope
        {
            private readonly byte[] _bytes;

            internal Envelope(string value, byte[] bytes, int encodedByteCount, string profileKey,
                string candidateId, string operationId, PlayerProgressSnapshot snapshot,
                PlayerProgressCloudReference[] parents, PlayerProgressCloudReference[] selections)
            {
                Value = value;
                _bytes = bytes;
                EncodedByteCount = encodedByteCount;
                ProfileKey = profileKey;
                CandidateId = candidateId;
                OperationId = operationId;
                Snapshot = snapshot;
                Parents = System.Array.AsReadOnly(parents);
                Selections = System.Array.AsReadOnly(selections);
                using (SHA256 hash = SHA256.Create())
                {
                    StringBuilder text = new StringBuilder(64);
                    foreach (byte part in hash.ComputeHash(bytes))
                    {
                        text.Append(part.ToString("x2", CultureInfo.InvariantCulture));
                    }
                    ContentHash = text.ToString();
                }
            }

            internal string Value { get; }
            internal string ContentHash { get; }
            internal string ProfileKey { get; }
            internal string CandidateId { get; }
            internal string OperationId { get; }
            internal int EncodedByteCount { get; }
            internal PlayerProgressSnapshot Snapshot { get; }
            internal IReadOnlyList<PlayerProgressCloudReference> Parents { get; }
            internal IReadOnlyList<PlayerProgressCloudReference> Selections { get; }
            internal byte[] CopyBytes() => (byte[])_bytes.Clone();
        }

        private sealed class Rejection : Exception
        {
            internal Rejection(Status state)
            {
                State = state;
            }

            internal Status State { get; }
        }

        // Json.NET accepts non-JSON extensions. Bound and check the strict v1 grammar before creating its DOM.
        // V1 has only Int32 numerical fields; fractions/exponents are not valid field representations.
        private sealed class SyntaxGuard
        {
            private readonly string _text;
            private int _position;
            private int _tokens;

            internal SyntaxGuard(string text)
            {
                _text = text;
            }

            internal void Validate()
            {
                Value(0);
                WhiteSpace();
                Require(_position == _text.Length);
            }

            private void Value(int depth)
            {
                RequireLimit(depth <= 16 && ++_tokens <= 8192);
                WhiteSpace();
                Require(_position < _text.Length);
                char first = _text[_position];
                if (first == '{' || first == '[')
                {
                    bool isObject = first == '{';
                    _position++;
                    WhiteSpace();
                    char end = isObject ? '}' : ']';
                    if (Take(end))
                    {
                        return;
                    }
                    do
                    {
                        if (isObject)
                        {
                            RequireLimit(++_tokens <= 8192);
                            String();
                            WhiteSpace();
                            Require(Take(':'));
                        }
                        Value(depth + 1);
                        WhiteSpace();
                        if (Take(end))
                        {
                            return;
                        }
                        Require(Take(','));
                        WhiteSpace();
                    } while (true);
                }
                if (first == '"')
                {
                    String();
                    return;
                }
                if (first == 't' || first == 'f' || first == 'n')
                {
                    string literal = first == 't' ? "true" : first == 'f' ? "false" : "null";
                    foreach (char character in literal)
                    {
                        Require(Take(character));
                    }
                    return;
                }
                Take('-');
                int start = _position;
                Require(_position < _text.Length && _text[_position] >= '0' && _text[_position] <= '9');
                bool isZero = Take('0');
                if (!isZero)
                {
                    while (_position < _text.Length && _text[_position] >= '0' && _text[_position] <= '9')
                    {
                        _position++;
                    }
                }
                Require(_position - start <= 10);
            }

            private void String()
            {
                Require(Take('"'));
                bool hasHighSurrogate = false;
                while (_position < _text.Length)
                {
                    char character = _text[_position++];
                    if (character == '"')
                    {
                        Require(!hasHighSurrogate);
                        return;
                    }
                    Require(character >= 32);
                    if (character == '\\')
                    {
                        Require(_position < _text.Length);
                        character = _text[_position++];
                        if (character == 'u')
                        {
                            int code = 0;
                            for (int index = 0; index < 4; index++)
                            {
                                Require(_position < _text.Length && Uri.IsHexDigit(_text[_position]));
                                char digit = _text[_position++];
                                code = code * 16 + (digit <= '9' ? digit - '0' :
                                    char.ToLowerInvariant(digit) - 'a' + 10);
                            }
                            character = (char)code;
                        }
                        else
                        {
                            Require("\"\\/bfnrt".IndexOf(character) >= 0);
                        }
                    }
                    if (hasHighSurrogate)
                    {
                        Require(char.IsLowSurrogate(character));
                        hasHighSurrogate = false;
                    }
                    else
                    {
                        Require(!char.IsLowSurrogate(character));
                        hasHighSurrogate = char.IsHighSurrogate(character);
                    }
                }
                Require(false);
            }

            private bool Take(char expected)
            {
                if (_position >= _text.Length || _text[_position] != expected)
                {
                    return false;
                }
                _position++;
                return true;
            }

            private void WhiteSpace()
            {
                while (_position < _text.Length && " \t\r\n".IndexOf(_text[_position]) >= 0)
                {
                    _position++;
                }
            }
        }
    }
}
