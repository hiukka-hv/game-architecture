namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    public interface IInAppNotificationService
    {
        void Show(InAppNotificationRequest request);

        bool Dismiss(InAppNotificationId id);

        bool IsVisible(InAppNotificationId id);
    }
}
