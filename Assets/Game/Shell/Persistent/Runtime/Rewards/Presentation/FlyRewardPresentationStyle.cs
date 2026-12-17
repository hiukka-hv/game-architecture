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
    /// The icon prefab, sounds and icon count come from the request, then the kind, then the Fly default. Icons are
    /// pooled per prefab and kept while their canvas lives. Main thread only.
    /// </summary>
    public sealed class FlyRewardPresentationStyle : IRewardPresentationStyle
    {
        public const string StyleId = "fly";

        private const int MaxPooledPerPrefab = 32;

        private readonly RewardsConfig _config;
        private readonly IAudioService _audio;
        private readonly Dictionary<Image, Stack<Image>> _pool = new Dictionary<Image, Stack<Image>>();

        public FlyRewardPresentationStyle(RewardsConfig config, IAudioService audio = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _audio = audio;
        }

        public string Id => StyleId;

        private FlyRewardPresentationSettings Settings => _config.Presentation.Fly;

        /// <summary>Icons for an amount: one per <c>amountPerIcon</c>, kept between the minimum and the maximum.</summary>
        public static int IconCount(long amount, FlyRewardPresentationSettings settings) =>
            IconCount(amount, settings.minIcons, settings.maxIcons, settings.amountPerIcon);

        /// <summary>Icons for an amount with these limits; see <see cref="IconCount(long, FlyRewardPresentationSettings)"/>.</summary>
        public static int IconCount(long amount, int minIcons, int maxIcons, long amountPerIcon)
        {
            int min = Math.Max(1, minIcons);
            int max = Math.Max(min, maxIcons);
            long byAmount = amount / Math.Max(1, amountPerIcon);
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

            RewardFlyLook look = _config.Presentation.FlyLookOf(context.Item.Kind, context.Fly);
            if (look.IconPrefab == null)
            {
                throw new InvalidOperationException(
                    "RewardsConfig > Presentation > Fly > Icon Prefab is not assigned; assign RewardFlyIcon or a copy.");
            }

            Transform layer = canvas.rootCanvas.transform;
            Vector3 start = context.Origin != null ? context.Origin.position : layer.position;
            long amount = context.Remaining;
            int count = IconCount(amount, Settings.minIcons, look.MaxIcons, look.AmountPerIcon);
            Vector3 restScale = destination.localScale;
            var icons = new List<Image>();
            PlaySound(look.StartSound);
            try
            {
                var flights = new UniTask[count];
                for (int index = 0; index < count; index++)
                {
                    Image icon = Rent(look.IconPrefab, context.Icon, layer, start);
                    icons.Add(icon);
                    long share = ShareOf(amount, count, index);
                    flights[index] = FlyAsync(icon.transform, start, destination, restScale, index, share, context,
                        look, layer.lossyScale.x, cancellationToken);
                }

                await UniTask.WhenAll(flights);
            }
            finally
            {
                foreach (Image icon in icons)
                {
                    Return(look.IconPrefab, icon);
                }

                if (destination != null)
                {
                    destination.localScale = restScale;
                }
            }
        }

        private async UniTask FlyAsync(Transform icon, Vector3 start, RectTransform destination, Vector3 restScale,
            int index, long share, RewardPresentationContext context, RewardFlyLook look, float canvasScale,
            CancellationToken token)
        {
            FlyRewardPresentationSettings settings = Settings;
            Vector3 burst = start + (Vector3)(Random.insideUnitCircle * settings.spread * canvasScale);
            await AnimateAsync(settings.burstSeconds, t => icon.position =
                Vector3.LerpUnclamped(start, burst, settings.burstCurve.Evaluate(t)), icon, token);
            await DelayAsync(settings.staggerSeconds * index, token);
            PlaySound(look.LaunchSound);
            await AnimateAsync(settings.flySeconds, t =>
            {
                if (destination != null)
                {
                    icon.position = Vector3.LerpUnclamped(burst, destination.position, settings.flyCurve.Evaluate(t));
                }
            }, icon, token);
            icon.gameObject.SetActive(false);
            context.Receive(share);
            PlaySound(look.LandSound);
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

        private Image Rent(Image prefab, Sprite sprite, Transform layer, Vector3 start)
        {
            Image image = null;
            if (_pool.TryGetValue(prefab, out Stack<Image> free))
            {
                while (image == null && free.Count > 0)
                {
                    image = free.Pop();
                }
            }

            if (image == null)
            {
                image = Object.Instantiate(prefab, layer, false);
            }
            else
            {
                image.transform.SetParent(layer, false);
            }

            image.transform.SetAsLastSibling();
            image.transform.position = start;
            image.sprite = sprite;
            image.gameObject.SetActive(true);
            return image;
        }

        // A pooled icon stays under its canvas: when the canvas goes, Unity destroys it and Rent skips it.
        private void Return(Image prefab, Image icon)
        {
            if (icon == null)
            {
                return;
            }

            if (!_pool.TryGetValue(prefab, out Stack<Image> free))
            {
                free = new Stack<Image>();
                _pool.Add(prefab, free);
            }

            if (free.Count >= MaxPooledPerPrefab)
            {
                Object.Destroy(icon.gameObject);
                return;
            }

            icon.gameObject.SetActive(false);
            free.Push(icon);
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
