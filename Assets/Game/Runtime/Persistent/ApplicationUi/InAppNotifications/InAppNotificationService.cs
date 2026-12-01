using System;
using System.Collections.Generic;
using System.Threading;
using UnityArchitect.Systems.Scheduling;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed class InAppNotificationService :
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

        private void ShowToast(
            InAppNotificationRequest request,
            long issuance)
        {
            int visibleIndex = FindVisibleToast(request.Id);
            if (visibleIndex >= 0)
            {
                ToastEntry entry = _visibleToasts[visibleIndex];
                entry.Update(
                    request,
                    issuance,
                    ScheduleToastExpiration(entry, issuance));
                RebuildVisibleRequests();
                Changed?.Invoke();
                return;
            }

            int queuedIndex = FindQueuedToast(request.Id);
            if (queuedIndex >= 0)
            {
                _toastQueue[queuedIndex] =
                    new NotificationEntry(request, issuance);
                return;
            }

            if (_visibleToasts.Count < _config.MaximumVisibleToasts)
            {
                AddVisibleToast(request, issuance);
                RebuildVisibleRequests();
                Changed?.Invoke();
                return;
            }

            if (_config.MaximumQueuedToasts == 0)
            {
                return;
            }

            if (_toastQueue.Count >= _config.MaximumQueuedToasts)
            {
                _toastQueue.RemoveAt(0);
            }

            _toastQueue.Add(new NotificationEntry(request, issuance));
        }

        private void AddVisibleToast(
            InAppNotificationRequest request,
            long issuance)
        {
            ToastEntry entry = new ToastEntry(request, issuance);
            entry.Update(
                request,
                issuance,
                ScheduleToastExpiration(entry, issuance));
            _visibleToasts.Add(entry);
        }

        private IScheduledTask ScheduleToastExpiration(ToastEntry entry, long issuance)
        {
            return _scheduler.Schedule(
                TimeSpan.FromSeconds(_config.ToastDurationSeconds),
                () => ExpireToast(entry, issuance),
                ScheduleTimeMode.Unscaled);
        }

        private void ExpireToast(ToastEntry entry, long issuance)
        {
            if (_disposed || entry.Issuance != issuance || !_visibleToasts.Remove(entry))
            {
                return;
            }

            entry.Dispose();
            PromoteQueuedToasts();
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

        private bool RemoveToast(
            InAppNotificationId id,
            long? issuance)
        {
            int visibleIndex = FindVisibleToast(id);
            if (visibleIndex >= 0 &&
                (!issuance.HasValue ||
                 _visibleToasts[visibleIndex].Issuance == issuance.Value))
            {
                ToastEntry entry = _visibleToasts[visibleIndex];
                _visibleToasts.RemoveAt(visibleIndex);
                entry.Dispose();
                PromoteQueuedToasts();
                return true;
            }

            int queuedIndex = FindQueuedToast(id);
            if (queuedIndex < 0 ||
                issuance.HasValue &&
                _toastQueue[queuedIndex].Issuance != issuance.Value)
            {
                return false;
            }

            _toastQueue.RemoveAt(queuedIndex);
            return true;
        }

        private void PromoteQueuedToasts()
        {
            while (_visibleToasts.Count < _config.MaximumVisibleToasts &&
                   _toastQueue.Count > 0)
            {
                NotificationEntry entry = _toastQueue[0];
                AddVisibleToast(entry.Request, entry.Issuance);
                _toastQueue.RemoveAt(0);
            }
        }

        private void RebuildVisibleRequests()
        {
            _banners.Sort(BannerEntryComparer.Instance);
            _visibleBanners.Clear();

            int bannerCount = Math.Min(
                _banners.Count,
                _config.MaximumVisibleBanners);
            for (int index = 0; index < bannerCount; index++)
            {
                _visibleBanners.Add(_banners[index].Request);
            }

            _visibleToastRequests.Clear();
            for (int index = 0; index < _visibleToasts.Count; index++)
            {
                _visibleToastRequests.Add(_visibleToasts[index].Request);
            }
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

        private int FindVisibleToast(InAppNotificationId id)
        {
            for (int index = 0; index < _visibleToasts.Count; index++)
            {
                if (_visibleToasts[index].Request.Id == id)
                {
                    return index;
                }
            }

            return -1;
        }

        private int FindQueuedToast(InAppNotificationId id)
        {
            for (int index = 0; index < _toastQueue.Count; index++)
            {
                if (_toastQueue[index].Request.Id == id)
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

        private sealed class NotificationHandle : IInAppNotificationHandle
        {
            private InAppNotificationService _owner;
            private readonly long _issuance;

            public InAppNotificationId Id { get; }

            public NotificationHandle(
                InAppNotificationService owner,
                InAppNotificationId id,
                long issuance)
            {
                _owner = owner;
                Id = id;
                _issuance = issuance;
            }

            public bool Dismiss()
            {
                InAppNotificationService owner = Interlocked.Exchange(
                    ref _owner,
                    null);
                return owner != null && owner.Dismiss(Id, _issuance);
            }

            public void Dispose()
            {
                Dismiss();
            }
        }

        private class NotificationEntry
        {
            public InAppNotificationRequest Request { get; protected set; }
            public long Issuance { get; protected set; }

            public NotificationEntry(
                InAppNotificationRequest request,
                long issuance)
            {
                Request = request;
                Issuance = issuance;
            }
        }

        private sealed class BannerEntry : NotificationEntry
        {
            public long Sequence { get; }

            public BannerEntry(
                InAppNotificationRequest request,
                long issuance,
                long sequence)
                : base(request, issuance)
            {
                Sequence = sequence;
            }
        }

        private sealed class BannerEntryComparer : IComparer<BannerEntry>
        {
            public static readonly BannerEntryComparer Instance =
                new BannerEntryComparer();

            public int Compare(BannerEntry left, BannerEntry right)
            {
                int severity = right.Request.Severity.CompareTo(
                    left.Request.Severity);
                return severity != 0
                    ? severity
                    : right.Sequence.CompareTo(left.Sequence);
            }
        }

        private sealed class ToastEntry : NotificationEntry, IDisposable
        {
            private IScheduledTask _expiration;

            public ToastEntry(
                InAppNotificationRequest request,
                long issuance)
                : base(request, issuance)
            {
            }

            public void Update(
                InAppNotificationRequest request,
                long issuance,
                IScheduledTask expiration)
            {
                IScheduledTask previous = _expiration;
                Request = request;
                Issuance = issuance;
                _expiration = expiration;
                previous?.Dispose();
            }

            public void Dispose()
            {
                IScheduledTask previous = _expiration;
                _expiration = null;
                previous?.Dispose();
            }
        }
    }
}
