using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Platforms.Unity.Advertising.Editor;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Editor
{
    /// <summary>
    /// Picks the AdvertisingConfiguration a game runs with: the one <see cref="AdvertisingConfigurationInUse"/>
    /// resolves (the app's feature set layers), else a game's own under Assets over a template's from a package.
    /// </summary>
    internal static class MaxAdvertisingConfigurationSelection
    {
        internal static string Select(IReadOnlyList<string> paths)
        {
            string inUse = AdvertisingConfigurationInUse.Find(paths);
            if (inUse != null)
            {
                return inUse;
            }

            string[] game = paths.Where(path => !path.StartsWith("Packages/", StringComparison.Ordinal)).ToArray();
            string[] candidates = game.Length > 0 ? game : paths.ToArray();

            if (candidates.Length > 1)
            {
                throw new InvalidOperationException(
                    "Multiple AdvertisingConfiguration assets were found at the same layer: " +
                    string.Join(", ", candidates) +
                    ". Keep one in the game, or one in the template, before synchronizing MAX consent.");
            }

            return candidates.Length == 1 ? candidates[0] : null;
        }
    }
}
