using System;
using UnityArchitect.Systems.Scheduling;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed partial class InAppNotificationService
    {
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
    }
}
