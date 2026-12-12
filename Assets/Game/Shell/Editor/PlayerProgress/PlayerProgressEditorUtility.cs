using System;
using System.Collections.Generic;
using System.IO;
using Game.Persistent;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    internal sealed class PlayerProgressEditorUtility : IDisposable
    {
        private bool _isQueued;
        private bool _isDisposed;
        private PlayerProgressCloudConfig _cloud;

        internal PlayerProgressEditorUtility()
        {
            EditorApplication.projectChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            Undo.postprocessModifications += OnModifications;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Refresh();
        }

        internal event Action Changed;
        internal PlayerCloudConfig[] Configs { get; private set; } = Array.Empty<PlayerCloudConfig>();
        internal Type[] CloudTypes { get; private set; } = Array.Empty<Type>();
        internal string ValidationError { get; private set; }
        internal string Summary { get; private set; } = "Local only. Select a cloud to enable cloud progress.";
        internal static bool CanEdit => CanAuthor(
            EditorApplication.isPlayingOrWillChangePlaymode,
            EditorApplication.isCompiling,
            EditorApplication.isUpdating);

        internal static bool CanAuthor(bool isPlaying, bool isCompiling, bool isUpdating)
        {
            return !isPlaying && !isCompiling && !isUpdating;
        }

        internal void SelectCloud(PlayerProgressCloudConfig cloud)
        {
            if (_cloud == cloud)
            {
                return;
            }
            _cloud = cloud;
            ValidateSelection();
            Changed?.Invoke();
        }

        internal void Invalidate()
        {
            if (_isQueued || _isDisposed)
            {
                return;
            }
            _isQueued = true;
            EditorApplication.delayCall += Refresh;
        }

        internal void Refresh()
        {
            EditorApplication.delayCall -= Refresh;
            _isQueued = false;
            if (_isDisposed)
            {
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Invalidate();
                return;
            }
            string[] guids = AssetDatabase.FindAssets("t:PlayerCloudConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            List<PlayerCloudConfig> configs = new List<PlayerCloudConfig>();
            foreach (string guid in guids)
            {
                PlayerCloudConfig config = AssetDatabase.LoadAssetAtPath<PlayerCloudConfig>(
                    AssetDatabase.GUIDToAssetPath(guid));
                if (config != null)
                {
                    configs.Add(config);
                }
            }
            Configs = configs.ToArray();
            List<Type> types = new List<Type>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<PlayerProgressCloudConfig>())
            {
                if (!type.IsAbstract && !type.ContainsGenericParameters && type.IsPublic)
                {
                    types.Add(type);
                }
            }
            types.Sort((left, right) => string.Compare(left.FullName, right.FullName, StringComparison.Ordinal));
            CloudTypes = types.ToArray();
            ValidateSelection();
            Changed?.Invoke();
        }

        internal static ScriptableObject CreateAsset(Type type, string path)
        {
            if (!CanEdit)
            {
                throw new InvalidOperationException("Stop Play Mode and wait for compilation/import before editing.");
            }
            if (type == null || type.IsAbstract || type.ContainsGenericParameters ||
                (type != typeof(PlayerCloudConfig) && !typeof(PlayerProgressCloudConfig).IsAssignableFrom(type)))
            {
                throw new ArgumentException("Choose a concrete player cloud configuration type.", nameof(type));
            }
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                path.Contains("..") || !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) ||
                !AssetDatabase.IsValidFolder(Path.GetDirectoryName(path)))
            {
                throw new ArgumentException("Choose an existing folder inside Assets and an .asset filename.",
                    nameof(path));
            }
            if (File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                throw new IOException("An asset already exists at this path. Choose another filename.");
            }
            ScriptableObject asset = ScriptableObject.CreateInstance(type);
            try
            {
                AssetDatabase.CreateAsset(asset, path);
                Undo.RegisterCreatedObjectUndo(asset, "Create player cloud configuration");
                AssetDatabase.SaveAssetIfDirty(asset);
                return asset;
            }
            catch
            {
                if (!AssetDatabase.Contains(asset))
                {
                    UnityEngine.Object.DestroyImmediate(asset);
                }
                throw;
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            EditorApplication.projectChanged -= Invalidate;
            Undo.undoRedoPerformed -= Invalidate;
            Undo.postprocessModifications -= OnModifications;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.delayCall -= Refresh;
            Changed = null;
        }

        private void ValidateSelection()
        {
            ValidationError = null;
            Summary = "Local only. Select a cloud to enable cloud progress.";
            if (_cloud == null)
            {
                return;
            }
            try
            {
                _cloud.Validate();
                Summary = _cloud.CloudId + (_cloud.AutoSave.IsEnabled
                    ? " • Cloud auto-save enabled"
                    : " • Manual cloud save");
            }
            catch (Exception error)
            {
                ValidationError = error.Message;
                Summary = "Cloud setup needs attention. Fix the configuration below.";
            }
        }

        private UndoPropertyModification[] OnModifications(UndoPropertyModification[] modifications)
        {
            Invalidate();
            return modifications;
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            Invalidate();
        }
    }
}
