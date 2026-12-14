using System;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    /// <summary>
    /// Creates or repairs a scene, its GameScene config, its Addressables entry and its catalog entry as one unit.
    /// <see cref="Rollback"/> undoes whatever <see cref="Run"/> managed to change before it failed.
    /// </summary>
    internal sealed class SceneAuthoringTransaction
    {
        private readonly SceneAuthoringRequest _request;
        private readonly AddressableAssetSettings _settings;
        private readonly AddressableAssetGroup _targetGroup;
        private readonly int _undoGroup;
        private string _scenePath;
        private string _sceneGuid;
        private string _createdScenePath;
        private string _createdConfigPath;
        private GameScene _config;
        private AddressableAssetEntry _previousEntry;
        private AddressableAssetGroup _previousGroup;
        private string _previousAddress;
        private bool _addressableMutationStarted;
        private bool _catalogEntryAdded;

        public SceneAuthoringTransaction(SceneAuthoringRequest request)
        {
            _request = request;
            _settings = AddressableAssetSettingsDefaultObject.Settings;
            _targetGroup = _settings.FindGroup(request.GroupName);
            _scenePath = SceneAuthoringService.ResolveScenePath(request);
            _config = request.ExistingConfig;

            Undo.IncrementCurrentGroup();
            _undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create Scene Setup");
        }

        public SceneAuthoringResult Run()
        {
            PrepareScene();
            ReadSceneGuid();
            RememberPreviousAddressableEntry();
            CreateConfigIfNeeded();
            RegisterAddressable();
            RegisterInCatalog();

            if (!SceneCatalogEditorUtility.TryResolveScene(
                    _config,
                    out SceneAsset sceneAsset,
                    out string _,
                    out string _,
                    out string resolutionError))
            {
                throw new InvalidOperationException(resolutionError);
            }

            Undo.CollapseUndoOperations(_undoGroup);
            return new SceneAuthoringResult(sceneAsset, _config);
        }

        public void Rollback()
        {
            if (_addressableMutationStarted)
            {
                SceneAuthoringService.RollbackAddressableEntry(
                    _settings,
                    _sceneGuid,
                    _previousEntry,
                    _previousGroup,
                    _previousAddress);
            }

            if (_catalogEntryAdded && _config != null)
            {
                SceneAuthoringService.RemoveFromCatalog(_request.Catalog, _config);
            }

            Undo.RevertAllDownToGroup(_undoGroup);

            if (!string.IsNullOrEmpty(_createdConfigPath))
            {
                AssetDatabase.DeleteAsset(_createdConfigPath);
            }

            if (!string.IsNullOrEmpty(_createdScenePath))
            {
                AssetDatabase.DeleteAsset(_createdScenePath);
            }
            else if (!_request.CreatesScene && !string.IsNullOrEmpty(_scenePath))
            {
                SaveOpenScene();
            }

            AssetDatabase.SaveAssets();
        }

        private void PrepareScene()
        {
            if (_request.CreatesScene)
            {
                UnityScene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                SceneAuthoringService.EnsureSceneStructure(scene, _request.Template, _request.SceneName);

                if (!EditorSceneManager.SaveScene(scene, _request.ScenePath))
                {
                    throw new InvalidOperationException($"Failed to save scene at '{_request.ScenePath}'.");
                }

                _createdScenePath = _request.ScenePath;
                _scenePath = _request.ScenePath;
                return;
            }

            UnityScene existing = EditorSceneManager.OpenScene(_scenePath, OpenSceneMode.Single);
            bool changed = SceneAuthoringService.EnsureSceneStructure(existing, _request.Template, _request.SceneName);

            if (changed && !EditorSceneManager.SaveScene(existing))
            {
                throw new InvalidOperationException($"Failed to save scene structure at '{_scenePath}'.");
            }
        }

        private void ReadSceneGuid()
        {
            AssetDatabase.ImportAsset(_scenePath, ImportAssetOptions.ForceSynchronousImport);
            _sceneGuid = AssetDatabase.AssetPathToGUID(_scenePath);

            if (string.IsNullOrEmpty(_sceneGuid))
            {
                throw new InvalidOperationException($"Unity did not create a GUID for scene '{_scenePath}'.");
            }
        }

        private void RememberPreviousAddressableEntry()
        {
            _previousEntry = _settings.FindAssetEntry(_sceneGuid);

            if (_previousEntry != null)
            {
                _previousGroup = _previousEntry.parentGroup;
                _previousAddress = _previousEntry.address;
            }
        }

        private void CreateConfigIfNeeded()
        {
            if (!_request.CreatesConfig)
            {
                return;
            }

            _config = ScriptableObject.CreateInstance<GameScene>();
            _config.name = _request.SceneName + "Scene";

            var configObject = new SerializedObject(_config);
            configObject.FindProperty("id").stringValue = _request.Id;
            configObject.FindProperty("address").stringValue = _request.Address;
            configObject.FindProperty("persistent").boolValue = _request.Persistent;
            configObject.ApplyModifiedPropertiesWithoutUndo();

            _createdConfigPath = _request.ConfigPath;
            AssetDatabase.CreateAsset(_config, _createdConfigPath);
        }

        private void RegisterAddressable()
        {
            _addressableMutationStarted = true;
            AddressableAssetEntry entry = _settings.CreateOrMoveEntry(_sceneGuid, _targetGroup, false, true);

            if (entry == null)
            {
                throw new InvalidOperationException($"Failed to register scene '{_scenePath}' as Addressable.");
            }

            entry.SetAddress(_request.Address, true);
        }

        private void RegisterInCatalog()
        {
            if (!SceneAuthoringService.Contains(_request.Catalog, _config))
            {
                SceneAuthoringService.AppendToCatalog(_request.Catalog, _config);
                _catalogEntryAdded = true;
            }

            EditorUtility.SetDirty(_settings);
            EditorUtility.SetDirty(_targetGroup);
            EditorUtility.SetDirty(_config);
            EditorUtility.SetDirty(_request.Catalog);
            AssetDatabase.SaveAssets();
            _request.Catalog.Validate();
        }

        private void SaveOpenScene()
        {
            UnityScene openScene = SceneManager.GetSceneByPath(_scenePath);

            if (openScene.IsValid() && openScene.isLoaded && openScene.isDirty)
            {
                EditorSceneManager.SaveScene(openScene);
            }
        }
    }
}
