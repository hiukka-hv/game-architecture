using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityLiveBridge.Editor
{
    /// <summary>Run on the real Unity Editor; only temporary fixtures are modified.</summary>
    internal static class BridgeSelfChecks
    {
        [MenuItem("Tools/Unity Live Bridge/Run Self Checks")]
        public static void Run()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run in idle Edit Mode.");
            Require(BridgePaths.Within("Assets/ScopeFixture/UI", "Assets/ScopeFixture"), "Subfolder match");
            Require(!BridgePaths.Within("Assets/ScopeFixtureOther", "Assets/ScopeFixture"), "Sibling exclusion");
            Fault(() => BridgePaths.Normalize("Assets/ScopeFixture/../Other"), "invalid_path");
            Fault(() => BridgePaths.Normalize("/etc/passwd"), "invalid_path");
            Fault(() => BridgePaths.Check("Assets/UnityLiveBridge/Editor/BridgeHost.cs", true), "protected_path");
            Fault(() => BridgePaths.Check("Assets/unitylivebridge/Editor/BridgeHost.cs", true), "protected_path");
            Require(!BridgePaths.TextExtension("Assets/Test.prefab", true), "Raw prefab write exclusion");
            Require(BridgeObjects.Sensitive("config.apiKey") && BridgeObjects.Sensitive("accessToken"), "Private property exclusion");

            string root = null;
            foreach (string candidate in BridgeSettings.instance.writeRoots)
            {
                try { BridgePaths.Check(candidate, true); BridgePaths.Check(candidate, false); if (AssetDatabase.IsValidFolder(candidate)) { root = candidate; break; } }
                catch (BridgeFault) { }
            }
            if (root == null) throw new InvalidOperationException("Create a folder present in both Read and Write scopes, then rerun checks.");
            string fixture = root + "/ULB_Check_" + Guid.NewGuid().ToString("N") + ".txt";
            string full = BridgePaths.Check(fixture, true);
            try
            {
                File.WriteAllText(full, "original"); AssetDatabase.ImportAsset(fixture);
                string guid = AssetDatabase.AssetPathToGUID(fixture);
                string firstHash = BridgePaths.HashFile(full);
                string proposal = BridgeJournal.Stage(Change(fixture, firstHash, "replacement")).id;
                File.WriteAllText(full, "manual edit");
                Fault(() => BridgeJournal.Apply(proposal, true), "conflict");
                Require(File.ReadAllText(full) == "manual edit", "Conflict preserves local edit");
                File.WriteAllText(full, "original");
                BridgeJournal.Apply(proposal, true); BridgeJournal.Apply(proposal, true);
                Require(File.ReadAllText(full) == "replacement", "Apply and retry");
                Require(AssetDatabase.AssetPathToGUID(fixture) == guid, "Existing GUID preserved");
                File.WriteAllText(full, "edited after apply");
                Fault(() => BridgeJournal.Rollback(proposal, true), "conflict");
                File.WriteAllText(full, "replacement");
                BridgeJournal.Rollback(proposal, true); BridgeJournal.Rollback(proposal, true);
                Require(File.ReadAllText(full) == "original", "Rollback and retry");
                Require(AssetDatabase.AssetPathToGUID(fixture) == guid, "Rollback preserves GUID");
                AssetDatabase.DeleteAsset(fixture);
                string newProposal = BridgeJournal.Stage(Change(fixture, "MISSING", "new file")).id;
                BridgeJournal.Apply(newProposal, true);
                Require(File.Exists(full), "New file creation");
                BridgeJournal.Rollback(newProposal, true);
                Require(!File.Exists(full) && !File.Exists(full + ".meta"), "New file rollback removes generated meta");
                Debug.Log("Unity Live Bridge self checks passed: scope, file conflicts, retry, GUID preservation, rollback. Inspector/network still require their own smoke checks.");
            }
            finally
            {
                if (File.Exists(full)) AssetDatabase.DeleteAsset(fixture);
                AssetDatabase.Refresh();
            }
        }
        private static BridgeRequest Change(string path, string hash, string content)
        {
            return new BridgeRequest { title = "Bridge self-check fixture", changes = new[] { new BridgeChange { kind = "write_file", path = path, expectedHash = hash, content = content } } };
        }
        private static void Require(bool condition, string name) { if (!condition) throw new Exception("Self check failed: " + name); }
        private static void Fault(Action action, string code)
        {
            try { action(); } catch (BridgeFault error) { Require(error.Code == code, "Expected " + code + ", got " + error.Code); return; }
            throw new Exception("Self check expected failure: " + code);
        }
    }
}
