using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public class UnityUINavigationScreen :
        MonoBehaviour,
        IUINavigationTarget
    {
        [SerializeField]
        [Tooltip(
            "Route for resident scene targets. Addressable catalog targets " +
            "receive their stable route when instantiated.")]
        private string route;

        [SerializeField]
        private UINavigationLayer layer;

        [SerializeField]
        private CanvasGroup canvasGroup;

        [SerializeField]
        private GameObject visualRoot;

        [SerializeField]
        private UnityUINavigationTransition transition;

        [SerializeField]
        private bool hideWhenPaused = true;

        [SerializeField]
        private Canvas popupCanvas;

        private int _popupBaseSortingOrder;
        private string _runtimeRoute;

        public string Route =>
            string.IsNullOrEmpty(_runtimeRoute)
                ? route
                : _runtimeRoute;

        public UINavigationLayer Layer => layer;

        public Task PrepareAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default)
        {
            ValidateContext(context);
            return PrepareCoreAsync(context, cancellationToken);
        }

        public Task EnterAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default)
        {
            ValidateContext(context);
            return SetEnteredAsync(context, cancellationToken);
        }

        public Task ExitAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default)
        {
            ValidateContext(context);
            return SetExitedAsync(context, cancellationToken);
        }

        public Task PauseAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default)
        {
            ValidateContext(context);
            return SetPausedAsync(context, cancellationToken);
        }

        public Task ResumeAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default)
        {
            ValidateContext(context);
            return SetEnteredAsync(context, cancellationToken);
        }

        internal void ValidateConfiguration()
        {
            _ = new UINavigationRequest(Route);

            if (!Enum.IsDefined(typeof(UINavigationLayer), layer))
            {
                throw new InvalidOperationException(
                    $"Navigation target '{name}' has unsupported layer '{layer}'.");
            }

            CanvasGroup configuredCanvasGroup = GetCanvasGroup();
            GameObject configuredVisualRoot = GetVisualRoot();

            if (configuredVisualRoot != gameObject &&
                !configuredVisualRoot.transform.IsChildOf(transform))
            {
                throw new InvalidOperationException(
                    $"Navigation target '{name}' visual root must be the target GameObject or its child.");
            }

            if (configuredCanvasGroup.gameObject != configuredVisualRoot &&
                !configuredCanvasGroup.transform.IsChildOf(
                    configuredVisualRoot.transform))
            {
                throw new InvalidOperationException(
                    $"Navigation target '{name}' CanvasGroup must belong to its visual root hierarchy.");
            }

            if (layer == UINavigationLayer.Popup && GetPopupCanvas() == null)
            {
                throw new InvalidOperationException(
                    $"Popup navigation target '{name}' requires a Canvas for deterministic sorting.");
            }

            transition?.Validate();
        }

        internal void BindRuntimeRoute(
            string runtimeRoute,
            UINavigationLayer runtimeLayer)
        {
            string requiredRoute =
                new UINavigationRequest(runtimeRoute).Route;

            if (runtimeLayer != layer)
            {
                throw new InvalidOperationException(
                    $"Navigation target '{name}' is configured as layer " +
                    $"'{layer}', but catalog route '{requiredRoute}' is " +
                    $"registered as '{runtimeLayer}'.");
            }

            if (!string.IsNullOrEmpty(_runtimeRoute) &&
                !string.Equals(
                    _runtimeRoute,
                    requiredRoute,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Navigation target '{name}' is already bound to " +
                    $"route '{_runtimeRoute}'.");
            }

            _runtimeRoute = requiredRoute;
        }

        internal void InitializeVisualState(
            bool visible,
            int popupBaseSortingOrder)
        {
            ValidateConfiguration();
            _popupBaseSortingOrder = popupBaseSortingOrder;

            GameObject root = GetVisualRoot();
            CanvasGroup group = GetCanvasGroup();

            if (visible)
            {
                root.SetActive(true);
                group.alpha = 1f;
                group.interactable = true;
                group.blocksRaycasts = true;
            }
            else
            {
                group.interactable = false;
                group.blocksRaycasts = false;
                group.alpha = 0f;
                root.SetActive(false);
            }

            if (layer == UINavigationLayer.Popup)
            {
                ApplyPopupOrder(0);
            }
        }

        protected virtual UniTask OnPrepareAsync(
            object payload,
            CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        private async Task PrepareCoreAsync(
            UINavigationContext context,
            CancellationToken cancellationToken)
        {
            await UniTask.SwitchToMainThread(cancellationToken);
            ThrowIfDestroyed();
            await OnPrepareAsync(
                context.Request.Payload,
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        }

        private async Task SetEnteredAsync(
            UINavigationContext context,
            CancellationToken cancellationToken)
        {
            await UniTask.SwitchToMainThread(cancellationToken);
            ThrowIfDestroyed();

            VisualState previous = CaptureState();

            try
            {
                GameObject root = GetVisualRoot();
                CanvasGroup group = GetCanvasGroup();

                root.SetActive(true);
                group.interactable = false;
                group.blocksRaycasts = false;

                if (layer == UINavigationLayer.Popup)
                {
                    ApplyPopupOrder(context.Order);
                }

                if (transition != null)
                {
                    await transition.EnterAsync(group, cancellationToken);
                }
                else
                {
                    group.alpha = 1f;
                }

                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfDestroyed();
                group.alpha = 1f;
                group.blocksRaycasts = true;
                group.interactable = true;
            }
            catch
            {
                await RestoreAsync(previous);
                throw;
            }
        }

        private async Task SetExitedAsync(
            UINavigationContext context,
            CancellationToken cancellationToken)
        {
            await UniTask.SwitchToMainThread(cancellationToken);
            ThrowIfDestroyed();

            VisualState previous = CaptureState();

            try
            {
                CanvasGroup group = GetCanvasGroup();
                group.interactable = false;
                group.blocksRaycasts = false;

                if (transition != null && GetVisualRoot().activeSelf)
                {
                    await transition.ExitAsync(group, cancellationToken);
                }
                else
                {
                    group.alpha = 0f;
                }

                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfDestroyed();
                group.alpha = 0f;
                GetVisualRoot().SetActive(false);
            }
            catch
            {
                await RestoreAsync(previous);
                throw;
            }
        }

        private async Task SetPausedAsync(
            UINavigationContext context,
            CancellationToken cancellationToken)
        {
            await UniTask.SwitchToMainThread(cancellationToken);
            ThrowIfDestroyed();

            VisualState previous = CaptureState();

            try
            {
                CanvasGroup group = GetCanvasGroup();
                group.interactable = false;
                group.blocksRaycasts = false;

                if (!hideWhenPaused)
                {
                    return;
                }

                if (transition != null && GetVisualRoot().activeSelf)
                {
                    await transition.ExitAsync(group, cancellationToken);
                }
                else
                {
                    group.alpha = 0f;
                }

                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfDestroyed();
                group.alpha = 0f;
                GetVisualRoot().SetActive(false);
            }
            catch
            {
                await RestoreAsync(previous);
                throw;
            }
        }

        private async UniTask RestoreAsync(VisualState state)
        {
            await UniTask.SwitchToMainThread();

            if (!this)
            {
                return;
            }

            GameObject root = GetVisualRoot();
            root.SetActive(true);
            CanvasGroup group = GetCanvasGroup();
            group.alpha = state.Alpha;
            group.interactable = state.Interactable;
            group.blocksRaycasts = state.BlocksRaycasts;

            if (state.HasPopupCanvas)
            {
                Canvas canvas = GetPopupCanvas();
                canvas.overrideSorting = state.OverrideSorting;
                canvas.sortingOrder = state.SortingOrder;
            }

            root.SetActive(state.Active);
        }

        private VisualState CaptureState()
        {
            CanvasGroup group = GetCanvasGroup();
            Canvas canvas = GetPopupCanvas();

            return new VisualState(
                GetVisualRoot().activeSelf,
                group.alpha,
                group.interactable,
                group.blocksRaycasts,
                canvas != null,
                canvas != null && canvas.overrideSorting,
                canvas != null ? canvas.sortingOrder : 0);
        }

        private void ApplyPopupOrder(int order)
        {
            Canvas canvas = GetPopupCanvas();

            if (canvas == null)
            {
                return;
            }

            canvas.overrideSorting = true;

            try
            {
                canvas.sortingOrder = checked(
                    _popupBaseSortingOrder + order);
            }
            catch (OverflowException exception)
            {
                throw new InvalidOperationException(
                    $"Popup sorting order overflowed for target '{name}'.",
                    exception);
            }
        }

        private CanvasGroup GetCanvasGroup()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            return canvasGroup != null
                ? canvasGroup
                : throw new InvalidOperationException(
                    $"Navigation target '{name}' is missing its CanvasGroup.");
        }

        private GameObject GetVisualRoot()
        {
            return visualRoot != null
                ? visualRoot
                : gameObject;
        }

        private Canvas GetPopupCanvas()
        {
            if (popupCanvas == null &&
                layer == UINavigationLayer.Popup)
            {
                popupCanvas = GetComponent<Canvas>();
            }

            return popupCanvas;
        }

        private void ValidateContext(UINavigationContext context)
        {
            if (context.Layer != layer ||
                !string.Equals(
                    context.Request.Route,
                    Route,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Navigation target '{name}' cannot handle route " +
                    $"'{context.Request.Route}' in layer '{context.Layer}'.");
            }
        }

        private void ThrowIfDestroyed()
        {
            if (!this)
            {
                throw new ObjectDisposedException(
                    nameof(UnityUINavigationScreen));
            }
        }

        private readonly struct VisualState
        {
            public bool Active { get; }
            public float Alpha { get; }
            public bool Interactable { get; }
            public bool BlocksRaycasts { get; }
            public bool HasPopupCanvas { get; }
            public bool OverrideSorting { get; }
            public int SortingOrder { get; }

            public VisualState(
                bool active,
                float alpha,
                bool interactable,
                bool blocksRaycasts,
                bool hasPopupCanvas,
                bool overrideSorting,
                int sortingOrder)
            {
                Active = active;
                Alpha = alpha;
                Interactable = interactable;
                BlocksRaycasts = blocksRaycasts;
                HasPopupCanvas = hasPopupCanvas;
                OverrideSorting = overrideSorting;
                SortingOrder = sortingOrder;
            }
        }
    }
}
