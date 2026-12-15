using Game.Bootstrap;
using UnityEditor;
using UnityArchitect.Platforms.Unity.Scene.Editor;

namespace Game.Editor
{
    /// <summary>
    /// Gives the Editor's scene list (Scene Catalog window, Scenes menu, Play through Bootstrap) the scenes the game's
    /// feature sets add, read with the same <see cref="GameFeatureContent.Load"/> the running game uses.
    /// </summary>
    [InitializeOnLoad]
    internal static class FeatureSetSceneSource
    {
        static FeatureSetSceneSource()
        {
            SceneCatalogEditorUtility.ProjectSceneSource = () => GameFeatureContent.Load().Scenes;
        }
    }
}
