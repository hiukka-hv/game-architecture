using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Advertising;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    // On Android a full-screen ad can close without MAX reporting it: the player leaves the app while the ad shows and
    // comes back through the launcher icon, and the singleTask game activity clears the ad activity above it. When the
    // game runs again for LostShowGrace while a show still waits for its close, the show ends as if the ad had closed,
    // so the presentation lease (game time, input, audio) is released and the next ad can load. MAX also reports the
    // app as back when the player returns to the ad itself, from the store or the home screen; the game stays paused
    // behind it, so that time does not count and the ad keeps its reward and close. iOS keeps the ad on screen over a
    // resumed app, so it waits for the SDK as before.
    internal sealed partial class MaxAdvertisingGateway
    {
        internal static readonly TimeSpan LostShowGrace = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan LostShowLateTurn = TimeSpan.FromSeconds(0.5);
        private Action<Action> _postToMainThread = action => UniTask.Post(action);

        private void HandleApplicationStateChanged(bool paused)
        {
            if (paused || Application.platform != RuntimePlatform.Android)
            {
                return;
            }

            MaxAdvertisingPendingShow owner;
            lock (_sync)
            {
                owner = _disposed ? null : _pendingShow;
            }

            if (owner != null && owner.DispatchStarted)
            {
                _ = EndLostShowLaterAsync(owner);
            }
        }

        internal async Task EndLostShowLaterAsync(MaxAdvertisingPendingShow owner)
        {
            try
            {
                // The main thread stops while an ad covers the game: a turn that comes late means it was covered.
                // The close may be next in line then, so the grace starts over.
                bool ranThroughGrace;
                do
                {
                    await MainThreadTurnAsync().ConfigureAwait(false);
                    await Task.Delay(LostShowGrace, _lifetimeToken).ConfigureAwait(false);
                    ranThroughGrace = await MainThreadTurnAsync().ConfigureAwait(false) <= LostShowLateTurn;
                }
                while (!ranThroughGrace && IsWaitingForClose(owner));
            }
            catch (OperationCanceledException)
            {
                return;
            }

            DispatchToMainThread(() => TryEndLostShowMainThread(owner));
        }

        // Completes once the main thread runs; returns how long that took.
        private Task<TimeSpan> MainThreadTurnAsync()
        {
            var turn = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
            Stopwatch waited = Stopwatch.StartNew();
            _postToMainThread(() => turn.TrySetResult(waited.Elapsed));
            return turn.Task;
        }

        private bool IsWaitingForClose(MaxAdvertisingPendingShow owner)
        {
            lock (_sync)
            {
                return !_disposed && ReferenceEquals(_pendingShow, owner);
            }
        }

        // Ends the show when it is still the one waiting for its close: as a close would, with the reward kept when it
        // was earned. False when the show already ended or another one took its place.
        internal bool TryEndLostShowMainThread(MaxAdvertisingPendingShow owner)
        {
            MaxAdvertisingPendingShow pendingShow;
            lock (_sync)
            {
                pendingShow = _pendingShow;
                if (_disposed || pendingShow == null || !ReferenceEquals(pendingShow, owner))
                {
                    return false;
                }

                _pendingShow = null;
                pendingShow.Placement.Availability = AdvertisingAvailability.Unavailable;
            }

            pendingShow.Completion.TrySetResult(
                CreateShowResult(
                    pendingShow,
                    pendingShow.RewardEarned ? AdvertisingShowStatus.RewardEarned : AdvertisingShowStatus.Completed,
                    "MAX reported no close after the app came back; the show ended without it."));
            NotifyChanged();
            TryBeginLoadMainThread(pendingShow.Placement, true);
            return true;
        }
    }
}
