using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Persistent.Analytics.Consent
{
    internal interface IAnalyticsConsentRequirement
    {
        bool IsEnabled { get; }
        bool IsVisible { get; }
        bool IsSubmitting { get; }

        event Action Changed;

        UniTask EnsureDecisionAsync(
            CancellationToken cancellationToken = default);

        UniTask GrantAsync();

        UniTask DenyAsync();
    }
}
