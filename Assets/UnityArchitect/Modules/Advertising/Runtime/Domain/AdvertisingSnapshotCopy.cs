using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    internal static class AdvertisingSnapshotCopy
    {
        public static IReadOnlyList<AdvertisingPlacementSnapshot> Placements(
            IReadOnlyList<AdvertisingPlacementSnapshot> placements)
        {
            if (placements == null || placements.Count == 0)
            {
                return Array.Empty<AdvertisingPlacementSnapshot>();
            }

            AdvertisingPlacementSnapshot[] copy =
                new AdvertisingPlacementSnapshot[placements.Count];

            for (int index = 0; index < placements.Count; index++)
            {
                copy[index] = placements[index]
                    ?? throw new ArgumentException(
                        $"Advertising placement snapshot at index {index} is null.",
                        nameof(placements));
            }

            return Array.AsReadOnly(copy);
        }
    }
}
