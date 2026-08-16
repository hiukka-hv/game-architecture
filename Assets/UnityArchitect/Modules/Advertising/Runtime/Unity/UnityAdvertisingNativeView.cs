using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AddComponentMenu("Unity Architect/Advertising/Native Ad")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(UnityAdvertisingNativeVisibilityRelay))]
    public sealed class UnityAdvertisingNativeView :
        UnityAdvertisingComponent
    {
        [AdvertisingPlacementId(AdvertisingBehavior.Display, "native")]
        [SerializeField]
        private string placementId;

        [SerializeField]
        private RectTransform viewRect;

        [SerializeField]
        private bool showOnEnable = true;

        private readonly Vector3[] _worldCorners = new Vector3[4];
        private UnityAdvertisingNativeVisibilityRelay _visibilityRelay;
        private AdvertisingNativeOverlayRect _lastAttemptedLayout;
        private bool _hasLastAttemptedLayout;
        private bool _ownerAvailable;
        private bool _wantsToShow;
        private bool _reconcileRequested;
        private bool _reconcileRunning;
        private int _lastScreenWidth = -1;
        private int _lastScreenHeight = -1;

        protected override string ConfiguredPlacementId => placementId;
        protected override AdvertisingBehavior RequiredBehavior =>
            AdvertisingBehavior.Display;
        protected override string RequiredFormatKey => "native";

        public void Show()
        {
            _wantsToShow = true;
            RequestReconcile();
        }

        public void Hide()
        {
            _wantsToShow = false;
            RequestReconcile();
        }

        public void DestroyAd()
        {
            _wantsToShow = false;

            if (IsInitialized)
            {
                Observe(Service.DestroyDisplayAsync(
                    PlacementKey,
                    CancellationToken.None));
            }
        }

        internal void SetOwnerAvailable(bool available)
        {
            if (_ownerAvailable == available)
            {
                return;
            }

            _ownerAvailable = available;
            RequestReconcile();
        }

        protected override void OnInitialized()
        {
            if (viewRect == null)
            {
                viewRect = (RectTransform)transform;
            }

            _visibilityRelay =
                GetComponent<UnityAdvertisingNativeVisibilityRelay>();
            _visibilityRelay.Bind(this);
        }

        protected override void OnRuntimeActivated()
        {
            if (showOnEnable)
            {
                _wantsToShow = true;
            }

            RequestReconcile();
        }

        protected override void OnRuntimeDeactivated()
        {
            if (IsRuntimeDisposing)
            {
                return;
            }

            RequestReconcile();
        }

        protected override void OnPlacementChanged(
            AdvertisingPlacementSnapshot snapshot)
        {
            if (!snapshot.IsRemoved &&
                !snapshot.IsVisible &&
                IsRuntimeActive &&
                _ownerAvailable &&
                _wantsToShow &&
                snapshot.Availability == AdvertisingAvailability.Ready)
            {
                RequestReconcile();
            }
        }

        protected override void OnDisposing()
        {
            _wantsToShow = false;
            _reconcileRequested = false;

            if (IsInitialized)
            {
                Observe(Service.DestroyDisplayAsync(
                    PlacementKey,
                    CancellationToken.None));
            }
        }

        protected override void OnDisposed()
        {
            _visibilityRelay = null;
            _hasLastAttemptedLayout = false;
        }

        private void LateUpdate()
        {
            if (!IsInitialized ||
                !IsRuntimeActive ||
                !_ownerAvailable ||
                !_wantsToShow)
            {
                return;
            }

            if (Screen.width != _lastScreenWidth ||
                Screen.height != _lastScreenHeight ||
                TryGetViewportRect(out AdvertisingNativeOverlayRect layout) &&
                (!_hasLastAttemptedLayout ||
                 layout != _lastAttemptedLayout))
            {
                RequestReconcile();
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (IsInitialized)
            {
                RequestReconcile();
            }
        }

        private void RequestReconcile()
        {
            if (!IsInitialized)
            {
                return;
            }

            _reconcileRequested = true;

            if (!_reconcileRunning)
            {
                Observe(ReconcileAsync());
            }
        }

        private async Task ReconcileAsync()
        {
            if (_reconcileRunning)
            {
                return;
            }

            _reconcileRunning = true;

            try
            {
                do
                {
                    _reconcileRequested = false;
                    bool shouldShow =
                        IsRuntimeActive &&
                        _ownerAvailable &&
                        _wantsToShow &&
                        !Service.IsRemoved(PlacementKey);

                    if (!shouldShow)
                    {
                        await Service.SetDisplayVisibleAsync(
                            PlacementKey,
                            false,
                            CancellationToken.None);
                        continue;
                    }

                    AdvertisingOperationResult preload =
                        await Service.PreloadAsync(
                            PlacementKey,
                            LifetimeToken);

                    if (preload.Status ==
                            AdvertisingOperationStatus.Failed ||
                        preload.Status ==
                            AdvertisingOperationStatus.NotReady ||
                        !IsRuntimeActive ||
                        !_ownerAvailable ||
                        !_wantsToShow)
                    {
                        continue;
                    }

                    if (!TryGetViewportRect(
                            out AdvertisingNativeOverlayRect layout))
                    {
                        throw new InvalidOperationException(
                            $"Native Ad '{name}' has no valid screen-space RectTransform layout.");
                    }

                    var request = new AdvertisingNativeOverlayRequest(
                        PlacementKey,
                        layout);
                    _lastAttemptedLayout = layout;
                    _hasLastAttemptedLayout = true;
                    AdvertisingOperationResult layoutResult =
                        await Service.UpdateNativeOverlayAsync(
                            request,
                            LifetimeToken);

                    if (layoutResult.Status !=
                        AdvertisingOperationStatus.Completed)
                    {
                        throw new InvalidOperationException(
                            string.IsNullOrWhiteSpace(layoutResult.Message)
                                ? $"Native Ad '{name}' provider rejected its layout."
                                : layoutResult.Message);
                    }

                    if (IsRuntimeActive &&
                        _ownerAvailable &&
                        _wantsToShow)
                    {
                        await Service.SetDisplayVisibleAsync(
                            PlacementKey,
                            true,
                            LifetimeToken);
                    }
                }
                while (_reconcileRequested);
            }
            finally
            {
                _reconcileRunning = false;
            }
        }

        private bool TryGetViewportRect(
            out AdvertisingNativeOverlayRect viewportRect)
        {
            viewportRect = default;

            if (viewRect == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return false;
            }

            Canvas canvas = viewRect.GetComponentInParent<Canvas>();
            Camera camera = canvas != null &&
                            canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            viewRect.GetWorldCorners(_worldCorners);
            Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(
                camera,
                _worldCorners[0]);
            Vector2 topRight = RectTransformUtility.WorldToScreenPoint(
                camera,
                _worldCorners[2]);
            float xMin = Mathf.Clamp(
                Mathf.Min(bottomLeft.x, topRight.x),
                0f,
                Screen.width);
            float xMax = Mathf.Clamp(
                Mathf.Max(bottomLeft.x, topRight.x),
                0f,
                Screen.width);
            float yMin = Mathf.Clamp(
                Mathf.Min(bottomLeft.y, topRight.y),
                0f,
                Screen.height);
            float yMax = Mathf.Clamp(
                Mathf.Max(bottomLeft.y, topRight.y),
                0f,
                Screen.height);

            if (xMax - xMin < 1f || yMax - yMin < 1f)
            {
                return false;
            }

            viewportRect = new AdvertisingNativeOverlayRect(
                xMin / Screen.width,
                yMin / Screen.height,
                (xMax - xMin) / Screen.width,
                (yMax - yMin) / Screen.height);
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            return true;
        }

        private void OnValidate()
        {
            MigrateLegacyPlacement(ref placementId);

            if (viewRect == null)
            {
                viewRect = transform as RectTransform;
            }
        }
    }
}
