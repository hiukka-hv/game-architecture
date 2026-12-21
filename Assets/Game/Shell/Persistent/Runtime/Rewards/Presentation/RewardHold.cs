using System;

namespace Game.Rewards
{
    /// <summary>
    /// What a counter keeps back from its number. A held amount is already in the balance; an upcoming one is not, so
    /// it takes nothing off until the balance grows, and then that growth is held. One per counter; main thread only.
    /// </summary>
    internal sealed class RewardHold
    {
        private long _held;
        private long _upcoming;
        private long _balance;

        /// <summary>The number to show for <paramref name="balance"/>; call it on every balance change.</summary>
        public long ShownOf(long balance)
        {
            long arrived = Math.Min(_upcoming, Math.Max(0, balance - _balance));
            _balance = balance;
            _upcoming -= arrived;
            _held += arrived;
            return Math.Max(0, balance - _held);
        }

        public void Hold(long amount) => _held += Math.Max(0, amount);

        /// <param name="balance">The balance the upcoming amount is not in yet.</param>
        public void HoldUpcoming(long amount, long balance)
        {
            ShownOf(balance);
            _upcoming += Math.Max(0, amount);
        }

        /// <summary>An amount landed: it leaves the held part first.</summary>
        public void Receive(long amount)
        {
            long landed = Math.Min(_held, Math.Max(0, amount));
            _held -= landed;
            _upcoming = Math.Max(0, _upcoming - (Math.Max(0, amount) - landed));
        }

        /// <summary>An upcoming amount is no longer awaited: other held rewards stay held.</summary>
        public void ReleaseUpcoming(long amount)
        {
            long dropped = Math.Min(_upcoming, Math.Max(0, amount));
            _upcoming -= dropped;
            _held = Math.Max(0, _held - (Math.Max(0, amount) - dropped));
        }
    }
}
