using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>Draws the buttons declared with <see cref="ButtonAttribute"/>. Custom editors can call it too.</summary>
    public static class InspectorButtons
    {
        private static readonly Dictionary<Type, MethodInfo[]> Cache = new Dictionary<Type, MethodInfo[]>();

        public static void Draw(UnityEngine.Object[] targets)
        {
            if (targets == null || targets.Length == 0 || targets[0] == null)
            {
                return;
            }

            MethodInfo[] methods = Find(targets[0].GetType());
            if (methods.Length > 0)
            {
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            }

            foreach (MethodInfo method in methods)
            {
                ButtonAttribute button = method.GetCustomAttribute<ButtonAttribute>();
                using (new EditorGUI.DisabledScope(button.PlayModeOnly && !EditorApplication.isPlaying))
                {
                    string label = button.Label ?? ObjectNames.NicifyVariableName(method.Name);
                    if (GUILayout.Button(label, GUILayout.Height(EditorUiMetrics.PrimaryActionHeight)))
                    {
                        Invoke(method, targets);
                    }
                }
            }
        }

        internal static MethodInfo[] Find(Type type)
        {
            if (Cache.TryGetValue(type, out MethodInfo[] methods))
            {
                return methods;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static |
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            List<MethodInfo> found = new List<MethodInfo>();
            for (Type current = type; current != null; current = current.BaseType)
            {
                found.InsertRange(0, current.GetMethods(flags).Where(method =>
                    method.IsDefined(typeof(ButtonAttribute), false) && method.GetParameters().Length == 0));
            }

            methods = found.ToArray();
            Cache[type] = methods;
            return methods;
        }

        private static void Invoke(MethodInfo method, UnityEngine.Object[] targets)
        {
            foreach (UnityEngine.Object target in targets)
            {
                try
                {
                    method.Invoke(method.IsStatic ? null : target, null);
                }
                catch (TargetInvocationException exception)
                {
                    Debug.LogException(exception.InnerException ?? exception, target);
                }

                if (!EditorApplication.isPlaying)
                {
                    EditorUtility.SetDirty(target);
                }
            }
        }
    }

    // Fallback editors apply only to types without a custom editor of their own.
    [CanEditMultipleObjects]
    [CustomEditor(typeof(MonoBehaviour), true, isFallback = true)]
    internal sealed class ButtonBehaviourEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            InspectorButtons.Draw(targets);
        }
    }

    [CanEditMultipleObjects]
    [CustomEditor(typeof(ScriptableObject), true, isFallback = true)]
    internal sealed class ButtonAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            InspectorButtons.Draw(targets);
        }
    }
}
