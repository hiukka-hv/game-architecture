using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    internal sealed class UGuiPrefabApplyCommand : IUnityAutomationCommand
    {
        public string Name => "prefab.apply";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            bool creating = arguments.create || !string.IsNullOrEmpty(arguments.variantOf);
            string problem = creating
                ? UnityAutomationAssetPaths.ValidateNew(arguments.prefab, ".prefab", arguments.createFolders)
                : AssetDatabase.LoadAssetAtPath<GameObject>(arguments.prefab) == null
                    ? $"No prefab at '{arguments.prefab}'; pass create to make one."
                    : null;
            if (problem != null)
            {
                return UnityAutomationCommandResult.Fail(problem);
            }

            using var target = new EditedPrefab(arguments, creating);
            if (target.Problem != null)
            {
                return UnityAutomationCommandResult.Fail(target.Problem);
            }

            List<UGuiRuleFinding> before = creating ? new List<UGuiRuleFinding>() : Check(target.Root);
            UGuiPrefabOperation[] operations = arguments.operations ?? Array.Empty<UGuiPrefabOperation>();
            for (int index = 0; index < operations.Length; index++)
            {
                problem = UGuiPrefabOperations.Apply(target.Root, operations[index], arguments.prefab);
                if (problem != null)
                {
                    return UnityAutomationCommandResult.Fail(
                        $"Operation {index + 1} ({operations[index]?.op}): {problem} Nothing was saved.");
                }
            }

            List<UGuiRuleFinding> after = Check(target.Root);
            if (!target.Save(arguments.prefab))
            {
                return UnityAutomationCommandResult.Fail($"Unity could not save '{arguments.prefab}'.");
            }

            return Report(arguments, creating, operations.Length, before, after);
        }

        private static List<UGuiRuleFinding> Check(GameObject root) => UGuiPrefabRules.Check(root).ToList();

        private static UnityAutomationCommandResult Report(Arguments arguments, bool created, int operations,
            List<UGuiRuleFinding> before, List<UGuiRuleFinding> after)
        {
            var known = new HashSet<string>(before.Select(Key));
            var output = new Output
            {
                prefab = arguments.prefab,
                guid = AssetDatabase.AssetPathToGUID(arguments.prefab),
                created = created,
                variantOf = arguments.variantOf,
                operations = operations,
                newFindings = after.Where(finding => !known.Contains(Key(finding))).ToList(),
                remainingFindings = after.Where(finding => known.Contains(Key(finding))).ToList()
            };
            string json = JsonUtility.ToJson(output);
            string verb = created ? "Created" : "Changed";
            string summary = $"{verb} '{arguments.prefab}' with {operations} operations; " +
                             $"{output.remainingFindings.Count} findings were there before";
            return output.newFindings.Count == 0
                ? UnityAutomationCommandResult.Pass(summary + ", none is new.", json)
                : UnityAutomationCommandResult.Fail(
                    summary + $", {output.newFindings.Count} are new; fix them with more operations.", json);
        }

        private static string Key(UGuiRuleFinding finding) => $"{finding.code}|{finding.path}|{finding.issue}";

        private sealed class EditedPrefab : IDisposable
        {
            private readonly bool _loaded;
            private Scene _scene;

            public EditedPrefab(Arguments arguments, bool creating)
            {
                if (!creating)
                {
                    Root = PrefabUtility.LoadPrefabContents(arguments.prefab);
                    _loaded = true;
                    return;
                }

                _scene = EditorSceneManager.NewPreviewScene();
                string name = Path.GetFileNameWithoutExtension(arguments.prefab);
                if (string.IsNullOrEmpty(arguments.variantOf))
                {
                    Root = arguments.ui ? new GameObject(name, typeof(RectTransform)) : new GameObject(name);
                    SceneManager.MoveGameObjectToScene(Root, _scene);
                    return;
                }

                var source = AssetDatabase.LoadAssetAtPath<GameObject>(arguments.variantOf);
                if (source == null)
                {
                    Problem = $"No prefab at '{arguments.variantOf}' to make a Variant of.";
                    return;
                }

                Root = (GameObject)PrefabUtility.InstantiatePrefab(source, _scene);
                Root.name = name;
            }

            public GameObject Root { get; }

            public string Problem { get; }

            public bool Save(string path)
            {
                UnityAutomationAssetPaths.CreateFolders(UnityAutomationAssetPaths.FolderOf(path));
                PrefabUtility.SaveAsPrefabAsset(Root, path, out bool success);
                return success;
            }

            public void Dispose()
            {
                if (_loaded)
                {
                    PrefabUtility.UnloadPrefabContents(Root);
                }
                else if (_scene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(_scene);
                }
            }
        }

        [Serializable]
        private sealed class Arguments
        {
            public string prefab;
            public bool create;
            public bool ui;
            public string variantOf;
            public bool createFolders;
            public UGuiPrefabOperation[] operations;
        }

        [Serializable]
        private sealed class Output
        {
            public string prefab;
            public string guid;
            public bool created;
            public string variantOf;
            public int operations;
            public List<UGuiRuleFinding> newFindings;
            public List<UGuiRuleFinding> remainingFindings;
        }
    }
}
