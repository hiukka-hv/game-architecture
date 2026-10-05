using System.Threading;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// A live session's one-shot send capability. Never serialize or recreate it from journal fields.
    /// The provider must establish a settled response before the owner records acknowledgment.
    /// </summary>
    public sealed class PlayerProgressUploadSubmission
    {
        private int _sendState;

        internal PlayerProgressUploadSubmission(object sessionIdentity, PlayerProgressPendingUpload upload)
        {
            SessionIdentity = sessionIdentity;
            Upload = upload;
        }

        public PlayerProgressPendingUpload Upload { get; }

        /// <summary>Acquire at most once, immediately before submitting. Failure grants no network action.</summary>
        public bool TryAcquireSend(out PlayerProgressPendingUpload upload)
        {
            if (Interlocked.CompareExchange(ref _sendState, 1, 0) != 0)
            {
                upload = null;
                return false;
            }
            upload = Upload;
            return true;
        }

        internal object SessionIdentity { get; }
        internal bool WasAcquired => Volatile.Read(ref _sendState) == 1;
        internal PlayerProgressCloudReference ConfirmedReference { get; set; }

        // Revocation and send acquisition compete for the same state transition.
        // A previous revocation remains valid evidence when local persistence is retried.
        internal bool TryRevokeUnacquired()
        {
            return Interlocked.CompareExchange(ref _sendState, 2, 0) != 1;
        }

        internal void Revoke()
        {
            Interlocked.CompareExchange(ref _sendState, 2, 0);
        }
    }
}
