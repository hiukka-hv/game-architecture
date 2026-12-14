using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;
using Game.Gameplay;

namespace Game.Mission
{
    internal static class MissionProgressDefinitions
    {
        internal static readonly PlayerProgressDataDefinition<MissionResultData> Results =
            new PlayerProgressDataDefinition<MissionResultData>("gameplay.mission.results", 1,
                () => new MissionResultData(), data =>
                    data.BestRemainingSeconds < 0 || float.IsNaN(data.BestRemainingSeconds) ||
                    float.IsInfinity(data.BestRemainingSeconds) || data.LastSequence < 0 ||
                    data.LastSequence == long.MaxValue ? "Invalid mission result data." : null);

        internal static readonly PlayerProgressDataDefinition<MissionRewardData> Rewards =
            new PlayerProgressDataDefinition<MissionRewardData>("gameplay.mission.rewards", 1,
                () => new MissionRewardData(), data => data.CoinBalance < 0 || data.LastClaimedSequence < 0
                    ? "Invalid mission reward data." : null);

        internal static void Register(GamePlayerProgressCatalog catalog)
        {
            catalog.Register(Results);
            catalog.Register(Rewards);
            catalog.AddValidation(snapshot =>
                catalog.Registry.Read(snapshot, Rewards).LastClaimedSequence >
                catalog.Registry.Read(snapshot, Results).LastSequence
                    ? "A reward cannot reference an unrecorded mission." : null);
        }
    }
}
