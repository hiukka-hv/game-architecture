using System;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    public interface IInAppNotificationHandle : IDisposable
    {
        InAppNotificationId Id { get; }

        bool Dismiss();
    }
}
