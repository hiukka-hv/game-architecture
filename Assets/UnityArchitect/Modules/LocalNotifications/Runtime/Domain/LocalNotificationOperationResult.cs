
namespace UnityArchitect.Systems.LocalNotifications
{
    public sealed class LocalNotificationOperationResult
    {
        public LocalNotificationOperationStatus Status { get; }
        public string Id { get; }
        public string Error { get; }

        public bool Success =>
            Status == LocalNotificationOperationStatus.Succeeded;

        public LocalNotificationOperationResult(
            LocalNotificationOperationStatus status,
            string id = "",
            string error = "")
        {
            Status = status;
            Id = id ?? string.Empty;
            Error = error ?? string.Empty;
        }
    }
}
