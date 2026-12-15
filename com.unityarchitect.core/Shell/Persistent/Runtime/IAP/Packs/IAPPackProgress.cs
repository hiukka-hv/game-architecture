using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rewards;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent.IAP
{
    /// <summary>How many times one pack was bought.</summary>
    [Serializable]
    public sealed class IAPPackPurchaseCount
    {
        public string PackId;
        public int Count;
    }

    /// <summary>Purchases per pack, saved with the player's progress.</summary>
    [Serializable]
    public sealed class IAPPackProgressData
    {
        public List<IAPPackPurchaseCount> Purchases = new List<IAPPackPurchaseCount>();

        public int CountOf(string packId) => Purchases.FirstOrDefault(entry => entry.PackId == packId)?.Count ?? 0;

        public void Add(string packId, int count)
        {
            IAPPackPurchaseCount entry = Purchases.FirstOrDefault(item => item.PackId == packId);
            if (entry == null)
            {
                entry = new IAPPackPurchaseCount { PackId = packId };
                Purchases.Add(entry);
            }

            entry.Count = checked(entry.Count + count);
        }
    }

    /// <summary>
    /// The progress section that counts pack purchases. Optional: a save made before the game sold packs lacks it
    /// and reads as no purchases.
    /// </summary>
    public static class IAPPackProgress
    {
        public static readonly PlayerProgressDataDefinition<IAPPackProgressData> Section =
            new PlayerProgressDataDefinition<IAPPackProgressData>("iap.packs", 1, () => new IAPPackProgressData(),
                data => data.Purchases == null || data.Purchases.Any(entry => entry == null || entry.Count < 0
                    || string.IsNullOrEmpty(entry.PackId)) ? "Invalid IAP pack data." : null, isRequired: false);

        public static IAPPackProgressData Of(PlayerProgressDraft draft) => OrNew(() => draft.Read(Section));

        public static IAPPackProgressData Of(PlayerProgressSession session) => OrNew(() => session.Read(Section));

        private static IAPPackProgressData OrNew(Func<IAPPackProgressData> read)
        {
            try
            {
                return read();
            }
            catch (KeyNotFoundException)
            {
                return new IAPPackProgressData();
            }
        }
    }

    internal sealed class IAPPackProgressContributor : IPlayerProgressDefinitionContributor
    {
        public void RegisterDefinitions(GamePlayerProgressCatalog catalog) =>
            catalog.Register(IAPPackProgress.Section, editable: false);
    }

    /// <summary>
    /// Counts a pack purchase (<see cref="IAPPack.PurchaseKind"/>) in the same commit as the pack's rewards, so a
    /// limited pack can never be paid without being counted.
    /// </summary>
    internal sealed class IAPPackPurchaseHandler : IRewardHandler
    {
        private readonly IAPPackCatalog _catalog;

        public IAPPackPurchaseHandler(IAPPackCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public bool CanHandle(string kind) => _catalog.FindByPurchaseKind(kind) != null;

        public void Apply(PlayerProgressDraft draft, RewardItem item)
        {
            IAPPack pack = _catalog.FindByPurchaseKind(item.Kind)
                ?? throw new InvalidOperationException($"'{item.Kind}' is not an IAP pack purchase.");
            IAPPackProgressData data = IAPPackProgress.Of(draft);
            data.Add(pack.Id, checked((int)item.Amount));
            draft.Set(IAPPackProgress.Section, data);
        }
    }
}
