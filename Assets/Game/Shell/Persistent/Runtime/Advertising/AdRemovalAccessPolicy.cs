using System;
using UnityArchitect.Systems.Advertising;

namespace Game.Persistent
{
    /// <summary>
    /// Blocks every placement whose format the player removed. When the removal changes, the advertising service
    /// evaluates again and hides a visible banner that is now removed.
    /// </summary>
    internal sealed class AdRemovalAccessPolicy : IAdvertisingAccessPolicy, IAdvertisingAccessPolicyChangeSource
    {
        private readonly AdRemoval _removal;

        public AdRemovalAccessPolicy(AdRemoval removal)
        {
            _removal = removal ?? throw new ArgumentNullException(nameof(removal));
            _removal.Changed += RaiseChanged;
        }

        public event Action Changed;

        public AdvertisingAccessDecision Evaluate(AdvertisingPlacementDefinition placement)
        {
            if (placement == null)
            {
                throw new ArgumentNullException(nameof(placement));
            }

            return _removal.IsRemoved(placement.FormatKey)
                ? AdvertisingAccessDecision.Block($"The player removed {placement.FormatKey} ads.")
                : AdvertisingAccessDecision.Allow();
        }

        public void Dispose()
        {
            _removal.Changed -= RaiseChanged;
        }

        private void RaiseChanged() => Changed?.Invoke();
    }
}
