using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.GameDebug;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Advertising;

namespace Game.Persistent
{
    /// <summary>
    /// Debug popup section: one "Remove" toggle per ad format in the catalog (rewarded, interstitial, banner…), so QA
    /// can play without any chosen ad type. Debug removal adds to what a purchase removed and never restores it; a
    /// removed rewarded format grants its reward without an ad. Not saved: it resets on restart.
    /// </summary>
    internal sealed class AdsDebugSection : IGameDebugSection
    {
        private readonly AdRemoval _removal;
        private readonly IReadOnlyList<string> _formats;

        public AdsDebugSection(AdRemoval removal, IAdvertisingCatalog catalog)
        {
            _removal = removal ?? throw new ArgumentNullException(nameof(removal));
            _formats = (catalog ?? throw new ArgumentNullException(nameof(catalog))).Placements
                .Select(placement => placement.FormatKey).Distinct(StringComparer.Ordinal).ToList();
        }

        public int Order => 200;

        public DebugPage CreatePage()
        {
            var page = new DebugPageBuilder("ads", "Ads")
                .Value("Removed by purchase", () => Describe(_formats.Where(_removal.IsRemovedByPurchase)));
            foreach (string format in _formats)
            {
                page.Toggle($"Remove {format}", () => _removal.IsRemoved(format), (removed, _) =>
                {
                    _removal.SetDebug(format, removed);
                    return Task.CompletedTask;
                });
            }

            return page.Build();
        }

        private static string Describe(IEnumerable<string> formats)
        {
            string text = string.Join(", ", formats);
            return text.Length == 0 ? "none" : text;
        }
    }
}
