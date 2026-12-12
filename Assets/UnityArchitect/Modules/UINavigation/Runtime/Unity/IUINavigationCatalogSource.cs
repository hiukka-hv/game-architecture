using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Popup catalogs added to a scene's UI Navigation from outside the scene, for example by the application. A
    /// <see cref="UnityUINavigationInstaller"/> asks its parent scope for one and uses the catalogs for its scene with
    /// its own.
    /// </summary>
    public interface IUINavigationCatalogSource
    {
        /// <summary>The catalogs added to the scene of this name; empty when none.</summary>
        IReadOnlyList<UINavigationCatalog> GetCatalogs(string sceneName);
    }
}
