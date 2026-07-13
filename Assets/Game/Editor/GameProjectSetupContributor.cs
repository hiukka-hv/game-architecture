using System;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public interface IGameProjectSetupContributor
    {
        int Order { get; }

        void Configure(
            GameProjectSetupContext context);
    }

    public sealed class GameProjectSetupContext
    {
        private const string ConfigDirectory =
            "Assets/Game/Configs";

        public GameObject Application { get; }

        internal GameProjectSetupContext(
            GameObject application)
        {
            Application = application
                ?? throw new ArgumentNullException(nameof(application));
        }

        public TComponent AddFeature<TComponent>()
            where TComponent : Component
        {
            TComponent existing =
                Application.GetComponent<TComponent>();

            return existing != null
                ? existing
                : Application.AddComponent<TComponent>();
        }

        public TAsset GetOrCreateConfig<TAsset>(
            string fileName)
            where TAsset : ScriptableObject
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                throw new ArgumentException(
                    "Config file name cannot be null or whitespace.",
                    nameof(fileName));
            }

            if (fileName.IndexOfAny(
                    new[] { '/', '\\' }) >= 0)
            {
                throw new ArgumentException(
                    "Config file name cannot contain a directory separator.",
                    nameof(fileName));
            }

            string normalizedName =
                fileName.EndsWith(
                    ".asset",
                    StringComparison.OrdinalIgnoreCase)
                    ? fileName
                    : $"{fileName}.asset";

            string assetPath =
                $"{ConfigDirectory}/{normalizedName}";

            TAsset asset =
                AssetDatabase.LoadAssetAtPath<TAsset>(
                    assetPath);

            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<TAsset>();
            AssetDatabase.CreateAsset(asset, assetPath);
            return asset;
        }

        public void Edit(
            UnityEngine.Object target,
            Action<SerializedObject> edit)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (edit == null)
            {
                throw new ArgumentNullException(nameof(edit));
            }

            SerializedObject serializedObject =
                new SerializedObject(target);

            edit(serializedObject);
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        public static SerializedProperty RequireProperty(
            SerializedObject serializedObject,
            string propertyName)
        {
            if (serializedObject == null)
            {
                throw new ArgumentNullException(
                    nameof(serializedObject));
            }

            if (string.IsNullOrWhiteSpace(propertyName))
            {
                throw new ArgumentException(
                    "Property name cannot be null or whitespace.",
                    nameof(propertyName));
            }

            return serializedObject.FindProperty(propertyName)
                   ?? throw new InvalidOperationException(
                       $"Serialized property '{propertyName}' was not found on " +
                       $"'{serializedObject.targetObject.GetType().FullName}'.");
        }
    }
}
