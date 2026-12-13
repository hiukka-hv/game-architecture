using System;
using Game.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Logging;

namespace Game.Tests
{
    public sealed class SoundSettingsPresenterTests
    {
        private GameSettingsDefaults _defaults;

        [TearDown]
        public void TearDown()
        {
            if (_defaults != null)
            {
                UnityEngine.Object.DestroyImmediate(_defaults);
                _defaults = null;
            }
        }

        [Test]
        public void Activate_ShowsVolumesAboveZeroAsOn()
        {
            GameSettings settings = CreateSettings(musicVolume: 0f, soundVolume: 0.6f, vibration: false);
            RecordingView view = new RecordingView();
            SoundSettingsPresenter presenter = new SoundSettingsPresenter(view, settings, new SilentLog());

            presenter.Initialize();
            presenter.Activate();

            Assert.That(view.Music, Is.False);
            Assert.That(view.Sound, Is.True);
            Assert.That(view.Vibration, Is.False);
        }

        [Test]
        public void Switches_WhenActive_WriteFullOrZeroVolumeAndVibration()
        {
            GameSettings settings = CreateSettings(musicVolume: 0f, soundVolume: 0.6f, vibration: false);
            RecordingView view = new RecordingView();
            SoundSettingsPresenter presenter = new SoundSettingsPresenter(view, settings, new SilentLog());
            presenter.Initialize();
            presenter.Activate();

            view.MusicChanged?.Invoke(true);
            view.SoundChanged?.Invoke(false);
            view.VibrationChanged?.Invoke(true);

            Assert.That(settings.MusicVolume, Is.EqualTo(1f));
            Assert.That(settings.SoundVolume, Is.EqualTo(0f));
            Assert.That(settings.VibrationEnabled, Is.True);
            Assert.That(view.Sound, Is.False);

            presenter.Deactivate();
            view.MusicChanged?.Invoke(false);
            Assert.That(settings.MusicVolume, Is.EqualTo(1f));
        }

        private GameSettings CreateSettings(float musicVolume, float soundVolume, bool vibration)
        {
            _defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            SerializedObject serialized = new SerializedObject(_defaults);
            serialized.FindProperty("musicVolume").floatValue = musicVolume;
            serialized.FindProperty("soundVolume").floatValue = soundVolume;
            serialized.FindProperty("vibrationEnabled").boolValue = vibration;
            serialized.FindProperty("masterVolume").floatValue = 1f;
            serialized.FindProperty("qualityPresetId").stringValue = "medium";
            serialized.FindProperty("languageCode").stringValue = "en";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return new GameSettings(_defaults);
        }

        private sealed class RecordingView : ISoundSettingsView
        {
            public Action<bool> MusicChanged;
            public Action<bool> SoundChanged;
            public Action<bool> VibrationChanged;

            public bool Music { get; private set; }
            public bool Sound { get; private set; }
            public bool Vibration { get; private set; }

            event Action<bool> ISoundSettingsView.MusicChanged
            {
                add => MusicChanged += value;
                remove => MusicChanged -= value;
            }

            event Action<bool> ISoundSettingsView.SoundChanged
            {
                add => SoundChanged += value;
                remove => SoundChanged -= value;
            }

            event Action<bool> ISoundSettingsView.VibrationChanged
            {
                add => VibrationChanged += value;
                remove => VibrationChanged -= value;
            }

            public void SetMusic(bool isOn) => Music = isOn;
            public void SetSound(bool isOn) => Sound = isOn;
            public void SetVibration(bool isOn) => Vibration = isOn;
        }

        private sealed class SilentLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }
    }
}
