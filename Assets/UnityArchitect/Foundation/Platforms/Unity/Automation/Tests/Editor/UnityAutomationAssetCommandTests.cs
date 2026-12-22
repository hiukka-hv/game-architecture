using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class UnityAutomationAssetCommandTests
    {
        private const string TempFolder = "Assets/AutomationAssetTestTemp";
        private const string TypeName = "UnityArchitect.Platforms.Unity.Automation.Editor.Tests.AutomationTestAsset";

        [TearDown]
        public void TearDown()
        {
            if (AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.DeleteAsset(TempFolder);
            }
        }

        [Test]
        public void Writer_WritesEachKindOfField()
        {
            var asset = ScriptableObject.CreateInstance<AutomationTestAsset>();
            try
            {
                using var serialized = new SerializedObject(asset);
                string problem = UnityAutomationPropertyWriter.Write(serialized, new[]
                {
                    Value("count", "3"), Value("speed", "1.5"), Value("enabled", "true"), Value("label", "Title"),
                    Value("mode", "Second"), Value("tint", "#FF000080"), Value("offset", "0.5,-2")
                });
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(problem, Is.Null);
                Assert.That(asset.count, Is.EqualTo(3));
                Assert.That(asset.speed, Is.EqualTo(1.5f));
                Assert.That(asset.enabled, Is.True);
                Assert.That(asset.label, Is.EqualTo("Title"));
                Assert.That(asset.mode, Is.EqualTo(AutomationTestAsset.Mode.Second));
                Assert.That(asset.tint.a, Is.EqualTo(128f / 255f).Within(0.01f));
                Assert.That(asset.offset, Is.EqualTo(new Vector2(0.5f, -2f)));
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [TestCase("count", "many", "count: 'many' is not a whole number.")]
        [TestCase("mode", "Third", "mode: 'Third' is not one of First, Second.")]
        [TestCase("missing", "1", "missing: 'AutomationTestAsset' has no such serialized field.")]
        [TestCase("items", "1", "items: is a list; give append, or an element such as items.Array.data[0].")]
        [TestCase("label", "x", null)]
        public void Writer_NamesTheFieldOfABadValue(string property, string value, string expected)
        {
            var asset = ScriptableObject.CreateInstance<AutomationTestAsset>();
            try
            {
                using var serialized = new SerializedObject(asset);
                Assert.That(UnityAutomationPropertyWriter.Write(serialized, new[] { Value(property, value) }),
                    Is.EqualTo(expected));
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void Create_RejectsAPathThatBreaksTheRulesBeforeWriting()
        {
            Assert.That(UnityAutomationAssetCreateCommand.ValidatePath("Packages/X/Config.asset", false),
                Does.Contain("is not a path such as"));
            Assert.That(UnityAutomationAssetCreateCommand.ValidatePath(TempFolder + "/Config.asset", false),
                Does.Contain("createFolders"));
            Assert.That(UnityAutomationAssetCreateCommand.FindType("No.Such.Type", out _), Does.Contain("No compiled"));
            Assert.That(AssetDatabase.IsValidFolder(TempFolder), Is.False);
        }

        [Test]
        public void CreateThenSet_WritesTheAssetAndAppendsAReference()
        {
            string first = TempFolder + "/Configs/FirstAsset.asset";
            string second = TempFolder + "/Configs/SecondAsset.asset";
            UnityAutomationCommandResult created = new UnityAutomationAssetCreateCommand().Execute(
                $"{{\"type\":\"{TypeName}\",\"path\":\"{first}\",\"createFolders\":true," +
                "\"values\":[{\"property\":\"count\",\"value\":\"2\"}]}");
            new UnityAutomationAssetCreateCommand().Execute($"{{\"type\":\"{TypeName}\",\"path\":\"{second}\"}}");

            UnityAutomationCommandResult set = new UnityAutomationAssetSetCommand().Execute(
                $"{{\"asset\":\"{first}\",\"values\":[{{\"property\":\"items\",\"reference\":\"{second}\"," +
                $"\"append\":true}},{{\"property\":\"other\",\"reference\":\"{second}\"}}]}}");

            var asset = AssetDatabase.LoadAssetAtPath<AutomationTestAsset>(first);
            var target = AssetDatabase.LoadAssetAtPath<AutomationTestAsset>(second);
            Assert.That(created.Passed, created.Message);
            Assert.That(set.Passed, set.Message);
            Assert.That(asset.count, Is.EqualTo(2));
            Assert.That(asset.items, Is.EqualTo(new[] { target }));
            Assert.That(asset.other, Is.EqualTo(target));
            Assert.That(set.OutputJson, Does.Contain("\"before\":\"0 items\"").And.Contain("\"after\":\"1 items\""));
        }

        [Test]
        public void Set_WritesNothingWhenOneValueIsWrong()
        {
            string path = TempFolder + "/Asset.asset";
            new UnityAutomationAssetCreateCommand().Execute(
                $"{{\"type\":\"{TypeName}\",\"path\":\"{path}\",\"createFolders\":true}}");

            UnityAutomationCommandResult set = new UnityAutomationAssetSetCommand().Execute(
                $"{{\"asset\":\"{path}\",\"values\":[{{\"property\":\"count\",\"value\":\"5\"}}," +
                "{\"property\":\"mode\",\"value\":\"Third\"}]}");

            Assert.That(set.Passed, Is.False);
            Assert.That(set.Message, Does.Contain("Nothing was written"));
            Assert.That(AssetDatabase.LoadAssetAtPath<AutomationTestAsset>(path).count, Is.EqualTo(0));
        }

        [Test]
        public void Set_RefusesAPackageAsset()
        {
            Assert.That(UnityAutomationAssetSetCommand.Load("Packages/com.x/Config.asset", out _), Does.Contain("C12"));
        }

        [Test]
        public void Move_KeepsTheGuidAndRemovesTheEmptiedFolder()
        {
            string from = TempFolder + "/Old/Asset.asset";
            string to = TempFolder + "/New/Kind/Asset.asset";
            new UnityAutomationAssetCreateCommand().Execute(
                $"{{\"type\":\"{TypeName}\",\"path\":\"{from}\",\"createFolders\":true}}");
            string guid = AssetDatabase.AssetPathToGUID(from);

            UnityAutomationCommandResult move = new UnityAutomationAssetMoveCommand().Execute(
                $"{{\"moves\":[{{\"from\":\"{from}\",\"to\":\"{to}\"}}],\"createFolders\":true," +
                "\"removeEmptyFolders\":true}");

            Assert.That(move.Passed, Is.True, move.Message);
            Assert.That(AssetDatabase.AssetPathToGUID(to), Is.EqualTo(guid));
            Assert.That(AssetDatabase.IsValidFolder(TempFolder + "/Old"), Is.False);
            Assert.That(move.OutputJson, Does.Contain(TempFolder + "/Old"));
        }

        [Test]
        public void Move_ChecksEveryMoveBeforeMovingAny()
        {
            string first = TempFolder + "/First.asset";
            new UnityAutomationAssetCreateCommand().Execute(
                $"{{\"type\":\"{TypeName}\",\"path\":\"{first}\",\"createFolders\":true}}");

            UnityAutomationCommandResult move = new UnityAutomationAssetMoveCommand().Execute(
                $"{{\"moves\":[{{\"from\":\"{first}\",\"to\":\"{TempFolder}/Moved.asset\"}}," +
                $"{{\"from\":\"{TempFolder}/Missing.asset\",\"to\":\"{TempFolder}/Other.asset\"}}]}}");

            Assert.That(move.Passed, Is.False);
            Assert.That(move.Message, Does.Contain("does not exist").And.Contain("Nothing was moved"));
            Assert.That(AssetDatabase.LoadMainAssetAtPath(first), Is.Not.Null);
        }

        [Test]
        public void Move_RejectsAMoveThatBreaksTheRules()
        {
            string asset = TempFolder + "/Asset.asset";
            new UnityAutomationAssetCreateCommand().Execute(
                $"{{\"type\":\"{TypeName}\",\"path\":\"{asset}\",\"createFolders\":true}}");

            Assert.That(Validate("Packages/a/X.asset", asset), Does.Contain("must be under Assets/"));
            Assert.That(Validate(asset, TempFolder + "/Asset.prefab"), Does.Contain("keeps the extension"));
            Assert.That(Validate(asset, asset), Does.Contain("already exists"));
            Assert.That(Validate(asset, TempFolder + "/None/Asset.asset"), Does.Contain("createFolders"));
        }

        private static string Validate(string from, string to) => UnityAutomationAssetMoveCommand.Validate(
            new[] { new UnityAutomationAssetMoveCommand.Move { from = from, to = to } }, false);

        private static UnityAutomationPropertyValue Value(string property, string value) =>
            new UnityAutomationPropertyValue { property = property, value = value };
    }
}
