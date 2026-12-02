using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    /// <summary>
    /// Supplies the options used to build the simulation view.
    /// </summary>
    public interface IAdvertisingSimulationViewOptionsProvider
    {
        /// <summary>Creates the view options.</summary>
        AdvertisingSimulationViewOptions CreateSimulationViewOptions();
    }
}
