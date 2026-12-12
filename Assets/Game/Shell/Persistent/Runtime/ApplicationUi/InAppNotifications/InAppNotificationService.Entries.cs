using System;
using System.Collections.Generic;
using System.Threading;
using UnityArchitect.Systems.Scheduling;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed partial class InAppNotificationService
    {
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
