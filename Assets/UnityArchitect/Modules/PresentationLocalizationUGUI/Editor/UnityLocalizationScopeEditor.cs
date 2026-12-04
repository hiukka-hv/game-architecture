using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    [CustomEditor(typeof(UnityLocalizationScope))]
    internal sealed class UnityLocalizationScopeEditor : UnityEditor.Editor
    {
        private OwnedTextSnapshot _snapshot;
        private bool _isEnabled;
        private bool _refreshPending;

        private void OnEnable()
        {
            _isEnabled = true;
            EditorApplication.hierarchyChanged += QueueRefresh;
            EditorApplication.projectChanged += QueueRefresh;
            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
            ObjectChangeEvents.changesPublished += HandleObjectChanges;
            Undo.undoRedoPerformed += QueueRefresh;
            QueueRefresh();
        }

        private void OnDisable()
        {
            _isEnabled = false;
            EditorApplication.hierarchyChanged -= QueueRefresh;
            EditorApplication.projectChanged -= QueueRefresh;
            EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
            ObjectChangeEvents.changesPublished -= HandleObjectChanges;
            Undo.undoRedoPerformed -= QueueRefresh;
            EditorApplication.delayCall -= RefreshSnapshot;
            _refreshPending = false;
            _snapshot = null;
        }

        private void HandlePlayModeChanged(PlayModeStateChange state)
        {
            QueueRefresh();
        }

        private void HandleObjectChanges(ref ObjectChangeEventStream stream)
        {
            for (int index = 0; index < stream.length; index++)
            {
                ObjectChangeKind kind = stream.GetEventType(index);
                if (kind == ObjectChangeKind.ChangeGameObjectStructure ||
                    kind == ObjectChangeKind.ChangeGameObjectStructureHierarchy ||
                    kind == ObjectChangeKind.UpdatePrefabInstances ||
                    kind == ObjectChangeKind.ChangeGameObjectParent ||
                    kind == ObjectChangeKind.CreateGameObjectHierarchy ||
                    kind == ObjectChangeKind.DestroyGameObjectHierarchy ||
                    kind == ObjectChangeKind.ChangeScene)
                {
                    QueueRefresh();
                    return;
                }
            }
        }

        private void QueueRefresh()
        {
            if (!_isEnabled || _refreshPending)
            {
                return;
            }
            _refreshPending = true;
            EditorApplication.delayCall += RefreshSnapshot;
            Repaint();
        }

        private void RefreshSnapshot()
        {
            EditorApplication.delayCall -= RefreshSnapshot;
            if (!_isEnabled || !_refreshPending || target == null)
            {
                return;
            }
            _refreshPending = false;
            UnityLocalizationScope scope =
                (UnityLocalizationScope)target;
            UnityLocalizedText[] discovered =
                scope.GetComponentsInChildren<UnityLocalizedText>(true);
            int ownedCount = 0;
            for (int index = 0; index < discovered.Length; index++)
            {
                UnityLocalizedText binding = discovered[index];
                if (binding != null &&
                    ReferenceEquals(
                        binding.GetComponentInParent<
                            UnityLocalizationScope>(true),
                        scope))
                {
                    ownedCount++;
                }
            }

            _snapshot = new OwnedTextSnapshot(ownedCount);
            Repaint();
        }

        public override void OnInspectorGUI()
        {
            UnityLocalizationScope scope = (UnityLocalizationScope)target;
            EditorGUILayout.LabelField("Owned Localized Texts",
                _refreshPending || _snapshot == null ? "Updating…" : _snapshot.Count);
            if (GUILayout.Button("Refresh Count"))
            {
                QueueRefresh();
                RefreshSnapshot();
            }
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField(
                    "Runtime State",
                    scope.IsInitialized ? "Initialized" : "Waiting");
            }

            EditorUiPage.Hint(
                "Place this participant below the owning UnityUIScope. " +
                "The UI scope discovers and drives it automatically. It " +
                "resolves ILocalizationService and updates the nearest " +
                "localized texts, including inactive children. Nested UI " +
                "and localization scopes retain independent ownership.");
        }

        private sealed class OwnedTextSnapshot
        {
            public string Count { get; }

            public OwnedTextSnapshot(int count)
            {
                Count = count.ToString();
            }
        }
    }
}
