using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityAIWorkspace.Core.Capabilities;

namespace UnityAIWorkspace.Editor
{
    internal static class WorkspaceSerializedAssetReadTool
    {
        private const int MaxProperties = 40;
        private const int MaxOffset = 10000;
        private const int MaxValueCharacters = 256;

        internal static WorkspaceSessionHostTool Create() =>
            new WorkspaceSessionHostTool(new WorkspaceAgentDynamicTool(
                "workspace_read_config",
                "Read serialized properties of one saved ScriptableObject .asset at an exact Assets path. " +
                "Includes hidden serialized fields and object references, never invokes custom getters. " +
                "Use nextOffset to page; unsupported values and shortened text are explicit. Read-only.",
                "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"}," +
                "\"offset\":{\"type\":\"integer\",\"minimum\":0,\"maximum\":" + MaxOffset + "}}," +
                "\"required\":[\"path\"],\"additionalProperties\":false}"),
                new WorkspaceToolCapability("workspace_read_config",
                    WorkspaceCapabilityIds.UnitySerializedAssetRead, WorkspaceToolRisk.ReadOnly), Read);

        private static string Read(string json)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                throw new InvalidOperationException("Config reading requires idle Edit Mode.");
            }
            var args = PlaytesterJson.Parse(json) as Dictionary<string, object>;
            if (args == null || args.Keys.Any(x => x != "path" && x != "offset") ||
                !args.TryGetValue("path", out var raw) || !(raw is string requested))
            {
                throw new ArgumentException("Provide an exact config path and optional integer offset.");
            }
            int offset = 0;
            if (args.TryGetValue("offset", out var rawOffset))
            {
                if (!(rawOffset is long number) || number < 0 || number > MaxOffset)
                {
                    throw new ArgumentException("offset must be 0-" + MaxOffset + "; omit it to start at 0.");
                }
                offset = (int)number;
            }
            string path = WorkspaceProjectReadTools.CanonicalPath(requested);
            if (!path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Only saved ScriptableObject .asset configs are supported.");
            }
            ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (asset == null)
            {
                throw new ArgumentException("Asset is not a readable ScriptableObject config.");
            }
            var properties = new List<object>();
            int visited = 0;
            bool more;
            using (SerializedObject serialized = new SerializedObject(asset))
            {
                SerializedProperty property = serialized.GetIterator();
                more = property.Next(true);
                while (more && visited < offset)
                {
                    visited++;
                    more = property.Next(property.propertyType == SerializedPropertyType.Generic);
                }
                while (more && properties.Count < MaxProperties)
                {
                    string value;
                    switch (property.propertyType)
                    {
                        case SerializedPropertyType.String: value = property.stringValue; break;
                        case SerializedPropertyType.Boolean: value = property.boolValue.ToString(); break;
                        case SerializedPropertyType.Integer: value = property.longValue.ToString(
                            System.Globalization.CultureInfo.InvariantCulture); break;
                        case SerializedPropertyType.Float: value = property.doubleValue.ToString(
                            System.Globalization.CultureInfo.InvariantCulture); break;
                        case SerializedPropertyType.Enum:
                            int enumIndex = property.enumValueIndex;
                            value = property.intValue.ToString() +
                                (enumIndex >= 0 && enumIndex < property.enumNames.Length
                                    ? " (" + property.enumNames[enumIndex] + ")" : "");
                            break;
                        case SerializedPropertyType.ArraySize:
                            value = property.intValue.ToString();
                            break;
                        case SerializedPropertyType.ObjectReference:
                            value = AssetDatabase.GetAssetPath(property.objectReferenceValue);
                            if (string.IsNullOrEmpty(value))
                            {
                                value = property.objectReferenceInstanceIDValue == 0 ? "null" : "unresolved-reference";
                            }
                            break;
                        case SerializedPropertyType.Generic:
                            value = property.isArray ? "array size=" + property.arraySize : "container";
                            break;
                        default: value = "unsupported-value"; break;
                    }
                    bool shortened = value != null && value.Length > MaxValueCharacters;
                    properties.Add(PlaytesterJson.Map("propertyPath", property.propertyPath,
                        "type", property.propertyType.ToString(), "value",
                        shortened ? value.Substring(0, MaxValueCharacters) : value,
                        "valueTruncated", shortened));
                    // Leave room for the envelope within the Gateway result budget.
                    if (PlaytesterJson.Stringify(properties).Length > 22000)
                    {
                        properties.RemoveAt(properties.Count - 1);
                        if (properties.Count == 0)
                        {
                            throw new ArgumentException("One property exceeds the response budget.");
                        }
                        break;
                    }
                    visited++;
                    more = property.Next(property.propertyType == SerializedPropertyType.Generic);
                }
            }
            return PlaytesterJson.Stringify(PlaytesterJson.Map("path", path,
                "guid", AssetDatabase.AssetPathToGUID(path),
                "dependencyHash", AssetDatabase.GetAssetDependencyHash(path).ToString(),
                "offset", offset, "properties", properties, "truncated", more,
                "nextOffset", more && visited <= MaxOffset ? (object)visited : null,
                "evidenceKind", "Saved serialized config snapshot; no runtime or build verification"));
        }
    }
}
