using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEngine;

namespace Game.Editor
{
    internal sealed partial class GameSetupWindow
    {
        private bool _showSamples = true;

        private void DrawSamples()
        {
            _showSamples = EditorGUILayout.Foldout(_showSamples, "Package samples", true);
            if (!_showSamples)
            {
                return;
            }

            List<Sample> samples = GameContentSamples.FindImportable();
            if (samples.Count == 0)
            {
                EditorGUILayout.HelpBox("No installed Unity Architect package ships samples.", MessageType.None);
                return;
            }

            foreach (Sample sample in samples)
            {
                string title = _createPanel.TitleOf(sample.resolvedPath, sample.displayName);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent(title, sample.description));
                    if (GUILayout.Button("Import And Move", GUILayout.Width(130)) && EditorUtility.DisplayDialog(
                            "Import And Move", $"Import the sample '{title}' and move it into " +
                            $"Assets/Game/{_game}? A file the game already has stays in Assets/Samples.", "Move",
                            "Cancel"))
                    {
                        ImportAndMove(sample, title);
                    }
                }
            }
        }

        private void ImportAndMove(Sample sample, string title)
        {
            if (!sample.Import(Sample.ImportOptions.OverridePreviousImports | Sample.ImportOptions.HideImportWindow))
            {
                _report.Add($"Could not import the sample '{title}'.");
                return;
            }

            AssetDatabase.Refresh();
            string root = "Assets" + Path.GetFullPath(sample.importPath).Replace('\\', '/')
                .Substring(Path.GetFullPath(Application.dataPath).Replace('\\', '/').Length);
            GameSampleMove.Result result = GameSampleMove.Move(root, $"Assets/Game/{_game}");
            _report.AddRange(AddressablesSync.Sync());
            _report.Add($"{title}: moved {result.Moved.Count} assets into Assets/Game/{_game}.");
            _report.AddRange(result.Kept.Select(path => $"  kept in the sample (the game has its own): {path}"));
            Reload();
        }
    }
}
