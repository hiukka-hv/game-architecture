using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Scripting.APIUpdating;
using UnityArchitect.Platforms.Unity.Audio;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Presentation;

namespace Game.Persistent
{
    [MovedFrom(
        true,
        sourceNamespace: "Game.Persistent",
        sourceAssembly: "UnityArchitect.Game",
        sourceClassName: "UiFeedbackConfig")]
    [CreateAssetMenu(
        fileName = "UiSensoryFeedbackProfile",
        menuName = "Game/Presentation/UI Sensory Feedback Profile")]
    public sealed class UiSensoryFeedbackProfile : ScriptableObject
    {
        [SerializeField]
        private List<Binding> bindings = new List<Binding>();

        public int BindingCount => bindings?.Count ?? 0;

        public bool TryResolve(
            UiSensoryFeedbackCue cue,
            out string audioAddress,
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
                        audioAddress = binding.AudioAddress;
                        playHaptics = binding.PlayHaptics;
                        hapticPattern = binding.HapticPattern;
                        return true;
                    }
                }
            }

            audioAddress = string.Empty;
            playHaptics = false;
            hapticPattern = default;
            return false;
        }

        /// <summary>Distinct non-empty audio addresses used by the bindings.</summary>
        public IReadOnlyList<string> GetAudioAddresses()
        {
            List<string> addresses = new List<string>();
            if (bindings == null)
            {
                return addresses;
            }

            for (int index = 0; index < bindings.Count; index++)
            {
                string address = bindings[index]?.AudioAddress;
                if (!string.IsNullOrWhiteSpace(address) && !addresses.Contains(address))
                {
                    addresses.Add(address);
                }
            }

            return addresses;
        }

        public void Validate()
        {
            if (bindings == null)
            {
                throw new InvalidOperationException(
                    "UI sensory feedback bindings collection is missing.");
            }

            HashSet<UiSensoryFeedbackCue> seen =
                new HashSet<UiSensoryFeedbackCue>();
            for (int index = 0; index < bindings.Count; index++)
            {
                Binding binding = bindings[index];
                if (binding == null)
                {
                    throw new InvalidOperationException(
                        $"UI sensory feedback binding at index {index} is " +
                        "missing.");
                }

                binding.Validate(index);
                if (!seen.Add(binding.Cue))
                {
                    throw new InvalidOperationException(
                        $"UI sensory feedback cue '{binding.Cue}' is " +
                        "configured more than once.");
                }
            }
        }

        [Serializable]
        private sealed class Binding
        {
            [SerializeField]
            private UiSensoryFeedbackCue cue =
                UiSensoryFeedbackCue.Confirm;

            [SerializeField]
            [FormerlySerializedAs("audioKey")]
            [AudioAddress]
            private string audioAddress = string.Empty;

            [SerializeField]
            private bool playHaptics;

            [SerializeField]
            private HapticPattern hapticPattern = HapticPattern.Selection;

            public UiSensoryFeedbackCue Cue => cue;
            public string AudioAddress => audioAddress;
            public bool PlayHaptics => playHaptics;
            public HapticPattern HapticPattern => hapticPattern;

            public void Validate(int index)
            {
                if (!Enum.IsDefined(typeof(UiSensoryFeedbackCue), cue) ||
                    cue == UiSensoryFeedbackCue.None)
                {
                    throw new InvalidOperationException(
                        $"UI sensory feedback binding at index {index} must " +
                        "use a defined cue other than None.");
                }

                if (string.IsNullOrWhiteSpace(audioAddress) && !playHaptics)
                {
                    throw new InvalidOperationException(
                        $"UI sensory feedback cue '{cue}' must configure " +
                        "audio, haptics, or both.");
                }

                if (!string.IsNullOrWhiteSpace(audioAddress))
                {
                    string normalized = audioAddress.Trim();
                    if (!string.Equals(
                            normalized,
                            audioAddress,
                            StringComparison.Ordinal) ||
                        normalized.IndexOf('\\') >= 0 ||
                        !string.Equals(
                            normalized,
                            normalized.ToLowerInvariant(),
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"UI sensory feedback audio address " +
                            $"'{audioAddress}' must be trimmed, lowercase, " +
                            "and use forward slashes.");
                    }
                }

                if (playHaptics &&
                    !Enum.IsDefined(typeof(HapticPattern), hapticPattern))
                {
                    throw new InvalidOperationException(
                        $"UI sensory feedback cue '{cue}' uses an undefined " +
                        "haptic pattern.");
                }
            }
        }
    }
}
