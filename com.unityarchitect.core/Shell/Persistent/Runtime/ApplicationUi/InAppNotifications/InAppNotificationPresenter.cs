using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Pooling;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed class InAppNotificationPresenter :
        Presenter<InAppNotificationView>
    {
        private readonly InAppNotificationView _toastTemplate;
        private readonly RectTransform _bannerContainer;
        private readonly RectTransform _toastContainer;
        private readonly RectTransform _layoutRoot;
        private readonly InAppNotificationService _service;
        private readonly InAppNotificationConfig _config;
        private readonly IObjectPoolFactory _poolFactory;

        private SurfaceState _banners;
        private SurfaceState _toasts;

        public InAppNotificationPresenter(
            InAppNotificationView bannerTemplate,
            InAppNotificationView toastTemplate,
            RectTransform bannerContainer,
            RectTransform toastContainer,
            InAppNotificationService service,
            InAppNotificationConfig config,
            IObjectPoolFactory poolFactory)
            : base(bannerTemplate)
        {
            _toastTemplate = toastTemplate
                ?? throw new ArgumentNullException(nameof(toastTemplate));
            _bannerContainer = bannerContainer
                ?? throw new ArgumentNullException(nameof(bannerContainer));
            _toastContainer = toastContainer
                ?? throw new ArgumentNullException(nameof(toastContainer));
            _layoutRoot = bannerContainer.parent as RectTransform
                ?? throw new ArgumentException(
                    "Notification containers require a shared layout root.",
                    nameof(bannerContainer));
            if (!ReferenceEquals(_layoutRoot, toastContainer.parent))
            {
                throw new ArgumentException(
                    "Banner and toast containers must share one layout root.",
                    nameof(toastContainer));
            }

            _service = service
                ?? throw new ArgumentNullException(nameof(service));
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _poolFactory = poolFactory
                ?? throw new ArgumentNullException(nameof(poolFactory));
        }

        protected override void OnInitialize()
        {
            View.ValidateConfiguration();
            _toastTemplate.ValidateConfiguration();
            _config.Validate();

            _banners = CreateSurface(
                View,
                _bannerContainer,
                _config.MaximumVisibleBanners);
            _toasts = CreateSurface(
                _toastTemplate,
                _toastContainer,
                _config.MaximumVisibleToasts);
            View.ResetForPool();
            _toastTemplate.ResetForPool();
        }

        protected override void OnActivate()
        {
            _service.Changed += Render;
            Render();
        }

        protected override void OnDeactivate()
        {
            _service.Changed -= Render;
            ReleaseAll(_banners);
            ReleaseAll(_toasts);
        }

        protected override void OnDispose()
        {
            _service.Changed -= Render;
            ReleaseAll(_banners);
            ReleaseAll(_toasts);
            _banners?.Pool.Dispose();
            _toasts?.Pool.Dispose();
            _banners = null;
            _toasts = null;
        }

        private SurfaceState CreateSurface(
            InAppNotificationView template,
            RectTransform container,
            int retainedCapacity)
        {
            IObjectPool<InAppNotificationView> pool =
                _poolFactory.Create(
                    () => CreateView(template, container),
                    onReturn: view => view.ResetForPool(),
                    onDestroy: DestroyView,
                    initialCapacity: retainedCapacity,
                    maximumSize: retainedCapacity);
            return new SurfaceState(container, pool);
        }

        private static InAppNotificationView CreateView(
            InAppNotificationView template,
            Transform container)
        {
            InAppNotificationView view = UnityEngine.Object.Instantiate(
                template,
                container,
                false);
            view.name = template.name;
            return view;
        }

        private static void DestroyView(InAppNotificationView view)
        {
            if (view != null)
            {
                UnityEngine.Object.Destroy(view.gameObject);
            }
        }

        private void Render()
        {
            CaptureLayout(_banners);
            CaptureLayout(_toasts);
            RenderSurface(_banners, _service.VisibleBanners);
            RenderSurface(_toasts, _service.VisibleToasts);
            RebuildLayouts();
            PlayReflow(_banners);
            PlayReflow(_toasts);
            PlayEntering(_banners);
            PlayEntering(_toasts);
        }

        private void RenderSurface(
            SurfaceState surface,
            IReadOnlyList<InAppNotificationRequest> requests)
        {
            surface.Removals.Clear();
            foreach (KeyValuePair<InAppNotificationId, ViewSlot> pair in
                     surface.Active)
            {
                if (FindRequest(requests, pair.Key) == null)
                {
                    surface.Removals.Add(pair.Key);
                }
            }

            for (int index = 0; index < surface.Removals.Count; index++)
            {
                Retire(surface, surface.Removals[index]);
            }

            surface.Entering.Clear();
            for (int index = 0; index < requests.Count; index++)
            {
                InAppNotificationRequest request = requests[index];
                ViewSlot slot;

                if (!surface.Active.TryGetValue(request.Id, out slot))
                {
                    if (surface.Retiring.TryGetValue(request.Id, out slot))
                    {
                        surface.Retiring.Remove(request.Id);
                    }
                    else
                    {
                        slot = new ViewSlot(surface.Pool.Rent());
                    }

                    surface.Active.Add(request.Id, slot);
                    surface.Entering.Add(slot);
                }

                slot.View.Prepare(request);
                slot.View.transform.SetSiblingIndex(index);
            }

        }

        private void Retire(
            SurfaceState surface,
            InAppNotificationId id)
        {
            ViewSlot slot = surface.Active[id];
            surface.Active.Remove(id);
            surface.Retiring[id] = slot;
            slot.View.PlayExit(
                () => CompleteRetirement(surface, id, slot));
        }

        private void CompleteRetirement(
            SurfaceState surface,
            InAppNotificationId id,
            ViewSlot slot)
        {
            if (!surface.Retiring.TryGetValue(id, out ViewSlot current) ||
                !ReferenceEquals(current, slot))
            {
                return;
            }

            CaptureLayout(_banners);
            CaptureLayout(_toasts);
            surface.Retiring.Remove(id);
            surface.Pool.Return(slot.View);
            RebuildLayouts();
            PlayReflow(_banners);
            PlayReflow(_toasts);
        }

        private void RebuildLayouts()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_bannerContainer);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_toastContainer);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_layoutRoot);
        }

        private static void CaptureLayout(SurfaceState surface)
        {
            if (surface == null)
            {
                return;
            }

            foreach (ViewSlot slot in surface.Active.Values)
            {
                slot.View.CaptureLayoutPosition();
            }
        }

        private static void PlayReflow(SurfaceState surface)
        {
            if (surface == null)
            {
                return;
            }

            foreach (KeyValuePair<InAppNotificationId, ViewSlot> pair in
                     surface.Active)
            {
                if (!surface.Entering.Contains(pair.Value))
                {
                    pair.Value.View.PlayReflow();
                }
            }
        }

        private static void PlayEntering(SurfaceState surface)
        {
            for (int index = 0; index < surface.Entering.Count; index++)
            {
                surface.Entering[index].View.PlayEnter();
            }

            surface.Entering.Clear();
        }

        private static InAppNotificationRequest FindRequest(
            IReadOnlyList<InAppNotificationRequest> requests,
            InAppNotificationId id)
        {
            for (int index = 0; index < requests.Count; index++)
            {
                if (requests[index].Id == id)
                {
                    return requests[index];
                }
            }

            return null;
        }

        private static void ReleaseAll(SurfaceState surface)
        {
            if (surface == null)
            {
                return;
            }

            foreach (ViewSlot slot in surface.Active.Values)
            {
                surface.Pool.Return(slot.View);
            }

            foreach (ViewSlot slot in surface.Retiring.Values)
            {
                surface.Pool.Return(slot.View);
            }

            surface.Active.Clear();
            surface.Retiring.Clear();
            surface.Removals.Clear();
            surface.Entering.Clear();
        }

        private sealed class SurfaceState
        {
            public RectTransform Container { get; }
            public IObjectPool<InAppNotificationView> Pool { get; }
            public Dictionary<InAppNotificationId, ViewSlot> Active { get; } =
                new Dictionary<InAppNotificationId, ViewSlot>();
            public Dictionary<InAppNotificationId, ViewSlot> Retiring { get; } =
                new Dictionary<InAppNotificationId, ViewSlot>();
            public List<InAppNotificationId> Removals { get; } =
                new List<InAppNotificationId>();
            public List<ViewSlot> Entering { get; } =
                new List<ViewSlot>();

            public SurfaceState(
                RectTransform container,
                IObjectPool<InAppNotificationView> pool)
            {
                Container = container;
                Pool = pool;
            }
        }

        private sealed class ViewSlot
        {
            public InAppNotificationView View { get; }

            public ViewSlot(InAppNotificationView view)
            {
                View = view;
            }
        }
    }
}
