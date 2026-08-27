namespace UnityArchitect.Systems.Analytics
{
    public enum AnalyticsServiceState
    {
        Uninitialized = 0,
        Initializing = 1,
        Ready = 2,
        Degraded = 3,
        Failed = 4,
        Disposed = 5
    }
}
