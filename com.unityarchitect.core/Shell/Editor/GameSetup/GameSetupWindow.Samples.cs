using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Game.Editor
{
    /// <summary>
    /// The samples of every installed package, each with Import And Move: Package Manager imports the sample into
    /// Assets/Samples and <see cref="GameSampleMove"/> moves it into the game, so the game owns the scenes, prefabs
    /// and configs a package ships as a sample while the package keeps the scripts.
    /// </summary>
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

            List<Sample> samples = PackageInfo.GetAllRegisteredPackages()
                .SelectMany(package => Sample.FindByPackage(package.name, package.version))
                .ToList();
            if (samples.Count == 0)
            {
                EditorGUILayout.HelpBox("No installed package ships samples.", MessageType.None);
                return;
            }

            foreach (Sample sample in samples)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent(sample.displayName, sample.description));
                    if (GUILayout.Button("Import And Move", GUILayout.Width(130)) && EditorUtility.DisplayDialog(
                            "Import And Move", $"Import the sample '{sample.displayName}' and move it into " +
                            $"Assets/Game/{_game}? A file the game already has stays in Assets/Samples.", "Move",
                            "Cancel"))
                    {
                        ImportAndMove(sample);
                    }
                }
            }
        }

        private void ImportAndMove(Sample sample)
        {
            if (!sample.Import(Sample.ImportOptions.OverridePreviousImports | Sample.ImportOptions.HideImportWindow))
            {
                _report.Add($"Could not import the sample '{sample.displayName}'.");
                return;
            }

            AssetDatabase.Refresh();
            string root = "Assets" + Path.GetFullPath(sample.importPath).Replace('\\', '/')
                .Substring(Path.GetFullPath(Application.dataPath).Replace('\\', '/').Length);
            GameSampleMove.Result result = GameSampleMove.Move(root, $"Assets/Game/{_game}");
            _report.AddRange(AddressablesSync.Sync());
            _report.Add($"{sample.displayName}: moved {result.Moved.Count} assets into Assets/Game/{_game}.");
            _report.AddRange(result.Kept.Select(path => $"  kept in the sample (the game has its own): {path}"));
            Reload();
        }
    }
}
