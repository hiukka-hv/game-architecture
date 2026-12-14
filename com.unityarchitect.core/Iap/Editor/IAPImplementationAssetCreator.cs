using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

[assembly: InternalsVisibleTo("UnityArchitect.IAP.Tests")]

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [InitializeOnLoad]
    internal static partial class IAPImplementationAssetCreator
    {
        private const string PendingKey =
            "UnityArchitect.IAP.PendingImplementation";
        private const double CompletionTimeoutSeconds = 120d;

        [Serializable]
        private sealed class PendingCreation
        {
            public string configurationGuid;
            public string propertyName;
            public string className;
            public string scriptPath;
            public string assetDirectory;
            public bool isProcessor;
        }

        private static Type[] _processorTypes;
        private static Type[] _verificationTypes;
        private static double _completionStartedAt;

        static IAPImplementationAssetCreator()
        {
            if (!string.IsNullOrWhiteSpace(SessionState.GetString(PendingKey, string.Empty)))
            {
                _completionStartedAt = EditorApplication.timeSinceStartup;
                EditorApplication.update += TryCompletePendingCreation;
            }
        }

        public static void ShowProcessorMenu(IAPConfiguration configuration, string propertyName)
        {
            ShowMenu(configuration, propertyName, true);
        }

        public static void ShowVerificationMenu(IAPConfiguration configuration, string propertyName)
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

        private static void ShowMenu(IAPConfiguration configuration, string propertyName, bool isProcessor)
        {
            GenericMenu menu = new GenericMenu();
            Type[] types = isProcessor
                ? GetProcessorTypes()
                : GetVerificationTypes();

            if (types.Length == 0)
            {
                menu.AddDisabledItem(new GUIContent("Create Asset/No concrete type found"));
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
                new GUIContent("Generate Project Adapter Script..."),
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
                UnityIAPPurchaseProcessorFactoryAsset>();
        }

        private static Type[] GetVerificationTypes()
        {
            return _verificationTypes ??= GetConcreteTypes<
                UnityIAPServerVerificationFactoryAsset>();
        }

        private static Type[] GetConcreteTypes<T>()
            where T : ScriptableObject
        {
            return TypeCache.GetTypesDerivedFrom<T>()
                .Where(type =>
                    IsCreatableImplementationType(type, typeof(T)))
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .ToArray();
        }

        internal static bool IsCreatableImplementationType(Type type, Type implementationBaseType)
        {
            if (type == null || implementationBaseType == null ||
                !implementationBaseType.IsAssignableFrom(type) ||
                type.IsAbstract ||
                type.IsGenericTypeDefinition ||
                !type.IsPublic ||
                type.IsNested)
            {
                return false;
            }

            string assemblyName = type.Assembly.GetName().Name ?? string.Empty;
            return assemblyName.IndexOf(
                       ".Tests",
                       StringComparison.OrdinalIgnoreCase) < 0 &&
                   assemblyName.IndexOf(
                       ".Editor",
                       StringComparison.OrdinalIgnoreCase) < 0 &&
                   !assemblyName.EndsWith("-Editor", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsRuntimeImplementationPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string normalized = "/" + path.Replace('\\', '/').Trim('/') + "/";
            return normalized.StartsWith(
                       "/Assets/",
                       StringComparison.OrdinalIgnoreCase) &&
                   normalized.IndexOf(
                       "/Runtime/",
                       StringComparison.OrdinalIgnoreCase) >= 0 &&
                   normalized.IndexOf(
                       "/Editor/",
                       StringComparison.OrdinalIgnoreCase) < 0 &&
                   normalized.IndexOf(
                       "/Tests/",
                       StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static string GetConfigurationDirectory(IAPConfiguration configuration)
        {
            string path = AssetDatabase.GetAssetPath(configuration);
            string directory = Path.GetDirectoryName(path);
            return string.IsNullOrWhiteSpace(directory)
                ? "Assets"
                : directory.Replace('\\', '/');
        }
    }
}
