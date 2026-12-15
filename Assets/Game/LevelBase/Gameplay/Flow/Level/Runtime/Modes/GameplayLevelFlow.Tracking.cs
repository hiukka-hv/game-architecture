using System;

namespace Game.Gameplay
{
    /// <summary>
    /// Raises <see cref="LevelStarted"/> when an attempt begins and <see cref="LevelEnded"/> once per attempt: on the
    /// win, on the final loss, or as <see cref="LevelResult.Quit"/> when the player leaves first. A revive keeps the
    /// attempt going, so it does not end it.
    /// </summary>
    public sealed partial class GameplayLevelFlow
    {
        private Guid _endedRunId;

        public event Action<LevelSession> LevelStarted;

        /// <summary>Raised right after the mode's <see cref="LevelMode.Begin"/>, so its opening has started.</summary>
        public event Action<LevelSession> LevelBegun;

        /// <summary>The attempt's session and its <see cref="LevelResult"/>.</summary>
        public event Action<LevelSession, string> LevelEnded;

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
