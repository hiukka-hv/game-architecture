using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public static class AdvertisingEditorSimulationBridge
    {
        private static readonly object Sync = new object();
        private static Func<IReadOnlyList<AdvertisingPlacementAsset>,
            IAdvertisingSimulationPresentation> _factory;

        public static void RegisterFactory(
            Func<IReadOnlyList<AdvertisingPlacementAsset>,
                IAdvertisingSimulationPresentation> factory)
        {
            lock (Sync)
            {
                _factory = factory
                    ?? throw new ArgumentNullException(nameof(factory));
            }
        }

        internal static bool TryCreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements,
            out IAdvertisingGateway gateway)
        {
            Func<IReadOnlyList<AdvertisingPlacementAsset>,
                IAdvertisingSimulationPresentation> factory;

            lock (Sync)
            {
                factory = _factory;
            }

            if (factory == null)
            {
                gateway = null;
                return false;
            }

            IAdvertisingSimulationPresentation presentation =
                factory(placements)
                ?? throw new InvalidOperationException(
                    "Advertising Editor simulation factory returned no presentation.");
            gateway = new SimulationAdvertisingGateway(presentation);
            return true;
        }
    }
}
