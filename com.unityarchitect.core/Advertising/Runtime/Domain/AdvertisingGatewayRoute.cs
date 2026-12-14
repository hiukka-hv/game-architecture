using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingGatewayRoute
    {
        public IAdvertisingGateway Gateway { get; }
        public IReadOnlyList<AdvertisingPlacementDefinition> Placements { get; }

        public AdvertisingGatewayRoute(
            IAdvertisingGateway gateway,
            IReadOnlyList<AdvertisingPlacementDefinition> placements)
        {
            Gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));

            if (placements == null || placements.Count == 0)
            {
                throw new ArgumentException(
                    "An advertising gateway route requires at least one placement.",
                    nameof(placements));
            }

            var copy = new AdvertisingPlacementDefinition[placements.Count];

            for (int index = 0; index < placements.Count; index++)
            {
                copy[index] = placements[index]
                    ?? throw new ArgumentException(
                        $"Advertising gateway route placement at index {index} is missing.",
                        nameof(placements));
            }

            Placements = Array.AsReadOnly(copy);
        }
    }
}
