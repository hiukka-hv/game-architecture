using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Systems.Tutorial;

namespace Game.Tests.Gameplay
{
    public sealed partial class GameplayLevelModeTests
    {
        [Test]
        public async Task Tutorial_StartSignalCarriesTheLevelAndTheEndStopsATutorialStillRunning()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            var tutorials = new TutorialService(new TransientTutorialProgressStore());
            var raised = new List<string>();
            tutorials.Register(new TutorialDefinition("intro", new SignalCondition("level.start", "1"), new[]
            {
                new TutorialStep("0", "text", null, null, TutorialInputPolicy.BlockAll, false, 0.0,
                    new TapAnywhereCondition()),
            }));
            new LevelTutorialSignals(tutorials, new LevelTutorialSettings("level.start", "level.end", true))
                .Attach(flow);

            await flow.StartAsync(First);
            raised.Add(tutorials.CurrentTutorialId);
            mode.Session.ReportLose();
            raised.Add(tutorials.CurrentTutorialId);
            await flow.RetryAsync();
            raised.Add(tutorials.CurrentTutorialId);
            await flow.ExitAsync();

            Assert.That(raised, Is.EqualTo(new[] { "intro", null, "intro" }),
                "the level starts it, the loss stops it unsaved, the retry starts it again");
        }
    }
}
