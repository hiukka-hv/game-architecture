using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.Inspector;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Tutorial;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    /// <summary>
    /// A tutorial authored in the Inspector: its id, what starts it and its steps. Conditions are picked from every
    /// <see cref="ITutorialCondition"/> class, so a new kind shows up without changing this asset. Read-only at run
    /// time.
    /// </summary>
    [CreateAssetMenu(menuName = "Unity Architect/Tutorial/Tutorial", fileName = "Tutorial")]
    public sealed class TutorialDefinitionAsset : ScriptableObject
    {
        [Tooltip("Saved once the tutorial is done; changing it shows the tutorial again to players who finished it.")]
        [SerializeField] private string id;
        [SerializeReference, SubclassSelector] private ITutorialCondition start = new SignalCondition();
        [Tooltip("Popups this tutorial is about, left open when a step shows; any other open popup is closed first.")]
        [SerializeField, PopupRoute] private List<string> keptPopups = new List<string>();
        [SerializeField] private List<TutorialStepData> steps = new List<TutorialStepData>();

        public string Id => id;

        public TutorialDefinition CreateDefinition()
        {
            var created = new TutorialStep[steps.Count];
            for (int i = 0; i < created.Length; i++)
            {
                created[i] = steps[i].CreateStep(i);
            }

            return new TutorialDefinition(id, start, created, keptPopups.ToArray());
        }
    }

    /// <summary>One step as authored; see <see cref="TutorialStep"/>.</summary>
    [Serializable]
    public sealed class TutorialStepData
    {
        [Tooltip("Localization key of the bubble text.")]
        public string textKey;
        [Tooltip("What the step is about, resolved by a target resolver or a TutorialTarget component; empty for none.")]
        public string targetId;
        [Tooltip("The overlay style to use, by name; empty for the overlay's first style.")]
        public string style;
        public TutorialInputPolicy input = TutorialInputPolicy.BlockAll;
        public bool pausesGame;
        [Min(0f)] public float delaySeconds;
        [SerializeReference, SubclassSelector] public ITutorialCondition completion = new TapAnywhereCondition();

        public TutorialStep CreateStep(int index) =>
            new TutorialStep(index.ToString(System.Globalization.CultureInfo.InvariantCulture), textKey, targetId,
                style, input, pausesGame, delaySeconds, completion);
    }
}
