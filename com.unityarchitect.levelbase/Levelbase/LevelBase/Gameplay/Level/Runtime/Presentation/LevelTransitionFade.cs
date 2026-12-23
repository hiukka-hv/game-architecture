using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// A full-screen cover that fades in while a level is replaced and fades out once the new one shows, so a retry
    /// does not cut. Its look (colour, sorting, art) is its prefab, assigned in <see cref="GameplayConfig"/>; the
    /// gameplay route creates it once per visit. It runs on unscaled time, so it also plays from a paused game, and
    /// blocks taps while it is visible. Main thread only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelTransitionFade : MonoBehaviour
    {
        [SerializeField] private CanvasGroup cover;
        [Tooltip("Seconds the cover takes to fade in before the level is replaced.")]
        [SerializeField, Min(0f)] private float fadeIn = 0.2f;
        [Tooltip("Seconds the cover takes to fade out once the new level shows.")]
        [SerializeField, Min(0f)] private float fadeOut = 0.3f;

        public CanvasGroup Cover => cover;

        private void Awake() => Show(0f);

        /// <summary>Fades the cover in; the screen is covered when it completes.</summary>
        public UniTask CoverAsync(CancellationToken token = default) => FadeAsync(1f, fadeIn, token);

        /// <summary>Fades the cover out; taps reach the game again when it completes.</summary>
        public UniTask RevealAsync(CancellationToken token = default) => FadeAsync(0f, fadeOut, token);

        private async UniTask FadeAsync(float to, float duration, CancellationToken token)
        {
            if (cover == null)
            {
                return;
            }

            float from = cover.alpha;
            cover.blocksRaycasts = true;
            for (float elapsed = 0f; elapsed < duration;)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                if (this == null)
                {
                    return;
                }

                elapsed += Time.unscaledDeltaTime;
                cover.alpha = Mathf.Lerp(from, to, elapsed / duration);
            }

            Show(to);
        }

        private void Show(float alpha)
        {
            if (cover == null)
            {
                return;
            }

            cover.alpha = alpha;
            cover.blocksRaycasts = alpha > 0f;
        }
    }
}
