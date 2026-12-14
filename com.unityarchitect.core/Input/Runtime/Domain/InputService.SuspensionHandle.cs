using System;
using System.Threading;

namespace UnityArchitect.Systems.Input
{
    internal sealed partial class InputService
    {
        private sealed class InputSuspensionHandle :
            IInputSuspensionHandle
        {
            private InputService _owner;
            private int _active = 1;

            public bool IsActive =>
                Volatile.Read(ref _active) != 0;

            public InputSuspensionHandle(
                InputService owner)
            {
                _owner = owner
                    ?? throw new ArgumentNullException(nameof(owner));
            }

            public void Dispose()
            {
                InputService owner =
                    Volatile.Read(ref _owner);

                owner?.ReleaseSuspension(this);
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _owner, null);
            }
        }
    }
}
