using Game.Configuration;
using NUnit.Framework;
using UnityArchitect.Core.Diagnostics;

namespace Game.Tests
{
    public sealed class GameRuntimeOptionsTests
    {
        [Test]
        public void OnScreenLogs_InSandbox_FollowConfig()
        {
            GameRuntimeOptions options = new GameRuntimeOptions(
                GameRuntimeMode.Sandbox, false, false, true, DebugSeverity.Error);

            Assert.That(options.IsOnScreenLogEnabled, Is.True);
            Assert.That(options.MinimumOnScreenLogLevel, Is.EqualTo(DebugSeverity.Error));
        }

        [Test]
        public void OnScreenLogs_InProduction_StayOff()
        {
            GameRuntimeOptions options = new GameRuntimeOptions(
                GameRuntimeMode.Production, true, true, true, DebugSeverity.Info);

            Assert.That(options.IsOnScreenLogEnabled, Is.False);
        }
    }
}
