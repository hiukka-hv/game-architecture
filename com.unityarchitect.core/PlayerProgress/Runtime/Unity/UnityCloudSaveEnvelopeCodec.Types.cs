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
    internal sealed partial class UnityCloudSaveEnvelopeCodec
    {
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
    }
}
