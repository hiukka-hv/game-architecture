using System;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;

namespace Game.Settings
{
    /// <summary>
    /// Shows music and sound as on (volume above zero) or off, and vibration as is. Turning one on sets full volume.
    /// The settings persistence saves the change on its own debounce.
    /// </summary>
    public sealed class SoundSettingsPresenter : Presenter<ISoundSettingsView>
    {
        private const float OnVolume = 1f;

        private readonly GameSettings _settings;
        private readonly ILogService _logging;

        public SoundSettingsPresenter(ISoundSettingsView view, GameSettings settings, ILogService logging)
            : base(view)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logging = logging?.For<SoundSettingsPresenter>() ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnActivate()
        {
            View.MusicChanged += OnMusicChanged;
            View.SoundChanged += OnSoundChanged;
            View.VibrationChanged += OnVibrationChanged;
            _settings.ChangedDetailed += OnSettingsChanged;
            RefreshView();
        }

        protected override void OnDeactivate()
        {
            Unsubscribe();
        }

        protected override void OnDispose()
        {
            Unsubscribe();
        }

        private void Unsubscribe()
        {
            View.MusicChanged -= OnMusicChanged;
            View.SoundChanged -= OnSoundChanged;
            View.VibrationChanged -= OnVibrationChanged;
            _settings.ChangedDetailed -= OnSettingsChanged;
        }

        private void OnMusicChanged(bool isOn) =>
            Apply(() => _settings.SetMusicVolume(isOn ? OnVolume : 0f), "Changing music failed.");

        private void OnSoundChanged(bool isOn) =>
            Apply(() => _settings.SetSoundVolume(isOn ? OnVolume : 0f), "Changing sound failed.");

        private void OnVibrationChanged(bool isOn) =>
            Apply(() => _settings.SetVibrationEnabled(isOn), "Changing vibration failed.");

        private void Apply(Action change, string failureMessage)
        {
            try
            {
                change();
            }
            catch (Exception exception)
            {
                _logging.Error(failureMessage, exception);
                RefreshView();
            }
        }

        private void OnSettingsChanged(GameSettingsChange changes)
        {
            RefreshView();
        }

        private void RefreshView()
        {
            View.SetMusic(_settings.MusicVolume > 0f);
            View.SetSound(_settings.SoundVolume > 0f);
            View.SetVibration(_settings.VibrationEnabled);
        }
    }
}
