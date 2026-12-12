using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Splash
{
    public sealed partial class SplashView
    {
        public UniTask PlayEnterAsync(CancellationToken cancellationToken = default)
            => PlayEnterAsync(cancellationToken, CancellationToken.None);

        internal async UniTask PlayEnterAsync(CancellationToken cancellationToken, CancellationToken lifetimeToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifetimeToken.ThrowIfCancellationRequested();
            CancellationToken destroyToken = this.GetCancellationTokenOnDestroy();
            using (CancellationTokenSource operationSource = CancellationTokenSource.CreateLinkedTokenSource(
                   cancellationToken, lifetimeToken, destroyToken))
            {
                CancellationToken operationToken = operationSource.Token;
                operationToken.ThrowIfCancellationRequested();

                var delays = ValidateEnterConfiguration();
                operationToken.ThrowIfCancellationRequested();
                try
                {
                    gameObject.SetActive(true);
                    operationToken.ThrowIfCancellationRequested();
                    ApplyEnterInitialState();

                    await SplashAnimationExecution.RunAsync(
                        token => AnimateCanvasAsync(0f, 1f, backgroundEnterDuration, token),
                        token => AnimateGraphicAsync(iconImage, iconTransform, iconStartScale, 1f, 0f, 1f,
                            iconEnterDuration, delays.Icon, token),
                        token => AnimateGraphicAsync(nameText, nameTransform, nameStartScale, 1f, 0f, 1f,
                            nameEnterDuration, delays.Name, token),
                        operationToken);

                    operationToken.ThrowIfCancellationRequested();
                    ApplyEnteredState();
                }
                catch
                {
                    RestoreVisibleState(destroyToken, lifetimeToken);
                    throw;
                }
            }
        }

        public UniTask PlayExitAsync(CancellationToken cancellationToken = default)
            => PlayExitAsync(cancellationToken, CancellationToken.None);

        internal async UniTask PlayExitAsync(CancellationToken cancellationToken, CancellationToken lifetimeToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifetimeToken.ThrowIfCancellationRequested();
            CancellationToken destroyToken = this.GetCancellationTokenOnDestroy();
            using (CancellationTokenSource operationSource = CancellationTokenSource.CreateLinkedTokenSource(
                   cancellationToken, lifetimeToken, destroyToken))
            {
                CancellationToken operationToken = operationSource.Token;
                operationToken.ThrowIfCancellationRequested();
                if (!gameObject.activeSelf)
                {
                    return;
                }

                var delays = ValidateExitConfiguration();
                operationToken.ThrowIfCancellationRequested();
                try
                {
                    await SplashAnimationExecution.RunAsync(
                        token => AnimateCanvasAsync(canvasGroup.alpha, 0f, backgroundExitDuration, token),
                        token => AnimateGraphicAsync(iconImage, iconTransform, iconTransform.localScale.x, iconExitScale,
                            GetGraphicAlpha(iconImage), 0f, iconExitDuration, delays.Icon, token),
                        token => AnimateGraphicAsync(nameText, nameTransform, nameTransform.localScale.x, nameExitScale,
                            GetGraphicAlpha(nameText), 0f, nameExitDuration, delays.Name, token),
                        operationToken);

                    operationToken.ThrowIfCancellationRequested();
                    Hide();
                }
                catch
                {
                    RestoreVisibleState(destroyToken, lifetimeToken);
                    throw;
                }
            }
        }

        private void RestoreVisibleState(CancellationToken destroyToken, CancellationToken lifetimeToken)
        {
            if (this == null || destroyToken.IsCancellationRequested || lifetimeToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                gameObject.SetActive(true);
                if (this == null || destroyToken.IsCancellationRequested || lifetimeToken.IsCancellationRequested)
                {
                    return;
                }

                ApplyEnteredState();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void ApplyEnterInitialState()
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            SetGraphicAlpha(iconImage, 0f);

            SetGraphicAlpha(nameText, 0f);

            iconTransform.localScale = Vector3.one * iconStartScale;

            nameTransform.localScale = Vector3.one * nameStartScale;
        }

        private void ApplyEnteredState()
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            SetGraphicAlpha(iconImage, 1f);

            SetGraphicAlpha(nameText, 1f);

            iconTransform.localScale = Vector3.one;

            nameTransform.localScale = Vector3.one;
        }

        private async UniTask AnimateCanvasAsync(float from, float to, float duration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (duration <= 0f)
            {
                canvasGroup.alpha = to;

                return;
            }

            float elapsed = 0f;

            canvasGroup.alpha = from;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);

                float easedProgress = SmoothStep(progress);

                canvasGroup.alpha = Mathf.Lerp(from, to, easedProgress);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            canvasGroup.alpha = to;
        }

        private static async UniTask AnimateGraphicAsync(
            Graphic graphic,
            RectTransform target,
            float scaleFrom,
            float scaleTo,
            float alphaFrom,
            float alphaTo,
            float duration,
            TimeSpan delay,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SetGraphicAlpha(graphic, alphaFrom);

            target.localScale = Vector3.one * scaleFrom;

            if (delay > TimeSpan.Zero)
            {
                await UniTask.Delay(delay, DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (duration <= 0f)
            {
                SetGraphicAlpha(graphic, alphaTo);

                target.localScale = Vector3.one * scaleTo;

                return;
            }

            float elapsed = 0f;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);

                float alphaProgress = SmoothStep(progress);

                float scaleProgress =
                    alphaTo > alphaFrom
                        ? EaseOutBack(progress)
                        : SmoothStep(progress);

                SetGraphicAlpha(graphic, Mathf.Lerp(alphaFrom, alphaTo, alphaProgress));

                target.localScale = Vector3.one * Mathf.LerpUnclamped(scaleFrom, scaleTo, scaleProgress);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            SetGraphicAlpha(graphic, alphaTo);

            target.localScale = Vector3.one * scaleTo;
        }

        private static void SetGraphicAlpha(Graphic graphic, float alpha)
        {
            graphic.canvasRenderer.SetAlpha(Mathf.Clamp01(alpha));
        }

        private static float GetGraphicAlpha(Graphic graphic)
        {
            return graphic.canvasRenderer.GetAlpha();
        }

        private static float SmoothStep(float value)
        {
            return value * value * (3f - 2f * value);
        }

        private static float EaseOutBack(float value)
        {
            const float strength = 1.70158f;
            const float shiftedStrength = strength + 1f;

            float shiftedValue = value - 1f;

            return 1f + shiftedStrength * shiftedValue * shiftedValue * shiftedValue + strength * shiftedValue * shiftedValue;
        }
    }
}
