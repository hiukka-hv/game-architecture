using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Splash
{
    public sealed partial class SplashView
    {
        private void ValidateReferences()
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException("Splash CanvasGroup is not assigned.");
            }

            if (iconImage == null)
            {
                throw new InvalidOperationException("Splash icon image is not assigned.");
            }

            if (nameText == null)
            {
                throw new InvalidOperationException("Splash name text is not assigned.");
            }

            if (iconTransform == null)
            {
                throw new InvalidOperationException("Splash icon transform is not assigned.");
            }

            if (nameTransform == null)
            {
                throw new InvalidOperationException("Splash name transform is not assigned.");
            }
        }

        private void ValidateConfiguration()
        {
            ValidateEnterConfiguration();
            ValidateExitConfiguration();
        }

        private (TimeSpan Icon, TimeSpan Name) ValidateEnterConfiguration()
        {
            ValidateNonNegative(backgroundEnterDuration, nameof(backgroundEnterDuration));
            ValidateNonNegative(iconEnterDuration, nameof(iconEnterDuration));
            ValidateNonNegative(nameEnterDuration, nameof(nameEnterDuration));
            ValidateNonNegative(iconStartScale, nameof(iconStartScale));
            ValidateNonNegative(nameStartScale, nameof(nameStartScale));
            return (ValidateDelay(iconEnterDelay, nameof(iconEnterDelay)), ValidateDelay(nameEnterDelay, nameof(nameEnterDelay)));
        }

        private (TimeSpan Icon, TimeSpan Name) ValidateExitConfiguration()
        {
            ValidateNonNegative(backgroundExitDuration, nameof(backgroundExitDuration));
            ValidateNonNegative(iconExitDuration, nameof(iconExitDuration));
            ValidateNonNegative(nameExitDuration, nameof(nameExitDuration));
            ValidateNonNegative(iconExitScale, nameof(iconExitScale));
            ValidateNonNegative(nameExitScale, nameof(nameExitScale));
            return (ValidateDelay(iconExitDelay, nameof(iconExitDelay)), ValidateDelay(nameExitDelay, nameof(nameExitDelay)));
        }

        private static TimeSpan ValidateDelay(float seconds, string fieldName)
        {
            ValidateNonNegative(seconds, fieldName);
            TimeSpan delay;
            try
            {
                delay = TimeSpan.FromSeconds(seconds);
            }
            catch (OverflowException exception)
            {
                throw new InvalidOperationException($"Splash field '{fieldName}' exceeds the supported TimeSpan range.", exception);
            }

            if (seconds > 0f && delay == TimeSpan.Zero)
            {
                throw new InvalidOperationException($"Splash field '{fieldName}' is too small to represent as a non-zero TimeSpan.");
            }

            return delay;
        }

        private static void ValidateNonNegative(float value, string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 0f)
            {
                throw new InvalidOperationException($"Splash field '{fieldName}' must be a finite, non-negative value.");
            }
        }
    }
}
