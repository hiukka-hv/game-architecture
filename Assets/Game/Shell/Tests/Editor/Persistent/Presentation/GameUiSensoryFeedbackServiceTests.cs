using System;
using Game.Persistent;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Presentation;

namespace Game.Tests.Persistent.Presentation
{
    public sealed class GameUiSensoryFeedbackServiceTests
    {
        private UiSensoryFeedbackProfile _profile;
        private GameObject _gameObject;
        private UiSensoryFeedbackServiceInstaller _installer;

        [SetUp]
        public void SetUp()
        {
            _profile =
                ScriptableObject.CreateInstance<UiSensoryFeedbackProfile>();
            ConfigureBinding(
                UiSensoryFeedbackCue.Confirm,
                "Click",
                true,
                HapticPattern.Light);

            _gameObject = new GameObject("UiSensoryFeedbackService");
            _installer =
                _gameObject.AddComponent<
                    UiSensoryFeedbackServiceInstaller>();
            SerializedObject serialized = new SerializedObject(_installer);
            serialized.FindProperty(
                    "uiSensoryFeedbackProfile")
                .objectReferenceValue = _profile;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
            UnityEngine.Object.DestroyImmediate(_profile);
        }

        [Test]
        public async Task PlayAsync_WhenMapped_PlaysAudioAndHaptics()
        {
            RecordingAudioService audio = new RecordingAudioService();
            RecordingHapticsService haptics =
                new RecordingHapticsService();

            using (IApplication application =
                BuildApplication(audio, haptics))
            {
                IUiSensoryFeedbackService feedback =
                    application.Services.GetRequiredService<
                        IUiSensoryFeedbackService>();

                await feedback.PlayAsync(UiSensoryFeedbackCue.Confirm);

                Assert.That(audio.PlaySfxCallCount, Is.EqualTo(1));
                Assert.That(audio.LastSfxKey, Is.EqualTo("Click"));
                Assert.That(haptics.PlayCallCount, Is.EqualTo(1));
                Assert.That(
                    haptics.LastPattern,
                    Is.EqualTo(HapticPattern.Light));
            }
        }

        [Test]
        public async Task PlayAsync_WhenHapticsAreUnavailable_StillPlaysAudio()
        {
            RecordingAudioService audio = new RecordingAudioService();

            using (IApplication application =
                BuildApplication(audio, null))
            {
                IUiSensoryFeedbackService feedback =
                    application.Services.GetRequiredService<
                        IUiSensoryFeedbackService>();

                await feedback.PlayAsync(UiSensoryFeedbackCue.Confirm);

                Assert.That(audio.PlaySfxCallCount, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task PlayAsync_WhenCueIsUnmapped_RemainsNoOp()
        {
            RecordingAudioService audio = new RecordingAudioService();
            RecordingHapticsService haptics =
                new RecordingHapticsService();

            using (IApplication application =
                BuildApplication(audio, haptics))
            {
                IUiSensoryFeedbackService feedback =
                    application.Services.GetRequiredService<
                        IUiSensoryFeedbackService>();

                await feedback.PlayAsync(UiSensoryFeedbackCue.Cancel);

                Assert.That(audio.PlaySfxCallCount, Is.Zero);
                Assert.That(haptics.PlayCallCount, Is.Zero);
            }
        }

        [Test]
        public async Task PlayAsync_WhenAlreadyCancelled_DoesNotEmitFeedback()
        {
            RecordingAudioService audio = new RecordingAudioService();
            RecordingHapticsService haptics =
                new RecordingHapticsService();

            using (IApplication application =
                BuildApplication(audio, haptics))
            using (CancellationTokenSource cancellation =
                new CancellationTokenSource())
            {
                cancellation.Cancel();
                IUiSensoryFeedbackService feedback =
                    application.Services.GetRequiredService<
                        IUiSensoryFeedbackService>();

                await AsyncAssert.CatchAsync<OperationCanceledException>(
                    async () => await feedback.PlayAsync(
                        UiSensoryFeedbackCue.Confirm,
                        cancellation.Token).ConfigureAwait(false));

                Assert.That(audio.PlaySfxCallCount, Is.Zero);
                Assert.That(haptics.PlayCallCount, Is.Zero);
            }
        }

        private IApplication BuildApplication(
            IAudioService audio,
            IHapticsService haptics)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(audio);
            if (haptics != null)
            {
                builder.Services.AddSingleton(haptics);
            }

            ((IModule)_installer).ConfigureServices(builder.Services);
            return builder.Build();
        }

        private void ConfigureBinding(
            UiSensoryFeedbackCue cue,
            string audioAddress,
            bool playHaptics,
            HapticPattern hapticPattern)
        {
            SerializedObject serialized = new SerializedObject(_profile);
            SerializedProperty bindings =
                serialized.FindProperty("bindings");
            bindings.arraySize = 1;
            SerializedProperty binding =
                bindings.GetArrayElementAtIndex(0);
            binding.FindPropertyRelative("cue").enumValueIndex = (int)cue;
            binding.FindPropertyRelative("audioAddress").stringValue =
                audioAddress;
            binding.FindPropertyRelative("playHaptics").boolValue =
                playHaptics;
            binding.FindPropertyRelative("hapticPattern").enumValueIndex =
                (int)hapticPattern;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class RecordingAudioService : IAudioService
        {
            public int PlaySfxCallCount { get; private set; }
            public string LastSfxKey { get; private set; }
            public string CurrentMusicKey => null;

            public Task PlayMusicAsync(
                string key,
                MusicPlayOptions options = null,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task StopMusicAsync(
                float fadeDuration = 0f,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task StopMusicAsync(
                string key,
                float fadeDuration = 0f,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task PlaySfxAsync(
                string key,
                SfxPlayOptions options = null,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PlaySfxCallCount++;
                LastSfxKey = key;
                return Task.CompletedTask;
            }

            public float GetVolume(AudioChannel channel)
            {
                return 1f;
            }

            public void SetVolume(AudioChannel channel, float volume)
            {
            }

            public bool IsMuted(AudioChannel channel)
            {
                return false;
            }

            public void SetMuted(AudioChannel channel, bool muted)
            {
            }
        }

        private sealed class RecordingHapticsService : IHapticsService
        {
            public bool IsEnabled => true;
            public HapticCapabilities Capabilities =>
                HapticCapabilities.SemanticPatterns;
            public int PlayCallCount { get; private set; }
            public HapticPattern LastPattern { get; private set; }

            public void SetEnabled(bool enabled)
            {
            }

            public HapticPlayResult TryPlay(HapticPattern pattern)
            {
                PlayCallCount++;
                LastPattern = pattern;
                return HapticPlayResult.Played;
            }
        }
    }
}
