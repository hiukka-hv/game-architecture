using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal sealed class UnityInputSource :
        IInputSource,
        IDisposable
    {
        private readonly IReadOnlyList<IInputMap> _maps;
        private InputActionAsset _runtimeAsset;
        private bool _disposed;

        public IReadOnlyList<IInputMap> Maps
        {
            get
            {
                ThrowIfDisposed();
                return _maps;
            }
        }

        public UnityInputSource(
            InputActionAsset asset)
        {
            if (asset == null)
            {
                throw new ArgumentNullException(nameof(asset));
            }

            _runtimeAsset =
                UnityEngine.Object.Instantiate(asset);

            _runtimeAsset.name =
                asset.name + " (Runtime)";

            List<IInputMap> maps =
                new List<IInputMap>(
                    _runtimeAsset.actionMaps.Count);

            HashSet<string> mapIds =
                new HashSet<string>(
                    StringComparer.Ordinal);

            try
            {
                _runtimeAsset.Disable();

                foreach (InputActionMap actionMap in
                         _runtimeAsset.actionMaps)
                {
                    ValidateMap(
                        _runtimeAsset,
                        actionMap,
                        mapIds);

                    maps.Add(
                        new UnityInputMap(actionMap));
                }
            }
            catch (Exception constructionException)
            {
                RollbackMaps(maps, constructionException, asset.name);
                throw;
            }

            _maps = maps.AsReadOnly();
        }

        /// <summary>Disposes created maps and the runtime asset; throws an aggregate only when cleanup failed.</summary>
        private void RollbackMaps(List<IInputMap> maps, Exception constructionException, string assetName)
        {
            List<Exception> exceptions =
                new List<Exception>
                {
                    constructionException
                };

            for (int index = maps.Count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    (maps[index] as IDisposable)?.Dispose();
                }
                catch (Exception cleanupException)
                {
                    exceptions.Add(cleanupException);
                }
            }

            try
            {
                DestroyRuntimeAsset();
            }
            catch (Exception cleanupException)
            {
                exceptions.Add(cleanupException);
            }

            if (exceptions.Count > 1)
            {
                throw new AggregateException(
                    $"Input asset '{assetName}' failed to initialize and " +
                    "one or more runtime resources also failed to clean up.",
                    exceptions);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            List<Exception> exceptions = null;

            for (int index = _maps.Count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    (_maps[index] as IDisposable)?.Dispose();
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(exception);
                }
            }

            try
            {
                DestroyRuntimeAsset();
            }
            catch (Exception exception)
            {
                if (exceptions == null)
                {
                    exceptions = new List<Exception>();
                }

                exceptions.Add(exception);
            }

            _disposed = true;

            if (exceptions != null)
            {
                throw new AggregateException(
                    "One or more Unity input maps failed during disposal.",
                    exceptions);
            }
        }

        private static void ValidateMap(
            InputActionAsset asset,
            InputActionMap actionMap,
            ISet<string> mapIds)
        {
            if (actionMap == null)
            {
                throw new InvalidOperationException(
                    $"Input asset '{asset.name}' contains a null map.");
            }

            if (string.IsNullOrWhiteSpace(actionMap.name))
            {
                throw new InvalidOperationException(
                    $"Input asset '{asset.name}' contains a map without " +
                    "a name.");
            }

            if (!mapIds.Add(actionMap.name))
            {
                throw new InvalidOperationException(
                    $"Input asset '{asset.name}' contains duplicate map " +
                    $"'{actionMap.name}'.");
            }
        }

        private void DestroyRuntimeAsset()
        {
            if (_runtimeAsset == null)
            {
                return;
            }

            InputActionAsset asset = _runtimeAsset;
            _runtimeAsset = null;

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(asset);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityInputSource));
            }
        }
    }
}
