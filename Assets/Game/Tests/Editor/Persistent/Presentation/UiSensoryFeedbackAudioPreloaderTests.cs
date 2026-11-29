using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace Game.Tests.Persistent.Presentation
{
    public sealed class UiSensoryFeedbackAudioPreloaderTests
    {
        private UiSensoryFeedbackProfile _profile;

        [SetUp]
        public void SetUp()
        {
            _profile = ScriptableObject.CreateInstance<UiSensoryFeedbackProfile>();
            SerializedObject serialized = new SerializedObject(_profile);
            SerializedProperty bindings = serialized.FindProperty("bindings");
            bindings.arraySize = 3;
            SetBinding(bindings, 0, UiSensoryFeedbackCue.Confirm, "audio/ui/click");
            SetBinding(bindings, 1, UiSensoryFeedbackCue.Cancel, "audio/ui/click");
            SetBinding(bindings, 2, UiSensoryFeedbackCue.Warning, "audio/ui/warn");
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_profile);
        }

        [Test]
        public void GetAudioAddresses_ReturnsEachAddressOnce()
        {
            Assert.That(
                _profile.GetAudioAddresses(),
                Is.EqualTo(new[] { "audio/ui/click", "audio/ui/warn" }));
        }

        [Test]
        public async Task Lifetime_PreloadsEachAddressAndReleasesOnShutdown()
        {
            RecordingBank bank = new RecordingBank();
            UiSensoryFeedbackAudioPreloader preloader =
                new UiSensoryFeedbackAudioPreloader(_profile, bank, new NullLog());

            await preloader.InitializeAsync();
            Assert.That(bank.Preloaded, Is.EqualTo(new[] { "audio/ui/click", "audio/ui/warn" }));

            await preloader.ShutdownAsync();
            Assert.That(bank.Released, Is.EqualTo(new[] { "audio/ui/click", "audio/ui/warn" }));
        }

        [Test]
        public async Task Initialize_WhenOneSoundFails_KeepsTheRestAndReleasesOnlyLoaded()
        {
            RecordingBank bank = new RecordingBank { FailingKey = "audio/ui/click" };
            UiSensoryFeedbackAudioPreloader preloader =
                new UiSensoryFeedbackAudioPreloader(_profile, bank, new NullLog());

            await preloader.InitializeAsync();
            await preloader.ShutdownAsync();

            Assert.That(bank.Preloaded, Is.EqualTo(new[] { "audio/ui/warn" }));
            Assert.That(bank.Released, Is.EqualTo(new[] { "audio/ui/warn" }));
        }

        [Test]
        public async Task Lifetime_WithoutBank_DoesNothing()
        {
            UiSensoryFeedbackAudioPreloader preloader =
                new UiSensoryFeedbackAudioPreloader(_profile, null, new NullLog());

            await preloader.InitializeAsync();
            await preloader.ShutdownAsync();
        }

        private static void SetBinding(
            SerializedProperty bindings,
            int index,
            UiSensoryFeedbackCue cue,
            string audioAddress)
        {
            SerializedProperty binding = bindings.GetArrayElementAtIndex(index);
            binding.FindPropertyRelative("cue").enumValueIndex = (int)cue;
            binding.FindPropertyRelative("audioAddress").stringValue = audioAddress;
        }

        private sealed class RecordingBank : IAudioSfxBank
        {
            public string FailingKey { get; set; }
            public List<string> Preloaded { get; } = new List<string>();
            public List<string> Released { get; } = new List<string>();

            public Task PreloadSfxAsync(string key, CancellationToken cancellationToken = default)
            {
                if (key == FailingKey)
                {
                    return Task.FromException(new InvalidOperationException("missing"));
                }

                Preloaded.Add(key);
                return Task.CompletedTask;
            }

            public void ReleasePreloadedSfx(string key) => Released.Add(key);
        }

        private sealed class NullLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }
    }
}
