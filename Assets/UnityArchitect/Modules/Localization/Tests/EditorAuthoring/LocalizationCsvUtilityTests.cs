using System.IO;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Localization.Editor.Tests
{
    /// <summary>
    /// Contract of CSV export and import preview: round trip, merge policies, added keys and locales, rejected rows,
    /// and applying only the changes the user left included.
    /// </summary>
    public sealed class LocalizationCsvUtilityTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "localization-csv-" + System.Guid.NewGuid().ToString("N") + ".csv");
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }

        [Test]
        public void ExportThenImport_WithSameDocument_ProducesNoChanges()
        {
            LocalizationEditorDocument document = CreateDocument();
            document.Locales[0].Entries[0].Value = "Hello, \"world\"\nsecond line";

            LocalizationCsvUtility.Export(_path, document);
            LocalizationCsvPreview preview = LocalizationCsvUtility.CreateImportPreview(
                _path, document, LocalizationCsvImportPolicy.MergeAndOverwrite);

            Assert.That(preview.Issues, Is.Empty);
            Assert.That(preview.Changes, Is.Empty);
        }

        [Test]
        public void Import_MergeMissing_FillsEmptyValuesAndKeepsExistingOnes()
        {
            LocalizationEditorDocument document = CreateDocument();
            document.FindLocale("vi").FindEntry("greeting").Value = string.Empty;
            File.WriteAllText(_path, "key,locale,value\ngreeting,vi,Xin chao\ntitle,vi,Tieu de moi\n");

            LocalizationCsvPreview preview = LocalizationCsvUtility.CreateImportPreview(
                _path, document, LocalizationCsvImportPolicy.MergeMissing);

            Assert.That(preview.Issues, Is.Empty);
            Assert.That(preview.Changes, Has.Count.EqualTo(1));
            Assert.That(preview.Changes[0].Key, Is.EqualTo("greeting"));
            Assert.That(preview.Changes[0].Kind, Is.EqualTo(LocalizationCsvChangeKind.Update));
        }

        [Test]
        public void Import_MergeAndOverwrite_UpdatesExistingValues()
        {
            LocalizationEditorDocument document = CreateDocument();
            File.WriteAllText(_path, "key,locale,value\ntitle,vi,Tieu de moi\n");

            LocalizationCsvPreview preview = LocalizationCsvUtility.CreateImportPreview(
                _path, document, LocalizationCsvImportPolicy.MergeAndOverwrite);

            Assert.That(preview.GetCount(LocalizationCsvChangeKind.Update), Is.EqualTo(1));
            Assert.That(preview.Changes[0].PreviousValue, Is.EqualTo("Tieu de"));
        }

        [Test]
        public void Import_WhenRowAddsKeyAndLocale_CountsThemAsAdded()
        {
            LocalizationEditorDocument document = CreateDocument();
            File.WriteAllText(_path, "key,locale,value\nextra,en,Extra\nextra,fr,Supplement\n");

            LocalizationCsvPreview preview = LocalizationCsvUtility.CreateImportPreview(
                _path, document, LocalizationCsvImportPolicy.MergeMissing);

            Assert.That(preview.GetCount(LocalizationCsvChangeKind.Add), Is.EqualTo(2));
            Assert.That(preview.GetAddedKeyCount(), Is.EqualTo(1));
            Assert.That(preview.GetAddedLocaleCount(), Is.EqualTo(1));
        }

        [Test]
        public void Import_WhenHeaderOrRowsAreInvalid_ReportsIssuesInsteadOfChanges()
        {
            LocalizationEditorDocument document = CreateDocument();

            File.WriteAllText(_path, "wrong,header\nx,y\n");
            LocalizationCsvPreview badHeader = LocalizationCsvUtility.CreateImportPreview(
                _path, document, LocalizationCsvImportPolicy.MergeMissing);
            Assert.That(badHeader.Issues, Is.Not.Empty);
            Assert.That(badHeader.Changes, Is.Empty);

            File.WriteAllText(_path, "key,locale,value\na,en,1\na,EN,2\n,en,3\nonly,two\n");
            LocalizationCsvPreview badRows = LocalizationCsvUtility.CreateImportPreview(
                _path, document, LocalizationCsvImportPolicy.MergeMissing);
            Assert.That(badRows.Issues, Has.Count.EqualTo(3));
            Assert.That(badRows.Changes, Has.Count.EqualTo(1));
        }

        [Test]
        public void TryBuildSelectedDocument_SkipsExcludedChangesAndLeavesCurrentUntouched()
        {
            LocalizationEditorDocument document = CreateDocument();
            File.WriteAllText(_path, "key,locale,value\ntitle,vi,Moi\ngreeting,vi,Chao\n");
            LocalizationCsvPreview preview = LocalizationCsvUtility.CreateImportPreview(
                _path, document, LocalizationCsvImportPolicy.MergeAndOverwrite);
            preview.Changes.Find(change => change.Key == "greeting").Included = false;

            bool built = preview.TryBuildSelectedDocument(document, out LocalizationEditorDocument result, out var issues);

            Assert.That(built, Is.True, string.Join("; ", issues));
            Assert.That(result.FindLocale("vi").FindEntry("title").Value, Is.EqualTo("Moi"));
            Assert.That(result.FindLocale("vi").FindEntry("greeting").Value, Is.EqualTo("Xin chao"));
            Assert.That(document.FindLocale("vi").FindEntry("title").Value, Is.EqualTo("Tieu de"));
        }

        private static LocalizationEditorDocument CreateDocument()
        {
            LocalizationEditorDocument document = new LocalizationEditorDocument();
            document.Locales.Add(Locale("en", "Hello", "Title"));
            document.Locales.Add(Locale("vi", "Xin chao", "Tieu de"));
            return document;
        }

        private static LocalizationEditorLocale Locale(string name, string greeting, string title)
        {
            LocalizationEditorLocale locale = new LocalizationEditorLocale { Locale = name };
            locale.Entries.Add(new LocalizationEditorEntry { Key = "greeting", Value = greeting });
            locale.Entries.Add(new LocalizationEditorEntry { Key = "title", Value = title });
            return locale;
        }
    }
}
