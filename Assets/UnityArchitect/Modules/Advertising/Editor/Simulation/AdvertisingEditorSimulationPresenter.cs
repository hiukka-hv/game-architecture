using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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

    internal sealed class AdvertisingEditorSimulationPresenter :
        IAdvertisingSimulationPresentation
    {
        private const string PrefabFolderSuffix =
            "/Editor/Simulation/Prefabs/";

        private readonly Dictionary<string, AdvertisingPlacementAsset>
            _assets = new Dictionary<string, AdvertisingPlacementAsset>(
                StringComparer.Ordinal);
        private readonly Dictionary<string, AdvertisingPlacementDefinition>
            _definitions =
                new Dictionary<string, AdvertisingPlacementDefinition>(
                    StringComparer.Ordinal);
        private readonly Dictionary<string, AdvertisingSimulationView>
            _displayViews =
                new Dictionary<string, AdvertisingSimulationView>(
                    StringComparer.Ordinal);
        private readonly Dictionary<string, GameObject> _prefabs =
            new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private readonly int _mainThreadId;

        private GameObject _root;
        private GameObject _inactiveRoot;
        private AdvertisingSimulationView _fullScreenView;
        private TaskCompletionSource<AdvertisingSimulationShowOutcome>
            _fullScreenCompletion;
        private string _fullScreenPlacementId;
        private bool _disposed;

        public event Action<string> Clicked;

        public AdvertisingEditorSimulationPresenter(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;

            if (placements == null || placements.Count == 0)
            {
                throw new ArgumentException(
                    "Editor simulation requires at least one placement.",
                    nameof(placements));
            }

            for (int index = 0; index < placements.Count; index++)
            {
                AdvertisingPlacementAsset placement = placements[index]
                    ?? throw new ArgumentException(
                        $"Editor simulation placement at index {index} is missing.",
                        nameof(placements));
                _assets.Add(placement.PlacementKey, placement);
            }

            LoadPrefab("banner", "AdvertisingSimulationBanner");
            LoadPrefab("mrec", "AdvertisingSimulationMrec");
            LoadPrefab("native", "AdvertisingSimulationNative");
            LoadPrefab("interstitial", "AdvertisingSimulationInterstitial");
            LoadPrefab("rewarded", "AdvertisingSimulationRewarded");
            LoadPrefab("app_open", "AdvertisingSimulationAppOpen");
        }

        public void Initialize(
            IReadOnlyList<AdvertisingPlacementDefinition> placements)
        {
            EnsureMainThread();
            ThrowIfDisposed();
            _definitions.Clear();

            if (placements == null || placements.Count == 0)
            {
                throw new ArgumentException(
                    "Editor simulation requires placement definitions.",
                    nameof(placements));
            }

            for (int index = 0; index < placements.Count; index++)
            {
                AdvertisingPlacementDefinition placement = placements[index]
                    ?? throw new ArgumentException(
                        $"Editor simulation definition at index {index} is missing.",
                        nameof(placements));

                if (!_assets.ContainsKey(placement.Id))
                {
                    throw new InvalidOperationException(
                        $"Editor simulation has no asset for placement '{placement.Id}'.");
                }

                _definitions.Add(placement.Id, placement);
            }
        }

        public Task SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default)
        {
            EnsureMainThread();
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingPlacementDefinition definition =
                RequireDefinition(placementId);

            if (!definition.IsDisplay)
            {
                throw new InvalidOperationException(
                    $"Simulation placement '{definition.Id}' is not Display.");
            }

            if (!visible)
            {
                if (_displayViews.TryGetValue(
                        definition.Id,
                        out AdvertisingSimulationView existing))
                {
                    existing.SetDisplayVisible(false);
                }

                return Task.CompletedTask;
            }

            AdvertisingSimulationView view = GetOrCreateDisplay(definition);
            view.SetDisplayVisible(true);
            return Task.CompletedTask;
        }

        public Task DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            EnsureMainThread();
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingPlacementDefinition definition =
                RequireDefinition(placementId);

            if (!definition.IsDisplay)
            {
                throw new InvalidOperationException(
                    $"Simulation placement '{definition.Id}' is not Display.");
            }

            if (_displayViews.TryGetValue(
                    definition.Id,
                    out AdvertisingSimulationView view))
            {
                _displayViews.Remove(definition.Id);
                DestroyObject(view.gameObject);
            }

            return Task.CompletedTask;
        }

        public Task UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default)
        {
            EnsureMainThread();
            ThrowIfDisposed();

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingPlacementDefinition definition =
                RequireDefinition(request.PlacementId);

            if (!definition.IsDisplay ||
                !string.Equals(
                    definition.FormatKey,
                    "native",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Simulation placement '{definition.Id}' is not Native.");
            }

            AdvertisingSimulationView view = GetOrCreateDisplay(definition);
            view.SetNativeOverlayLayout(request.ViewportRect);
            return Task.CompletedTask;
        }

        public Task<AdvertisingSimulationShowOutcome> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default)
        {
            EnsureMainThread();
            ThrowIfDisposed();

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingPlacementDefinition definition =
                RequireDefinition(request.PlacementId);

            if (!definition.IsFullScreen)
            {
                throw new InvalidOperationException(
                    $"Simulation placement '{definition.Id}' is not full-screen.");
            }

            if (_fullScreenCompletion != null)
            {
                throw new InvalidOperationException(
                    "Another simulated full-screen advertisement is active.");
            }

            AdvertisingSimulationView view = CreateView(definition);
            var completion =
                new TaskCompletionSource<AdvertisingSimulationShowOutcome>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            _fullScreenView = view;
            _fullScreenCompletion = completion;
            _fullScreenPlacementId = definition.Id;
            view.gameObject.SetActive(true);

            try
            {
                view.ConfigureFullScreen(
                    definition,
                    () => NotifyClicked(definition.Id),
                    CompleteFullScreen);
            }
            catch
            {
                _fullScreenView = null;
                _fullScreenCompletion = null;
                _fullScreenPlacementId = null;
                view.gameObject.SetActive(false);
                DestroyObject(view.gameObject);
                throw;
            }

            return completion.Task;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            EnsureMainThread();
            _disposed = true;

            foreach (AdvertisingSimulationView view in _displayViews.Values)
            {
                if (view != null)
                {
                    DestroyObject(view.gameObject);
                }
            }

            _displayViews.Clear();

            if (_fullScreenView != null)
            {
                DestroyObject(_fullScreenView.gameObject);
                _fullScreenView = null;
            }

            _fullScreenCompletion?.TrySetResult(
                AdvertisingSimulationShowOutcome.Failed);
            _fullScreenCompletion = null;
            _fullScreenPlacementId = null;

            if (_root != null)
            {
                DestroyObject(_root);
                _root = null;
                _inactiveRoot = null;
            }

            Clicked = null;
        }

        private AdvertisingSimulationView GetOrCreateDisplay(
            AdvertisingPlacementDefinition definition)
        {
            if (_displayViews.TryGetValue(
                    definition.Id,
                    out AdvertisingSimulationView existing) &&
                existing != null)
            {
                return existing;
            }

            AdvertisingSimulationView view = CreateView(definition);
            AdvertisingPlacementAsset asset = _assets[definition.Id];
            AdvertisingSimulationViewOptions options =
                asset is IAdvertisingSimulationViewOptionsProvider configured
                    ? configured.CreateSimulationViewOptions()
                    : AdvertisingSimulationViewOptions.DefaultFor(
                        definition.FormatKey);
            _displayViews[definition.Id] = view;

            try
            {
                // Register first so UI Toolkit geometry callbacks that request
                // Native layout during activation reuse this exact instance.
                view.gameObject.SetActive(true);
                view.ConfigureDisplay(
                    definition,
                    options,
                    () => NotifyClicked(definition.Id));
                // Display visibility remains owned by SetDisplayVisibleAsync.
                view.SetDisplayVisible(false);
                return view;
            }
            catch
            {
                _displayViews.Remove(definition.Id);
                view.gameObject.SetActive(false);
                DestroyObject(view.gameObject);
                throw;
            }
        }

        private AdvertisingSimulationView CreateView(
            AdvertisingPlacementDefinition definition)
        {
            EnsureRoot();

            if (!_prefabs.TryGetValue(
                    definition.FormatKey,
                    out GameObject prefab))
            {
                throw new InvalidOperationException(
                    $"No Editor simulation prefab supports format '{definition.FormatKey}'.");
            }

            GameObject instance = UnityEngine.Object.Instantiate(
                prefab,
                _inactiveRoot.transform);
            instance.SetActive(false);
            instance.transform.SetParent(_root.transform, false);
            instance.name = $"Simulation Ad — {definition.Id}";
            instance.hideFlags = HideFlags.DontSave;
            AdvertisingSimulationView view =
                instance.GetComponent<AdvertisingSimulationView>();

            if (view == null)
            {
                DestroyObject(instance);
                throw new InvalidOperationException(
                    $"Simulation prefab '{prefab.name}' is missing AdvertisingSimulationView.");
            }

            return view;
        }

        private void CompleteFullScreen(
            AdvertisingSimulationShowOutcome outcome)
        {
            EnsureMainThread();

            if (_fullScreenCompletion == null)
            {
                return;
            }

            TaskCompletionSource<AdvertisingSimulationShowOutcome> completion =
                _fullScreenCompletion;
            AdvertisingSimulationView view = _fullScreenView;
            _fullScreenCompletion = null;
            _fullScreenView = null;
            _fullScreenPlacementId = null;

            if (view != null)
            {
                DestroyObject(view.gameObject);
            }

            completion.TrySetResult(outcome);
        }

        private void NotifyClicked(string placementId)
        {
            Clicked?.Invoke(placementId);
        }

        private AdvertisingPlacementDefinition RequireDefinition(
            string placementId)
        {
            string normalized = AdvertisingPlacementId.Require(placementId);

            if (!_definitions.TryGetValue(
                    normalized,
                    out AdvertisingPlacementDefinition definition))
            {
                throw new ArgumentException(
                    $"Simulation placement '{normalized}' is not configured.",
                    nameof(placementId));
            }

            return definition;
        }

        private void EnsureRoot()
        {
            if (_root != null)
            {
                return;
            }

            _root = new GameObject("Unity Architect Advertising Simulator");
            _root.hideFlags = HideFlags.DontSave;
            UnityEngine.Object.DontDestroyOnLoad(_root);
            _inactiveRoot = new GameObject("Inactive View Staging");
            _inactiveRoot.hideFlags = HideFlags.DontSave;
            _inactiveRoot.transform.SetParent(_root.transform, false);
            _inactiveRoot.SetActive(false);
        }

        private void LoadPrefab(string formatKey, string prefabName)
        {
            string[] guids = AssetDatabase.FindAssets(
                $"{prefabName} t:Prefab");
            GameObject match = null;

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index])
                    .Replace('\\', '/');

                if (!path.EndsWith(
                        PrefabFolderSuffix + prefabName + ".prefab",
                        StringComparison.Ordinal))
                {
                    continue;
                }

                if (match != null)
                {
                    throw new InvalidOperationException(
                        $"More than one Advertising simulator prefab named '{prefabName}' is installed.");
                }

                match = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }

            if (match == null)
            {
                throw new InvalidOperationException(
                    $"Advertising simulator prefab '{prefabName}' is missing. Reimport com.unityarchitect.advertising.");
            }

            _prefabs.Add(formatKey, match);
        }

        private void EnsureMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != _mainThreadId)
            {
                throw new InvalidOperationException(
                    "Advertising Editor presentation must run on the Unity main thread.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(AdvertisingEditorSimulationPresenter));
            }
        }

        private static void DestroyObject(UnityEngine.Object value)
        {
            if (value == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(value);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
        }
    }
}
