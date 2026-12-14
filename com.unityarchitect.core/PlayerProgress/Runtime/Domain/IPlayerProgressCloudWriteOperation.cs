using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Captured account ownership. Close only after the underlying submission settles.</summary>
    public interface IPlayerProgressCloudWriteOperation
    {
        PlayerProgressProfile Profile { get; }
        bool IsCurrent { get; }
        byte[] Encode(PlayerProgressSnapshot snapshot, string candidateId, string operationId,
            PlayerProgressCloudReference expectedReference);
        Task<PlayerProgressCloudWriteResult> WriteAsync(PlayerProgressUploadSubmission submission,
            CancellationToken cancellationToken = default);
        Task CloseAsync();
    }
}
