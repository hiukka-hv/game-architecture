using System;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress
{
    public sealed partial class PlayerProgressLocalSession
    {
        private JournalDocument Capture(PlayerProgressCheckpoint state)
        {
            SectionDocument[] sections = new SectionDocument[state.Snapshot.Sections.Count];
            for (int index = 0; index < sections.Length; index++)
            {
                PlayerProgressSection section = state.Snapshot.Sections[index];
                sections[index] = new SectionDocument
                {
                    Id = section.Id,
                    SchemaVersion = section.SchemaVersion,
                    Payload = Convert.ToBase64String(section.CopyPayload())
                };
            }
            return new JournalDocument
            {
                ProtocolVersion = JournalSchema,
                ProfileKey = Profile.StorageKey,
                Revision = state.Revision,
                AcknowledgedRevision = state.AcknowledgedRevision,
                CloudRevision = state.CloudRevision,
                CloudSnapshotId = state.CloudSnapshotId,
                SnapshotId = state.Snapshot.Id,
                Sections = sections,
                CloudReference = CaptureReference(state.CloudReference),
                PendingUpload = CaptureUpload(state.PendingUpload)
            };
        }

        private PlayerProgressCheckpoint Restore(JournalDocument document, int storedSchema)
        {
            if (document == null || (storedSchema != 1 && storedSchema != JournalSchema) ||
                document.ProtocolVersion != storedSchema ||
                (storedSchema == 1 && ((document.CloudReference != null && document.CloudReference.Length != 0) ||
                    (document.PendingUpload != null && document.PendingUpload.Length != 0))) ||
                document.ProfileKey != Profile.StorageKey || document.Revision < 1 ||
                document.AcknowledgedRevision < 0 || document.AcknowledgedRevision > document.Revision ||
                document.Sections == null || document.Sections.Length == 0 || document.Sections.Length > MaximumSections)
            {
                throw new InvalidOperationException("Invalid or foreign player progress journal.");
            }
            bool hasBaseline = document.AcknowledgedRevision > 0;
            if (hasBaseline)
            {
                if (string.IsNullOrWhiteSpace(document.CloudRevision) ||
                    document.CloudRevision.Length > MaximumCloudRevisionLength ||
                    !Guid.TryParseExact(document.CloudSnapshotId, "N", out Guid baselineId) ||
                    baselineId == Guid.Empty ||
                    (document.AcknowledgedRevision == document.Revision &&
                        document.CloudSnapshotId != document.SnapshotId))
                {
                    throw new InvalidOperationException("Invalid cloud baseline.");
                }
            }
            else if (!string.IsNullOrEmpty(document.CloudRevision) || !string.IsNullOrEmpty(document.CloudSnapshotId))
            {
                throw new InvalidOperationException("Unacknowledged journal contains a cloud baseline.");
            }
            PlayerProgressSection[] sections = new PlayerProgressSection[document.Sections.Length];
            long bytes = 0;
            for (int index = 0; index < sections.Length; index++)
            {
                SectionDocument section = document.Sections[index];
                if (section == null || string.IsNullOrEmpty(section.Payload))
                {
                    throw new InvalidOperationException("Invalid or oversized section.");
                }
                if (section.Payload.Length > ((_maximumPayloadBytes + 2L) / 3) * 4)
                {
                    throw new PlayerProgressCapacityExceededException(
                        PlayerProgressCapacityKind.LocalPayload, _maximumPayloadBytes);
                }
                byte[] payload = Convert.FromBase64String(section.Payload);
                bytes += payload.Length;
                if (bytes > _maximumPayloadBytes)
                {
                    throw new PlayerProgressCapacityExceededException(
                        PlayerProgressCapacityKind.LocalPayload, _maximumPayloadBytes);
                }
                sections[index] = new PlayerProgressSection(section.Id, section.SchemaVersion, payload);
            }
            PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(document.SnapshotId, sections);
            PlayerProgressCloudReference reference = RestoreReference(document.CloudReference);
            if (reference != null && (!hasBaseline || reference.ProfileKey != Profile.StorageKey ||
                reference.WriteLock != document.CloudRevision || reference.SnapshotId != document.CloudSnapshotId))
            {
                throw new InvalidOperationException("Cloud reference does not match the journal baseline.");
            }
            PlayerProgressPendingUpload upload = RestoreUpload(document.PendingUpload);
            if (upload != null && (Profile.Kind != PlayerProgressProfileKind.Player ||
                upload.ProfileKey != Profile.StorageKey || upload.Revision > document.Revision ||
                upload.Revision <= document.AcknowledgedRevision ||
                ((upload.Revision == document.Revision) != (upload.SnapshotId == document.SnapshotId)) ||
                (hasBaseline && reference == null) || !SameReference(upload.ExpectedReference, reference)))
            {
                throw new InvalidOperationException("Pending upload does not match the journal checkpoint or baseline.");
            }
            return new PlayerProgressCheckpoint(_sessionIdentity, document.Revision,
                document.AcknowledgedRevision, document.CloudRevision, document.CloudSnapshotId, snapshot,
                reference, upload);
        }

        private static ReferenceDocument[] CaptureReference(PlayerProgressCloudReference reference)
        {
            // Zero-or-one arrays preserve absence with Unity's inline class serializer as well as Newtonsoft.
            return reference == null ? Array.Empty<ReferenceDocument>() : new[] { new ReferenceDocument
            {
                ProfileKey = reference.ProfileKey,
                CandidateId = reference.CandidateId,
                SnapshotId = reference.SnapshotId,
                ContentHash = reference.ContentHash,
                WriteLock = reference.WriteLock
            } };
        }

        private static PlayerProgressCloudReference RestoreReference(ReferenceDocument[] documents)
        {
            if (documents == null || documents.Length == 0)
            {
                return null;
            }
            if (documents.Length != 1 || documents[0] == null)
            {
                throw new InvalidOperationException("Expected one cloud reference or none.");
            }
            ReferenceDocument document = documents[0];
            return new PlayerProgressCloudReference(document.ProfileKey, document.CandidateId,
                document.SnapshotId, document.ContentHash, document.WriteLock);
        }

        private static UploadDocument[] CaptureUpload(PlayerProgressPendingUpload upload)
        {
            return upload == null ? Array.Empty<UploadDocument>() : new[] { new UploadDocument
            {
                ProfileKey = upload.ProfileKey,
                CandidateId = upload.CandidateId,
                OperationId = upload.OperationId,
                SnapshotId = upload.SnapshotId,
                Revision = upload.Revision,
                Envelope = Convert.ToBase64String(upload.CopyEnvelope()),
                ContentHash = upload.ContentHash,
                ExpectedReference = CaptureReference(upload.ExpectedReference),
                State = (int)upload.State
            } };
        }

        private PlayerProgressPendingUpload RestoreUpload(UploadDocument[] documents)
        {
            if (documents == null || documents.Length == 0)
            {
                return null;
            }
            if (documents.Length != 1 || documents[0] == null)
            {
                throw new InvalidOperationException("Expected one pending upload or none.");
            }
            UploadDocument document = documents[0];
            if (string.IsNullOrEmpty(document.Envelope))
            {
                throw new InvalidOperationException("Invalid pending upload.");
            }
            if (document.Envelope.Length > ((_maximumEnvelopeBytes + 2L) / 3) * 4)
            {
                throw new PlayerProgressCapacityExceededException(
                    PlayerProgressCapacityKind.PendingEnvelope, _maximumEnvelopeBytes);
            }
            PlayerProgressPendingUpload upload = new PlayerProgressPendingUpload(document.ProfileKey,
                document.CandidateId, document.OperationId, document.SnapshotId, document.Revision,
                Convert.FromBase64String(document.Envelope), RestoreReference(document.ExpectedReference),
                (PlayerProgressUploadState)document.State, _maximumEnvelopeBytes);
            if (upload.ContentHash != document.ContentHash)
            {
                throw new InvalidOperationException("Pending upload content hash does not match.");
            }
            return upload;
        }

        [Serializable]
        private sealed class ReferenceDocument
        {
            public string ProfileKey;
            public string CandidateId;
            public string SnapshotId;
            public string ContentHash;
            public string WriteLock;
        }

        [Serializable]
        private sealed class UploadDocument
        {
            public string ProfileKey;
            public string CandidateId;
            public string OperationId;
            public string SnapshotId;
            public long Revision;
            public string Envelope;
            public string ContentHash;
            public ReferenceDocument[] ExpectedReference;
            public int State;
        }

        [Serializable]
        private sealed class JournalDocument
        {
            public int ProtocolVersion;
            public string ProfileKey;
            public long Revision;
            public long AcknowledgedRevision;
            public string CloudRevision;
            public string CloudSnapshotId;
            public string SnapshotId;
            public SectionDocument[] Sections;
            public ReferenceDocument[] CloudReference;
            public UploadDocument[] PendingUpload;
        }

        [Serializable]
        private sealed class SectionDocument
        {
            public string Id;
            public int SchemaVersion;
            public string Payload;
        }
    }
}
