using System;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Advertising.Editor;
using UnityArchitect.Platforms.Unity.Advertising.MAX.Editor;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Tests
{
    public sealed class MaxAdvertisingConfigurationSelectionTests
    {
        private const string Game = "Assets/Game/Demo/Configs/DemoAdvertisingConfiguration.asset";
        private const string Template = "Packages/com.example.template/Configs/AdvertisingConfiguration.asset";

        [TearDown]
        public void ClearResolver()
        {
            AdvertisingConfigurationInUse.Resolver = null;
        }

        [Test]
        public void Select_WhenTheAppResolvesOneOfThem_UsesIt()
        {
            string moved = "Assets/Game/Demo/Gameplay/Configs/AdvertisingConfiguration.asset";
            AdvertisingConfigurationInUse.Resolver = () => Game;

            Assert.That(MaxAdvertisingConfigurationSelection.Select(new[] { moved, Game }), Is.EqualTo(Game),
                "a template's config moved into the game is not the game's own");
        }

        [Test]
        public void Select_WhenTheAppResolvesNoneOfThem_KeepsItsOwnRule()
        {
            AdvertisingConfigurationInUse.Resolver = () => "Assets/Elsewhere/AdvertisingConfiguration.asset";

            Assert.That(MaxAdvertisingConfigurationSelection.Select(new[] { Template, Game }), Is.EqualTo(Game));
        }

        [Test]
        public void Select_WhenAGameAndATemplateSupplyOne_UsesTheGames()
        {
            Assert.That(MaxAdvertisingConfigurationSelection.Select(new[] { Template, Game }), Is.EqualTo(Game));
        }

        [Test]
        public void Select_WhenOnlyATemplateSuppliesOne_UsesTheTemplates()
        {
            Assert.That(MaxAdvertisingConfigurationSelection.Select(new[] { Template }), Is.EqualTo(Template));
        }

        [Test]
        public void Select_WhenTheGameHasTwo_Throws()
        {
            string other = "Assets/Game/Demo/Configs/OtherAdvertisingConfiguration.asset";

            Assert.Throws<InvalidOperationException>(
                () => MaxAdvertisingConfigurationSelection.Select(new[] { Game, other, Template }));
        }

        [Test]
        public void Select_WhenNoneExists_ReturnsNull()
        {
            Assert.That(MaxAdvertisingConfigurationSelection.Select(Array.Empty<string>()), Is.Null);
        }
    }
}
