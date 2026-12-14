using Game.Bootstrap;
using NUnit.Framework;

namespace Game.Tests
{
    public sealed class GameFeatureProjectsTests
    {
        [TestCase("Assets/Game/FoodSort/Gameplay/Resources/GameFeatures/A.asset", "FoodSort")]
        [TestCase("Assets\\Game\\FoodSort\\Resources\\GameFeatures\\A.asset", "FoodSort")]
        [TestCase("Packages/com.unityarchitect.levelbase/Gameplay/Resources/GameFeatures/A.asset", null)]
        [TestCase("Assets/Other/Resources/GameFeatures/A.asset", null)]
        [TestCase("Assets/Game/A.asset", null)]
        public void ProjectOf_ReadsTheProjectFolder(string path, string expected)
        {
            Assert.That(GameFeatureProjects.ProjectOf(path), Is.EqualTo(expected));
        }

        // Several modes of one game each bring a feature set; templates come from packages.
        [Test]
        public void FindConflict_WithSetsOfOneProjectAndTemplates_IsNull()
        {
            Assert.That(GameFeatureProjects.FindConflict(new[]
            {
                "Assets/Game/FoodSort/Gameplay/Resources/GameFeatures/Classic.asset",
                "Assets/Game/FoodSort/Timed/Resources/GameFeatures/Timed.asset",
                "Packages/com.unityarchitect.levelbase/Gameplay/Resources/GameFeatures/Gameplay.asset",
            }), Is.Null);
        }

        [Test]
        public void FindConflict_WithSetsOfTwoProjects_NamesBoth()
        {
            string conflict = GameFeatureProjects.FindConflict(new[]
            {
                "Assets/Game/FoodSort/Resources/GameFeatures/A.asset",
                "Assets/Game/Other/Resources/GameFeatures/B.asset",
            });

            StringAssert.Contains("2 projects (FoodSort, Other)", conflict);
        }

        [TestCase("Packages/com.unityarchitect.levelbase/Gameplay/Resources/GameFeatures/A.asset",
            GameFeatureLayer.Game, true)]
        [TestCase("Packages/com.unityarchitect.levelbase/Gameplay/Resources/GameFeatures/A.asset",
            GameFeatureLayer.Template, false)]
        [TestCase("Packages/com.unityarchitect.levelbase/Gameplay/Examples/Mission/Resources/GameFeatures/A.asset",
            GameFeatureLayer.Example, false)]
        [TestCase("Assets/Game/FoodSort/Resources/GameFeatures/A.asset", GameFeatureLayer.Game, false)]
        [TestCase("Assets/Game/LevelBase/Gameplay/Resources/GameFeatures/A.asset", GameFeatureLayer.Template, false)]
        public void FindLayerMismatch_FlagsOnlyAPackageSetNotMarkedTemplate(
            string path, GameFeatureLayer layer, bool mismatch)
        {
            Assert.That(GameFeatureProjects.FindLayerMismatch(path, layer) != null, Is.EqualTo(mismatch));
        }
    }
}
