using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.UINavigation;

namespace Game.Bootstrap
{
    /// <summary>
    /// The popup catalogs every feature set adds to scenes, found by the scene's name (its <c>GameScene</c>
    /// address). Registered with the application, so a scene's UI Navigation installer uses them with its own.
    /// Immutable; safe from any thread.
    /// </summary>
    public sealed class GamePopupCatalogs : IUINavigationCatalogSource
    {
        private readonly Dictionary<string, List<UINavigationCatalog>> _byScene =
            new Dictionary<string, List<UINavigationCatalog>>(StringComparer.Ordinal);

        internal GamePopupCatalogs(IReadOnlyList<(string Owner, ScenePopupCatalogs Entry)> entries)
        {
            foreach ((string owner, ScenePopupCatalogs entry) in entries)
            {
                if (entry == null || entry.Scene == null)
                {
                    throw new InvalidOperationException($"Feature set '{owner}' adds popup catalogs without a scene.");
                }

                if (!_byScene.TryGetValue(entry.Scene.Address, out List<UINavigationCatalog> catalogs))
                {
                    catalogs = new List<UINavigationCatalog>();
                    _byScene.Add(entry.Scene.Address, catalogs);
                }

                for (int index = 0; index < entry.Catalogs.Count; index++)
                {
                    catalogs.Add(entry.Catalogs[index] ?? throw new InvalidOperationException(
                        $"Feature set '{owner}' adds an empty popup catalog to scene '{entry.Scene.name}'."));
                }
            }
        }

        public static GamePopupCatalogs Empty { get; } =
            new GamePopupCatalogs(Array.Empty<(string, ScenePopupCatalogs)>());

        public IReadOnlyList<UINavigationCatalog> GetCatalogs(string sceneName) =>
            sceneName != null && _byScene.TryGetValue(sceneName, out List<UINavigationCatalog> catalogs)
                ? catalogs
                : (IReadOnlyList<UINavigationCatalog>)Array.Empty<UINavigationCatalog>();
    }
}
