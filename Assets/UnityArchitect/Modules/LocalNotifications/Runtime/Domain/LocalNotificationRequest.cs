using System;

namespace UnityArchitect.Systems.LocalNotifications
{
    public sealed class LocalNotificationRequest
    {
        public const int MaximumIdLength = 128;
        public const int MaximumTitleLength = 256;
        public const int MaximumBodyLength = 2048;
        public const int MaximumPayloadLength = 4096;

        public string Id { get; }
        public string Title { get; }
        public string Body { get; }
        public LocalNotificationSchedule Schedule { get; }
        public string Payload { get; }
        public int Badge { get; }
        public bool ShowInForeground { get; }
        public string Group { get; }

        public LocalNotificationRequest(
            string id,
            string title,
            string body,
            LocalNotificationSchedule schedule,
            string payload = "",
            int badge = 0,
            bool showInForeground = false,
            string group = "")
        {
            Id = RequireId(id);
            Title = RequireText(
                title,
                nameof(title),
                MaximumTitleLength);
            Body = RequireText(
                body,
                nameof(body),
                MaximumBodyLength);
            Schedule = schedule;
            Schedule.ValidateForScheduling();
            Payload = RequireOptionalText(
                payload,
                nameof(payload),
                MaximumPayloadLength);

            if (badge < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(badge));
            }

            Badge = badge;
            ShowInForeground = showInForeground;
            Group = RequireOptionalText(
                group,
                nameof(group),
                MaximumIdLength);
        }

        internal static string RequireId(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException(
                    "Notification id is required.",
                    nameof(id));
            }

            string normalized = id.Trim();

            if (normalized.Length > MaximumIdLength)
            {
                throw new ArgumentException(
                    $"Notification id cannot exceed {MaximumIdLength} characters.",
                    nameof(id));
            }

            for (int index = 0; index < normalized.Length; index++)
            {
                char character = normalized[index];
                bool valid =
                    char.IsLetterOrDigit(character) ||
                    character == '.' ||
                    character == '-' ||
                    character == '_';

                if (!valid)
                {
                    throw new ArgumentException(
                        "Notification id may only contain letters, numbers, " +
                        "periods, hyphens and underscores.",
                        nameof(id));
                }
            }

            return normalized;
        }

        private static string RequireText(
            string value,
            string parameterName,
            int maximumLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Notification text is required.",
                    parameterName);
            }

            string normalized = value.Trim();

            if (normalized.Length > maximumLength)
            {
                throw new ArgumentException(
                    $"Notification text cannot exceed {maximumLength} characters.",
                    parameterName);
            }

            return normalized;
        }

        private static string RequireOptionalText(
            string value,
            string parameterName,
            int maximumLength)
        {
            string normalized = value ?? string.Empty;

            if (normalized.Length > maximumLength)
            {
                throw new ArgumentException(
                    $"Notification value cannot exceed {maximumLength} characters.",
                    parameterName);
            }

            return normalized;
        }
    }
}
