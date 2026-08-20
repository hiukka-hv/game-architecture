using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    public sealed class RemoteConfigManagerWindow : EditorWindow
    {
        private readonly List<RemoteConfigConfig> _configs =
            new List<RemoteConfigConfig>();
        private readonly List<string> _configLabels =
            new List<string>();
        private readonly List<Type> _providerTypes =
            new List<Type>();
        private string[] _configOptions = { "None" };
        private string[] _providerLabels = Array.Empty<string>();

        private RemoteConfigConfig _selected;
        private SerializedObject _serializedConfig;
        private Vector2 _scroll;
        private string _filter = string.Empty;
        private string _validationMessage = string.Empty;
        private MessageType _validationType = MessageType.None;
        private bool _refreshScheduled;

        [MenuItem("Tools/Unity Architect/Remote Config Manager")]
        public static void Open()
        {
            GetWindow<RemoteConfigManagerWindow>("Remote Config");
        }

        public static void Open(RemoteConfigConfig config)
        {
            RemoteConfigManagerWindow window =
                GetWindow<RemoteConfigManagerWindow>("Remote Config");
            window.RefreshConfigs();
            window.Select(config);
            window.Show();
        }

        private void OnEnable()
        {
            minSize = new Vector2(560f, 360f);
            EditorApplication.projectChanged += ScheduleRefresh;
            RefreshConfigs();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= ScheduleRefresh;
            EditorApplication.delayCall -= RefreshAfterProjectChange;
            _refreshScheduled = false;
        }

        private void OnGUI()
        {
            DrawConfigToolbar();
            if (_selected == null || _serializedConfig == null)
            {
                EditorGUILayout.HelpBox(
                    "Create or select a Remote Config asset.",
                    MessageType.Info);
                return;
            }

            _serializedConfig.Update();
            bool locked = EditorApplication.isPlayingOrWillChangePlaymode ||
                          EditorApplication.isCompiling ||
                          EditorApplication.isUpdating;

            using (new EditorGUI.DisabledScope(locked))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.PropertyField(
                    _serializedConfig.FindProperty("cacheKey"));
                DrawProvider(
                    _serializedConfig.FindProperty("source"));

                EditorGUILayout.Space(6f);
                _filter = EditorGUILayout.TextField("Filter", _filter);
                DrawEntries(
                    _serializedConfig.FindProperty("entries"));
            }

            bool changed = _serializedConfig.ApplyModifiedProperties();
            if (changed)
            {
                ValidateSelected();
                RemoteConfigKeyCache.Invalidate();
            }

            if (!string.IsNullOrEmpty(_validationMessage))
            {
                EditorGUILayout.HelpBox(
                    _validationMessage,
                    _validationType);
            }
        }

        private void DrawConfigToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int currentIndex = _selected == null
                    ? 0
                    : _configs.IndexOf(_selected) + 1;
                int nextIndex = EditorGUILayout.Popup(
                    currentIndex,
                    _configOptions,
                    EditorStyles.toolbarPopup,
                    GUILayout.MinWidth(220f));
                if (nextIndex != currentIndex)
                {
                    Select(nextIndex == 0
                        ? null
                        : _configs[nextIndex - 1]);
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button(
                        "Refresh",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(58f)))
                {
                    RefreshConfigs();
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           EditorApplication.isCompiling ||
                           EditorApplication.isUpdating))
                {
                    if (GUILayout.Button(
                            "Create",
                            EditorStyles.toolbarButton,
                            GUILayout.Width(54f)))
                    {
                        CreateConfig();
                    }
                }
            }
        }

        private void DrawEntries(SerializedProperty entries)
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);
                SerializedProperty key =
                    entry.FindPropertyRelative("key");
                SerializedProperty description =
                    entry.FindPropertyRelative("description");

                if (!MatchesFilter(
                        key.stringValue,
                        description.stringValue))
                {
                    continue;
                }

                if (DrawEntry(entries, entry, index))
                {
                    break;
                }
            }
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button(
                    "Add Key",
                    GUILayout.Height(30f)))
            {
                AddEntry(entries);
            }
        }

        private void DrawProvider(SerializedProperty source)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(
                    source,
                    new GUIContent("Provider (Optional)"));

                if (source.objectReferenceValue != null)
                {
                    if (GUILayout.Button("Select", GUILayout.Width(58f)))
                    {
                        Selection.activeObject =
                            source.objectReferenceValue;
                        EditorGUIUtility.PingObject(
                            source.objectReferenceValue);
                    }

                    return;
                }

                if (_providerTypes.Count == 0)
                {
                    if (GUILayout.Button(
                            "Package Setup",
                            GUILayout.Width(96f)))
                    {
                        EditorApplication.ExecuteMenuItem(
                            "Tools/Unity Architect/Package Setup");
                    }

                    return;
                }

                if (GUILayout.Button("Create", GUILayout.Width(58f)))
                {
                    ShowCreateProviderMenu();
                }
            }
        }

        private void ShowCreateProviderMenu()
        {
            var menu = new GenericMenu();
            for (int index = 0; index < _providerTypes.Count; index++)
            {
                Type providerType = _providerTypes[index];
                string label = _providerLabels[index];
                menu.AddItem(
                    new GUIContent(label),
                    false,
                    () => CreateProvider(providerType));
            }

            menu.ShowAsContext();
        }

        private void CreateProvider(Type providerType)
        {
            if (providerType == null ||
                providerType.IsAbstract ||
                !typeof(RemoteConfigSourceAsset).IsAssignableFrom(
                    providerType))
            {
                throw new InvalidOperationException(
                    "Remote Config provider type is invalid.");
            }

            string configPath = AssetDatabase.GetAssetPath(_selected);
            string directory = string.IsNullOrEmpty(configPath)
                ? "Assets"
                : Path.GetDirectoryName(configPath)?.Replace('\\', '/');
            string defaultName = providerType.Name.Replace(
                "Asset",
                string.Empty);
            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {_providerLabels[_providerTypes.IndexOf(providerType)]}",
                defaultName,
                "asset",
                "Select where to save the Remote Config provider asset.",
                directory);

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var provider = CreateInstance(providerType) as
                RemoteConfigSourceAsset;
            if (provider == null)
            {
                throw new InvalidOperationException(
                    $"Type '{providerType.FullName}' could not create a " +
                    "Remote Config provider asset.");
            }

            provider.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(provider, path);
            Undo.RegisterCreatedObjectUndo(
                provider,
                "Create Remote Config Provider");
            Undo.RecordObject(
                _selected,
                "Assign Remote Config Provider");

            _serializedConfig.Update();
            _serializedConfig.FindProperty("source")
                .objectReferenceValue = provider;
            _serializedConfig.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            ValidateSelected();
            Selection.activeObject = provider;
            EditorGUIUtility.PingObject(provider);
        }

        private bool DrawEntry(
            SerializedProperty entries,
            SerializedProperty entry,
            int index)
        {
            SerializedProperty key = entry.FindPropertyRelative("key");
            SerializedProperty type = entry.FindPropertyRelative("type");
            SerializedProperty output =
                entry.FindPropertyRelative("outputVariable");

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    key.stringValue = EditorGUILayout.TextField(
                        key.stringValue,
                        GUILayout.MinWidth(170f));
                    EditorGUILayout.PropertyField(
                        type,
                        GUIContent.none,
                        GUILayout.Width(92f));

                    if (GUILayout.Button("Remove", GUILayout.Width(62f)))
                    {
                        entries.DeleteArrayElementAtIndex(index);
                        return true;
                    }
                }

                DrawTypedValue(entry, type.enumValueIndex);

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PropertyField(
                        output,
                        new GUIContent("Output Variable"));
                    if (output.objectReferenceValue == null &&
                        GUILayout.Button("Create", GUILayout.Width(58f)))
                    {
                        CreateOutputVariable(entry, output);
                    }
                }

                EditorGUILayout.PropertyField(
                    entry.FindPropertyRelative("description"));
            }

            return false;
        }

        private static void DrawTypedValue(
            SerializedProperty entry,
            int typeIndex)
        {
            RemoteConfigValueType type =
                (RemoteConfigValueType)typeIndex;
            string propertyName;
            switch (type)
            {
                case RemoteConfigValueType.String:
                    propertyName = "stringValue";
                    break;
                case RemoteConfigValueType.Boolean:
                    propertyName = "booleanValue";
                    break;
                case RemoteConfigValueType.Integer:
                    propertyName = "integerValue";
                    break;
                case RemoteConfigValueType.Number:
                    propertyName = "numberValue";
                    break;
                default:
                    EditorGUILayout.HelpBox(
                        $"Unsupported type '{type}'.",
                        MessageType.Error);
                    return;
            }

            EditorGUILayout.PropertyField(
                entry.FindPropertyRelative(propertyName),
                new GUIContent("Default Value"));
        }

        private static void AddEntry(SerializedProperty entries)
        {
            int index = entries.arraySize;
            entries.InsertArrayElementAtIndex(index);
            SerializedProperty entry = entries.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("key").stringValue = string.Empty;
            entry.FindPropertyRelative("type").enumValueIndex =
                (int)RemoteConfigValueType.String;
            entry.FindPropertyRelative("stringValue").stringValue =
                string.Empty;
            entry.FindPropertyRelative("booleanValue").boolValue = false;
            entry.FindPropertyRelative("integerValue").longValue = 0L;
            entry.FindPropertyRelative("numberValue").doubleValue = 0d;
            entry.FindPropertyRelative("description").stringValue =
                string.Empty;
            entry.FindPropertyRelative("outputVariable")
                .objectReferenceValue = null;
        }

        private void CreateOutputVariable(
            SerializedProperty entry,
            SerializedProperty output)
        {
            RemoteConfigValueType type = (RemoteConfigValueType)entry
                .FindPropertyRelative("type").enumValueIndex;
            Type variableType = GetVariableType(type);
            string key = entry.FindPropertyRelative("key").stringValue;
            string defaultName = string.IsNullOrWhiteSpace(key)
                ? variableType.Name
                : ObjectNames.NicifyVariableName(key.Trim()) +
                  "Variable";
            string configPath = AssetDatabase.GetAssetPath(_selected);
            string directory = string.IsNullOrEmpty(configPath)
                ? "Assets"
                : Path.GetDirectoryName(configPath)?.Replace('\\', '/');
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Remote Config Output Variable",
                defaultName,
                "asset",
                "Select where to save the Variable asset.",
                directory);

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ScriptableVariableBase variable =
                (ScriptableVariableBase)CreateInstance(variableType);
            variable.name = Path.GetFileNameWithoutExtension(path);
            ApplyInitialValue(variable, entry, type);
            AssetDatabase.CreateAsset(variable, path);
            Undo.RegisterCreatedObjectUndo(
                variable,
                "Create Remote Config Variable");
            output.objectReferenceValue = variable;
            EditorGUIUtility.PingObject(variable);
        }

        private static void ApplyInitialValue(
            ScriptableVariableBase variable,
            SerializedProperty entry,
            RemoteConfigValueType type)
        {
            var serialized = new SerializedObject(variable);
            SerializedProperty initial =
                serialized.FindProperty("initialValue");
            switch (type)
            {
                case RemoteConfigValueType.String:
                    initial.stringValue = entry
                        .FindPropertyRelative("stringValue").stringValue;
                    break;
                case RemoteConfigValueType.Boolean:
                    initial.boolValue = entry
                        .FindPropertyRelative("booleanValue").boolValue;
                    break;
                case RemoteConfigValueType.Integer:
                    long integer = entry
                        .FindPropertyRelative("integerValue").longValue;
                    initial.intValue = checked((int)integer);
                    break;
                case RemoteConfigValueType.Number:
                    double number = entry
                        .FindPropertyRelative("numberValue").doubleValue;
                    if (number < -float.MaxValue || number > float.MaxValue)
                    {
                        throw new InvalidOperationException(
                            "Remote Config number cannot fit in a " +
                            "FloatVariable.");
                    }
                    initial.floatValue = (float)number;
                    break;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Type GetVariableType(RemoteConfigValueType type)
        {
            switch (type)
            {
                case RemoteConfigValueType.String:
                    return typeof(StringVariable);
                case RemoteConfigValueType.Boolean:
                    return typeof(BoolVariable);
                case RemoteConfigValueType.Integer:
                    return typeof(IntVariable);
                case RemoteConfigValueType.Number:
                    return typeof(FloatVariable);
                default:
                    throw new InvalidOperationException(
                        $"Unsupported Remote Config type '{type}'.");
            }
        }

        private void CreateConfig()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Remote Config",
                "RemoteConfigConfig",
                "asset",
                "Select where to save the Remote Config asset.",
                "Assets");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var config = CreateInstance<RemoteConfigConfig>();
            config.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(config, path);
            Undo.RegisterCreatedObjectUndo(config, "Create Remote Config");
            AssetDatabase.SaveAssets();
            RemoteConfigKeyCache.Invalidate();
            RefreshConfigs();
            Select(config);
            EditorGUIUtility.PingObject(config);
        }

        private void RefreshConfigs()
        {
            RemoteConfigConfig previous = _selected;
            RefreshProviderTypes();
            _configs.Clear();
            _configLabels.Clear();

            string[] guids = AssetDatabase.FindAssets(
                "t:RemoteConfigConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                RemoteConfigConfig config =
                    AssetDatabase.LoadAssetAtPath<RemoteConfigConfig>(path);
                if (config == null)
                {
                    continue;
                }

                _configs.Add(config);
                _configLabels.Add(
                    $"{config.name}  —  {path}");
            }

            _configOptions = new string[_configLabels.Count + 1];
            _configOptions[0] = "None";
            for (int index = 0; index < _configLabels.Count; index++)
            {
                _configOptions[index + 1] = _configLabels[index];
            }

            if (previous != null && _configs.Contains(previous))
            {
                Select(previous);
            }
            else if (_selected == null && _configs.Count == 1)
            {
                Select(_configs[0]);
            }

            Repaint();
        }

        private void RefreshProviderTypes()
        {
            _providerTypes.Clear();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         RemoteConfigSourceAsset>())
            {
                if (type.IsAbstract ||
                    type.IsGenericTypeDefinition ||
                    !typeof(ScriptableObject).IsAssignableFrom(type))
                {
                    continue;
                }

                _providerTypes.Add(type);
            }

            _providerTypes.Sort(
                (left, right) => string.Compare(
                    GetProviderDisplayName(left),
                    GetProviderDisplayName(right),
                    StringComparison.OrdinalIgnoreCase));
            _providerLabels = new string[_providerTypes.Count];
            for (int index = 0; index < _providerTypes.Count; index++)
            {
                _providerLabels[index] =
                    GetProviderDisplayName(_providerTypes[index]);
            }
        }

        private static string GetProviderDisplayName(Type type)
        {
            string name = type.Name.Replace(
                "SourceAsset",
                string.Empty);
            return ObjectNames.NicifyVariableName(name);
        }

        private void Select(RemoteConfigConfig config)
        {
            _selected = config;
            _serializedConfig = config == null
                ? null
                : new SerializedObject(config);
            ValidateSelected();
            Repaint();
        }

        private void ValidateSelected()
        {
            if (_selected == null)
            {
                _validationMessage = string.Empty;
                _validationType = MessageType.None;
                return;
            }

            try
            {
                _selected.Validate();
                _validationMessage =
                    $"Valid: {_selected.Entries.Count} key(s).";
                _validationType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _validationMessage = exception.Message;
                _validationType = MessageType.Error;
            }
        }

        private bool MatchesFilter(string key, string description)
        {
            if (string.IsNullOrWhiteSpace(_filter))
            {
                return true;
            }

            return Contains(key, _filter) ||
                   Contains(description, _filter);
        }

        private static bool Contains(string value, string filter)
        {
            return value?.IndexOf(
                filter,
                StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ScheduleRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RefreshAfterProjectChange;
        }

        private void RefreshAfterProjectChange()
        {
            EditorApplication.delayCall -= RefreshAfterProjectChange;
            _refreshScheduled = false;
            if (this != null)
            {
                RefreshConfigs();
            }
        }
    }
}
