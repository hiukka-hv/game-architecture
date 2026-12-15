using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Finds the app's <see cref="AdjustRuntime"/>: the one the Adjust Services installer registered, or else one
    /// shared per <see cref="AdjustConfig"/>, so the analytics provider and the purchase reporter use the same
    /// runtime when a game adds Adjust through configs only. Main thread; cleared when play starts.
    /// </summary>
    internal static class AdjustRuntimes
    {
        private static readonly Dictionary<AdjustConfig, AdjustRuntime> Shared =
            new Dictionary<AdjustConfig, AdjustRuntime>();

        /// <summary>True when the runtime came from <paramref name="settings"/>, not from an installer.</summary>
        public static AdjustRuntime Resolve(IServiceProvider services, AdjustConfig settings, string user,
            out bool standalone)
        {
            AdjustRuntime registered = services?.GetService<AdjustRuntime>();
            standalone = registered == null;
            if (registered != null)
            {
                return registered;
            }

            if (settings == null)
            {
                throw new InvalidOperationException(
                    $"{user} needs Adjust Settings, or the Adjust Services installer in the Persistent scene.");
            }

            if (!Shared.TryGetValue(settings, out AdjustRuntime runtime))
            {
                settings.Validate();
                runtime = new AdjustRuntime(settings);
                Shared[settings] = runtime;
            }

            return runtime;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => Shared.Clear();
    }
}
