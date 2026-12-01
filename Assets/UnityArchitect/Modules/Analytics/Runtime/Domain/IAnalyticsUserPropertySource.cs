using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Analytics
{
    public readonly struct AnalyticsUserProperty :
        IEquatable<AnalyticsUserProperty>
    {
        public string Name { get; }
        public bool HasValue { get; }
        public AnalyticsValue Value { get; }

        private AnalyticsUserProperty(
            string name,
            bool hasValue,
            AnalyticsValue value)
        {
            Name = AnalyticsOptions.RequireName(
                name,
                nameof(name),
                "user property name");
            HasValue = hasValue;
            Value = value;
        }

        public static AnalyticsUserProperty Set(
            string name,
            AnalyticsValue value)
        {
            return new AnalyticsUserProperty(name, true, value);
        }

        public static AnalyticsUserProperty Clear(string name)
        {
            return new AnalyticsUserProperty(name, false, default);
        }

        public bool Equals(AnalyticsUserProperty other)
        {
            return string.Equals(Name, other.Name, StringComparison.Ordinal) &&
                   HasValue == other.HasValue &&
                   (!HasValue || Value.Equals(other.Value));
        }

        public override bool Equals(object value)
        {
            return value is AnalyticsUserProperty other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Name == null ? 0 : StringComparer.Ordinal.GetHashCode(Name);
                hash = hash * 397 ^ HasValue.GetHashCode();
                return HasValue ? hash * 397 ^ Value.GetHashCode() : hash;
            }
        }
    }

    public interface IAnalyticsUserPropertySource
    {
        IReadOnlyList<AnalyticsUserProperty> Current { get; }

        event Action<AnalyticsUserProperty> Changed;

        event Action<Exception> Failed;
    }
}
