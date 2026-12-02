using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Platforms.Unity.Scene;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    internal sealed class SceneAuthoringRequest
    {
        public SceneCatalog Catalog { get; set; }
        public SceneAsset ExistingScene { get; set; }
        public GameScene ExistingConfig { get; set; }
        public string SceneName { get; set; }
        public string ScenePath { get; set; }
        public string ConfigPath { get; set; }
        public string Id { get; set; }
        public string Address { get; set; }
        public string GroupName { get; set; }
        public SceneAuthoringTemplate Template { get; set; }

        public bool CreatesScene => ExistingScene == null;
        public bool CreatesConfig => ExistingConfig == null;
        public bool Persistent =>
            Template == SceneAuthoringTemplate.SharedPersistent;
    }
}
