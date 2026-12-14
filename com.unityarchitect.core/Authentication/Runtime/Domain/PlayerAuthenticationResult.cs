using System;

namespace UnityArchitect.Systems.Authentication
{
    /// <summary>Only confirmed sign-in carries identity. SDK exceptions and tokens stay inside adapters.</summary>
    public sealed class PlayerAuthenticationResult
    {
        public PlayerAuthenticationResult(PlayerAuthenticationOutcome outcome,
            PlayerAuthenticationSession session = null)
        {
            if (!Enum.IsDefined(typeof(PlayerAuthenticationOutcome), outcome))
            {
                throw new ArgumentOutOfRangeException(nameof(outcome));
            }
            if ((outcome == PlayerAuthenticationOutcome.SignedIn) != (session != null))
            {
                throw new ArgumentException("Only SignedIn requires a session.", nameof(session));
            }
            Outcome = outcome;
            Session = session;
        }

        public PlayerAuthenticationOutcome Outcome { get; }
        public PlayerAuthenticationSession Session { get; }
    }
}
