using System;
using System.Globalization;

namespace UnityArchitect.Systems.Analytics
{
    public enum AnalyticsValueType
    {
        String = 0,
        Boolean = 1,
        Integer = 2,
        Number = 3
    }

    public readonly struct AnalyticsValue : IEquatable<AnalyticsValue>
    {
        public AnalyticsValueType Type { get; }

        private string StringValue { get; }
        private bool BooleanValue { get; }
        private long IntegerValue { get; }
        private double NumberValue { get; }

        private AnalyticsValue(
            AnalyticsValueType type,
            string stringValue,
            bool booleanValue,
            long integerValue,
            double numberValue)
        {
            Type = type;
            StringValue = stringValue;
            BooleanValue = booleanValue;
            IntegerValue = integerValue;
            NumberValue = numberValue;
        }

        public static AnalyticsValue FromString(string value)
        {
            return new AnalyticsValue(
                AnalyticsValueType.String,
                value ?? string.Empty,
                false,
                0L,
                0d);
        }

        public static AnalyticsValue FromBoolean(bool value)
        {
            return new AnalyticsValue(
                AnalyticsValueType.Boolean,
                null,
                value,
                0L,
                0d);
        }

        public static AnalyticsValue FromInteger(long value)
        {
            return new AnalyticsValue(
                AnalyticsValueType.Integer,
                null,
                false,
                value,
                0d);
        }

        public static AnalyticsValue FromNumber(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Analytics number must be finite.");
            }

            return new AnalyticsValue(
                AnalyticsValueType.Number,
                null,
                false,
                0L,
                value);
        }

        public bool TryGetString(out string value)
        {
            value = Type == AnalyticsValueType.String
                ? StringValue ?? string.Empty
                : null;
            return Type == AnalyticsValueType.String;
        }

        public bool TryGetBoolean(out bool value)
        {
            value = BooleanValue;
            return Type == AnalyticsValueType.Boolean;
        }

        public bool TryGetInteger(out long value)
        {
            value = IntegerValue;
            return Type == AnalyticsValueType.Integer;
        }

        public bool TryGetNumber(out double value)
        {
            value = NumberValue;
            return Type == AnalyticsValueType.Number;
        }

        public bool Equals(AnalyticsValue other)
        {
            return Type == other.Type &&
                   string.Equals(
                       StringValue,
                       other.StringValue,
                       StringComparison.Ordinal) &&
                   BooleanValue == other.BooleanValue &&
                   IntegerValue == other.IntegerValue &&
                   NumberValue.Equals(other.NumberValue);
        }

        public override bool Equals(object value)
        {
            return value is AnalyticsValue other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Type;
                hash = hash * 397 ^
                       (StringValue == null
                           ? 0
                           : StringComparer.Ordinal.GetHashCode(StringValue));
                hash = hash * 397 ^ BooleanValue.GetHashCode();
                hash = hash * 397 ^ IntegerValue.GetHashCode();
                hash = hash * 397 ^ NumberValue.GetHashCode();
                return hash;
            }
        }

        public override string ToString()
        {
            switch (Type)
            {
                case AnalyticsValueType.String:
                    return StringValue ?? string.Empty;
                case AnalyticsValueType.Boolean:
                    return BooleanValue.ToString();
                case AnalyticsValueType.Integer:
                    return IntegerValue.ToString(CultureInfo.InvariantCulture);
                case AnalyticsValueType.Number:
                    return NumberValue.ToString(CultureInfo.InvariantCulture);
                default:
                    return string.Empty;
            }
        }

        internal void Validate(string key, int maximumStringLength)
        {
            if (!Enum.IsDefined(typeof(AnalyticsValueType), Type))
            {
                throw new ArgumentException(
                    $"Analytics property '{key}' has unsupported value " +
                    $"type '{Type}'.",
                    nameof(Type));
            }

            if (Type == AnalyticsValueType.String &&
                (StringValue?.Length ?? 0) > maximumStringLength)
            {
                throw new ArgumentException(
                    $"Analytics property '{key}' exceeds the configured " +
                    $"string length of {maximumStringLength}.",
                    nameof(StringValue));
            }

            if (Type == AnalyticsValueType.Number &&
                (double.IsNaN(NumberValue) ||
                 double.IsInfinity(NumberValue)))
            {
                throw new ArgumentException(
                    $"Analytics property '{key}' has a non-finite number.",
                    nameof(NumberValue));
            }
        }
    }
}
