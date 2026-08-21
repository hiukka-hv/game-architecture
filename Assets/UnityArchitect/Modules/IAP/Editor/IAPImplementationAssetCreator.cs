using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEditor;
using UnityEngine;

[assembly: InternalsVisibleTo("UnityArchitect.IAP.Tests")]

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [InitializeOnLoad]
    internal static class IAPImplementationAssetCreator
    {
        private const string PendingKey =
            "UnityArchitect.IAP.PendingImplementation";
        private const double CompletionTimeoutSeconds = 30d;

        [Serializable]
        private sealed class PendingCreation
        {
            public string configurationGuid;
            public string propertyName;
            public string className;
            public string scriptPath;
            public bool isProcessor;
        }

        private static Type[] _processorTypes;
        private static Type[] _verificationTypes;
        private static double _completionStartedAt;

        static IAPImplementationAssetCreator()
        {
            if (!string.IsNullOrWhiteSpace(
                    SessionState.GetString(PendingKey, string.Empty)))
            {
                _completionStartedAt = EditorApplication.timeSinceStartup;
                EditorApplication.update += TryCompletePendingCreation;
            }
        }

        public static void ShowProcessorMenu(
            IAPConfiguration configuration,
            string propertyName)
        {
            ShowMenu(configuration, propertyName, true);
        }

        public static void ShowVerificationMenu(
            IAPConfiguration configuration,
            string propertyName)
        {
            ShowMenu(configuration, propertyName, false);
        }

        internal static string MakeValidClassName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "IAPImplementation";
            }

            StringBuilder builder = new StringBuilder(value.Length + 1);

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];

                if (char.IsLetterOrDigit(character) || character == '_')
                {
                    builder.Append(character);
                }
            }

            if (builder.Length == 0)
            {
                builder.Append("IAPImplementation");
            }

            if (!char.IsLetter(builder[0]) && builder[0] != '_')
            {
                builder.Insert(0, '_');
            }

            return builder.ToString();
        }

        internal static string CreateProcessorTemplate(string className)
        {
            return
$@"using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

public sealed class {MakeValidClassName(className)} : UnityIAPPurchaseProcessorAsset
{{
    public override Task<IAPPurchaseProcessingResult> ProcessAsync(
        IAPPurchaseOrder order,
        CancellationToken cancellationToken = default)
    {{
        cancellationToken.ThrowIfCancellationRequested();

        // TODO: Grant and persist the entitlement idempotently by order ID.
        return Task.FromResult(
            IAPPurchaseProcessingResult.Deferred(
                ""Project fulfillment is not implemented.""));
    }}
}}
";
        }

        internal static string CreateVerificationTemplate(string className)
        {
            return
$@"using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

public sealed class {MakeValidClassName(className)} : UnityIAPServerVerificationAsset
{{
    protected override Task<IAPPurchaseVerificationResult> VerifyWithServerAsync(
        IAPPurchaseOrder order,
        CancellationToken cancellationToken)
    {{
        cancellationToken.ThrowIfCancellationRequested();

        // TODO: Send store proof to the project backend. Keep secrets off-device.
        return Task.FromResult(
            IAPPurchaseVerificationResult.Deferred(
                ""Project server verification is not implemented.""));
    }}
}}
";
        }

        private static void ShowMenu(
            IAPConfiguration configuration,
            string propertyName,
            bool isProcessor)
        {
            GenericMenu menu = new GenericMenu();
            Type[] types = isProcessor
                ? GetProcessorTypes()
                : GetVerificationTypes();

            if (types.Length == 0)
            {
                menu.AddDisabledItem(
                    new GUIContent("Create Asset/No concrete type found"));
            }
            else
            {
                for (int index = 0; index < types.Length; index++)
                {
                    Type capturedType = types[index];
                    menu.AddItem(
                        new GUIContent($"Create Asset/{capturedType.Name}"),
                        false,
                        () => CreateConcreteAsset(
                            configuration,
                            propertyName,
                            capturedType));
                }
            }

            menu.AddSeparator(string.Empty);
            menu.AddItem(
                new GUIContent("Generate Project Script..."),
                false,
                () => GenerateProjectScript(
                    configuration,
                    propertyName,
                    isProcessor));
            menu.ShowAsContext();
        }

        private static Type[] GetProcessorTypes()
        {
            return _processorTypes ??= GetConcreteTypes<
                UnityIAPPurchaseProcessorAsset>();
        }

        private static Type[] GetVerificationTypes()
        {
            return _verificationTypes ??= GetConcreteTypes<
                UnityIAPServerVerificationAsset>();
        }

        private static Type[] GetConcreteTypes<T>()
            where T : ScriptableObject
        {
            return TypeCache.GetTypesDerivedFrom<T>()
                .Where(type =>
                    !type.IsAbstract &&
                    !type.IsGenericTypeDefinition)
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .ToArray();
        }

        private static void CreateConcreteAsset(
            IAPConfiguration configuration,
            string propertyName,
            Type concreteType)
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create IAP Implementation Asset",
                concreteType.Name,
                "asset",
                "Choose where to save the project-owned implementation.",
                GetConfigurationDirectory(configuration));

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            ScriptableObject asset =
                ScriptableObject.CreateInstance(concreteType);
            AssetDatabase.CreateAsset(asset, path);
            Undo.RegisterCreatedObjectUndo(
                asset,
                "Create IAP Implementation Asset");
            Assign(configuration, propertyName, asset);
            AssetDatabase.SaveAssets();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private static void GenerateProjectScript(
            IAPConfiguration configuration,
            string propertyName,
            bool isProcessor)
        {
            string defaultName = isProcessor
                ? "GameIAPPurchaseProcessor"
                : "GameIAPServerVerification";
            string path = EditorUtility.SaveFilePanelInProject(
                isProcessor
                    ? "Generate Purchase Processor Script"
                    : "Generate Server Verification Script",
                defaultName,
                "cs",
                "Choose where to save the editable project implementation.",
                GetConfigurationDirectory(configuration));

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            string className = MakeValidClassName(
                Path.GetFileNameWithoutExtension(path));
            string guid = AssetDatabase.AssetPathToGUID(
                AssetDatabase.GetAssetPath(configuration));

            if (string.IsNullOrWhiteSpace(guid))
            {
                EditorUtility.DisplayDialog(
                    "Generate IAP Implementation",
                    "Save the IAP Configuration as an asset before " +
                    "generating a project implementation.",
                    "OK");
                return;
            }

            PendingCreation pending = new PendingCreation
            {
                configurationGuid = guid,
                propertyName = propertyName,
                className = className,
                scriptPath = path,
                isProcessor = isProcessor
            };
            SessionState.SetString(
                PendingKey,
                JsonUtility.ToJson(pending));
            _completionStartedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= TryCompletePendingCreation;
            EditorApplication.update += TryCompletePendingCreation;

            string source = isProcessor
                ? CreateProcessorTemplate(className)
                : CreateVerificationTemplate(className);
            File.WriteAllText(
                Path.GetFullPath(path),
                source,
                new UTF8Encoding(false));
            AssetDatabase.ImportAsset(
                path,
                ImportAssetOptions.ForceUpdate);
        }

        private static void TryCompletePendingCreation()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                return;
            }

            string json = SessionState.GetString(PendingKey, string.Empty);

            if (string.IsNullOrWhiteSpace(json))
            {
                StopCompletion();
                return;
            }

            PendingCreation pending =
                JsonUtility.FromJson<PendingCreation>(json);
            Type type = FindPendingType(pending);

            if (type == null)
            {
                if (EditorApplication.timeSinceStartup -
                    _completionStartedAt < CompletionTimeoutSeconds)
                {
                    return;
                }

                Debug.LogError(
                    $"IAP generated script '{pending.scriptPath}' did not " +
                    "produce concrete type '{pending.className}'. Fix any " +
                    "compiler errors, then use Create Asset again.");
                SessionState.EraseString(PendingKey);
                StopCompletion();
                return;
            }

            string configurationPath = AssetDatabase.GUIDToAssetPath(
                pending.configurationGuid);
            IAPConfiguration configuration =
                AssetDatabase.LoadAssetAtPath<IAPConfiguration>(
                    configurationPath);

            if (configuration == null)
            {
                Debug.LogError(
                    "The IAP Configuration used to generate the project " +
                    "implementation no longer exists.");
                SessionState.EraseString(PendingKey);
                StopCompletion();
                return;
            }

            string directory = Path.GetDirectoryName(pending.scriptPath)
                ?.Replace('\\', '/');
            string assetPath = AssetDatabase.GenerateUniqueAssetPath(
                $"{directory}/{pending.className}.asset");
            ScriptableObject asset =
                ScriptableObject.CreateInstance(type);
            AssetDatabase.CreateAsset(asset, assetPath);
            Assign(configuration, pending.propertyName, asset);
            AssetDatabase.SaveAssets();
            SessionState.EraseString(PendingKey);
            StopCompletion();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            Debug.Log(
                $"Created and assigned IAP implementation " +
                $"'{assetPath}'.");
        }

        private static Type FindPendingType(PendingCreation pending)
        {
            Type[] types = pending.isProcessor
                ? GetProcessorTypes()
                : GetVerificationTypes();

            return types.FirstOrDefault(type =>
                string.Equals(
                    type.Name,
                    pending.className,
                    StringComparison.Ordinal));
        }

        private static void StopCompletion()
        {
            EditorApplication.update -= TryCompletePendingCreation;
        }

        private static void Assign(
            IAPConfiguration configuration,
            string propertyName,
            UnityEngine.Object asset)
        {
            Undo.RecordObject(configuration, "Assign IAP Implementation");
            SerializedObject serialized =
                new SerializedObject(configuration);
            serialized.Update();
            SerializedProperty property =
                serialized.FindProperty(propertyName);
            property.objectReferenceValue = asset;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(configuration);
        }

        private static string GetConfigurationDirectory(
            IAPConfiguration configuration)
        {
            string path = AssetDatabase.GetAssetPath(configuration);
            string directory = Path.GetDirectoryName(path);
            return string.IsNullOrWhiteSpace(directory)
                ? "Assets"
                : directory.Replace('\\', '/');
        }
    }
}
