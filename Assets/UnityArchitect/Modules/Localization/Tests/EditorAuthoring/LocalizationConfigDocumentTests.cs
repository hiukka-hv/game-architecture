using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor.Tests
{
    /// <summary>
    /// Contract of the config document round trip used by the Manager window: everything the config stores,
    /// including each locale's display name, survives read and apply, and reordering keeps names with their locale.
    /// </summary>
    public sealed class LocalizationConfigDocumentTests
    {
        [Test]
        public void ApplyThenRead_KeepsDisplayNamesAndEntries()
        {
            LocalizationConfig config = ScriptableObject.CreateInstance<LocalizationConfig>();

            try
            {
                LocalizationEditorDocument document = new LocalizationEditorDocument();
                document.Locales.Add(Locale("en", "English (UK)", "Hello"));
                document.Locales.Add(Locale("vi", string.Empty, "Xin chao"));
                LocalizationConfigEditorUtility.ApplyDocument(config, document, "Test apply");

                document.Locales.Reverse();
                document.DefaultLocale = "en";
                LocalizationConfigEditorUtility.ApplyDocument(config, document, "Test reorder");

                LocalizationEditorDocument read = LocalizationConfigEditorUtility.ReadDocument(config);

                Assert.That(read.Locales[0].Locale, Is.EqualTo("vi"));
                Assert.That(read.Locales[0].DisplayName, Is.Empty);
                Assert.That(read.Locales[1].DisplayName, Is.EqualTo("English (UK)"));
                Assert.That(read.Locales[1].FindEntry("greeting").Value, Is.EqualTo("Hello"));
                Assert.That(read.ContentEquals(document), Is.True);
                Assert.That(config.CreateTables()[1].DisplayName, Is.EqualTo("English (UK)"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        private static LocalizationEditorLocale Locale(string name, string displayName, string greeting)
        {
            LocalizationEditorLocale locale = new LocalizationEditorLocale { Locale = name, DisplayName = displayName };
            locale.Entries.Add(new LocalizationEditorEntry { Key = "greeting", Value = greeting });
            return locale;
        }
    }
}
