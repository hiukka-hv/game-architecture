using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [InitializeOnLoad]
    internal static class AdvertisingEditorSimulationBootstrap
    {
        static AdvertisingEditorSimulationBootstrap()
        {
            AdvertisingEditorSimulationBridge.RegisterFactory(
                placements =>
                    new AdvertisingEditorSimulationPresenter(placements));
        }
    }
}
