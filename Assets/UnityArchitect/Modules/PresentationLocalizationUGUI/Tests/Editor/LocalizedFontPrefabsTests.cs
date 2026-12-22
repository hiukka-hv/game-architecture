using NUnit.Framework;
using TMPro;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor.Tests
{
    public sealed class LocalizedFontPrefabsTests
    {
        private const string Root = "Assets/Game/FontApplySample";
        private const string ProfilePath = Root + "/Configs/SampleFontProfile.asset";
        private const string PrefabPath = Root + "/Prefabs/SampleText.prefab";
        private const string NotoPath = "Assets/Game/Shell/Shared/Fonts/NotoSansSDF.asset";
        private const string RobotoPath = "Assets/Game/Shell/Shared/Fonts/RobotoSDF.asset";

        private LocalizedFontProfile _profile;
        private TMP_FontAsset _noto;

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.CreateFolder("Assets/Game", "FontApplySample");
            AssetDatabase.CreateFolder(Root, "Configs");
            AssetDatabase.CreateFolder(Root, "Prefabs");
            _noto = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NotoPath);
            TMP_FontAsset roboto = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RobotoPath);
            Assert.That(_noto, Is.Not.Null);
            Assert.That(roboto, Is.Not.Null);

            _profile = ScriptableObject.CreateInstance<LocalizedFontProfile>();
            var owner = new SerializedObject(_profile);
            owner.FindProperty("defaultFont").objectReferenceValue = _noto;
            owner.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(_profile, ProfilePath);

            var text = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            TextMeshProUGUI component = text.GetComponent<TextMeshProUGUI>();
            component.font = roboto;
            component.fontSharedMaterial = roboto.material;
            PrefabUtility.SaveAsPrefabAsset(text, PrefabPath);
            Object.DestroyImmediate(text);
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(Root);
        }

        [Test]
        public void ProjectFolder_IsTheGameFolderThatOwnsTheProfile()
        {
            Assert.That(LocalizedFontPrefabs.ProjectFolder(_profile), Is.EqualTo(Root));
        }

        [Test]
        public void Apply_GivesEveryTextTheDefaultFontAndItsMaterial()
        {
            Assert.That(LocalizedFontPrefabs.FindMismatches(_profile), Has.Count.EqualTo(1));

            Assert.That(LocalizedFontPrefabs.Apply(_profile), Has.Count.EqualTo(1));

            TMP_Text text = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<TMP_Text>();
            Assert.That(text.font, Is.SameAs(_noto));
            Assert.That(new SerializedObject(text).FindProperty("m_sharedMaterial").objectReferenceValue,
                Is.SameAs(_noto.material));
            Assert.That(LocalizedFontPrefabs.FindMismatches(_profile), Is.Empty);
            Assert.That(LocalizedFontPrefabs.Apply(_profile), Is.Empty);
        }

        [Test]
        public void Command_ListsFirstAndAppliesOnlyWhenAsked()
        {
            var command = new LocalizedFontApplyCommand();

            UnityAutomationCommandResult listed = command.Execute($"{{\"profile\":\"{ProfilePath}\"}}");
            UnityAutomationCommandResult outside = command.Execute(
                $"{{\"profile\":\"{ProfilePath}\",\"prefabs\":[\"Assets/Other/Text.prefab\"],\"apply\":true}}");
            UnityAutomationCommandResult applied = command.Execute(
                $"{{\"profile\":\"{ProfilePath}\",\"prefabs\":[\"{PrefabPath}\"],\"apply\":true}}");

            Assert.That(listed.Passed, Is.False);
            Assert.That(listed.OutputJson, Does.Contain("SampleText.prefab: SampleText"));
            Assert.That(outside.Message, Does.Contain("is not a prefab of"));
            Assert.That(applied.Passed, applied.Message);
            Assert.That(LocalizedFontPrefabs.FindMismatches(_profile), Is.Empty);
        }
    }
}
