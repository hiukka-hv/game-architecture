using System;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    /// <summary>
    /// Which AdvertisingConfiguration asset the project runs with, for Editor tools that read it (such as the MAX
    /// consent sync). The app that composes configs (its feature sets and their layers) sets <see cref="Resolver"/>;
    /// a tool falls back to its own rule when it is not set or finds none.
    /// </summary>
    public static class AdvertisingConfigurationInUse
    {
        /// <summary>The asset path of the configuration in use, or null when the app supplies none.</summary>
        public static Func<string> Resolver { get; set; }

        /// <summary>The resolver's path when it is one of <paramref name="candidates"/>; otherwise null.</summary>
        public static string Find(System.Collections.Generic.IReadOnlyList<string> candidates)
        {
            string path = Resolver?.Invoke();
            if (string.IsNullOrEmpty(path) || candidates == null)
            {
                return null;
            }

            foreach (string candidate in candidates)
            {
                if (string.Equals(candidate, path, StringComparison.Ordinal))
                {
                    return path;
                }
            }

            return null;
        }
    }
}
