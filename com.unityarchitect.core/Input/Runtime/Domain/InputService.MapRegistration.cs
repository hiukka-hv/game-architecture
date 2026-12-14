using System;

namespace UnityArchitect.Systems.Input
{
    internal sealed partial class InputService
    {
        private sealed class MapRegistration
        {
            public IInputMap Map { get; }

            public int ActiveHandleCount { get; set; }

            public bool ExplicitEnableRequested { get; set; }

            public MapRegistration(
                IInputMap map)
            {
                Map = map
                    ?? throw new ArgumentNullException(nameof(map));

                ExplicitEnableRequested = map.IsEnabled;
            }
        }
    }
}
