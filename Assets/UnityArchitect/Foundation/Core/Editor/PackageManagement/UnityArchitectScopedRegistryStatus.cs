using System;

namespace UnityArchitect.Editor.PackageManagement
{
    internal readonly struct UnityArchitectScopedRegistryStatus
    {
        public UnityArchitectScopedRegistryState State { get; }
        public string Message { get; }
        public string[] MissingScopes { get; }

        public bool IsReady =>
            State == UnityArchitectScopedRegistryState.Ready;

        public bool CanRepair =>
            State == UnityArchitectScopedRegistryState.Missing ||
            State == UnityArchitectScopedRegistryState.MissingScopes;

        public UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState state, string message, string[] missingScopes = null)
        {
            State = state;
            Message = message ?? string.Empty;
            MissingScopes = missingScopes ?? Array.Empty<string>();
        }
    }
}
