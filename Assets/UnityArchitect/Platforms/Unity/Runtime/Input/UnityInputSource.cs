using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal sealed class UnityInputSource :
        IInputSource
    {
        private readonly IReadOnlyList<IInputMap> _maps;

        public IReadOnlyList<IInputMap> Maps =>
            _maps;

        public UnityInputSource(
            InputActionAsset asset)
        {
            if (asset == null)
            {
                throw new ArgumentNullException(nameof(asset));
            }

            List<IInputMap> maps =
                new List<IInputMap>(
                    asset.actionMaps.Count);

            HashSet<string> mapIds =
                new HashSet<string>(
                    StringComparer.Ordinal);

            foreach (InputActionMap actionMap in asset.actionMaps)
            {
                if (!mapIds.Add(actionMap.name))
                {
                    throw new InvalidOperationException(
                        $"Input asset '{asset.name}' contains duplicate map " +
                        $"'{actionMap.name}'.");
                }

                maps.Add(
                    new UnityInputMap(actionMap));
            }

            _maps = maps.AsReadOnly();
        }
    }
}