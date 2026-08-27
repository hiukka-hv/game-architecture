using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UnityArchitect.Systems.RemoteConfig
{
    /// <summary>
    /// Defines the serialized and provider-neutral value formats supported by
    /// Remote Config. Integer and Number both map to Firebase Number values.
    /// </summary>
    public enum RemoteConfigValueType
    {
        String = 0,
        Boolean = 1,
        Integer = 2,
        Number = 3,
        Json = 4
    }

    public readonly struct RemoteConfigValue :
        IEquatable<RemoteConfigValue>
    {
        public RemoteConfigValueType Type { get; }

        internal string StringValue { get; }
        internal bool BooleanValue { get; }
        internal long IntegerValue { get; }
        internal double NumberValue { get; }

        private RemoteConfigValue(
            RemoteConfigValueType type,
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

        public static RemoteConfigValue FromString(string value)
        {
            return new RemoteConfigValue(
                RemoteConfigValueType.String,
                value ?? string.Empty,
                false,
                0L,
                0d);
        }

        public static RemoteConfigValue FromBoolean(bool value)
        {
            return new RemoteConfigValue(
                RemoteConfigValueType.Boolean,
                null,
                value,
                0L,
                0d);
        }

        public static RemoteConfigValue FromInteger(long value)
        {
            return new RemoteConfigValue(
                RemoteConfigValueType.Integer,
                null,
                false,
                value,
                0d);
        }

        public static RemoteConfigValue FromNumber(double value)
        {
            if (double.IsNaN(value) ||
                double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Remote Config number must be finite.");
            }

            return new RemoteConfigValue(
                RemoteConfigValueType.Number,
                null,
                false,
                0L,
                value);
        }

        public static RemoteConfigValue FromJson(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Remote Config JSON cannot be empty.",
                    nameof(value));
            }

            string normalized;
            try
            {
                normalized = JToken
                    .Parse(value)
                    .ToString(Formatting.None);
            }
            catch (JsonException exception)
            {
                throw new ArgumentException(
                    "Remote Config JSON must contain one valid JSON value.",
                    nameof(value),
                    exception);
            }

            return new RemoteConfigValue(
                RemoteConfigValueType.Json,
                normalized,
                false,
                0L,
                0d);
        }

        public bool TryGetString(out string value)
        {
            value = Type == RemoteConfigValueType.String
                ? StringValue ?? string.Empty
                : null;
            return Type == RemoteConfigValueType.String;
        }

        public bool TryGetBoolean(out bool value)
        {
            value = BooleanValue;
            return Type == RemoteConfigValueType.Boolean;
        }

        public bool TryGetInteger(out long value)
        {
            value = IntegerValue;
            return Type == RemoteConfigValueType.Integer;
        }

        public bool TryGetNumber(out double value)
        {
            value = NumberValue;
            return Type == RemoteConfigValueType.Number;
        }

        public bool TryGetJson(out string value)
        {
            value = Type == RemoteConfigValueType.Json
                ? StringValue
                : null;
            return Type == RemoteConfigValueType.Json;
        }

        public string GetString(string key = null)
        {
            if (TryGetString(out string value))
            {
                return value;
            }

            throw CreateTypeMismatch(key, RemoteConfigValueType.String);
        }

        public bool GetBoolean(string key = null)
        {
            if (TryGetBoolean(out bool value))
            {
                return value;
            }

            throw CreateTypeMismatch(key, RemoteConfigValueType.Boolean);
        }

        public long GetInteger(string key = null)
        {
            if (TryGetInteger(out long value))
            {
                return value;
            }

            throw CreateTypeMismatch(key, RemoteConfigValueType.Integer);
        }

        public double GetNumber(string key = null)
        {
            if (TryGetNumber(out double value))
            {
                return value;
            }

            throw CreateTypeMismatch(key, RemoteConfigValueType.Number);
        }

        public string GetJson(string key = null)
        {
            if (TryGetJson(out string value))
            {
                return value;
            }

            throw CreateTypeMismatch(key, RemoteConfigValueType.Json);
        }

        public bool Equals(RemoteConfigValue other)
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
            return value is RemoteConfigValue other &&
                   Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Type;
                hash = hash * 397 ^
                       (StringValue == null
                           ? 0
                           : StringComparer.Ordinal.GetHashCode(
                               StringValue));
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
                case RemoteConfigValueType.String:
                    return StringValue ?? string.Empty;
                case RemoteConfigValueType.Boolean:
                    return BooleanValue.ToString();
                case RemoteConfigValueType.Integer:
                    return IntegerValue.ToString(
                        CultureInfo.InvariantCulture);
                case RemoteConfigValueType.Number:
                    return NumberValue.ToString(
                        CultureInfo.InvariantCulture);
                case RemoteConfigValueType.Json:
                    return StringValue ?? string.Empty;
                default:
                    return string.Empty;
            }
        }

        internal void Validate(string key)
        {
            if (!Enum.IsDefined(
                    typeof(RemoteConfigValueType),
                    Type))
            {
                throw new InvalidOperationException(
                    $"Remote Config key '{key}' has unsupported value " +
                    $"type '{Type}'.");
            }

            if (Type == RemoteConfigValueType.Number &&
                (double.IsNaN(NumberValue) ||
                 double.IsInfinity(NumberValue)))
            {
                throw new InvalidOperationException(
                    $"Remote Config key '{key}' has a non-finite number.");
            }

            if (Type == RemoteConfigValueType.Json)
            {
                try
                {
                    _ = JToken.Parse(StringValue ?? string.Empty);
                }
                catch (JsonException exception)
                {
                    throw new InvalidOperationException(
                        $"Remote Config key '{key}' has invalid JSON.",
                        exception);
                }
            }
        }

        private InvalidOperationException CreateTypeMismatch(
            string key,
            RemoteConfigValueType expected)
        {
            string label = string.IsNullOrWhiteSpace(key)
                ? "Remote Config value"
                : $"Remote Config key '{key.Trim()}'";
            return new InvalidOperationException(
                $"{label} is {Type}, not {expected}.");
        }
    }

    internal static class RemoteConfigValues
    {
        public static IReadOnlyDictionary<string, RemoteConfigValue>
            Normalize(
                IReadOnlyDictionary<string, RemoteConfigValue> values,
                string parameterName)
        {
            if (values == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            Dictionary<string, RemoteConfigValue> normalized =
                new Dictionary<string, RemoteConfigValue>(
                    StringComparer.Ordinal);

            foreach (KeyValuePair<string, RemoteConfigValue> pair
                     in values)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    throw new ArgumentException(
                        "Remote Config key cannot be empty.",
                        parameterName);
                }

                string key = pair.Key.Trim();
                pair.Value.Validate(key);

                if (normalized.ContainsKey(key))
                {
                    throw new ArgumentException(
                        $"Remote Config key '{key}' is registered more " +
                        "than once after normalization.",
                        parameterName);
                }

                normalized.Add(key, pair.Value);
            }

            return new ReadOnlyDictionary<
                string,
                RemoteConfigValue>(normalized);
        }
    }
}
