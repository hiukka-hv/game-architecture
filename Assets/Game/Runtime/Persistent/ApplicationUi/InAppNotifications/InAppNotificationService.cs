using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Scheduling;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed class InAppNotificationService :
        IInAppNotificationService,
        IDisposable
    {
        private readonly InAppNotificationConfig _config;
        private readonly IScheduler _scheduler;
        private readonly List<InAppNotificationRequest> _banners =
            new List<InAppNotificationRequest>();
        private readonly List<InAppNotificationRequest> _toastQueue =
            new List<InAppNotificationRequest>();

        private IScheduledTask _toastTask;
        private InAppNotificationRequest _currentToast;
        private bool _disposed;

        internal event Action Changed;

        internal InAppNotificationRequest CurrentBanner =>
            SelectCurrentBanner();

        internal InAppNotificationRequest CurrentToast =>
            _currentToast;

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

        public void Show(InAppNotificationRequest request)
        {
            ThrowIfDisposed();

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            switch (request.Lifetime)
            {
                case InAppNotificationLifetime.Transient:
                    ShowToast(request);
                    break;
                case InAppNotificationLifetime.UntilDismissed:
                    ShowBanner(request);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(request),
                        request.Lifetime,
                        "Unsupported in-app notification lifetime.");
            }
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

            bool bannerChanged = RemoveBanner(id);
            bool toastChanged = RemoveToast(id);

            if (bannerChanged || toastChanged)
            {
                Changed?.Invoke();
            }

            return bannerChanged || toastChanged;
        }

        public bool IsVisible(InAppNotificationId id)
        {
            ThrowIfDisposed();

            if (!id.IsValid)
            {
                return false;
            }

            if (_currentToast != null && _currentToast.Id == id)
            {
                return true;
            }

            InAppNotificationRequest banner = SelectCurrentBanner();
            return banner != null && banner.Id == id;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CancelToastTask();
            _banners.Clear();
            _toastQueue.Clear();
            _currentToast = null;
            Changed = null;
        }

        private void ShowBanner(InAppNotificationRequest request)
        {
            for (int index = 0; index < _banners.Count; index++)
            {
                if (_banners[index].Id != request.Id)
                {
                    continue;
                }

                _banners.RemoveAt(index);
                break;
            }

            _banners.Add(request);
            Changed?.Invoke();
        }

        private void ShowToast(InAppNotificationRequest request)
        {
            if (_currentToast != null && _currentToast.Id == request.Id)
            {
                _currentToast = request;
                ScheduleCurrentToast();
                Changed?.Invoke();
                return;
            }

            for (int index = 0; index < _toastQueue.Count; index++)
            {
                if (_toastQueue[index].Id == request.Id)
                {
                    _toastQueue[index] = request;
                    return;
                }
            }

            if (_currentToast == null)
            {
                _currentToast = request;
                ScheduleCurrentToast();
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

            _toastQueue.Add(request);
        }

        private bool RemoveBanner(InAppNotificationId id)
        {
            for (int index = 0; index < _banners.Count; index++)
            {
                if (_banners[index].Id != id)
                {
                    continue;
                }

                _banners.RemoveAt(index);
                return true;
            }

            return false;
        }

        private bool RemoveToast(InAppNotificationId id)
        {
            if (_currentToast != null && _currentToast.Id == id)
            {
                AdvanceToast(false);
                return true;
            }

            for (int index = 0; index < _toastQueue.Count; index++)
            {
                if (_toastQueue[index].Id != id)
                {
                    continue;
                }

                _toastQueue.RemoveAt(index);
                return true;
            }

            return false;
        }

        private InAppNotificationRequest SelectCurrentBanner()
        {
            InAppNotificationRequest selected = null;

            for (int index = 0; index < _banners.Count; index++)
            {
                InAppNotificationRequest candidate = _banners[index];
                if (selected == null || candidate.Severity >= selected.Severity)
                {
                    selected = candidate;
                }
            }

            return selected;
        }

        private void ScheduleCurrentToast()
        {
            CancelToastTask();
            _toastTask = _scheduler.Schedule(
                TimeSpan.FromSeconds(_config.ToastDurationSeconds),
                AdvanceToast,
                ScheduleTimeMode.Unscaled);
        }

        private void AdvanceToast()
        {
            AdvanceToast(true);
        }

        private void AdvanceToast(bool notify)
        {
            CancelToastTask();
            _currentToast = null;

            if (_toastQueue.Count > 0)
            {
                _currentToast = _toastQueue[0];
                _toastQueue.RemoveAt(0);
                ScheduleCurrentToast();
            }

            if (notify)
            {
                Changed?.Invoke();
            }
        }

        private void CancelToastTask()
        {
            _toastTask?.Dispose();
            _toastTask = null;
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
