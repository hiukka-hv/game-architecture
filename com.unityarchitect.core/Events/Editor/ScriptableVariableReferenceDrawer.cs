using System.Reflection;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    [CustomPropertyDrawer(typeof(ScriptableVariableBase), true)]
    internal sealed class ScriptableVariableReferenceDrawer :
        ScriptableAssetReferenceDrawer
    {
    }
}
