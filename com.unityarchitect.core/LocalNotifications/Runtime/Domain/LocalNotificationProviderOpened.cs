
namespace UnityArchitect.Systems.LocalNotifications
{
    public sealed class LocalNotificationProviderOpened
    {
        public int NativeId { get; }
        public string Payload { get; }

        public LocalNotificationProviderOpened(int nativeId, string payload)
        {
            NativeId = nativeId;
            Payload = payload ?? string.Empty;
        }
    }
}
