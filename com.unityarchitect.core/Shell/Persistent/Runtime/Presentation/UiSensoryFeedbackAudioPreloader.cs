using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent
{
    /// <summary>Keeps UI feedback sounds resident for the Persistent scene's lifetime.</summary>
    /// <remarks>
    /// Preloads every address in the feedback profile while the startup loading
    /// screen is visible, so a button press plays immediately and never reloads
    /// its clip or bundle. A sound that fails to preload is logged and still
    /// plays through the normal load path; startup does not fail for it.
    /// </remarks>
    internal sealed class UiSensoryFeedbackAudioPreloader : ISceneServiceLifetime
    {
        private readonly UiSensoryFeedbackProfile _profile;
        private readonly IAudioSfxBank _bank;
        private readonly ILogService _log;
        private readonly List<string> _preloaded = new List<string>();

        public UiSensoryFeedbackAudioPreloader(
            UiSensoryFeedbackProfile profile,
            IAudioSfxBank bank,
            ILogService logging)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _bank = bank;
            _log = logging?.ForSource("UiSensoryFeedback")
                ?? throw new ArgumentNullException(nameof(logging));
        }

        public async UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (_bank == null)
            {
                return;
            }

            IReadOnlyList<string> addresses = _profile.GetAudioAddresses();
            for (int index = 0; index < addresses.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await _bank.PreloadSfxAsync(addresses[index], cancellationToken);
                    _preloaded.Add(addresses[index]);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _log.Warning(
                        $"UI sound '{addresses[index]}' could not be preloaded; it will load on demand.",
                        exception);
                }
            }
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            for (int index = 0; index < _preloaded.Count; index++)
            {
                _bank.ReleasePreloadedSfx(_preloaded[index]);
            }

            _preloaded.Clear();
            return UniTask.CompletedTask;
        }
    }
}
