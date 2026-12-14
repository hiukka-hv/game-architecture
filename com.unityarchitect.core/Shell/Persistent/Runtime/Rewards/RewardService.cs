using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Rewards
{
    /// <summary>
    /// Gives rewards. Every item of a grant goes to the handler of its kind and the whole grant is saved in one
    /// progress commit, with its id recorded so it is never paid twice. After a grant is saved, listeners hear
    /// <see cref="Granted"/> (presentation, analytics) and the grant is reported to every
    /// <see cref="IRewardGrantObserver"/>.
    /// </summary>
    public sealed class RewardService
    {
        private readonly GamePlayerProgressService _progress;
        private readonly IReadOnlyList<IRewardHandler> _handlers;
        private readonly IReadOnlyList<IRewardGrantObserver> _observers;

        public RewardService(GamePlayerProgressService progress, IEnumerable<IRewardHandler> handlers,
            IEnumerable<IRewardGrantObserver> observers = null)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _handlers = (handlers ?? throw new ArgumentNullException(nameof(handlers))).ToList();
            _observers = (observers ?? Enumerable.Empty<IRewardGrantObserver>()).ToList();
        }

        /// <summary>Raised on the caller's context once a grant is saved; never for a repeated grant.</summary>
        public event Action<RewardGrant> Granted;

        public bool CanGrant(string kind) => _handlers.Any(handler => handler.CanHandle(kind));

        /// <summary>Every kind the handlers name (<see cref="IRewardKindSource"/>), without repeats.</summary>
        public IReadOnlyList<string> Kinds => _handlers.OfType<IRewardKindSource>().SelectMany(source => source.Kinds)
            .Distinct(StringComparer.Ordinal).ToList();

        /// <returns>False when this grant id was already given: nothing changes.</returns>
        public async Task<bool> GrantAsync(RewardGrant grant, CancellationToken cancellationToken = default)
        {
            if (grant == null)
            {
                throw new ArgumentNullException(nameof(grant));
            }

            IRewardHandler[] handlers = grant.Items.Select(HandlerOf).ToArray();
            bool granted = await RewardsProgressEdit.RunAsync(_progress, draft =>
            {
                RewardLedgerData ledger = RewardsProgress.LedgerOf(draft);
                if (ledger.Contains(grant.Id))
                {
                    return false;
                }

                for (int i = 0; i < handlers.Length; i++)
                {
                    handlers[i].Apply(draft, grant.Items[i]);
                }

                ledger.Record(grant.Id);
                draft.Set(RewardsProgress.Ledger, ledger);
                return true;
            }, cancellationToken);

            if (granted)
            {
                Report(grant);
            }

            return granted;
        }

        /// <summary>Whether a grant id was already given (among the latest <see cref="RewardLedgerData.Capacity"/>).</summary>
        public bool WasGranted(string grantId) =>
            _progress.IsOpen && RewardsProgress.LedgerOf(_progress.Session).Contains(grantId);

        private IRewardHandler HandlerOf(RewardItem item) =>
            _handlers.FirstOrDefault(handler => handler.CanHandle(item.Kind))
            ?? throw new InvalidOperationException($"No reward handler stores '{item.Kind}'. Add the currency to " +
                "the Rewards config, or register an IRewardHandler for it.");

        private void Report(RewardGrant grant)
        {
            foreach (IRewardGrantObserver observer in _observers)
            {
                observer.OnGranted(grant);
            }

            Granted?.Invoke(grant);
        }
    }

    /// <summary>Hears every saved grant, e.g. to track it. Register with AddSingletonToCollection.</summary>
    public interface IRewardGrantObserver
    {
        void OnGranted(RewardGrant grant);
    }
}
