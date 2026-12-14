using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal enum LocalizationCsvImportPolicy
    {
        MergeMissing,
        MergeAndOverwrite
    }

    internal enum LocalizationCsvChangeKind
    {
        Add,
        Update
    }

    internal sealed class LocalizationCsvChange
    {
        public LocalizationCsvChangeKind Kind;
        public string Key;
        public string Locale;
        public string PreviousValue;
        public string Value;
        public bool Included = true;
    }

    internal sealed class LocalizationCsvPreview
    {
        public LocalizationEditorDocument BaseDocument;
        public readonly List<LocalizationCsvChange> Changes =
            new List<LocalizationCsvChange>();
        public readonly List<string> Issues = new List<string>();

        public int IncludedCount
        {
            get
            {
                int count = 0;
                for (int index = 0; index < Changes.Count; index++)
                {
                    if (Changes[index].Included)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public int ExcludedCount => Changes.Count - IncludedCount;

        public int GetCount(LocalizationCsvChangeKind kind)
        {
            int count = 0;
            for (int index = 0; index < Changes.Count; index++)
            {
                LocalizationCsvChange change = Changes[index];
                if (change.Included && change.Kind == kind)
                {
                    count++;
                }
            }
            return count;
        }

        public int GetAddedLocaleCount()
        {
            HashSet<string> locales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < Changes.Count; index++)
            {
                LocalizationCsvChange change = Changes[index];
                if (change.Included &&
                    BaseDocument.FindLocale(change.Locale) == null)
                {
                    locales.Add(change.Locale);
                }
            }
            return locales.Count;
        }

        public int GetAddedKeyCount()
        {
            HashSet<string> existing = new HashSet<string>(BaseDocument.GetAllKeys(), StringComparer.Ordinal);
            HashSet<string> added = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < Changes.Count; index++)
            {
                LocalizationCsvChange change = Changes[index];
                if (change.Included && !existing.Contains(change.Key))
                {
                    added.Add(change.Key);
                }
            }
            return added.Count;
        }

        public void ResetExclusions()
        {
            for (int index = 0; index < Changes.Count; index++)
            {
                Changes[index].Included = true;
            }
        }

        public bool TryBuildSelectedDocument(
            LocalizationEditorDocument currentDocument,
            out LocalizationEditorDocument document,
            out List<string> selectionIssues)
        {
            if (currentDocument == null)
            {
                throw new ArgumentNullException(nameof(currentDocument));
            }

            document = currentDocument.Clone();
            selectionIssues = new List<string>(Issues);

            for (int index = 0; index < Changes.Count; index++)
            {
                LocalizationCsvChange change = Changes[index];
                if (!change.Included)
                {
                    continue;
                }

                LocalizationEditorLocale locale =
                    document.FindLocale(change.Locale);
                if (locale == null)
                {
                    locale = new LocalizationEditorLocale
                    {
                        Locale = change.Locale
                    };
                    document.Locales.Add(locale);
                }

                LocalizationEditorEntry entry = locale.FindEntry(change.Key);
                if (entry == null)
                {
                    locale.Entries.Add(
                        new LocalizationEditorEntry
                        {
                            Key = change.Key,
                            Value = change.Value
                        });
                }
                else
                {
                    entry.Value = change.Value;
                }
            }

            if (selectionIssues.Count == 0)
            {
                try
                {
                    LocalizationConfigEditorUtility.ValidateDocument(document);
                }
                catch (Exception exception)
                {
                    selectionIssues.Add(exception.Message);
                }
            }

            return selectionIssues.Count == 0;
        }
    }

    internal static class LocalizationCsvUtility
    {
        private const string Header = "key,locale,value";

        public static void Export(string path, LocalizationEditorDocument document)
        {
            LocalizationConfigEditorUtility.ValidateDocument(document);
            List<string> keys = document.GetAllKeys();
            StringBuilder builder = new StringBuilder();
            builder.AppendLine(Header);

            for (int keyIndex = 0; keyIndex < keys.Count; keyIndex++)
            {
                string key = keys[keyIndex];
                for (int localeIndex = 0;
                     localeIndex < document.Locales.Count;
                     localeIndex++)
                {
                    LocalizationEditorLocale locale =
                        document.Locales[localeIndex];
                    LocalizationEditorEntry entry = locale.FindEntry(key);
                    if (entry == null)
                    {
                        continue;
                    }

                    AppendField(builder, key);
                    builder.Append(',');
                    AppendField(builder, locale.Locale);
                    builder.Append(',');
                    AppendField(builder, entry.Value ?? string.Empty);
                    builder.AppendLine();
                }
            }

            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(true));
        }

        public static LocalizationCsvPreview CreateImportPreview(
            string path,
            LocalizationEditorDocument current,
            LocalizationCsvImportPolicy policy)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Localization CSV file was not found.", path);
            }

            List<string[]> rows = Parse(File.ReadAllText(path));
            var preview = new LocalizationCsvPreview { BaseDocument = current.Clone() };

            if (!HasValidHeader(rows))
            {
                preview.Issues.Add($"CSV header must be exactly '{Header}'.");
                return preview;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int rowIndex = 1; rowIndex < rows.Count; rowIndex++)
            {
                AddRowChange(preview, rows[rowIndex], rowIndex + 1, current, policy, seen);
            }

            preview.Changes.Sort(CompareChanges);
            return preview;
        }

        private static bool HasValidHeader(List<string[]> rows)
        {
            return rows.Count > 0 &&
                rows[0].Length == 3 &&
                string.Equals(rows[0][0], "key", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(rows[0][1], "locale", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(rows[0][2], "value", StringComparison.OrdinalIgnoreCase);
        }

        private static void AddRowChange(
            LocalizationCsvPreview preview,
            string[] row,
            int line,
            LocalizationEditorDocument current,
            LocalizationCsvImportPolicy policy,
            HashSet<string> seen)
        {
            if (row.Length != 3)
            {
                preview.Issues.Add($"CSV line {line} must contain three columns.");
                return;
            }

            string key = row[0]?.Trim();
            string localeName = row[1]?.Trim();
            string value = row[2] ?? string.Empty;

            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(localeName))
            {
                preview.Issues.Add($"CSV line {line} has an empty key or locale.");
                return;
            }

            if (!seen.Add(localeName.ToUpperInvariant() + "\n" + key))
            {
                preview.Issues.Add($"CSV line {line} duplicates '{localeName}:{key}'.");
                return;
            }

            LocalizationEditorEntry entry = current.FindLocale(localeName)?.FindEntry(key);

            if (entry == null)
            {
                preview.Changes.Add(CreateChange(LocalizationCsvChangeKind.Add, key, localeName, string.Empty, value));
                return;
            }

            bool valueDiffers = !string.Equals(entry.Value, value, StringComparison.Ordinal);
            bool canReplace = policy == LocalizationCsvImportPolicy.MergeAndOverwrite ||
                string.IsNullOrEmpty(entry.Value);

            if (valueDiffers && canReplace)
            {
                preview.Changes.Add(
                    CreateChange(LocalizationCsvChangeKind.Update, key, localeName, entry.Value ?? string.Empty, value));
            }
        }

        private static LocalizationCsvChange CreateChange(
            LocalizationCsvChangeKind kind,
            string key,
            string locale,
            string previousValue,
            string value)
        {
            return new LocalizationCsvChange
            {
                Kind = kind,
                Key = key,
                Locale = locale,
                PreviousValue = previousValue,
                Value = value
            };
        }

        private static int CompareChanges(LocalizationCsvChange left, LocalizationCsvChange right)
        {
            int kind = right.Kind.CompareTo(left.Kind);
            if (kind != 0)
            {
                return kind;
            }
            int key = string.Compare(left.Key, right.Key, StringComparison.Ordinal);
            return key != 0
                ? key
                : string.Compare(left.Locale, right.Locale, StringComparison.OrdinalIgnoreCase);
        }

        private static void AppendField(StringBuilder builder, string value)
        {
            value = value ?? string.Empty;
            bool quoted = value.IndexOfAny(
                new[] { ',', '"', '\r', '\n' }) >= 0;
            if (!quoted)
            {
                builder.Append(value);
                return;
            }

            builder.Append('"');
            builder.Append(value.Replace("\"", "\"\""));
            builder.Append('"');
        }

        private static List<string[]> Parse(string csv)
        {
            List<string[]> rows = new List<string[]>();
            List<string> fields = new List<string>();
            StringBuilder field = new StringBuilder();
            bool quoted = false;

            for (int index = 0; index < csv.Length; index++)
            {
                char character = csv[index];
                if (quoted)
                {
                    if (character == '"')
                    {
                        if (index + 1 < csv.Length && csv[index + 1] == '"')
                        {
                            field.Append('"');
                            index++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else
                    {
                        field.Append(character);
                    }
                    continue;
                }

                if (character == '"' && field.Length == 0)
                {
                    quoted = true;
                }
                else if (character == ',')
                {
                    fields.Add(field.ToString());
                    field.Length = 0;
                }
                else if (character == '\r' || character == '\n')
                {
                    if (character == '\r' &&
                        index + 1 < csv.Length &&
                        csv[index + 1] == '\n')
                    {
                        index++;
                    }

                    fields.Add(field.ToString());
                    field.Length = 0;
                    if (fields.Count > 1 || fields[0].Length > 0)
                    {
                        rows.Add(fields.ToArray());
                    }
                    fields.Clear();
                }
                else
                {
                    field.Append(character);
                }
            }

            if (quoted)
            {
                throw new InvalidDataException("CSV contains an unterminated quoted field.");
            }

            if (field.Length > 0 || fields.Count > 0)
            {
                fields.Add(field.ToString());
                rows.Add(fields.ToArray());
            }
            return rows;
        }
    }
}
