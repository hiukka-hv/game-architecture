using System;
using System.Globalization;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Save.Editor;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Tests
{
    public sealed class SaveKeyGeneratorTests
    {
        [TestCase("PlayerProgress", "player-progress")]
        [TestCase("HTTPSettings", "http-settings")]
        [TestCase("Slot2Data", "slot2-data")]
        [TestCase("  Player___Settings!!  ", "player-settings")]
        [TestCase("player-progress", "player-progress")]
        [TestCase("Hồ Sơ", "hồ-sơ")]
        [TestCase("玩家 数据", "玩家-数据")]
        public void Generate_WhenNameSupported_ReturnsStableValidKey(string name, string expected)
        {
            string key = SaveKeyGenerator.Generate(name);
            Assert.That(key, Is.EqualTo(expected));
            Assert.DoesNotThrow(() => SaveKeyValidator.Validate(key));
            Assert.That(SaveKeyGenerator.Generate(name), Is.EqualTo(key));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("!?_")]
        public void Generate_WhenNameHasNoUsableCharacters_Rejects(string name)
        {
            Assert.Throws<ArgumentException>(() => SaveKeyGenerator.Generate(name));
        }

        [Test]
        public void Generate_WhenCultureChanges_PreservesPersistedSpelling()
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
                string expected = SaveKeyGenerator.Generate("IInventoryID");
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                Assert.That(SaveKeyGenerator.Generate("IInventoryID"), Is.EqualTo(expected));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }
    }
}
