using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Routes available to the navigation service.
    /// </summary>
    [CreateAssetMenu(
        fileName = "UINavigationCatalog",
        menuName = "Unity Architect/UI Navigation/Catalog")]
    public sealed class UINavigationCatalog : ScriptableObject
    {
        [SerializeField]
        private List<UINavigationCatalogEntry> entries =
            new List<UINavigationCatalogEntry>();

        public IReadOnlyList<UINavigationCatalogEntry> Entries =>
            entries;

        public void Validate()
        {
            if (entries == null)
            {
                throw new InvalidOperationException(
                    $"UI Navigation catalog '{name}' has no entry list.");
            }

            HashSet<string> routes =
                new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> resourceKeys =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < entries.Count; index++)
            {
                UINavigationCatalogEntry entry = entries[index]
                    ?? throw new InvalidOperationException(
                        $"UI Navigation catalog '{name}' has a missing " +
                        $"entry at index {index}.");

                entry.Validate(name, index);

                if (!routes.Add(entry.Route))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation catalog '{name}' contains duplicate " +
                        $"route '{entry.Route}'.");
                }

                if (!resourceKeys.Add(entry.ResourceKey))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation catalog '{name}' references " +
                        $"resource '{entry.ResourceKey}' more than once in " +
                        $"layer '{entry.Layer}'.");
                }
            }
        }
    }
}
