using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    internal sealed partial class InputService
    {
        private static Exception EnableMaps(
            IReadOnlyList<IInputMap> maps)
        {
            return MutateMaps(
                maps,
                map => map.Enable());
        }

        private static Exception DisableMaps(
            IReadOnlyList<IInputMap> maps)
        {
            return MutateMaps(
                maps,
                map => map.Disable());
        }

        private static Exception MutateMaps(
            IReadOnlyList<IInputMap> maps,
            Action<IInputMap> mutation)
        {
            if (maps == null)
            {
                return null;
            }

            List<Exception> exceptions = null;

            for (int index = maps.Count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    mutation(maps[index]);
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(exception);
                }
            }

            return exceptions == null
                ? null
                : new AggregateException(exceptions);
        }

        private static bool HasOwner(
            MapRegistration registration)
        {
            return registration.ActiveHandleCount > 0 ||
                   registration.ExplicitEnableRequested;
        }

        private static void EnsureEnabled(
            IInputMap map)
        {
            if (!map.IsEnabled)
            {
                map.Enable();
            }
        }

        private static void EnsureDisabled(
            IInputMap map)
        {
            if (map.IsEnabled)
            {
                map.Disable();
            }
        }
    }
}
