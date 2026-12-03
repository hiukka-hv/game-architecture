using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent
{
    // Adapts the applied audio/localization/quality state to the common game checkpoint.
    // Ordinary data sections use typed transactions directly and need no synchronizer.
    internal sealed class GameSettingsProgressSynchronizer : IDisposable
    {
        private readonly GameSettings _settings;
        private readonly GamePlayerProgressService _progress;
        private bool _isLoaded;
        private string _captureError;
        private bool _isDisposed;

        internal GameSettingsProgressSynchronizer(GameSettings settings, GamePlayerProgressService progress)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _progress.CapturingData += Capture;
            _progress.RestoringData += Restore;
            _settings.ValidateChange = ValidateChange;
        }

        internal bool IsApplying { get; private set; }
        internal bool CanEdit => _progress.CanChangeExternalData;
        internal object Context { get; private set; } = new object();

        internal bool TryRestore()
        {
            PlayerProgressSession session = _progress.Session;
            GameSettingsProgressDefinition saved = ReadSettings(session);
            if (!saved.HasValue && !_isLoaded)
            {
                return false;
            }
            Restore(session);
            return true;
        }

        internal void Activate()
        {
            _isLoaded = true;
            _captureError = null;
        }

        internal void BlockCapture(string reason)
        {
            _captureError = reason;
        }

        internal async Task SaveAsync(CancellationToken cancellationToken)
        {
            if (_captureError != null)
            {
                throw new InvalidOperationException(_captureError);
            }

            PlayerProgressCommitResult result = await _progress.SaveAsync(cancellationToken);
            if (!result.Success)
            {
                throw new InvalidOperationException("Game data save failed: " + result.Status);
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            _progress.CapturingData -= Capture;
            _progress.RestoringData -= Restore;
            _settings.ValidateChange = null;
        }

        private void ValidateChange()
        {
            if (_isLoaded && !IsApplying && !_progress.CanChangeExternalData)
            {
                throw new InvalidOperationException("Wait for the current game data operation to finish.");
            }
        }

        private void Capture(PlayerProgressDraft draft)
        {
            // The stored settings section stays as it is; other data, such as rewards, must still commit.
            if (_captureError == null && _isLoaded)
            {
                draft.Set(GameSettingsProgressDefinition.Definition,
                    new GameSettingsProgressDefinition { HasValue = true, Value = _settings.CreateData() });
            }
        }

        private static GameSettingsProgressDefinition ReadSettings(PlayerProgressSession session)
        {
            try
            {
                return session.Read(GameSettingsProgressDefinition.Definition);
            }
            catch (KeyNotFoundException)
            {
                // This section was introduced after the original game-save format.
                return new GameSettingsProgressDefinition();
            }
        }

        private void Restore(PlayerProgressSession session)
        {
            GameSettingsProgressDefinition saved = ReadSettings(session);
            Context = new object();
            IsApplying = true;
            try
            {
                if (saved.HasValue)
                {
                    _settings.Apply(saved.Value);
                }
                else
                {
                    // Missing data in an old snapshot uses defaults, never another account's preferences.
                    _settings.ApplyDefaults();
                }
                _isLoaded = true;
                _captureError = null;
            }
            finally
            {
                IsApplying = false;
            }
        }
    }
}
