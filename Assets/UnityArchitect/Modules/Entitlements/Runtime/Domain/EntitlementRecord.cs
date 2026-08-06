using System;

namespace UnityArchitect.Systems.Entitlements
{
    public sealed class EntitlementRecord
    {
        public string Id { get; }
        public EntitlementAccessState State { get; }
        public DateTimeOffset? ExpiresAtUtc { get; }
        public DateTimeOffset VerifiedAtUtc { get; }

        public EntitlementRecord(
            string id,
            EntitlementAccessState state,
            DateTimeOffset verifiedAtUtc,
            DateTimeOffset? expiresAtUtc = null)
        {
            Id = EntitlementId.Require(id, nameof(id));

            if (!Enum.IsDefined(typeof(EntitlementAccessState), state))
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            RequireUtc(verifiedAtUtc, nameof(verifiedAtUtc));

            if (expiresAtUtc.HasValue)
            {
                RequireUtc(expiresAtUtc.Value, nameof(expiresAtUtc));
            }

            State = state;
            VerifiedAtUtc = verifiedAtUtc;
            ExpiresAtUtc = expiresAtUtc;
        }

        public bool IsActiveAt(DateTimeOffset utcNow)
        {
            RequireUtc(utcNow, nameof(utcNow));

            return State == EntitlementAccessState.Active &&
                   (!ExpiresAtUtc.HasValue || ExpiresAtUtc.Value > utcNow);
        }

        private static void RequireUtc(
            DateTimeOffset value,
            string parameterName)
        {
            if (value.Offset != TimeSpan.Zero)
            {
                throw new ArgumentException(
                    "Entitlement timestamps must use UTC.",
                    parameterName);
            }
        }
    }
}
