namespace UnityArchitect.Systems.LocalNotifications
{
    public readonly struct LocalNotificationContent
    {
        public string Title { get; }
        public string Body { get; }

        public LocalNotificationContent(string title, string body)
        {
            Title = LocalNotificationRequest.RequireText(
                title,
                nameof(title),
                LocalNotificationRequest.MaximumTitleLength);
            Body = LocalNotificationRequest.RequireText(
                body,
                nameof(body),
                LocalNotificationRequest.MaximumBodyLength);
        }

        internal void Validate()
        {
            LocalNotificationRequest.RequireText(
                Title,
                nameof(Title),
                LocalNotificationRequest.MaximumTitleLength);
            LocalNotificationRequest.RequireText(
                Body,
                nameof(Body),
                LocalNotificationRequest.MaximumBodyLength);
        }
    }
}
