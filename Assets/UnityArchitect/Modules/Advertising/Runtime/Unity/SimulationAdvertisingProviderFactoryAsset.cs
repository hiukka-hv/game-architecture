using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AdvertisingProvider("simulation", "Simulation")]
    [CreateAssetMenu(
        fileName = "SimulationAdvertisingProvider",
        menuName = "Unity Architect/Advertising/Providers/Simulation")]
    public sealed class SimulationAdvertisingProviderFactoryAsset :
        UnityAdvertisingProviderFactoryAsset
    {
        protected override bool RequiresAdUnitId => false;

        public override IAdvertisingGateway CreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            Validate(placements);
            return new SimulationAdvertisingGateway();
        }
    }
}
