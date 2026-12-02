using System;
using System.Collections.Generic;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Quality.Editor
{
    public sealed partial class QualityConfigEditor : UnityEditor.Editor
    {
        private sealed class ChoiceSnapshot
        {
            public readonly string StoredValue;
            public readonly string[] Values;
            public readonly string[] Labels;
            public readonly int SelectedIndex;
            public readonly int PlaceholderCount;
            public bool HasUniqueSelection => PlaceholderCount == 0;

            public ChoiceSnapshot(string storedValue, string[] source)
            {
                StoredValue = storedValue;
                Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (string value in source)
                {
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        continue;
                    }

                    string key = value.Trim();
                    counts.TryGetValue(key, out int count);
                    counts[key] = count + 1;
                }

                List<string> values = new List<string>();
                int selected = -1;
                foreach (string value in source)
                {
                    if (string.IsNullOrWhiteSpace(value) || counts[value.Trim()] != 1)
                    {
                        continue;
                    }

                    if (string.Equals(value.Trim(), storedValue?.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        selected = values.Count;
                    }

                    values.Add(value);
                }

                Values = values.ToArray();
                PlaceholderCount = selected < 0 ? 1 : 0;
                SelectedIndex = selected < 0 ? 0 : selected;
                Labels = new string[Values.Length + PlaceholderCount];
                if (PlaceholderCount != 0)
                {
                    Labels[0] = string.IsNullOrWhiteSpace(storedValue) ? "None" :
                        counts.TryGetValue(storedValue.Trim(), out int count) && count > 1
                            ? "Ambiguous: " + storedValue : "Missing: " + storedValue;
                }

                Array.Copy(Values, 0, Labels, PlaceholderCount, Values.Length);
            }
        }
    }
}
