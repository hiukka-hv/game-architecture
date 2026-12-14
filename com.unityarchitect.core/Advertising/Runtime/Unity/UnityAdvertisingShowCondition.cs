using System;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public abstract class UnityAdvertisingShowCondition : ScriptableObject
    {
        public virtual string DisplayName => string.IsNullOrWhiteSpace(name)
            ? GetType().Name
            : name;

        public abstract IAdvertisingAccessPolicy CreatePolicy(
            IServiceProvider services,
            AdvertisingPlacementAsset placement);

        public virtual void Validate(AdvertisingPlacementAsset placement)
        {
        }
    }
}
