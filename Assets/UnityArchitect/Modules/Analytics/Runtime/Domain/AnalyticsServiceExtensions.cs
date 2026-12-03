using System;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// User id helpers built on user properties, so every provider and the service's epoch and consent handling apply
    /// to it unchanged.
    /// </summary>
    public static class AnalyticsServiceExtensions
    {
        /// <summary>
        /// Sets the backend's user id. A provider that does not support user ids rejects it when validating the
        /// reserved <see cref="AnalyticsUserProperty.UserIdName"/> property, so this throws for it.
        /// </summary>
        public static void SetUserId(this IAnalyticsService service, string userId)
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            service.SetUserProperty(AnalyticsUserProperty.UserIdName, AnalyticsValue.FromString(userId));
        }

        /// <summary>Clears the backend's user id, for example on sign-out.</summary>
        public static void ClearUserId(this IAnalyticsService service)
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            service.ClearUserProperty(AnalyticsUserProperty.UserIdName);
        }
    }
}
