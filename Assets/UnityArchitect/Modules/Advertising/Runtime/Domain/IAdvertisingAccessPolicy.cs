using System;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Decides whether a placement may be shown, based on the placement alone.
    /// </summary>
    public interface IAdvertisingAccessPolicy : IDisposable
    {
        /// <summary>Returns the decision for the placement.</summary>
        AdvertisingAccessDecision Evaluate(AdvertisingPlacementDefinition placement);
    }
}
