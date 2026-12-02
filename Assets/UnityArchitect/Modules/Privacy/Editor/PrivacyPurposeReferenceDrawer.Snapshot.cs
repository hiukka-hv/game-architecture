using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    public sealed partial class PrivacyPurposeReferenceDrawer : PropertyDrawer
    {
        private static bool TryGetSnapshot(PrivacyConsentCatalog catalog, out OptionSnapshot snapshot)
        {
            if (catalog == null)
            {
                snapshot = null;
                return false;
            }

            int instanceId = catalog.GetInstanceID();
            if (Snapshots.TryGetValue(instanceId, out snapshot))
            {
                return true;
            }

            ScheduleBuild(catalog, instanceId, _generation);
            return false;
        }

        internal static bool IsCachedPurposeAmbiguous(PrivacyConsentCatalog catalog, string purposeId)
        {
            return TryGetSnapshot(catalog, out OptionSnapshot snapshot) &&
                   snapshot.AmbiguousIds.Contains(purposeId ?? string.Empty);
        }

        private static void ScheduleBuild(PrivacyConsentCatalog catalog, int instanceId, int generation)
        {
            if (PendingGenerations.TryGetValue(
                    instanceId,
                    out int pendingGeneration) &&
                pendingGeneration == generation)
            {
                return;
            }

            PendingGenerations[instanceId] = generation;
            PendingCatalogs[instanceId] = catalog;

            if (!_buildsScheduled)
            {
                _buildsScheduled = true;
                EditorApplication.delayCall += RunPendingBuilds;
            }
        }

        // Builds outside OnGUI so a large catalog never stalls a layout pass; also the test seam, because
        // delayCall does not run while an Edit Mode UnityTest is executing.
        internal static void RunPendingBuilds()
        {
            _buildsScheduled = false;
            PendingBuffer.Clear();
            PendingBuffer.AddRange(PendingGenerations.Keys);
            bool built = false;

            for (int index = 0; index < PendingBuffer.Count; index++)
            {
                int instanceId = PendingBuffer[index];
                int generation = PendingGenerations[instanceId];
                PendingCatalogs.TryGetValue(instanceId, out PrivacyConsentCatalog catalog);
                PendingGenerations.Remove(instanceId);
                PendingCatalogs.Remove(instanceId);
                if (catalog == null || generation != _generation)
                {
                    continue;
                }

                Snapshots[instanceId] = BuildSnapshot(catalog);
                built = true;
            }

            if (built)
            {
                InternalEditorUtility.RepaintAllViews();
            }
        }

        private static OptionSnapshot BuildSnapshot(PrivacyConsentCatalog catalog)
        {
            IReadOnlyList<PrivacyConsentEntry> purposes = catalog.Purposes;
            SnapshotBuildCount++;
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int index = 0; index < purposes.Count; index++)
            {
                string id = purposes[index]?.Id ?? string.Empty;
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                counts.TryGetValue(id, out int count);
                counts[id] = count + 1;
            }

            var rows = new OptionRow[purposes.Count];
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var ambiguousIds = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < purposes.Count; index++)
            {
                string id = purposes[index]?.Id ?? string.Empty;
                bool invalid = string.IsNullOrWhiteSpace(id);
                bool ambiguous = !invalid && counts[id] > 1;
                if (!invalid)
                {
                    ids.Add(id);
                }
                if (ambiguous)
                {
                    ambiguousIds.Add(id);
                }

                string tooltip = invalid
                    ? "This catalog entry has no stable purpose ID."
                    : ambiguous
                        ? $"Purpose ID '{id}' occurs more than once."
                        : id;
                rows[index] = new OptionRow
                {
                    Id = id,
                    Primary = new GUIContent(invalid ? "Invalid purpose" : id, tooltip),
                    Secondary = new GUIContent(
                        ambiguous
                            ? "Duplicate ID"
                            : invalid
                                ? "Stable ID required"
                                : "Privacy purpose",
                        tooltip),
                    Badge = ambiguous || invalid
                        ? new GUIContent("Error", tooltip)
                        : null,
                    IsSelectable = !invalid && !ambiguous
                };
            }

            return new OptionSnapshot
            {
                Rows = rows,
                IdSet = ids,
                AmbiguousIds = ambiguousIds
            };
        }

        private void UpdateCatalogLabel(GUIContent label)
        {
            string text = label?.text ?? string.Empty;
            string tooltip = label?.tooltip ?? string.Empty;
            if (string.Equals(text, _sourceLabelText, StringComparison.Ordinal) &&
                string.Equals(
                    tooltip,
                    _sourceLabelTooltip,
                    StringComparison.Ordinal))
            {
                return;
            }

            _sourceLabelText = text;
            _sourceLabelTooltip = tooltip;
            EditorUiProperty.UpdateContent(
                _catalogLabel,
                string.IsNullOrEmpty(text) ? "Catalog" : text + " Catalog",
                tooltip);
        }

        private static UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (modifications == null)
            {
                return modifications;
            }

            bool invalidated = false;
            for (int index = 0; index < modifications.Length; index++)
            {
                if (modifications[index].currentValue?.target is
                    PrivacyConsentCatalog catalog)
                {
                    if (!invalidated)
                    {
                        _generation++;
                        invalidated = true;
                    }
                    int instanceId = catalog.GetInstanceID();
                    Snapshots.Remove(instanceId);
                    PendingGenerations.Remove(instanceId);
                }
            }

            if (invalidated)
            {
                InternalEditorUtility.RepaintAllViews();
            }

            return modifications;
        }

        private static void InvalidateAll()
        {
            _generation++;
            Snapshots.Clear();
            PendingGenerations.Clear();
            PendingCatalogs.Clear();
            InternalEditorUtility.RepaintAllViews();
        }
    }
}
