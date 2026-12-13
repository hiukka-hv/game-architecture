using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Presentation;

namespace Game.Gameplay
{
    /// <summary>Shows the level Play opens next, such as the "Level 10" text on a Menu's Play button.</summary>
    [DisallowMultipleComponent]
    public sealed class NextLevelLabelView : MonoBehaviour, INextLevelLabelView
    {
        [SerializeField, LocalizationKey]
        private string labelKey = "ui.gameplay.level.summary";

        [Tooltip("The label that shows the text; it must implement IUiTextContent.")]
        [SerializeField]
        private MonoBehaviour text;

        public string LabelKey => labelKey;

        public void ShowText(string value)
        {
            ResolveText().SetLiteralText(value);
        }

        public void ValidateConfiguration()
        {
            if (string.IsNullOrEmpty(labelKey))
            {
                throw new InvalidOperationException($"Next level label '{name}' needs a label key.");
            }

            _ = ResolveText();
        }

        private IUiTextContent ResolveText() => text as IUiTextContent ??
            throw new InvalidOperationException($"Next level label '{name}' needs a text that implements " +
                                                $"{nameof(IUiTextContent)}.");
    }
}
