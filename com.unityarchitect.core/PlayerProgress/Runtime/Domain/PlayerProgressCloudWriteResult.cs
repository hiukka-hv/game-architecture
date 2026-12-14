using System;

namespace UnityArchitect.Systems.PlayerProgress
{
    public sealed class PlayerProgressCloudWriteResult
    {
        public PlayerProgressCloudWriteResult(PlayerProgressCloudWriteStatus status,
            PlayerProgressCloudReference reference = null)
        {
            if (!Enum.IsDefined(typeof(PlayerProgressCloudWriteStatus), status) ||
                (status == PlayerProgressCloudWriteStatus.Succeeded) != (reference != null))
            {
                throw new ArgumentException("A successful write requires its exact reference.");
            }
            Status = status;
            Reference = reference;
        }

        public PlayerProgressCloudWriteStatus Status { get; }
        public PlayerProgressCloudReference Reference { get; }
    }
}
