namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    public interface IInAppNotificationService
    {
        IInAppNotificationHandle Show(InAppNotificationRequest request);

        bool Dismiss(InAppNotificationId id);

        bool IsVisible(InAppNotificationId id);
    }
}
