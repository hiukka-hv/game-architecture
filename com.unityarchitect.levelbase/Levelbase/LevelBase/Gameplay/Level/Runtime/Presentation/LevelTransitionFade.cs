using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Gameplay
{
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

        public UniTask CoverAsync(CancellationToken token = default) => FadeAsync(1f, fadeIn, token);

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
