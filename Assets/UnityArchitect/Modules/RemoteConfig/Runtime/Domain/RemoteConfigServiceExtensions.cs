using System;

namespace UnityArchitect.Systems.RemoteConfig
{
    public static class RemoteConfigServiceExtensions
    {
        public static string GetString(
            this IRemoteConfigService service,
            string key)
        {
            return RequireService(service).Current.GetString(key);
        }

        public static bool GetBoolean(
            this IRemoteConfigService service,
            string key)
        {
            return RequireService(service).Current.GetBoolean(key);
        }

        public static long GetInteger(
            this IRemoteConfigService service,
            string key)
        {
            return RequireService(service).Current.GetInteger(key);
        }

        public static double GetNumber(
            this IRemoteConfigService service,
            string key)
        {
            return RequireService(service).Current.GetNumber(key);
        }

        public static string GetJson(
            this IRemoteConfigService service,
            string key)
        {
            return RequireService(service).Current.GetJson(key);
        }

        private static IRemoteConfigService RequireService(
            IRemoteConfigService service)
        {
            return service ?? throw new ArgumentNullException(nameof(service));
        }
    }
}
