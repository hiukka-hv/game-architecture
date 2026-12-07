using System.Threading.Tasks;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.PlayerProgress.Tests
{
    /// <summary>The shared progress fixture with the mission sections registered.</summary>
    internal static class MissionProgressFixture
    {
        internal static Task<GamePlayerProgressIntegrationTests.Context> CreateAsync()
        {
            return GamePlayerProgressIntegrationTests.Context.CreateAsync(
                configure: MissionProgressDefinitions.Register);
        }

        internal static async Task SeedMissionAsync(
            this GamePlayerProgressIntegrationTests.Context context, long sequence)
        {
            PlayerProgressDraft draft = context.Owner.Session.BeginEdit();
            draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = sequence });
            Assert.That((await context.Owner.CommitAsync(context.Owner.Session, draft, true)).Success, Is.True);
            context.Save.WriteCount = 0;
        }

        internal static MissionSnapshot CompletedMission()
        {
            return new MissionSnapshot(8, 8, 7f, false, true, true);
        }
    }
}
