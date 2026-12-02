
namespace UnityArchitect.Systems.RemoteConfig
{
    /// <summary>Where the values of a snapshot came from.</summary>
    public enum RemoteConfigOrigin
    {
        /// <summary>Declared default values; nothing was loaded from the cache or a provider.</summary>
        Defaults = 0,

        /// <summary>Values restored from the local cache of an earlier fetch.</summary>
        Cache = 1,

        /// <summary>Values fetched from the Remote Config provider.</summary>
        Remote = 2
    }
}
