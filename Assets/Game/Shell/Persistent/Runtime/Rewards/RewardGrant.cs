using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Rewards
{
    /// <summary>
    /// A bundle of rewards given at once. The id makes it idempotent: granting the same id again gives nothing,
    /// so a retried win, a double tap or a replayed purchase cannot pay twice. Build ids from what makes the event
    /// unique (<c>level_win_12</c>, an order id); <see cref="Once"/> makes a fresh one for one-off grants.
    /// </summary>
    public sealed class RewardGrant
    {
        public RewardGrant(string id, string source, IEnumerable<RewardItem> items, string placement = null)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A grant needs an id.", nameof(id));
            }

            Id = id.Trim();
            Source = RewardItem.RequireKind(source);
            Placement = placement ?? string.Empty;
            Items = (items ?? throw new ArgumentNullException(nameof(items))).ToList();
            if (Items.Count == 0 || Items.Any(item => item == null))
            {
                throw new ArgumentException("A grant needs at least one reward.", nameof(items));
            }
        }

        public string Id { get; }
        public string Source { get; }
        public string Placement { get; }
        public IReadOnlyList<RewardItem> Items { get; }

        /// <summary>A grant with a new unique id, for rewards that are not tied to a repeatable event.</summary>
        public static RewardGrant Once(string source, IEnumerable<RewardItem> items, string placement = null) =>
            new RewardGrant($"{source}_{Guid.NewGuid():N}", source, items, placement);

        public override string ToString() => $"{Id} ({Source}): {string.Join(", ", Items)}";
    }
}
