using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>
    /// The campaign of a level test: opens the chosen level address (as its catalog number when listed) and keeps
    /// progress in memory only, so testing never changes the saved game. Main thread only.
    /// </summary>
    internal sealed class LevelTestCampaign : ILevelCampaign, ILevelCampaignCurrent
    {
        private readonly LevelCampaign _inner;
        private readonly LevelSelection _first;

        public LevelTestCampaign(string modeId, LevelCatalog catalog, string address)
        {
            _inner = new LevelCampaign(modeId, catalog, null);
            int number = 1;
            for (int candidate = 1; candidate <= catalog.Count; candidate++)
            {
                if (catalog.AddressOf(candidate) == address)
                {
                    number = candidate;
                    break;
                }
            }

            _first = new LevelSelection(modeId, number, address);
        }

        public bool AdvancesOnLoss => _inner.AdvancesOnLoss;

        public LevelSelection Continue() => _first;

        public LevelSelection Preview(int number) => _inner.Preview(number);

        public Task<LevelSelection> CommitWinAsync(LevelRun run, CancellationToken cancellationToken) =>
            _inner.CommitWinAsync(run, cancellationToken);

        public Task SetCurrentAsync(int number, CancellationToken cancellationToken) =>
            _inner.SetCurrentAsync(number, cancellationToken);

        public Task<LevelSelection> CommitLossAsync(LevelRun run, CancellationToken cancellationToken) =>
            _inner.CommitLossAsync(run, cancellationToken);
    }
}
