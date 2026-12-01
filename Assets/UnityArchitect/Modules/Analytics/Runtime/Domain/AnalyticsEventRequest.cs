using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace UnityArchitect.Systems.Analytics
{
    public interface IAnalyticsEventSource
    {
        event Action<AnalyticsEventRequest> Requested;
    }

    public abstract class AnalyticsEventRequest
    {
        private static readonly IReadOnlyDictionary<string, AnalyticsValue>
            EmptyProperties =
                new ReadOnlyDictionary<string, AnalyticsValue>(
                    new Dictionary<string, AnalyticsValue>(
                        StringComparer.Ordinal));

        public string Name { get; }
        public IReadOnlyDictionary<string, AnalyticsValue> Properties { get; }

        protected AnalyticsEventRequest(
            string name,
            params AnalyticsParameter[] parameters)
        {
            Name = AnalyticsOptions.RequireName(
                name,
                nameof(name),
                "event name");
            Properties = CopyParameters(parameters);
        }

        private static IReadOnlyDictionary<string, AnalyticsValue>
            CopyParameters(AnalyticsParameter[] parameters)
        {
            if (parameters == null || parameters.Length == 0)
            {
                return EmptyProperties;
            }

            var copy = new Dictionary<string, AnalyticsValue>(
                parameters.Length,
                StringComparer.Ordinal);

            for (int index = 0; index < parameters.Length; index++)
            {
                AnalyticsParameter parameter = parameters[index];
                string name = AnalyticsOptions.RequireName(parameter.Name, nameof(parameters), "parameter name");
                if (!copy.TryAdd(name, parameter.Value))
                {
                    throw new ArgumentException(
                        $"Analytics parameter '{parameter.Name}' is " +
                        "duplicated.",
                        nameof(parameters));
                }
            }

            return new ReadOnlyDictionary<string, AnalyticsValue>(copy);
        }
    }
}
