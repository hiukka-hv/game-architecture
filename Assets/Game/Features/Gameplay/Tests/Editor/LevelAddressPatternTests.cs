using Game.Gameplay.Editor;
using NUnit.Framework;

namespace Game.Tests.Gameplay
{
    /// <summary>Finding the address format that a folder of level prefabs shares.</summary>
    public sealed class LevelAddressPatternTests
    {
        [Test]
        public void TryDetect_UnpaddedNumbers_GivesAPlainFormatAndTheHighestNumber()
        {
            Assert.That(LevelAddressPattern.TryDetect(new[] { "Level2", "Level10", "Level1" }, out string format,
                out int count), Is.True);
            Assert.That(format, Is.EqualTo("Level{0}"));
            Assert.That(count, Is.EqualTo(10));
        }

        [Test]
        public void TryDetect_ZeroPaddedNumbers_KeepsThePadding()
        {
            Assert.That(LevelAddressPattern.TryDetect(new[] { "fs/level-001", "fs/level-012" }, out string format,
                out int count), Is.True);
            Assert.That(format, Is.EqualTo("fs/level-{0:000}"));
            Assert.That(count, Is.EqualTo(12));
        }

        [Test]
        public void TryDetect_DifferentNamesOrNoNumber_Fails()
        {
            Assert.That(LevelAddressPattern.TryDetect(new[] { "Level1", "Stage2" }, out _, out _), Is.False);
            Assert.That(LevelAddressPattern.TryDetect(new[] { "Boss" }, out _, out _), Is.False);
        }
    }
}
