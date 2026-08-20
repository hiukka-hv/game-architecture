using System;
using System.Globalization;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    [Serializable]
    public sealed class AnalyticsUserPropertyBinding
    {
        [SerializeField]
        private string propertyName = string.Empty;

        [SerializeField]
        private ScriptableVariableBase source;

        public string PropertyName =>
            string.IsNullOrWhiteSpace(propertyName)
                ? string.Empty
                : propertyName.Trim();

        public ScriptableVariableBase Source => source;

        public AnalyticsUserProperty ReadCurrent()
        {
            Validate();
            return AnalyticsUserProperty.Set(
                PropertyName,
                ConvertValue(source.RuntimeValue, source.ValueType));
        }

        internal AnalyticsUserProperty ConvertChangedValue(object value)
        {
            return AnalyticsUserProperty.Set(
                PropertyName,
                ConvertValue(value, source.ValueType));
        }

        internal void Validate()
        {
            if (string.IsNullOrWhiteSpace(PropertyName))
            {
                throw new InvalidOperationException(
                    "Analytics User Property name cannot be empty.");
            }

            if (source == null)
            {
                throw new InvalidOperationException(
                    $"Analytics User Property '{PropertyName}' has no " +
                    "Variable source.");
            }

            if (!IsSupportedType(source.ValueType))
            {
                throw new InvalidOperationException(
                    $"Analytics User Property '{PropertyName}' uses " +
                    $"unsupported Variable type '{source.ValueType}'. " +
                    "Use String, Bool, an integer, a finite number, or an " +
                    "enum Variable.");
            }
        }

        internal static bool IsSupportedType(Type type)
        {
            if (type == null)
            {
                return false;
            }

            if (type.IsEnum || type == typeof(string) || type == typeof(bool))
            {
                return true;
            }

            switch (Type.GetTypeCode(type))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return true;
                default:
                    return false;
            }
        }

        private static AnalyticsValue ConvertValue(object value, Type type)
        {
            if (type == typeof(string))
            {
                return AnalyticsValue.FromString(value as string);
            }

            if (type == typeof(bool))
            {
                return AnalyticsValue.FromBoolean(value is bool boolean &&
                                                  boolean);
            }

            if (type.IsEnum)
            {
                return AnalyticsValue.FromString(
                    value == null ? string.Empty : value.ToString());
            }

            switch (Type.GetTypeCode(type))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                    return AnalyticsValue.FromInteger(
                        Convert.ToInt64(value, CultureInfo.InvariantCulture));
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return AnalyticsValue.FromNumber(
                        Convert.ToDouble(value, CultureInfo.InvariantCulture));
                default:
                    throw new InvalidOperationException(
                        $"Variable type '{type}' cannot be converted to an " +
                        "Analytics User Property.");
            }
        }
    }
}
