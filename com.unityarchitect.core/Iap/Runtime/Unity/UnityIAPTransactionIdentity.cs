namespace UnityArchitect.Platforms.Unity.IAP
{
    internal static class UnityIAPTransactionIdentity
    {
        internal const string UnresolvedMessage = "Unity IAP transaction identity is unavailable; reconciliation is required.";

        internal static bool TryResolve(string transactionId, out string token)
        {
            token = transactionId?.Trim() ?? string.Empty;
            return token.Length > 0;
        }
    }
}
