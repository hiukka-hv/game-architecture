using System.Reflection;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    [CustomPropertyDrawer(typeof(ScriptableEventChannelBase), true)]
    internal sealed class ScriptableEventChannelReferenceDrawer :
        ScriptableAssetReferenceDrawer
    {
    }
}
