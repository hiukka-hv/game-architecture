namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    /// <summary>
    /// A placement that supplies its MAX options.
    /// </summary>
    public interface IMaxAdvertisingPlacement
    {
        /// <summary>Creates the MAX options for the placement.</summary>
        MaxAdvertisingPlacementOptions CreateOptions();
    }
}
