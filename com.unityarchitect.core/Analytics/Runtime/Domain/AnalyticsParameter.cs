namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// A named event parameter with a typed value.
    /// </summary>
    public readonly struct AnalyticsParameter
    {
        public string Name { get; }
        public AnalyticsValue Value { get; }

        public AnalyticsParameter(string name, AnalyticsValue value)
        {
            Name = AnalyticsOptions.RequireName(name, nameof(name), "parameter name");
            Value = value;
        }

        public AnalyticsParameter(string name, string value)
            : this(name, AnalyticsValue.FromString(value))
        {
        }

        public AnalyticsParameter(string name, bool value)
            : this(name, AnalyticsValue.FromBoolean(value))
        {
        }

        public AnalyticsParameter(string name, int value)
            : this(name, AnalyticsValue.FromInteger(value))
        {
        }

        public AnalyticsParameter(string name, long value)
            : this(name, AnalyticsValue.FromInteger(value))
        {
        }

        public AnalyticsParameter(string name, float value)
            : this(name, AnalyticsValue.FromNumber(value))
        {
        }

        public AnalyticsParameter(string name, double value)
            : this(name, AnalyticsValue.FromNumber(value))
        {
        }
    }
}
