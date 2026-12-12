using System;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    public readonly struct InAppNotificationId :
        IEquatable<InAppNotificationId>
    {
        public string Value { get; }

        public bool IsValid =>
            !string.IsNullOrEmpty(Value);

        public InAppNotificationId(string value)
        {
            Validate(value);
            Value = value;
        }

        public bool Equals(InAppNotificationId other)
        {
            return string.Equals(
                Value,
                other.Value,
                StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is InAppNotificationId other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Value == null
                ? 0
                : StringComparer.Ordinal.GetHashCode(Value);
        }

        public override string ToString()
        {
            return Value ?? string.Empty;
        }

        public static bool operator ==(
            InAppNotificationId left,
            InAppNotificationId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            InAppNotificationId left,
            InAppNotificationId right)
        {
            return !left.Equals(right);
        }

        private static void Validate(string value)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !string.Equals(value, value.Trim(), StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "In-app notification id must contain a trimmed value.",
                    nameof(value));
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                bool isLowercaseLetter =
                    character >= 'a' && character <= 'z';
                bool isDigit = character >= '0' && character <= '9';
                bool isSeparator =
                    character == '.' ||
                    character == '-' ||
                    character == '_';

                if (!isLowercaseLetter && !isDigit && !isSeparator)
                {
                    throw new ArgumentException(
                        "In-app notification id must use lowercase runtime " +
                        "identifier characters.",
                        nameof(value));
                }
            }
        }
    }
}
