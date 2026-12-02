using System;
using System.Threading;

namespace UnityArchitect.Systems.Input
{
    internal sealed partial class InputService
    {
        private sealed class InputMapHandle : IInputMapHandle
        {
            private InputService _owner;
            private int _active = 1;

            public string MapId { get; }

            public bool IsActive =>
                Volatile.Read(ref _active) != 0;

            public InputMapHandle(
                InputService owner,
                string mapId)
            {
                _owner = owner
                    ?? throw new ArgumentNullException(nameof(owner));

                MapId = mapId
                    ?? throw new ArgumentNullException(nameof(mapId));
            }

            public void Dispose()
            {
                InputService owner =
                    Volatile.Read(ref _owner);

                owner?.ReleaseMap(this);
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _owner, null);
            }
        }
    }
}
