namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// Optional captured-read capability. The provider must prove that an exact conditional update
    /// consumed its expected version, so replaying that old condition cannot overwrite later updates.
    /// Ordinary payload presence, initial creation and an unsupported provider never supply this proof.
    /// </summary>
    public interface IPlayerProgressConditionalUpdateRecoveryOperation : IPlayerProgressCloudReadOperation
    {
        /// <summary>
        /// Verify this operation's completed observation while it is current and open.
        /// False means insufficient evidence, never permission to resend. No network write is allowed.
        /// </summary>
        bool TryVerifyConditionalUpdate(
            PlayerProgressPendingUpload upload,
            PlayerProgressCloudReadResult observation,
            out PlayerProgressConditionalUpdateProof proof);
    }
}
