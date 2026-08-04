using System.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceDiagnostics :
        IUnityResourceDiagnostics
    {
        private int _activeAssetHandleCount;
        private int _activeInstanceCount;

        public int ActiveAssetHandleCount =>
            Volatile.Read(ref _activeAssetHandleCount);

        public int ActiveInstanceCount =>
            Volatile.Read(ref _activeInstanceCount);

        public void TrackAssetHandleAcquired()
        {
            Interlocked.Increment(ref _activeAssetHandleCount);
        }

        public void TrackAssetHandleReleased()
        {
            Interlocked.Decrement(ref _activeAssetHandleCount);
        }

        public void TrackInstanceAcquired()
        {
            Interlocked.Increment(ref _activeInstanceCount);
        }

        public void TrackInstanceReleased()
        {
            Interlocked.Decrement(ref _activeInstanceCount);
        }
    }
}
