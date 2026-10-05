using System;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// A trusted adapter's certification of an exact conditional update at a consumed write lock.
    /// Structural validation is not server verification; only a provider with that guarantee may issue it.
    /// This is historical evidence for the captured upload, not permission to overwrite current cloud data.
    /// </summary>
    public sealed class PlayerProgressConditionalUpdateProof
    {
        public PlayerProgressConditionalUpdateProof(
            string operationId,
            PlayerProgressCloudReference expectedReference,
            PlayerProgressCloudReference observedReference)
        {
            PlayerProgressCloudReference.RequireId(operationId, nameof(operationId));
            ExpectedReference = expectedReference ?? throw new ArgumentNullException(nameof(expectedReference));
            ObservedReference = observedReference ?? throw new ArgumentNullException(nameof(observedReference));
            if (expectedReference.ProfileKey != observedReference.ProfileKey ||
                expectedReference.CandidateId != observedReference.CandidateId ||
                expectedReference.SnapshotId == observedReference.SnapshotId ||
                expectedReference.WriteLock == observedReference.WriteLock)
            {
                throw new ArgumentException("A conditional update requires a new version of the same candidate.");
            }
            OperationId = operationId;
        }

        public string OperationId { get; }
        public PlayerProgressCloudReference ExpectedReference { get; }
        public PlayerProgressCloudReference ObservedReference { get; }
    }
}
