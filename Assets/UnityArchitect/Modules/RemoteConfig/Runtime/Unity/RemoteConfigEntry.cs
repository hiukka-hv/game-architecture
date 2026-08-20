using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    [Serializable]
    public sealed class RemoteConfigEntry
    {
        [SerializeField]
        private string key = string.Empty;

        [SerializeField]
        private RemoteConfigValueType type = RemoteConfigValueType.String;

        [SerializeField]
        private string stringValue = string.Empty;

        [SerializeField]
        private bool booleanValue;

        [SerializeField]
        private long integerValue;

        [SerializeField]
        private double numberValue;

        [SerializeField]
        [TextArea]
        private string description = string.Empty;

        [Tooltip(
            "Optional Scriptable Variable updated when Defaults, Cache, or " +
            "Remote values become active.")]
        [SerializeField]
        private ScriptableVariableBase outputVariable;

        public string Key => string.IsNullOrWhiteSpace(key)
            ? string.Empty
            : key.Trim();
        public RemoteConfigValueType Type => type;
        public string Description => description ?? string.Empty;
        public ScriptableVariableBase OutputVariable => outputVariable;

        public RemoteConfigValue CreateDefaultValue()
        {
            switch (type)
            {
                case RemoteConfigValueType.String:
                    return RemoteConfigValue.FromString(stringValue);
                case RemoteConfigValueType.Boolean:
                    return RemoteConfigValue.FromBoolean(booleanValue);
                case RemoteConfigValueType.Integer:
                    return RemoteConfigValue.FromInteger(integerValue);
                case RemoteConfigValueType.Number:
                    return RemoteConfigValue.FromNumber(numberValue);
                default:
                    throw new InvalidOperationException(
                        $"Remote Config key '{Key}' has unsupported type " +
                        $"'{type}'.");
            }
        }

        internal void Validate(int index)
        {
            if (string.IsNullOrWhiteSpace(Key))
            {
                throw new InvalidOperationException(
                    $"Remote Config entry {index} has an empty key.");
            }

            _ = CreateDefaultValue();

            if (outputVariable == null)
            {
                return;
            }

            Type requiredType = GetRequiredVariableType(type);
            if (outputVariable.GetType() != requiredType)
            {
                throw new InvalidOperationException(
                    $"Remote Config key '{Key}' is {type}, but output " +
                    $"Variable '{outputVariable.name}' is " +
                    $"{outputVariable.ValueType.Name}. Assign a " +
                    $"{requiredType.Name}.");
            }

            ValidateOutputRange(CreateDefaultValue());
        }

        internal void Apply(RemoteConfigValue value)
        {
            if (outputVariable == null)
            {
                return;
            }

            if (value.Type != type)
            {
                throw new InvalidOperationException(
                    $"Remote Config key '{Key}' is {value.Type}, expected " +
                    $"{type}.");
            }

            ValidateOutputRange(value);

            switch (type)
            {
                case RemoteConfigValueType.String:
                    ((StringVariable)outputVariable).SetValue(
                        value.GetString(Key));
                    break;
                case RemoteConfigValueType.Boolean:
                    ((BoolVariable)outputVariable).SetValue(
                        value.GetBoolean(Key));
                    break;
                case RemoteConfigValueType.Integer:
                    ((IntVariable)outputVariable).SetValue(
                        checked((int)value.GetInteger(Key)));
                    break;
                case RemoteConfigValueType.Number:
                    ((FloatVariable)outputVariable).SetValue(
                        checked((float)value.GetNumber(Key)));
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Unsupported Remote Config value type '{type}'.");
            }
        }

        internal static Type GetRequiredVariableType(
            RemoteConfigValueType valueType)
        {
            switch (valueType)
            {
                case RemoteConfigValueType.String:
                    return typeof(StringVariable);
                case RemoteConfigValueType.Boolean:
                    return typeof(BoolVariable);
                case RemoteConfigValueType.Integer:
                    return typeof(IntVariable);
                case RemoteConfigValueType.Number:
                    return typeof(FloatVariable);
                default:
                    throw new InvalidOperationException(
                        $"Unsupported Remote Config value type " +
                        $"'{valueType}'.");
            }
        }

        private void ValidateOutputRange(RemoteConfigValue value)
        {
            if (type == RemoteConfigValueType.Integer)
            {
                long integer = value.GetInteger(Key);
                if (integer < int.MinValue || integer > int.MaxValue)
                {
                    throw new InvalidOperationException(
                        $"Remote Config key '{Key}' cannot write value " +
                        $"{integer} to an IntVariable.");
                }
            }
            else if (type == RemoteConfigValueType.Number)
            {
                double number = value.GetNumber(Key);
                if (number < -float.MaxValue || number > float.MaxValue)
                {
                    throw new InvalidOperationException(
                        $"Remote Config key '{Key}' cannot write value " +
                        $"{number} to a FloatVariable.");
                }
            }
        }
    }
}
