using System;
using System.Collections.Generic;
using System.Threading;
using UnityArchitect.Systems.Scheduling;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed partial class InAppNotificationService :
        IInAppNotificationService,
        IDisposable
    {
        private readonly InAppNotificationConfig _config;
        private readonly IScheduler _scheduler;
        private readonly List<BannerEntry> _banners =
            new List<BannerEntry>();
        private readonly List<ToastEntry> _visibleToasts =
            new List<ToastEntry>();
        private readonly List<NotificationEntry> _toastQueue =
            new List<NotificationEntry>();
        private readonly List<InAppNotificationRequest> _visibleBanners =
            new List<InAppNotificationRequest>();
        private readonly List<InAppNotificationRequest> _visibleToastRequests =
            new List<InAppNotificationRequest>();

        private long _sequence;
        private bool _disposed;

        internal event Action Changed;

        internal IReadOnlyList<InAppNotificationRequest> VisibleBanners =>
            _visibleBanners;

        internal IReadOnlyList<InAppNotificationRequest> VisibleToasts =>
            _visibleToastRequests;

        public InAppNotificationService(
            InAppNotificationConfig config,
            IScheduler scheduler)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _scheduler = scheduler
                ?? throw new ArgumentNullException(nameof(scheduler));
            _config.Validate();
        }

        public IInAppNotificationHandle Show(
            InAppNotificationRequest request)
        {
            ThrowIfDisposed();

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            long issuance = NextSequence();
            switch (request.Lifetime)
            {
                case InAppNotificationLifetime.Transient:
                    ShowToast(request, issuance);
                    break;
                case InAppNotificationLifetime.UntilDismissed:
                    ShowBanner(request, issuance);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(request),
                        request.Lifetime,
                        "Unsupported in-app notification lifetime.");
            }

            return new NotificationHandle(this, request.Id, issuance);
        }

        public bool Dismiss(InAppNotificationId id)
        {
            ThrowIfDisposed();

            if (!id.IsValid)
            {
                throw new ArgumentException(
                    "In-app notification id is invalid.",
                    nameof(id));
            }

            return Dismiss(id, null);
        }

        public bool IsVisible(InAppNotificationId id)
        {
            ThrowIfDisposed();

            if (!id.IsValid)
            {
                return false;
            }

            return Contains(_visibleBanners, id) ||
                   Contains(_visibleToastRequests, id);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            for (int index = 0; index < _visibleToasts.Count; index++)
            {
                _visibleToasts[index].Dispose();
            }

            _banners.Clear();
            _visibleBanners.Clear();
            _visibleToasts.Clear();
            _visibleToastRequests.Clear();
            _toastQueue.Clear();
            Changed = null;
        }

        private void ShowBanner(
            InAppNotificationRequest request,
            long issuance)
        {
            int index = FindBanner(request.Id);
            BannerEntry entry = new BannerEntry(
                request,
                issuance,
                NextSequence());

            if (index >= 0)
            {
                _banners[index] = entry;
            }
            else
            {
                _banners.Add(entry);
            }

            RebuildVisibleRequests();
            Changed?.Invoke();
        }

        private bool Dismiss(
            InAppNotificationId id,
            long? issuance)
        {
            if (_disposed)
            {
                return false;
            }

            bool bannerChanged = RemoveBanner(id, issuance);
            bool toastChanged = RemoveToast(id, issuance);

            if (!bannerChanged && !toastChanged)
            {
                return false;
            }

            RebuildVisibleRequests();
            Changed?.Invoke();
            return true;
        }

        private bool RemoveBanner(
            InAppNotificationId id,
            long? issuance)
        {
            int index = FindBanner(id);
            if (index < 0 ||
                issuance.HasValue &&
                _banners[index].Issuance != issuance.Value)
            {
                return false;
            }

            _banners.RemoveAt(index);
            return true;
        }

        private int FindBanner(InAppNotificationId id)
        {
            for (int index = 0; index < _banners.Count; index++)
            {
                if (_banners[index].Request.Id == id)
                {
                    return index;
                }
            }

            return -1;
        }

        private long NextSequence()
        {
            _sequence++;
            return _sequence;
        }

        private static bool Contains(
            IReadOnlyList<InAppNotificationRequest> requests,
            InAppNotificationId id)
        {
            for (int index = 0; index < requests.Count; index++)
            {
                if (requests[index].Id == id)
                {
                    return true;
                }
            }

            return false;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(InAppNotificationService));
            }
        }
    }
}
