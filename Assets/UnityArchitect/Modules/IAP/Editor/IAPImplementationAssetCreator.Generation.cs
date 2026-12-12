using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    internal static partial class IAPImplementationAssetCreator
    {
        internal static string CreateProcessorTemplate(string className)
        {
            return
                $@"using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

public sealed class {MakeValidClassName(className)} : UnityIAPPurchaseProcessorFactoryAsset
{{
    public override IIAPPurchaseProcessor CreateProcessor(IServiceProvider services)
    {{
        if (services == null)
        {{
            throw new ArgumentNullException(nameof(services));
        }}

        // TODO: Resolve project services required to grant and persist
        // entitlements idempotently by order ID.
        return new PurchaseProcessor();
    }}

    private sealed class PurchaseProcessor : IIAPPurchaseProcessor
    {{
        public Task<IAPPurchaseProcessingResult> ProcessAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default)
        {{
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(IAPPurchaseProcessingResult.Deferred( ""Project fulfillment is not implemented.""));
        }}
    }}
}}
";
        }

        internal static string CreateVerificationTemplate(string className)
        {
            return
                $@"using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

public sealed class {MakeValidClassName(className)} : UnityIAPServerVerificationFactoryAsset
{{
    public override IIAPPurchaseVerifier CreateVerifier(IServiceProvider services)
    {{
        if (services == null)
        {{
            throw new ArgumentNullException(nameof(services));
        }}

        // TODO: Resolve the project backend client. Keep store credentials
        // and verification secrets off-device.
        return new ServerVerifier();
    }}

    private sealed class ServerVerifier : IIAPPurchaseVerifier
    {{
        public Task<IAPPurchaseVerificationResult> VerifyAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default)
        {{
            if (order == null)
            {{
                throw new ArgumentNullException(nameof(order));
            }}

            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(order.Receipt) &&
                string.IsNullOrWhiteSpace(order.AppleJwsRepresentation))
            {{
                return Task.FromResult(IAPPurchaseVerificationResult.Deferred( ""Store proof is not available yet.""));
            }}

            // TODO: Send the order proof to the project backend. Return
            // Verified only for an authoritative success. Authentication,
            // connectivity, timeout and transient server failures must stay
            // Deferred so fulfillment and store confirmation do not run.
            return Task.FromResult(
                IAPPurchaseVerificationResult.Deferred(
                    ""Project server verification is not implemented.""));
        }}
    }}
}}
";
        }

        private static void CreateConcreteAsset(IAPConfiguration configuration, string propertyName, Type concreteType)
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
            MonoScript script = MonoScript.FromScriptableObject(asset);

            if (script == null || script.GetClass() != concreteType)
            {
                UnityEngine.Object.DestroyImmediate(asset);
                EditorUtility.DisplayDialog(
                    "Create IAP Implementation",
                    $"'{concreteType.FullName}' is not backed by a " +
                    "runtime-loadable MonoScript asset. Generate a project " +
                    "script instead.",
                    "OK");
                return;
            }

            AssetDatabase.CreateAsset(asset, path);
            Undo.RegisterCreatedObjectUndo(asset, "Create IAP Implementation Asset");
            Assign(configuration, propertyName, asset);
            AssetDatabase.SaveAssets();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private static void GenerateProjectScript(IAPConfiguration configuration, string propertyName, bool isProcessor)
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
                "Choose a project Runtime assembly for the editable " +
                "adapter. The generated asset will be saved beside the " +
                "IAP Configuration.",
                GetDefaultScriptDirectory(configuration));

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            if (!TryGetRuntimeAssembly(path, out string assemblyName, out string pathError))
            {
                EditorUtility.DisplayDialog("Generate IAP Implementation", pathError, "OK");
                return;
            }

            string className = MakeValidClassName(Path.GetFileNameWithoutExtension(path));
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(configuration));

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
                assetDirectory =
                    GetConfigurationDirectory(configuration),
                isProcessor = isProcessor
            };
            SessionState.SetString(PendingKey, JsonUtility.ToJson(pending));
            _completionStartedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= TryCompletePendingCreation;
            EditorApplication.update += TryCompletePendingCreation;

            string source = isProcessor
                ? CreateProcessorTemplate(className)
                : CreateVerificationTemplate(className);
            File.WriteAllText(Path.GetFullPath(path), source, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            Debug.Log(
                $"Generated IAP adapter '{path}' in runtime assembly " +
                $"'{assemblyName}'. Waiting for compilation before " +
                "creating and assigning its asset.");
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
                    $"produce concrete runtime type '{pending.className}' " +
                    $"within {CompletionTimeoutSeconds:0} seconds. Open the " +
                    "Console, fix compiler or assembly-reference errors, " +
                    "then select Create Asset for the compiled type from " +
                    "IAP Manager.");
                SessionState.EraseString(PendingKey);
                StopCompletion();
                return;
            }

            string configurationPath = AssetDatabase.GUIDToAssetPath(pending.configurationGuid);
            IAPConfiguration configuration =
                AssetDatabase.LoadAssetAtPath<IAPConfiguration>(configurationPath);

            if (configuration == null)
            {
                Debug.LogError(
                    "The IAP Configuration used to generate the project " +
                    "implementation no longer exists.");
                SessionState.EraseString(PendingKey);
                StopCompletion();
                return;
            }

            string directory = string.IsNullOrWhiteSpace(pending.assetDirectory)
                ? GetConfigurationDirectory(configuration)
                : pending.assetDirectory;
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
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(pending.scriptPath);
            Type type = script?.GetClass();
            Type expectedBaseType = pending.isProcessor
                ? typeof(UnityIAPPurchaseProcessorFactoryAsset)
                : typeof(UnityIAPServerVerificationFactoryAsset);

            if (!IsCreatableImplementationType(type, expectedBaseType) ||
                !string.Equals(
                    type.Name,
                    pending.className,
                    StringComparison.Ordinal))
            {
                return null;
            }

            _processorTypes = null;
            _verificationTypes = null;
            return type;
        }

        private static void StopCompletion()
        {
            EditorApplication.update -= TryCompletePendingCreation;
        }

        private static void Assign(IAPConfiguration configuration, string propertyName, UnityEngine.Object asset)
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

        private static string GetDefaultScriptDirectory(IAPConfiguration configuration)
        {
            string configurationPath =
                AssetDatabase.GetAssetPath(configuration)
                    .Replace('\\', '/');
            string directory = Path.GetDirectoryName(configurationPath)?.Replace('\\', '/');

            // Walk up from the configuration: the nearest owner with a Runtime/IAP folder, else its Runtime folder.
            while (!string.IsNullOrEmpty(directory) &&
                   directory.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                string iapDirectory = directory + "/Runtime/IAP";
                if (AssetDatabase.IsValidFolder(iapDirectory))
                {
                    return iapDirectory;
                }

                string runtimeDirectory = directory + "/Runtime";
                if (AssetDatabase.IsValidFolder(runtimeDirectory))
                {
                    return runtimeDirectory;
                }

                directory = Path.GetDirectoryName(directory)?.Replace('\\', '/');
            }

            return "Assets";
        }

        private static bool TryGetRuntimeAssembly(string path, out string assemblyName, out string error)
        {
            assemblyName = string.Empty;

            if (!IsRuntimeImplementationPath(path))
            {
                error =
                    "IAP adapters must be saved under an Assets/.../Runtime " +
                    "folder, outside Editor and Tests folders.";
                return false;
            }

            string resolvedAssembly =
                CompilationPipeline.GetAssemblyNameFromScriptPath(path);
            assemblyName = Path.GetFileNameWithoutExtension(resolvedAssembly ?? string.Empty);

            if (string.IsNullOrWhiteSpace(assemblyName) ||
                assemblyName.StartsWith(
                    "Assembly-CSharp",
                    StringComparison.OrdinalIgnoreCase))
            {
                error =
                    "Choose a Runtime folder owned by an explicit asmdef. " +
                    "The generated adapter must compile into a project " +
                    "runtime assembly that references the IAP runtime " +
                    "assembly.";
                return false;
            }

            if (assemblyName.IndexOf(
                    ".Editor",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                assemblyName.EndsWith(
                    "-Editor",
                    StringComparison.OrdinalIgnoreCase) ||
                assemblyName.IndexOf(
                    ".Tests",
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                error =
                    $"Assembly '{assemblyName}' is not a runtime assembly. " +
                    "Choose a project Runtime folder.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
