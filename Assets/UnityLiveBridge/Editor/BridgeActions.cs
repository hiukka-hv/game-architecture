using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace UnityLiveBridge.Editor
{
    internal static class BridgeActions
    {
        private static readonly object logGate = new object();
        private static LogList logs;
        private static string LogPath { get { return Path.Combine(BridgePaths.StateRoot, "Logs.json"); } }
        public static void Log(string type, string message, string stack = "")
        {
            // Unity raises log callbacks on any thread; serialize access to the shared list and file.
            LogEntry entry = new LogEntry { time = DateTime.UtcNow.ToString("o"), type = type, message = Redact(message, 4000), stack = Redact(stack, 4000) };
            lock (logGate)
            {
                if (logs == null)
                {
                    try { logs = File.Exists(LogPath) ? JsonUtility.FromJson<LogList>(File.ReadAllText(LogPath)) : new LogList(); }
                    catch (Exception) { logs = new LogList(); }
                }
                logs.entries.Add(entry);
                while (logs.entries.Count > 100) logs.entries.RemoveAt(0);
                try { BridgePaths.WriteState(LogPath, JsonUtility.ToJson(logs)); } catch (IOException) { }
            }
        }
        private static string Redact(string text, int max)
        {
            string value = Regex.Replace(text ?? "", @"(?i)(Bearer\s+)[A-Za-z0-9._~-]+|sk-(?:proj-)?[A-Za-z0-9_-]{12,}", "[redacted]");
            return value.Length > max ? value.Substring(0, max) : value;
        }
        public static BridgeReply Run(BridgeRequest request)
        {
            try
            {
                switch (request.action)
                {
                    case "project_info": return BridgeReply.Success(Project());
                    case "list_assets": return BridgeReply.Success(Assets(request));
                    case "read_file": return BridgeReply.Success(ReadFile(request.path));
                    case "get_hierarchy": return BridgeReply.Success(Hierarchy(request.limit));
                    case "get_selection": return BridgeReply.Success(SelectionInfo());
                    case "inspect_object": return BridgeReply.Success(Inspect(request.objectId, request.limit));
                    case "get_console": return BridgeReply.Success(Console(request.limit));
                    case "stage_changes": return BridgeReply.Success(BridgeJournal.Stage(request));
                    case "get_proposal": return BridgeReply.Success(BridgeJournal.Summary(BridgeJournal.Load(request.id)));
                    case "apply_proposal": return BridgeReply.Success(BridgeJournal.Apply(request.id));
                    case "rollback_proposal": return BridgeReply.Success(BridgeJournal.Rollback(request.id));
                    case "editor_control": return BridgeReply.Success(Control(request.mode));
                    case "run_menu": return BridgeReply.Success(RunMenu(request.menu));
                    default: return BridgeReply.Failure("unknown_action", "Unsupported Unity bridge action.");
                }
            }
            catch (BridgeFault fault) { return BridgeReply.Failure(fault.Code, fault.Message); }
            catch (Exception error) { return BridgeReply.Failure("editor_error", Redact(error.Message, 1000)); }
        }
        private static ProjectInfo Project()
        {
            var settings = BridgeSettings.instance;
            var result = new ProjectInfo { projectName = Path.GetFileName(BridgePaths.ProjectRoot), unityVersion = Application.unityVersion, sessionId = BridgeHost.SessionId, compiling = EditorApplication.isCompiling || EditorApplication.isUpdating, playing = EditorApplication.isPlayingOrWillChangePlaymode, directApply = settings.directApply, readRoots = settings.readRoots, writeRoots = settings.writeRoots, allowedMenus = settings.allowedMenus };
            for (int i = 0; i < SceneManager.sceneCount; i++) { var scene = SceneManager.GetSceneAt(i); result.scenes.Add(new SceneEntry { name = scene.name, path = scene.path, dirty = scene.isDirty }); }
            return result;
        }
        private static AssetList Assets(BridgeRequest request)
        {
            string root = BridgePaths.Normalize(request.path); string full = BridgePaths.Check(root, false);
            if (!Directory.Exists(full)) throw new BridgeFault("missing_folder", "Asset folder does not exist.");
            int limit = Mathf.Clamp(request.limit, 1, 500); var result = new AssetList();
            foreach (string guid in AssetDatabase.FindAssets("", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                try { BridgePaths.Check(path, false); } catch (BridgeFault) { continue; }
                if (AssetDatabase.IsValidFolder(path)) continue;
                if (result.assets.Count == limit) { result.truncated = true; break; }
                var target = AssetDatabase.LoadMainAssetAtPath(path);
                result.assets.Add(new AssetEntry { path = path, objectId = BridgeObjects.Id(target), type = target == null ? "Unknown" : target.GetType().FullName });
            }
            return result;
        }
        private static FileInfoResult ReadFile(string path)
        {
            string full = BridgePaths.Check(path, false);
            if (!BridgePaths.TextExtension(path, false)) throw new BridgeFault("unsupported_file", "Use inspect_object for binary assets.");
            if (!File.Exists(full)) throw new BridgeFault("missing_file", "File not found; use MISSING as expectedHash only when creating a new file.");
            if (new FileInfo(full).Length > BridgePaths.MaxTextBytes) throw new BridgeFault("too_large", "File exceeds 256 KiB.");
            byte[] bytes = File.ReadAllBytes(full);
            if (bytes.Length > BridgePaths.MaxTextBytes) throw new BridgeFault("too_large", "File exceeds 256 KiB.");
            string content;
            try { content = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\ufeff'); }
            catch (DecoderFallbackException) { throw new BridgeFault("binary_file", "File is not UTF-8 text."); }
            return new FileInfoResult { path = BridgePaths.Normalize(path), content = content, bytes = bytes.Length, sha256 = BridgePaths.Hash(bytes) };
        }
        private static ObjectEntry Entry(Object target) { return new ObjectEntry { id = BridgeObjects.Id(target), name = target.name, type = target.GetType().FullName }; }
        private static HierarchyResult Hierarchy(int requestedLimit)
        {
            int limit = Mathf.Clamp(requestedLimit, 1, 500); var result = new HierarchyResult(); var queue = new Queue<Transform>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i); if (!scene.isLoaded || string.IsNullOrEmpty(scene.path)) continue;
                try { BridgePaths.Check(scene.path, false); } catch (BridgeFault) { continue; }
                foreach (var root in scene.GetRootGameObjects()) queue.Enqueue(root.transform);
            }
            while (queue.Count > 0 && result.nodes.Count < limit)
            {
                var transform = queue.Dequeue();
                var node = new NodeEntry { id = BridgeObjects.Id(transform.gameObject), parentId = transform.parent == null ? "" : BridgeObjects.Id(transform.parent.gameObject), name = transform.name, active = transform.gameObject.activeSelf, scenePath = transform.gameObject.scene.path };
                foreach (var component in transform.GetComponents<Component>()) if (component != null) node.components.Add(Entry(component));
                result.nodes.Add(node); for (int i = 0; i < transform.childCount; i++) queue.Enqueue(transform.GetChild(i));
            }
            result.truncated = queue.Count > 0; return result;
        }
        private static SelectionResult SelectionInfo()
        {
            var result = new SelectionResult();
            foreach (var target in Selection.objects)
            {
                try { BridgeObjects.CheckScope(target, false); result.objects.Add(Entry(target)); } catch (BridgeFault) { }
            }
            return result;
        }
        private static InspectorResult Inspect(string id, int requestedLimit)
        {
            var target = BridgeObjects.Resolve(id); BridgeObjects.CheckScope(target, false);
            int limit = Mathf.Clamp(requestedLimit, 1, 500);
            var result = new InspectorResult { objectId = BridgeObjects.Id(target), name = target.name, type = target.GetType().FullName };
            using (var serialized = new SerializedObject(target))
            {
                serialized.Update(); var property = serialized.GetIterator();
                while (property.NextVisible(true))
                {
                    if (BridgeObjects.Sensitive(property.propertyPath)) continue;
                    if (result.properties.Count == limit) { result.truncated = true; break; }
                    result.properties.Add(new PropertyEntry { path = property.propertyPath, type = property.propertyType.ToString(), value = BridgeObjects.Read(property), editable = BridgeObjects.Editable(property) });
                }
            }
            var go = target as GameObject;
            if (go != null) foreach (var component in go.GetComponents<Component>()) if (component != null) result.components.Add(Entry(component));
            return result;
        }
        private static LogList Console(int requestedLimit)
        {
            var result = new LogList(); int limit = Mathf.Clamp(requestedLimit, 1, 100);
            lock (logGate)
            {
                if (logs == null)
                {
                    try { logs = File.Exists(LogPath) ? JsonUtility.FromJson<LogList>(File.ReadAllText(LogPath)) : new LogList(); } catch (Exception) { logs = new LogList(); }
                }
                result.entries.AddRange(logs.entries.GetRange(Math.Max(0, logs.entries.Count - limit), Math.Min(limit, logs.entries.Count)));
            }
            return result;
        }
        private static SimpleResult Control(string mode)
        {
            if (!BridgeSettings.instance.allowEditorControls) throw new BridgeFault("controls_disabled", "Enable Editor controls in the local window first.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) throw new BridgeFault("editor_busy", "Wait for Unity compilation/import.");
            if (mode == "play" || mode == "stop") EditorApplication.delayCall += () => EditorApplication.isPlaying = mode == "play";
            else if (mode == "refresh") EditorApplication.delayCall += () => AssetDatabase.Refresh();
            else throw new BridgeFault("invalid_mode", "Supported modes: play, stop, refresh.");
            return new SimpleResult { status = "queued", message = "Editor action queued; read project_info to confirm completion." };
        }
        private static SimpleResult RunMenu(string menu)
        {
            if (!BridgeSettings.instance.allowEditorControls || !BridgeSettings.instance.allowedMenus.Contains(menu)) throw new BridgeFault("menu_not_allowed", "This exact menu is not in the local allowlist.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) throw new BridgeFault("editor_busy", "Menu actions require idle Edit Mode.");
            EditorApplication.delayCall += () => { if (!EditorApplication.ExecuteMenuItem(menu)) Log("Error", "Menu not available: " + menu); };
            return new SimpleResult { status = "queued", message = "Menu queued. A native Unity dialog may need attention; check Console/status afterwards." };
        }
    }
}
