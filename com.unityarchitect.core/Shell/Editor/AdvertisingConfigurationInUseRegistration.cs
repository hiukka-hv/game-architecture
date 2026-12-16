using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Advertising.Editor;
using UnityEditor;

namespace Game.Editor
{
    /// <summary>
    /// Tells Editor tools which AdvertisingConfiguration the game runs with: the one its feature sets resolve to
    /// (Game over Example over Template), wherever the asset sits, such as a template's config moved into the game.
    /// </summary>
    [InitializeOnLoad]
    internal static class AdvertisingConfigurationInUseRegistration
    {
        static AdvertisingConfigurationInUseRegistration()
        {
            AdvertisingConfigurationInUse.Resolver = () =>
            {
                AdvertisingConfiguration configuration = GameConfigsInUse.Find<AdvertisingConfiguration>();
                return configuration == null ? null : AssetDatabase.GetAssetPath(configuration);
            };
        }
    }
}
