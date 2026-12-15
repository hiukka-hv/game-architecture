using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Audio;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Game.Rewards
{
    /// <summary>
    /// Icons of the reward burst out of the origin, then fly into the target one after another; each landing counts
    /// part of the amount up and gives the target a small punch. Runs on unscaled time, so a paused game still shows it.
    /// </summary>
    public sealed class FlyRewardPresentationStyle : IRewardPresentationStyle
    {
        public const string StyleId = "fly";

        private readonly RewardsConfig _config;
        private readonly IAudioService _audio;

        public FlyRewardPresentationStyle(RewardsConfig config, IAudioService audio = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _audio = audio;
        }

        public string Id => StyleId;

        private FlyRewardPresentationSettings Settings => _config.Presentation.Fly;

        /// <summary>Icons for an amount: one per <c>amountPerIcon</c>, kept between the minimum and the maximum.</summary>
        public static int IconCount(long amount, FlyRewardPresentationSettings settings)
        {
            int min = Math.Max(1, settings.minIcons);
            int max = Math.Max(min, settings.maxIcons);
            long byAmount = amount / Math.Max(1, settings.amountPerIcon);
            long count = Math.Min(Math.Max(byAmount, min), max);
            return (int)Math.Max(1, Math.Min(count, amount));
        }

        /// <summary>The part of <paramref name="amount"/> icon <paramref name="index"/> lands; the last takes the rest.</summary>
        public static long ShareOf(long amount, int count, int index)
        {
            long share = amount / count;
            return index == count - 1 ? amount - share * (count - 1) : share;
        }

        public async UniTask PlayAsync(RewardPresentationContext context, CancellationToken cancellationToken)
        {
            RectTransform destination = context.Destination;
            Canvas canvas = (context.Origin != null ? context.Origin : destination)?.GetComponentInParent<Canvas>();
            if (canvas == null || context.Icon == null)
            {
                return;
            }

            Transform layer = canvas.rootCanvas.transform;
            Vector3 start = context.Origin != null ? context.Origin.position : layer.position;
            long amount = context.Remaining;
            int count = IconCount(amount, Settings);
            Vector3 restScale = destination.localScale;
            var icons = new List<GameObject>();
            PlaySound(Settings.startSound);
            try
            {
                var flights = new UniTask[count];
                for (int index = 0; index < count; index++)
                {
                    GameObject icon = CreateIcon(context.Icon, layer, start);
                    icons.Add(icon);
                    long share = ShareOf(amount, count, index);
                    flights[index] = FlyAsync(icon.transform, start, destination, restScale, index, share, context,
                        layer.lossyScale.x, cancellationToken);
                }

                await UniTask.WhenAll(flights);
            }
            finally
            {
                foreach (GameObject icon in icons)
                {
                    if (icon != null)
                    {
                        Object.Destroy(icon);
                    }
                }

                if (destination != null)
                {
                    destination.localScale = restScale;
                }
            }
        }

        private async UniTask FlyAsync(Transform icon, Vector3 start, RectTransform destination, Vector3 restScale,
            int index, long share, RewardPresentationContext context, float canvasScale, CancellationToken token)
        {
            FlyRewardPresentationSettings settings = Settings;
            Vector3 burst = start + (Vector3)(Random.insideUnitCircle * settings.spread * canvasScale);
            await AnimateAsync(settings.burstSeconds, t => icon.position =
                Vector3.LerpUnclamped(start, burst, settings.burstCurve.Evaluate(t)), icon, token);
            await DelayAsync(settings.staggerSeconds * index, token);
            await AnimateAsync(settings.flySeconds, t =>
            {
                if (destination != null)
                {
                    icon.position = Vector3.LerpUnclamped(burst, destination.position, settings.flyCurve.Evaluate(t));
                }
            }, icon, token);
            icon.gameObject.SetActive(false);
            context.Receive(share);
            PlaySound(settings.landSound);
            await PunchAsync(destination, restScale, token);
        }

        private async UniTask PunchAsync(RectTransform destination, Vector3 restScale, CancellationToken token)
        {
            FlyRewardPresentationSettings settings = Settings;
            if (destination == null || settings.punchScale <= 1f)
            {
                return;
            }

            await AnimateAsync(settings.punchSeconds, t =>
            {
                if (destination != null)
                {
                    destination.localScale = restScale * Mathf.Lerp(settings.punchScale, 1f, t);
                }
            }, destination, token);
        }

        private static async UniTask AnimateAsync(float seconds, Action<float> step, Component owner,
            CancellationToken token)
        {
            float elapsed = 0f;
            while (elapsed < seconds && owner != null)
            {
                step(elapsed / seconds);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                elapsed += Time.unscaledDeltaTime;
            }

            if (owner != null)
            {
                step(1f);
            }
        }

        private static UniTask DelayAsync(float seconds, CancellationToken token) => seconds <= 0f
            ? UniTask.CompletedTask
            : UniTask.Delay(TimeSpan.FromSeconds(seconds), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, token);

        private GameObject CreateIcon(Sprite sprite, Transform layer, Vector3 start)
        {
            var icon = new GameObject("RewardIcon", typeof(RectTransform), typeof(Canvas), typeof(Image));
            var rect = (RectTransform)icon.transform;
            rect.SetParent(layer, false);
            rect.SetAsLastSibling();
            // Popups sort on their own canvases, so the icon needs its own order to show above them.
            var canvas = icon.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = Settings.sortingOrder;
            rect.sizeDelta = Settings.iconSize;
            rect.position = start;
            var image = icon.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return icon;
        }

        private void PlaySound(string key)
        {
            if (_audio != null && !string.IsNullOrEmpty(key))
            {
                _audio.PlaySfxAsync(key).AsUniTask().Forget(Debug.LogException);
            }
        }
    }
}
