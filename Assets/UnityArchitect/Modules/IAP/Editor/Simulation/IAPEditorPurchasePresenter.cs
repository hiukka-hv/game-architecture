using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [InitializeOnLoad]
    internal static class IAPEditorPurchasePresenter
    {
        private const string PrefabName = "IAPPurchaseSimulation";
        internal const string PrefabPathSuffix =
            "/IAP/Editor/Simulation/IAPPurchaseSimulation.prefab";
        private const string TemplateName = "IAPPurchaseSimulation";
        internal const string TemplatePathSuffix =
            "/IAP/Editor/Simulation/IAPPurchaseSimulation.uxml";

        private static readonly int MainThreadId =
            Thread.CurrentThread.ManagedThreadId;

        private static GameObject _root;
        private static IAPPurchaseSimulationView _view;
        private static CancellationToken _cancellationToken;
        private static TaskCompletionSource<
            IAPEditorPurchaseSimulation.Decision> _completion;

        static IAPEditorPurchasePresenter()
        {
            IAPEditorPurchaseSimulation.SetHandler(ShowAsync);
            AssemblyReloadEvents.beforeAssemblyReload += CancelBeforeReload;
            EditorApplication.playModeStateChanged += HandlePlayModeState;
        }

        private static Task<IAPEditorPurchaseSimulation.Decision> ShowAsync(
            IAPProductSnapshot product,
            CancellationToken cancellationToken)
        {
            EnsureMainThread();

            if (product == null)
            {
                throw new ArgumentNullException(nameof(product));
            }

            if (!EditorApplication.isPlaying)
            {
                return Task.FromException<
                    IAPEditorPurchaseSimulation.Decision>(
                    new InvalidOperationException(
                        "Editor purchases are available only in Play Mode."));
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (_completion != null)
            {
                return Task.FromException<
                    IAPEditorPurchaseSimulation.Decision>(
                    new InvalidOperationException(
                        "Another Editor purchase is already active."));
            }

            var completion = new TaskCompletionSource<
                IAPEditorPurchaseSimulation.Decision>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _completion = completion;

            try
            {
                GameObject prefab = LoadPrefab();
                VisualTreeAsset template = LoadTemplate();
                _root = new GameObject(
                    "Unity Architect IAP Purchase Simulator");
                _root.hideFlags = HideFlags.DontSave;
                UnityEngine.Object.DontDestroyOnLoad(_root);

                GameObject instance = UnityEngine.Object.Instantiate(
                    prefab,
                    _root.transform);
                instance.name = "Simulated Store Purchase";
                instance.hideFlags = HideFlags.DontSave;
                instance.SetActive(true);
                _view = new IAPPurchaseSimulationView(
                    instance,
                    template,
                    product,
                    () => Complete(
                        IAPEditorPurchaseSimulation.Decision.Cancelled),
                    ScheduleConfirmation);
                _cancellationToken = cancellationToken;
                EditorApplication.update += HandleEditorUpdate;
            }
            catch (Exception exception)
            {
                ClearActiveView(true);
                completion.TrySetException(exception);
            }

            return completion.Task;
        }

        private static GameObject LoadPrefab()
        {
            string[] guids = AssetDatabase.FindAssets(
                PrefabName + " t:Prefab");
            GameObject result = null;
            string resultPath = null;

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index])
                    .Replace('\\', '/');

                if (!IsSimulatorAsset(path, PrefabPathSuffix))
                {
                    continue;
                }

                if (result != null)
                {
                    throw new InvalidOperationException(
                        $"IAP purchase simulator is declared by both " +
                        $"'{resultPath}' and '{path}'. Keep one prefab.");
                }

                result = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                resultPath = path;
            }

            return result != null
                ? result
                : throw new InvalidOperationException(
                    "IAP purchase simulator prefab is unavailable. " +
                    "Reimport the IAP Editor assets.");
        }

        // A package may name the module folder Iap instead of IAP, so the folder case is not compared.
        internal static bool IsSimulatorAsset(string path, string suffix) =>
            path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

        private static VisualTreeAsset LoadTemplate()
        {
            string[] guids = AssetDatabase.FindAssets(
                TemplateName + " t:VisualTreeAsset");
            VisualTreeAsset result = null;
            string resultPath = null;

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index])
                    .Replace('\\', '/');

                if (!IsSimulatorAsset(path, TemplatePathSuffix))
                {
                    continue;
                }

                if (result != null)
                {
                    throw new InvalidOperationException(
                        $"IAP purchase simulator is declared by both " +
                        $"'{resultPath}' and '{path}'. Keep one template.");
                }

                result = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
                resultPath = path;
            }

            return result != null
                ? result
                : throw new InvalidOperationException(
                    "IAP purchase simulator template is unavailable. " +
                    "Reimport the IAP Editor assets.");
        }

        private static void Complete(
            IAPEditorPurchaseSimulation.Decision decision,
            bool destroyImmediately = false)
        {
            EnsureMainThread();
            TaskCompletionSource<IAPEditorPurchaseSimulation.Decision>
                completion = _completion;

            if (completion == null)
            {
                return;
            }

            ClearActiveView(destroyImmediately);
            completion.TrySetResult(decision);
        }

        private static void ScheduleConfirmation()
        {
            EnsureMainThread();
            EditorApplication.delayCall -= CompleteConfirmation;
            EditorApplication.delayCall += CompleteConfirmation;
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private static void CompleteConfirmation()
        {
            EditorApplication.delayCall -= CompleteConfirmation;
            if (_completion != null)
            {
                Complete(
                    IAPEditorPurchaseSimulation.Decision.Confirmed);
            }
        }

        private static void HandleEditorUpdate()
        {
            if (_completion == null)
            {
                return;
            }

            if (_root == null || _cancellationToken.IsCancellationRequested)
            {
                Complete(IAPEditorPurchaseSimulation.Decision.Cancelled);
            }
        }

        private static void ClearActiveView(bool destroyImmediately)
        {
            IAPPurchaseSimulationView view = _view;
            GameObject root = _root;
            _view = null;
            _root = null;
            _cancellationToken = default;
            _completion = null;
            EditorApplication.update -= HandleEditorUpdate;
            EditorApplication.delayCall -= CompleteConfirmation;

            if (view != null)
            {
                view.Dispose();
            }

            DestroyObject(root, destroyImmediately);
        }

        private static void CancelBeforeReload()
        {
            if (_completion != null)
            {
                Complete(
                    IAPEditorPurchaseSimulation.Decision.Cancelled,
                    true);
            }
        }

        private static void HandlePlayModeState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode &&
                _completion != null)
            {
                Complete(
                    IAPEditorPurchaseSimulation.Decision.Cancelled,
                    true);
            }
        }

        private static void EnsureMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != MainThreadId)
            {
                throw new InvalidOperationException(
                    "IAP Editor presentation must run on the Unity main thread.");
            }
        }

        private static void DestroyObject(
            UnityEngine.Object value,
            bool destroyImmediately)
        {
            if (value == null)
            {
                return;
            }

            if (destroyImmediately || !Application.isPlaying)
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
            else
            {
                UnityEngine.Object.Destroy(value);
            }
        }
    }
}
