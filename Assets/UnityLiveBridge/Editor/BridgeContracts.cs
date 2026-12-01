using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityLiveBridge.Editor
{
    [Serializable] internal sealed class BridgeDescriptor { public int version = 1; public int port; public string token; public string sessionId; }
    [Serializable] internal sealed class McpConnection { public string secret; public int port; public int pid; }
    [Serializable] internal sealed class BridgeRequest
    {
        public string action, path, objectId, id, title, mode, menu;
        public int limit = 100;
        public BridgeChange[] changes;
    }
    [Serializable] internal sealed class BridgeChange
    {
        public string kind, path, expectedHash, content, objectId, propertyPath, expectedValue, value;
    }
    [Serializable] internal sealed class BridgeReply
    {
        public bool ok;
        public string code, message, resultJson;
        public static BridgeReply Success(object data) { return new BridgeReply { ok = true, resultJson = UnityEngine.JsonUtility.ToJson(data) }; }
        public static BridgeReply Failure(string code, string message) { return new BridgeReply { ok = false, code = code, message = message }; }
    }
    [Serializable] internal sealed class BridgeFault : Exception
    {
        public readonly string Code;
        public BridgeFault(string code, string message) : base(message) { Code = code; }
    }
    [Serializable] internal sealed class BridgeProposal
    {
        public string id, title, status, createdAt, message;
        public BridgeChange[] changes;
        public List<BridgeBackup> backups = new List<BridgeBackup>();
    }
    [Serializable] internal sealed class BridgeBackup
    {
        public string kind, path, beforeHash, afterHash, bytesBase64, objectId, propertyPath, oldValue, newValue;
        public bool existed;
    }
    [Serializable] internal sealed class ProposalSummary { public string id, title, status, createdAt, message; public int changeCount; }
    [Serializable] internal sealed class ProposalList { public List<ProposalSummary> proposals = new List<ProposalSummary>(); }
    [Serializable] internal sealed class SimpleResult { public string status, message; }
    [Serializable] internal sealed class FileInfoResult { public string path, sha256, content; public int bytes; }
    [Serializable] internal sealed class AssetEntry { public string path, objectId, type; }
    [Serializable] internal sealed class AssetList { public List<AssetEntry> assets = new List<AssetEntry>(); public bool truncated; }
    [Serializable] internal sealed class SceneEntry { public string name, path; public bool dirty; }
    [Serializable] internal sealed class ProjectInfo
    {
        public string projectName, unityVersion, sessionId;
        public bool compiling, playing, directApply;
        public List<string> readRoots, writeRoots, allowedMenus;
        public List<SceneEntry> scenes = new List<SceneEntry>();
    }
    [Serializable] internal sealed class ObjectEntry { public string id, name, type; }
    [Serializable] internal sealed class NodeEntry
    {
        public string id, parentId, name, scenePath;
        public bool active;
        public List<ObjectEntry> components = new List<ObjectEntry>();
    }
    [Serializable] internal sealed class HierarchyResult { public List<NodeEntry> nodes = new List<NodeEntry>(); public bool truncated; }
    [Serializable] internal sealed class SelectionResult { public List<ObjectEntry> objects = new List<ObjectEntry>(); }
    [Serializable] internal sealed class PropertyEntry { public string path, type, value; public bool editable; }
    [Serializable] internal sealed class InspectorResult
    {
        public string objectId, name, type;
        public List<PropertyEntry> properties = new List<PropertyEntry>();
        public List<ObjectEntry> components = new List<ObjectEntry>();
        public bool truncated;
    }
    [Serializable] internal sealed class LogEntry { public string time, type, message, stack; }
    [Serializable] internal sealed class LogList { public List<LogEntry> entries = new List<LogEntry>(); }
}
