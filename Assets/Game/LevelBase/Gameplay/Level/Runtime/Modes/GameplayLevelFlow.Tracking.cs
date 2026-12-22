using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Gameplay
{
    /// <summary>
    /// Raises <see cref="LevelStarted"/> when an attempt begins and <see cref="LevelEnded"/> once per attempt: on the
    /// win, on the final loss, as <see cref="LevelResult.Replay"/> when <see cref="ReplayAsync"/> restarts it, or as
    /// <see cref="LevelResult.Quit"/> when the player leaves first. A revive keeps the attempt going.
    /// </summary>
    public sealed partial class GameplayLevelFlow
    {
        private Guid _endedRunId;
        private string _leaveResult = LevelResult.Quit;

        public event Action<LevelSession> LevelStarted;

        /// <summary>Raised right after the mode's <see cref="LevelMode.Begin"/>, so its opening has started.</summary>
        public event Action<LevelSession> LevelBegun;

        /// <summary>The attempt's session and its <see cref="LevelResult"/>.</summary>
        public event Action<LevelSession, string> LevelEnded;

        /// <summary>
        /// Starts the current level again like <c>RetryAsync</c>; an attempt still running ends as
        /// <see cref="LevelResult.Replay"/> instead of <see cref="LevelResult.Quit"/>.
        /// </summary>
        public async Task<bool> ReplayAsync(CancellationToken token = default)
        {
            _leaveResult = LevelResult.Replay;
            try
            {
                return await RetryAsync(token);
            }
            finally
            {
                _leaveResult = LevelResult.Quit;
            }
        }

        private void RaiseStarted()
        {
            _endedRunId = Guid.Empty;
            LevelStarted?.Invoke(Session);
        }

        private void RaiseEnded(string result)
        {
            LevelSession session = Session;
            if (session == null || _endedRunId == session.Run.Id)
            {
                return;
            }

            _endedRunId = session.Run.Id;
            LevelEnded?.Invoke(session, result);
        }
    }
}
