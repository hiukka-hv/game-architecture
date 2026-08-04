namespace UnityArchitect.Platforms.Unity.Resource
{
    /// <summary>
    /// Exposes allocation-free Addressables ownership counters for runtime
    /// diagnostics. Counts cover resources acquired through this adapter.
    /// </summary>
    public interface IUnityResourceDiagnostics
    {
        int ActiveAssetHandleCount { get; }

        int ActiveInstanceCount { get; }
    }
}
