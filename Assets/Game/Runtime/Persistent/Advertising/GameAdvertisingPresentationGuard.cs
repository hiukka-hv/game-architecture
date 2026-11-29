using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Audio;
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
        private readonly IAudioSuspension _audio;

        public GameAdvertisingPresentationGuard(
            IMainThreadDispatcher dispatcher,
            IGameClock gameClock,
            IInputService input,
            IAudioSuspension audio = null)
        {
            // A full-screen ad owns the screen and its own sound, so game time,
            // input and game audio all pause until the lease is released.
            _audio = audio;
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
            IInputSuspensionHandle input = null;

            try
            {
                pause = _gameClock.AcquirePause();
                input = _input?.AcquireSuspension();
                IDisposable audio = _audio?.AcquireSuspension();
                return new Lease(_dispatcher, pause, input, audio);
            }
            catch
            {
                input?.Dispose();
                pause?.Dispose();
                throw;
            }
        }

        private sealed class Lease : IAdvertisingPresentationLease
        {
            private readonly IMainThreadDispatcher _dispatcher;
            private IGamePauseHandle _pause;
            private IInputSuspensionHandle _input;
            private IDisposable _audio;
            private int _released;

            public Lease(
                IMainThreadDispatcher dispatcher,
                IGamePauseHandle pause,
                IInputSuspensionHandle input,
                IDisposable audio)
            {
                _dispatcher = dispatcher;
                _pause = pause;
                _input = input;
                _audio = audio;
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
                IDisposable audio =
                    Interlocked.Exchange(ref _audio, null);

                try
                {
                    audio?.Dispose();
                }
                finally
                {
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
}
