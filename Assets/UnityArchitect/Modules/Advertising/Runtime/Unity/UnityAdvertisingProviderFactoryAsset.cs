using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public abstract class UnityAdvertisingProviderFactoryAsset :
        ScriptableObject
    {
        public abstract Type PlacementAssetType { get; }

        public abstract IAdvertisingGateway CreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements);

        public virtual void Validate(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            if (placements == null || placements.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Advertising provider '{name}' requires at least one placement.");
            }
        }
    }
}
