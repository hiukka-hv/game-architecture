using System;
using System.Collections.Generic;
using Game.Persistent;
using NUnit.Framework;
using Unity.Services.Core.Editor.Environments;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Authentication;

namespace Game.Tests
{
    public sealed class PlayerCloudConfigurationEditorTests
    {
        private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object item in _objects)
            {
                UnityEngine.Object.DestroyImmediate(item);
            }
            _objects.Clear();
        }

        [Test]
        public void Environment_WhenListIsUnloadedOrRefreshing_DoesNotClaimMissingLogin()
        {
            Game.Editor.UnityPlayerAuthenticationConfigEditor.EnvironmentChoices choices =
                new Game.Editor.UnityPlayerAuthenticationConfigEditor.EnvironmentChoices();
            choices.Update(null, "sandbox", false, null);
            Assert.That(choices.IsWarning, Is.False);
            Assert.That(choices.SelectedName, Is.EqualTo("sandbox"));
            Assert.That(choices.Message, Does.Contain("not been loaded"));
            choices.Update(null, "sandbox", true, null);
            Assert.That(choices.IsWarning, Is.False);
            Assert.That(choices.Message, Does.Contain("Loading"));
        }

        [Test]
        public void Environment_WhenRefreshRecovers_RemovesStaleWarningAndPreservesChoice()
        {
            Game.Editor.UnityPlayerAuthenticationConfigEditor.EnvironmentChoices choices =
                new Game.Editor.UnityPlayerAuthenticationConfigEditor.EnvironmentChoices();
            choices.Update(null, "sandbox", false, "Could not refresh");
            Assert.That(choices.IsWarning, Is.True);
            choices.Update(new[] { new EnvironmentInfo("sandbox", Guid.NewGuid(), false) }, "sandbox", false, null);
            Assert.That(choices.IsWarning, Is.False);
            Assert.That(choices.Message, Is.Null);
            Assert.That(choices.Labels[choices.SelectedIndex], Is.EqualTo("sandbox"));
            choices.Update(Array.Empty<EnvironmentInfo>(), "sandbox", false, null);
            Assert.That(choices.IsWarning, Is.True);
            Assert.That(choices.SelectedName, Is.EqualTo("sandbox"));
        }

        [Test]
        public void Platforms_WhenLoginShared_AreSelectedIndependentlyByEachCloud()
        {
            UnityPlayerAccountsLoginConfig login = Asset<UnityPlayerAccountsLoginConfig>();
            UnityPlayerProgressCloudConfig editor = Cloud(login, "editor");
            UnityPlayerProgressCloudConfig mobile = Cloud(login, "android");
            Assert.That(editor.CaptureLogins("editor"), Has.Count.EqualTo(1));
            Assert.That(editor.CaptureLogins("android"), Is.Empty);
            Assert.That(mobile.CaptureLogins("editor"), Is.Empty);
            Assert.That(mobile.CaptureLogins("android"), Has.Count.EqualTo(1));
        }

        [TestCase("unsupported")]
        [TestCase("")]
        public void Platforms_WhenUnsupported_RejectsConfiguration(string platform)
        {
            UnityPlayerProgressCloudConfig cloud = Cloud(Asset<UnityPlayerAccountsLoginConfig>(), platform);
            Assert.Throws<InvalidOperationException>(cloud.Validate);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(4f)]
        [TestCase(86401f)]
        public void AutoSave_WhenEnabledWithInvalidInterval_RejectsConfiguration(float interval)
        {
            PlayerCloudAutoSaveConfig config = new PlayerCloudAutoSaveConfig();
            JsonUtility.FromJsonOverwrite("{\"isEnabled\":true,\"intervalSeconds\":" + interval + "}", config);
            Assert.Throws<InvalidOperationException>(config.Validate);
        }

        [Test]
        public void Environment_WhenInspected_UsesServicesAwareEditorAndPreservesSerializedChoice()
        {
            UnityPlayerAuthenticationConfig config = Asset<UnityPlayerAuthenticationConfig>();
            JsonUtility.FromJsonOverwrite("{\"environmentName\":\"existing-production\"}", config);
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(config);
            _objects.Add(editor);
            Assert.That(editor.GetType(), Is.EqualTo(typeof(Game.Editor.UnityPlayerAuthenticationConfigEditor)));
            Assert.That(config.EnvironmentName, Is.EqualTo("existing-production"));
        }

        [Test]
        public void RenamedConfig_WhenLoaded_KeepsSelectedCloudReference()
        {
            PlayerCloudConfig config = AssetDatabase.LoadAssetAtPath<PlayerCloudConfig>(
                "Assets/Game/Shell/Persistent/Configs/Services/Identity/PlayerCloudConfig.asset");
            Assert.That(config, Is.Not.Null);
            Assert.That(config.SelectedCloud, Is.TypeOf<UnityPlayerProgressCloudConfig>());
            Assert.DoesNotThrow(config.Validate);
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T value = ScriptableObject.CreateInstance<T>();
            _objects.Add(value);
            return value;
        }

        private UnityPlayerProgressCloudConfig Cloud(PlayerLoginProviderConfig login, string platform)
        {
            UnityPlayerProgressCloudConfig cloud = Asset<UnityPlayerProgressCloudConfig>();
            SerializedObject serialized = new SerializedObject(cloud);
            serialized.FindProperty("authentication").objectReferenceValue = Asset<UnityPlayerAuthenticationConfig>();
            SerializedProperty logins = serialized.FindProperty("logins");
            logins.arraySize = 1;
            SerializedProperty entry = logins.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("provider").objectReferenceValue = login;
            SerializedProperty platforms = entry.FindPropertyRelative("platforms");
            platforms.arraySize = 1;
            platforms.GetArrayElementAtIndex(0).stringValue = platform;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return cloud;
        }
    }
}
