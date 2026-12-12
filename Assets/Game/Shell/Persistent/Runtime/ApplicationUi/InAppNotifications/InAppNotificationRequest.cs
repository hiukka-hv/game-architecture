using System;
using System.Collections.Generic;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    public sealed class InAppNotificationRequest
    {
        private readonly object[] _arguments;
        private readonly IReadOnlyList<object> _readOnlyArguments;

        public InAppNotificationId Id { get; }
        public string LocalizationKey { get; }
        public IReadOnlyList<object> Arguments => _readOnlyArguments;
        public InAppNotificationSeverity Severity { get; }
        public InAppNotificationLifetime Lifetime { get; }

        public InAppNotificationRequest(
            InAppNotificationId id,
            string localizationKey,
            InAppNotificationSeverity severity,
            InAppNotificationLifetime lifetime,
            params object[] arguments)
        {
            if (!id.IsValid)
            {
                throw new ArgumentException(
                    "In-app notification id is invalid.",
                    nameof(id));
            }

            if (string.IsNullOrWhiteSpace(localizationKey) ||
                !string.Equals(
                    localizationKey,
                    localizationKey.Trim(),
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Notification localization key must contain a trimmed value.",
                    nameof(localizationKey));
            }

            if (!Enum.IsDefined(typeof(InAppNotificationSeverity), severity))
            {
                throw new ArgumentOutOfRangeException(nameof(severity));
            }

            if (!Enum.IsDefined(typeof(InAppNotificationLifetime), lifetime))
            {
                throw new ArgumentOutOfRangeException(nameof(lifetime));
            }

            Id = id;
            LocalizationKey = localizationKey;
            Severity = severity;
            Lifetime = lifetime;
            _arguments = Copy(arguments);
            _readOnlyArguments = Array.AsReadOnly(_arguments);
        }

        internal object[] CopyArguments()
        {
            return Copy(_arguments);
        }

        private static object[] Copy(object[] source)
        {
            if (source == null || source.Length == 0)
            {
                return Array.Empty<object>();
            }

            object[] copy = new object[source.Length];
            Array.Copy(source, copy, source.Length);
            return copy;
        }
    }
}
