namespace UnityArchitect.Platforms.Unity.Resource
{
    /// <summary>
    /// Exposes allocation-free Addressables ownership counters for runtime
    /// diagnostics. Counts cover resources acquired through this adapter.
    /// </summary>
    public interface IUnityResourceDiagnostics
    {
        /// <summary>Gets the number of loaded-asset handles not yet released.</summary>
        int ActiveAssetHandleCount { get; }

        /// <summary>Gets the number of instantiated GameObjects not yet released.</summary>
        int ActiveInstanceCount { get; }
    }
}
