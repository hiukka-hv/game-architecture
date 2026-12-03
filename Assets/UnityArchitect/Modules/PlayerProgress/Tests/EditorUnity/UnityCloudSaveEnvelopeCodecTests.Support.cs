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

namespace UnityArchitect.Platforms.Unity.PlayerProgress.Tests
{
    public sealed partial class UnityCloudSaveEnvelopeCodecTests
    {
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
