using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Audio;
using UnityArchitect.Systems.Audio;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Popup transition driven by the game's shared <see cref="PopupTransitionConfig"/>, with the fields this popup
    /// overrides. Fade fades the whole popup; Pop fades the canvas group (the backdrop with it) and scales only the
    /// panel. The shared config arrives when the popup loads; without one the default fade plays. A popup may name a
    /// sound for opening and one for closing, played as each transition starts; empty plays nothing, as does a game
    /// without an audio service. Runs on unscaled time so it plays while the game is paused. Main thread only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnityUIPopupNavigationTransition :
        UnityUINavigationTransition
    {
        [SerializeField, Tooltip("The panel that scales in Pop. Empty scales the target's CanvasGroup object.")]
        private RectTransform panel;

        [SerializeField, Tooltip("Tick a field to set it for this popup; the others follow the shared config.")]
        private PopupTransitionOverrides overrides = new PopupTransitionOverrides();

        [SerializeField, AudioAddress, Tooltip("Played as the popup opens, such as a win jingle. Empty plays nothing.")]
        private string openSound;

        [SerializeField, AudioAddress, Tooltip("Played as the popup closes. Empty plays nothing.")]
        private string closeSound;

        private PopupTransitionSettings _shared = PopupTransitionSettings.Default;
        private IAudioService _audio;

        /// <summary>The values this popup plays: the shared ones with its overrides put in.</summary>
        public PopupTransitionSettings Settings => (overrides ?? new PopupTransitionOverrides()).Apply(_shared);

        public override void Configure(IServiceProvider services)
        {
            var config = services?.GetService(typeof(PopupTransitionConfig)) as PopupTransitionConfig;
            _shared = config != null ? config.Settings : PopupTransitionSettings.Default;
            _audio = services?.GetService(typeof(IAudioService)) as IAudioService;
            Validate();
        }

        public override async UniTask EnterAsync(CanvasGroup canvasGroup, CancellationToken cancellationToken = default)
        {
            Require(canvasGroup);
            PlaySound(openSound);
            PopupTransitionSettings settings = Settings;
            Transform scaled = settings.Style == PopupTransitionStyle.Pop ? Scaled(canvasGroup) : null;
            canvasGroup.alpha = 0f;
            float fade = settings.Style == PopupTransitionStyle.Pop ? settings.FadeDuration : settings.EnterDuration;
            float duration = Mathf.Max(settings.EnterDuration, fade);
            try
            {
                await PlayAsync(duration, elapsed =>
                {
                    canvasGroup.alpha = Mathf.SmoothStep(0f, 1f, Progress(elapsed, fade));
                    if (scaled != null)
                    {
                        scaled.localScale = Vector3.one * settings.EnterScaleAt(Progress(elapsed, settings.EnterDuration));
                    }
                }, cancellationToken);
            }
            finally
            {
                if (scaled != null && !cancellationToken.IsCancellationRequested)
                {
                    scaled.localScale = Vector3.one;
                }
            }
        }

        public override async UniTask ExitAsync(CanvasGroup canvasGroup, CancellationToken cancellationToken = default)
        {
            Require(canvasGroup);
            PlaySound(closeSound);
            PopupTransitionSettings settings = Settings;
            Transform scaled = settings.Style == PopupTransitionStyle.Pop ? Scaled(canvasGroup) : null;
            float startAlpha = canvasGroup.alpha;
            try
            {
                await PlayAsync(settings.ExitDuration, elapsed =>
                {
                    float progress = Progress(elapsed, settings.ExitDuration);
                    canvasGroup.alpha = startAlpha * (1f - progress * progress);
                    if (scaled != null)
                    {
                        scaled.localScale = Vector3.one * settings.ExitScaleAt(progress);
                    }
                }, cancellationToken);
            }
            finally
            {
                // The panel waits hidden at its normal size, so the next Enter or a direct show starts clean.
                if (scaled != null)
                {
                    scaled.localScale = Vector3.one;
                }
            }
        }

        public override void Validate() => Settings.Validate($"Popup transition '{name}'");

        // Fire and forget: the transition does not wait for the sound, and a sound that fails is logged, not thrown.
        private void PlaySound(string address)
        {
            if (_audio != null && !string.IsNullOrWhiteSpace(address))
            {
                Observe(_audio.PlaySfxAsync(address), address);
            }
        }

        private async void Observe(Task task, string address)
        {
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                Debug.LogError($"Popup '{name}' could not play sound '{address}'.", this);
                Debug.LogException(exception, this);
            }
        }

        private Transform Scaled(CanvasGroup canvasGroup) => panel != null ? panel : canvasGroup.transform;

        private static float Progress(float elapsed, float duration) =>
            duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);

        private static async UniTask PlayAsync(float duration, Action<float> apply, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            float elapsed = 0f;
            apply(0f);
            while (elapsed < duration)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                elapsed += Time.unscaledDeltaTime;
                apply(elapsed);
            }

            apply(duration);
        }

        private static void Require(CanvasGroup canvasGroup)
        {
            if (canvasGroup == null)
            {
                throw new ArgumentNullException(nameof(canvasGroup));
            }
        }
    }
}
