using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Resource
{
    /// <summary>Asks Unity to unload assets that nothing references any more.</summary>
    /// <remarks>
    /// Call it only while the screen is covered (a loading screen or a full
    /// transition cover), because the unload can take a noticeable frame. Use it
    /// after an owner has released a large set of content, such as a route
    /// scene: assets loaded through a scene or an asset bundle that stays open
    /// are otherwise kept until their bundle unloads. Addressables does not
    /// track this unload, so it complements, and never replaces, releasing
    /// handles.
    /// </remarks>
    public interface IUnityAssetMemory
    {
        Task UnloadUnusedAssetsAsync(CancellationToken cancellationToken = default);
    }
}
