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
        public LocalNotificationContent Content { get; }
        public string Title => Content.Title;
        public string Body => Content.Body;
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
            : this(
                id,
                new LocalNotificationContent(title, body),
                schedule,
                payload,
                badge,
                showInForeground,
                group)
        {
        }

        public LocalNotificationRequest(
            string id,
            LocalNotificationContent content,
            LocalNotificationSchedule schedule,
            string payload = "",
            int badge = 0,
            bool showInForeground = false,
            string group = "")
        {
            Id = RequireId(id);
            content.Validate();
            Content = content;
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
            Group = RequireOptionalGroup(group);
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

        internal static string RequireText(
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

        internal static string RequireGroup(string group)
        {
            string normalized = RequireOptionalGroup(group);
            if (normalized.Length == 0)
            {
                throw new ArgumentException(
                    "Notification group is required.",
                    nameof(group));
            }

            return normalized;
        }

        internal static string RequireOptionalGroup(string group)
        {
            if (string.IsNullOrWhiteSpace(group))
            {
                return string.Empty;
            }

            string normalized = group.Trim();
            if (normalized.Length > MaximumIdLength)
            {
                throw new ArgumentException(
                    $"Notification group cannot exceed {MaximumIdLength} " +
                    "characters.",
                    nameof(group));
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
                        "Notification group may only contain letters, " +
                        "numbers, periods, hyphens and underscores.",
                        nameof(group));
                }
            }

            return normalized;
        }
    }
}
