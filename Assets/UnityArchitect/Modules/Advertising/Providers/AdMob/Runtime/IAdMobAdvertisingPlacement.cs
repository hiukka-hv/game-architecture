namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    /// <summary>
    /// A placement that supplies its AdMob options.
    /// </summary>
    public interface IAdMobAdvertisingPlacement
    {
        /// <summary>Creates the AdMob options for the placement.</summary>
        AdMobAdvertisingPlacementOptions CreateOptions();
    }
}
