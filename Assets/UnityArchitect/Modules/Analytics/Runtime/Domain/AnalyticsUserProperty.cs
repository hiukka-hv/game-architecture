using System;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// A request to set or clear one user property.
    /// </summary>
    public readonly struct AnalyticsUserProperty :
        IEquatable<AnalyticsUserProperty>
    {
        public string Name { get; }
        public bool HasValue { get; }
        public AnalyticsValue Value { get; }

        private AnalyticsUserProperty(string name, bool hasValue, AnalyticsValue value)
        {
            Name = AnalyticsOptions.RequireName(name, nameof(name), "user property name");
            HasValue = hasValue;
            Value = value;
        }

        /// <summary>Creates a request that sets the property.</summary>
        public static AnalyticsUserProperty Set(string name, AnalyticsValue value)
        {
            return new AnalyticsUserProperty(name, true, value);
        }

        /// <summary>Creates a request that clears the property.</summary>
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
}
