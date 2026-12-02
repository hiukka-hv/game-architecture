
namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Result of asking the store to restore purchases.
    /// </summary>
    public sealed class IAPRestoreResult
    {
        public bool RequestSucceeded { get; }
        public string Message { get; }

        public IAPRestoreResult(bool requestSucceeded, string message = null)
        {
            RequestSucceeded = requestSucceeded;
            Message = message ?? string.Empty;
        }
    }
}
