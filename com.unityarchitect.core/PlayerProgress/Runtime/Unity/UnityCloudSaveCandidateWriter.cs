using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityArchitect.Systems.PlayerProgress;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    internal sealed class UnityCloudSaveCandidateWriter
    {
        private readonly ITransport _transport;
        private readonly UnityCloudSaveCapacityOptions _options;
        private readonly UnityCloudSaveEnvelopeCodec _codec;

        internal UnityCloudSaveCandidateWriter(ITransport transport)
            : this(transport, UnityCloudSaveCapacityOptions.Legacy(1024 * 1024))
        {
        }

        internal UnityCloudSaveCandidateWriter(ITransport transport, UnityCloudSaveCapacityOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _codec = new UnityCloudSaveEnvelopeCodec(options);
            _transport = transport;
        }

        internal async Task<PlayerProgressCloudWriteResult> WriteAsync(
            UnityCloudSaveSessionOwner.Operation operation, PlayerProgressUploadSubmission submission,
            CancellationToken cancellationToken)
        {
            PlayerProgressPendingUpload intended = submission?.Upload;
            UnityCloudSaveCandidateReader.Session session = operation.Session;
            PlayerProgressProfile profile = new PlayerProgressProfile(session.EnvironmentId,
                "ugs/" + session.ProjectId, session.Subject, PlayerProgressProfileKind.Player);
            if (_transport == null || !operation.IsCurrent || cancellationToken.IsCancellationRequested ||
                intended == null || intended.ProfileKey != profile.StorageKey)
            {
                return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Rejected);
            }
            byte[] envelope = intended.CopyEnvelope();
            UnityCloudSaveEnvelopeCodec.Result decoded = _codec.Decode(
                profile, UnityCloudSaveCandidateReader.CandidatePrefix + intended.CandidateId,
                new UTF8Encoding(false, true).GetString(envelope));
            if (decoded.State != UnityCloudSaveEnvelopeCodec.Status.Succeeded ||
                decoded.Value.OperationId != intended.OperationId || decoded.Value.Snapshot.Id != intended.SnapshotId ||
                decoded.Value.ContentHash != intended.ContentHash)
            {
                return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Rejected);
            }
            byte[] bytes = EncodeRequest(envelope, intended.CandidateId, intended.ExpectedReference);
            Uri uri = new Uri("https://" + UnityCloudSaveHttpTransport.ServiceHost +
                "/v1/data/projects/" + Uri.EscapeDataString(session.ProjectId) +
                "/players/" + Uri.EscapeDataString(session.Subject) + "/items");
            if (!operation.IsCurrent || cancellationToken.IsCancellationRequested ||
                !submission.TryAcquireSend(out PlayerProgressPendingUpload acquired))
            {
                return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Rejected);
            }
            try
            {
                UnityCloudSaveHttpTransport.Response response = await _transport.PostAsync(uri, session.AccessToken,
                    session.EnvironmentId, bytes, cancellationToken).ConfigureAwait(false);
                if (response.StatusCode == 409)
                {
                    return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Conflict);
                }
                if (!operation.IsCurrent || response.Failure != UnityCloudSaveHttpTransport.Error.None ||
                    response.StatusCode != 200)
                {
                    return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Unknown);
                }
                using (JsonTextReader reader = new JsonTextReader(new StringReader(
                    new UTF8Encoding(false, true).GetString(response.Bytes))))
                {
                    reader.MaxDepth = 4;
                    reader.DateParseHandling = DateParseHandling.None;
                    JObject result = JObject.Load(reader, new JsonLoadSettings
                    {
                        DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                    });
                    if (reader.Read() || result["writeLock"]?.Type != JTokenType.String)
                    {
                        return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Unknown);
                    }
                    PlayerProgressCloudReference reference = new PlayerProgressCloudReference(acquired.ProfileKey,
                        acquired.CandidateId, acquired.SnapshotId, acquired.ContentHash, (string)result["writeLock"]);
                    return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Succeeded, reference);
                }
            }
            catch (Exception)
            {
                return new PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus.Unknown);
            }
        }

        internal byte[] EncodeRequest(byte[] envelope, string candidateId,
            PlayerProgressCloudReference expectedReference)
        {
            _options.Capacity.ValidateEnvelope(envelope);
            JObject body = new JObject
            {
                ["key"] = UnityCloudSaveCandidateReader.CandidatePrefix + candidateId,
                ["value"] = new UTF8Encoding(false, true).GetString(envelope)
            };
            if (expectedReference != null)
            {
                body["writeLock"] = expectedReference.WriteLock;
            }
            byte[] bytes = Encoding.UTF8.GetBytes(body.ToString(Formatting.None));
            if (bytes.Length > _options.MaximumRequestBytes)
            {
                throw new PlayerProgressCapacityExceededException(
                    PlayerProgressCapacityKind.CloudRequest, _options.MaximumRequestBytes);
            }
            return bytes;
        }

        internal interface ITransport
        {
            Task<UnityCloudSaveHttpTransport.Response> PostAsync(Uri uri, string accessToken,
                string environmentId, byte[] body, CancellationToken cancellationToken);
        }
    }
}
