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
    internal sealed class SceneAuthoringResult
    {
        public SceneAuthoringResult(SceneAsset scene, GameScene config)
        {
            Scene = scene;
            Config = config;
        }

        public SceneAsset Scene { get; }
        public GameScene Config { get; }
    }
}
