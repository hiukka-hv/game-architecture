using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;

namespace Game.Persistent
{
    internal sealed class GameAdvertisingPresentationGuard :
        IAdvertisingPresentationGuard
    {
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly IGameClock _gameClock;
        private readonly IInputService _input;

        public GameAdvertisingPresentationGuard(
            IMainThreadDispatcher dispatcher,
            IGameClock gameClock,
            IInputService input)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _gameClock = gameClock
                ?? throw new ArgumentNullException(nameof(gameClock));
            _input = input;
        }

        public Task<IAdvertisingPresentationLease> AcquireAsync(
            string placementId,
            AdvertisingBehavior behavior,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));

            if (behavior == AdvertisingBehavior.Display)
            {
                throw new InvalidOperationException(
                    "Display advertisements do not pause gameplay.");
            }

            return _dispatcher.InvokeAsync<IAdvertisingPresentationLease>(
                AcquireMainThread,
                cancellationToken);
        }

        private IAdvertisingPresentationLease AcquireMainThread()
        {
            IGamePauseHandle pause = null;

            try
            {
                pause = _gameClock.AcquirePause();
                IInputSuspensionHandle input =
                    _input?.AcquireSuspension();
                return new Lease(_dispatcher, pause, input);
            }
            catch
            {
                pause?.Dispose();
                throw;
            }
        }

        private sealed class Lease : IAdvertisingPresentationLease
        {
            private readonly IMainThreadDispatcher _dispatcher;
            private IGamePauseHandle _pause;
            private IInputSuspensionHandle _input;
            private int _released;

            public Lease(
                IMainThreadDispatcher dispatcher,
                IGamePauseHandle pause,
                IInputSuspensionHandle input)
            {
                _dispatcher = dispatcher;
                _pause = pause;
                _input = input;
            }

            public Task ReleaseAsync(
                CancellationToken cancellationToken = default)
            {
                if (Interlocked.Exchange(ref _released, 1) != 0)
                {
                    return Task.CompletedTask;
                }

                return _dispatcher.InvokeAsync(
                    ReleaseMainThread,
                    cancellationToken);
            }

            private void ReleaseMainThread()
            {
                IInputSuspensionHandle input =
                    Interlocked.Exchange(ref _input, null);
                IGamePauseHandle pause =
                    Interlocked.Exchange(ref _pause, null);

                try
                {
                    input?.Dispose();
                }
                finally
                {
                    pause?.Dispose();
                }
            }
        }
    }
}
