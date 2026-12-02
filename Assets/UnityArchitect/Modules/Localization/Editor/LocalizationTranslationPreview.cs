using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationTranslationPreview
    {
        public readonly List<LocalizationTranslationChange> Changes =
            new List<LocalizationTranslationChange>();
        public readonly List<string> Issues = new List<string>();
        public int SourceCharacters;
    }
}
