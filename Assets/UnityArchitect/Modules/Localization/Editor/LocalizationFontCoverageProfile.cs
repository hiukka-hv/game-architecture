using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    /// <summary>
    /// Fonts to check when verifying that every localized character can be drawn.
    /// </summary>
    [CreateAssetMenu(
        fileName = "LocalizationFontCoverageProfile",
        menuName = "Unity Architect/Localization/Font Coverage Profile")]
    public sealed class LocalizationFontCoverageProfile : ScriptableObject
    {
        [SerializeField]
        private LocalizationConfig localizationConfig;

        [SerializeField]
        private TMP_FontAsset primaryFont;

        [SerializeField]
        private List<TMP_FontAsset> fallbackFonts =
            new List<TMP_FontAsset>();

        [SerializeField]
        private Font dynamicSourceFont;

        [SerializeField, TextArea(2, 5)]
        private string extraRuntimeCharacters = string.Empty;

        [SerializeField]
        private bool validateOnBuild;

        public LocalizationConfig LocalizationConfig => localizationConfig;
        public TMP_FontAsset PrimaryFont => primaryFont;
        public IReadOnlyList<TMP_FontAsset> FallbackFonts => fallbackFonts;
        public Font DynamicSourceFont => dynamicSourceFont;
        public string ExtraRuntimeCharacters => extraRuntimeCharacters;
        public bool ValidateOnBuild => validateOnBuild;
    }
}
