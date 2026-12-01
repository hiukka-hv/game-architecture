using System;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityLiveBridge.Editor
{
    internal static class BridgeObjects
    {
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
        public static string Id(Object target)
        {
            if (target == null) return "";
            var id = GlobalObjectId.GetGlobalObjectIdSlow(target);
            return id.identifierType == 0 ? "instance:" + target.GetInstanceID() : id.ToString();
        }
        public static Object Resolve(string id)
        {
            Object target = null;
            if (!string.IsNullOrEmpty(id) && id.StartsWith("Assets/", StringComparison.Ordinal))
            {
                BridgePaths.Check(id, false); target = AssetDatabase.LoadMainAssetAtPath(id);
            }
            else if (!string.IsNullOrEmpty(id) && id.StartsWith("instance:", StringComparison.Ordinal))
            {
                int instanceId; if (int.TryParse(id.Substring(9), out instanceId)) target = EditorUtility.InstanceIDToObject(instanceId);
            }
            else
            {
                GlobalObjectId global;
                if (GlobalObjectId.TryParse(id ?? "", out global)) target = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(global);
            }
            if (target == null) throw new BridgeFault("missing_object", "Object is not loaded. Read the hierarchy/asset list again.");
            return target;
        }
        public static void CheckScope(Object target, bool write)
        {
            if (write && !(target is GameObject) && !(target is Component) && !(target is ScriptableObject))
                throw new BridgeFault("unsupported_object", "Only scene/prefab objects and ScriptableObjects are supported.");
            string path = AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrEmpty(path))
            {
                var component = target as Component; var go = target as GameObject;
                if (component != null) path = component.gameObject.scene.path;
                else if (go != null) path = go.scene.path;
            }
            if (string.IsNullOrEmpty(path)) throw new BridgeFault("unsaved_scene", "Save this scene inside an allowed folder first.");
            BridgePaths.Check(path, write);
        }
        public static bool Editable(SerializedProperty property)
        {
            if (!property.editable || property.propertyPath == "m_Script" || Sensitive(property.propertyPath)) return false;
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer: case SerializedPropertyType.Float: case SerializedPropertyType.Boolean:
                case SerializedPropertyType.String: case SerializedPropertyType.Enum: case SerializedPropertyType.Vector2:
                case SerializedPropertyType.Vector3: case SerializedPropertyType.Color: case SerializedPropertyType.ObjectReference: return true;
                default: return false;
            }
        }
        public static bool Sensitive(string path)
        {
            string lower = path.ToLowerInvariant();
            return lower.Contains("password") || lower.Contains("secret") || lower.Contains("apikey") || lower.Contains("token");
        }
        public static string Read(SerializedProperty property)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer: return property.longValue.ToString(Culture);
                case SerializedPropertyType.Float: return property.doubleValue.ToString("R", Culture);
                case SerializedPropertyType.Boolean: return property.boolValue ? "true" : "false";
                case SerializedPropertyType.String: return property.stringValue;
                case SerializedPropertyType.Enum: return property.enumValueIndex.ToString(Culture);
                case SerializedPropertyType.Vector2: return Join(property.vector2Value.x, property.vector2Value.y);
                case SerializedPropertyType.Vector3: return Join(property.vector3Value.x, property.vector3Value.y, property.vector3Value.z);
                case SerializedPropertyType.Color: var c = property.colorValue; return Join(c.r, c.g, c.b, c.a);
                case SerializedPropertyType.ObjectReference: return Id(property.objectReferenceValue);
                default: return "<" + property.propertyType + ">";
            }
        }
        private static string Join(params float[] values) { return string.Join(",", Array.ConvertAll(values, x => x.ToString("R", Culture))); }
        private static float[] Numbers(string value, int count)
        {
            string[] pieces = (value ?? "").Split(',');
            if (pieces.Length != count) throw new BridgeFault("invalid_value", "Use " + count + " comma-separated numbers.");
            var values = new float[count];
            for (int i = 0; i < count; i++)
                if (!float.TryParse(pieces[i], NumberStyles.Float, Culture, out values[i]) || float.IsInfinity(values[i]) || float.IsNaN(values[i]))
                    throw new BridgeFault("invalid_value", "Expected finite numbers.");
            return values;
        }
        public static void Set(SerializedProperty property, string value)
        {
            if (!Editable(property)) throw new BridgeFault("unsupported_property", "Property is not editable through this bridge.");
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer: long integer; if (!long.TryParse(value, NumberStyles.Integer, Culture, out integer)) throw new BridgeFault("invalid_value", "Expected integer."); property.longValue = integer; if (property.longValue != integer) throw new BridgeFault("invalid_value", "Integer is outside this field's range."); break;
                case SerializedPropertyType.Float: double number; if (!double.TryParse(value, NumberStyles.Float, Culture, out number) || double.IsNaN(number) || double.IsInfinity(number)) throw new BridgeFault("invalid_value", "Expected finite number."); property.doubleValue = number; if (double.IsNaN(property.doubleValue) || double.IsInfinity(property.doubleValue)) throw new BridgeFault("invalid_value", "Number is outside this field's range."); break;
                case SerializedPropertyType.Boolean: if (value != "true" && value != "false") throw new BridgeFault("invalid_value", "Expected true/false."); property.boolValue = value == "true"; break;
                case SerializedPropertyType.String: property.stringValue = value ?? ""; break;
                case SerializedPropertyType.Enum: int index; if (!int.TryParse(value, out index) || index < 0 || index >= property.enumNames.Length) throw new BridgeFault("invalid_value", "Expected enum index."); property.enumValueIndex = index; break;
                case SerializedPropertyType.Vector2: var v2 = Numbers(value, 2); property.vector2Value = new Vector2(v2[0], v2[1]); break;
                case SerializedPropertyType.Vector3: var v3 = Numbers(value, 3); property.vector3Value = new Vector3(v3[0], v3[1], v3[2]); break;
                case SerializedPropertyType.Color: var color = Numbers(value, 4); property.colorValue = new Color(color[0], color[1], color[2], color[3]); break;
                case SerializedPropertyType.ObjectReference: var referenced = string.IsNullOrEmpty(value) ? null : Resolve(value); if (referenced != null) CheckScope(referenced, false); property.objectReferenceValue = referenced; if (property.objectReferenceValue != referenced) throw new BridgeFault("invalid_value", "Reference type is not accepted by this field."); break;
            }
        }
        public static SerializedProperty Property(SerializedObject serialized, string path)
        {
            serialized.Update(); var property = serialized.FindProperty(path);
            if (property == null) throw new BridgeFault("missing_property", "Read inspect_object to get the exact property path.");
            return property;
        }
        public static void Apply(Object target, string path, string value)
        {
            CheckScope(target, true);
            using (var serialized = new SerializedObject(target))
            {
                var property = Property(serialized, path);
                Set(property, value);
                string expected = Read(property);
                serialized.ApplyModifiedProperties(); serialized.Update();
                var actual = serialized.FindProperty(path);
                if (actual == null || Read(actual) != expected)
                    throw new BridgeFault("property_rejected", "Unity or OnValidate changed/rejected this value; inspect the object again.");
            }
            if (AssetDatabase.Contains(target))
            {
                var assetComponent = target as Component;
                var prefabObject = target as GameObject;
                if (assetComponent != null) prefabObject = assetComponent.gameObject;
                if (prefabObject != null && PrefabUtility.IsPartOfPrefabAsset(prefabObject))
                    PrefabUtility.SavePrefabAsset(prefabObject.transform.root.gameObject);
                else AssetDatabase.SaveAssetIfDirty(target);
            }
            else
            {
                var component = target as Component; var go = target as GameObject;
                if (component != null) { PrefabUtility.RecordPrefabInstancePropertyModifications(component); EditorSceneManager.MarkSceneDirty(component.gameObject.scene); }
                else if (go != null) { PrefabUtility.RecordPrefabInstancePropertyModifications(go); EditorSceneManager.MarkSceneDirty(go.scene); }
            }
        }
    }
}
