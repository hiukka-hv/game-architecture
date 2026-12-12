using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Persistent
{
    /// <summary>
    /// The ad formats the player no longer sees, by format key (<c>banner</c>, <c>mrec</c>, <c>interstitial</c>,
    /// <c>rewarded</c>, <c>app_open</c> or a custom key such as a native format). A format is removed when a purchase
    /// removes it or debug removes it for this session; debug never restores what a purchase removed.
    /// Main thread only.
    /// </summary>
    public sealed class AdRemoval
    {
        private readonly HashSet<string> _purchased = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _debug = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Raised when any format's removal changes.</summary>
        public event Action Changed;

        public bool IsRemoved(string formatKey)
        {
            return formatKey != null && (_purchased.Contains(formatKey) || _debug.Contains(formatKey));
        }

        public bool IsRemovedByPurchase(string formatKey) => formatKey != null && _purchased.Contains(formatKey);

        public bool IsRemovedByDebug(string formatKey) => formatKey != null && _debug.Contains(formatKey);

        /// <summary>Replaces the formats removed by purchases.</summary>
        public void SetPurchased(IEnumerable<string> formatKeys)
        {
            string[] next = (formatKeys ?? throw new ArgumentNullException(nameof(formatKeys)))
                .Where(key => !string.IsNullOrWhiteSpace(key)).ToArray();
            if (_purchased.SetEquals(next))
            {
                return;
            }

            _purchased.Clear();
            _purchased.UnionWith(next);
            Changed?.Invoke();
        }

        /// <summary>Removes or restores one format for this session only; nothing is saved.</summary>
        public void SetDebug(string formatKey, bool removed)
        {
            if (string.IsNullOrWhiteSpace(formatKey))
            {
                throw new ArgumentException("A format key is required.", nameof(formatKey));
            }

            if (removed ? _debug.Add(formatKey) : _debug.Remove(formatKey))
            {
                Changed?.Invoke();
            }
        }
    }
}
