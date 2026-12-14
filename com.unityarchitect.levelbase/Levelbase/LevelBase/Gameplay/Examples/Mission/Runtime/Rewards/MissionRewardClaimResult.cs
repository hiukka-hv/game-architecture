using Game.Gameplay;
namespace Game.Mission
{
    internal readonly struct MissionRewardClaimResult
    {
        public enum OutcomeKind
        {
            Available = 0,
            Rewarded = 1,
            AlreadyClaimed = 2,
            Unavailable = 3,
            NotEarned = 4,
            Failed = 5,
        }

        public OutcomeKind Outcome { get; }
        public int CoinBalance { get; }
        public string Detail { get; }

        public bool CanClaim =>
            Outcome == OutcomeKind.Available ||
            Outcome == OutcomeKind.Unavailable ||
            Outcome == OutcomeKind.NotEarned ||
            Outcome == OutcomeKind.Failed;

        public MissionRewardClaimResult(
            OutcomeKind outcome,
            int coinBalance,
            string detail = null)
        {
            Outcome = outcome;
            CoinBalance = coinBalance;
            Detail = detail ?? string.Empty;
        }
    }
}
