using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent
{
    [CreateAssetMenu(
        fileName = "UiFeedbackConfig",
        menuName = "Game/Presentation/UI Feedback")]
    public sealed class UiFeedbackConfig : ScriptableObject
    {
        [SerializeField]
        private List<Binding> bindings = new List<Binding>();

        public int BindingCount => bindings?.Count ?? 0;

        public bool TryResolve(
            UiFeedbackCue cue,
            out string audioKey,
            out bool playHaptics,
            out HapticPattern hapticPattern)
        {
            if (bindings != null)
            {
                for (int index = 0; index < bindings.Count; index++)
                {
                    Binding binding = bindings[index];
                    if (binding != null && binding.Cue == cue)
                    {
                        audioKey = binding.AudioKey;
                        playHaptics = binding.PlayHaptics;
                        hapticPattern = binding.HapticPattern;
                        return true;
                    }
                }
            }

            audioKey = string.Empty;
            playHaptics = false;
            hapticPattern = default;
            return false;
        }

        public void Validate()
        {
            if (bindings == null)
            {
                throw new InvalidOperationException(
                    "UI feedback bindings collection is missing.");
            }

            HashSet<UiFeedbackCue> seen = new HashSet<UiFeedbackCue>();
            for (int index = 0; index < bindings.Count; index++)
            {
                Binding binding = bindings[index];
                if (binding == null)
                {
                    throw new InvalidOperationException(
                        $"UI feedback binding at index {index} is missing.");
                }

                binding.Validate(index);
                if (!seen.Add(binding.Cue))
                {
                    throw new InvalidOperationException(
                        $"UI feedback cue '{binding.Cue}' is configured more " +
                        "than once.");
                }
            }
        }

        [Serializable]
        private sealed class Binding
        {
            [SerializeField]
            private UiFeedbackCue cue = UiFeedbackCue.Confirm;

            [SerializeField]
            private string audioKey = string.Empty;

            [SerializeField]
            private bool playHaptics;

            [SerializeField]
            private HapticPattern hapticPattern = HapticPattern.Selection;

            public UiFeedbackCue Cue => cue;
            public string AudioKey => audioKey;
            public bool PlayHaptics => playHaptics;
            public HapticPattern HapticPattern => hapticPattern;

            public void Validate(int index)
            {
                if (!Enum.IsDefined(typeof(UiFeedbackCue), cue) ||
                    cue == UiFeedbackCue.None)
                {
                    throw new InvalidOperationException(
                        $"UI feedback binding at index {index} must use a " +
                        "defined cue other than None.");
                }

                if (string.IsNullOrWhiteSpace(audioKey) && !playHaptics)
                {
                    throw new InvalidOperationException(
                        $"UI feedback cue '{cue}' must configure audio, " +
                        "haptics, or both.");
                }

                if (!string.IsNullOrWhiteSpace(audioKey))
                {
                    string normalized = audioKey.Trim();
                    if (!string.Equals(
                            normalized,
                            audioKey,
                            StringComparison.Ordinal) ||
                        normalized.IndexOf('\\') >= 0 ||
                        !string.Equals(
                            normalized,
                            normalized.ToLowerInvariant(),
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"UI feedback audio key '{audioKey}' must be " +
                            "trimmed, lowercase, and use forward slashes.");
                    }
                }

                if (playHaptics &&
                    !Enum.IsDefined(typeof(HapticPattern), hapticPattern))
                {
                    throw new InvalidOperationException(
                        $"UI feedback cue '{cue}' uses an undefined haptic " +
                        "pattern.");
                }
            }
        }
    }
}
