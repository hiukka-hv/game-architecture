using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Bootstrap;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    [InitializeOnLoad]
    internal static class GameCreator
    {
        private const string PendingKey = "UnityArchitect.GameCreator.Pending";
        private const string ReportKey = "UnityArchitect.GameCreator.Report";
        private const string ExampleScene = "Gameplay";

        static GameCreator()
        {
            if (IsPending)
            {
                EditorApplication.update += FinishWhenCompiled;
            }
        }

        internal static bool IsPending => PendingGame.Length > 0;

        internal static string Report => SessionState.GetString(ReportKey, string.Empty);

        private static string PendingGame => SessionState.GetString(PendingKey, string.Empty);

        internal static string FindProblem(string game, string example, IReadOnlyList<GameContentSample> samples,
            IReadOnlyList<string> featureSetPaths, Func<string, GameFeatureLayer> layerOf)
        {
            if (!GameSetupWindow.IsGameName(game))
            {
                return "Type the game's name in PascalCase, such as FruitMatch. It names the folder under Assets/Game.";
            }

            if (samples.Count == 0)
            {
                return "No installed Unity Architect package ships content to create a game from.";
            }

            if (!string.IsNullOrEmpty(example) && !samples.Any(sample => sample.IsExample && sample.Name == example))
            {
                return $"No installed package has an example named {example}.";
            }

            string other = featureSetPaths.Select(GameFeatureProjects.ProjectOf)
                .FirstOrDefault(project => project != null && project != game);
            if (other != null)
            {
                return $"This project already holds {other}; a repository holds one game.";
            }

            return featureSetPaths.Any(path => GameFeatureProjects.ProjectOf(path) == game &&
                                               layerOf(path) == GameFeatureLayer.Game)
                ? $"{game} is already created. Bring in single files under Advanced."
                : null;
        }

        internal static string FindProblem(string game, string example, IReadOnlyList<GameContentSample> samples)
        {
            if (IsPending)
            {
                return $"{PendingGame} is being finished; Unity has to compile its scripts first.";
            }

            return EditorApplication.isPlayingOrWillChangePlaymode
                ? "Leave Play Mode first."
                : FindProblem(game, example, samples, GameFeatureProjectBuildValidator.FindFeatureSetPaths(),
                    path => AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path).Layer);
        }

        internal static void Create(string game, string example, IReadOnlyList<GameContentSample> samples)
        {
            string problem = FindProblem(game, example, samples);
            if (problem != null)
            {
                throw new InvalidOperationException(problem);
            }

            var report = new List<string>();
            CopyContent(game, example, samples, report);
            SessionState.SetString(ReportKey, string.Join("\n", report));
            SessionState.SetString(PendingKey, game);
            EditorApplication.update += FinishWhenCompiled;
            AssetDatabase.Refresh();
        }

        internal static void CopyContent(string game, string example, IReadOnlyList<GameContentSample> samples,
            List<string> report)
        {
            string gameFolder = "Assets/Game/" + game;
            var copy = new GameContentCopy();
            try
            {
                foreach (GameContentSample sample in samples.Where(sample => !sample.IsExample || sample.Name == example))
                {
                    int before = copy.Copied;
                    copy.Add(sample.Folder, sample.IsExample ? $"{gameFolder}/{ExampleScene}/{sample.Name}" : gameFolder);
                    report.Add($"{GameContentSamples.TitleOf(sample, samples)}: {copy.Copied - before} files");
                }
            }
            catch
            {
                copy.Undo();
                throw;
            }

            report.AddRange(copy.Kept.Select(path => $"  already in the project, left alone: {path}"));
        }

        internal static void SetUpFeatureSet(string game, List<string> report)
        {
            string target = GameSetupWiring.FeatureSetPath(game);
            string example = GameFeatureProjectBuildValidator.FindFeatureSetPaths()
                .Where(path => GameFeatureProjects.ProjectOf(path) == game)
                .FirstOrDefault(path => AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path).Layer ==
                                        GameFeatureLayer.Example);
            if (example == null)
            {
                GameSetupWiring.CreateFeatureSet(game, report);
                return;
            }

            GameSampleMove.EnsureFolder(Path.GetDirectoryName(target)?.Replace('\\', '/'));
            string error = AssetDatabase.MoveAsset(example, target);
            if (!string.IsNullOrEmpty(error))
            {
                throw new InvalidOperationException(error);
            }

            Set(AssetDatabase.LoadAssetAtPath<GameFeatureSet>(target),
                "layer", property => property.intValue = (int)GameFeatureLayer.Game);
            string emptied = Path.GetDirectoryName(example)?.Replace('\\', '/');
            if (AssetDatabase.FindAssets(string.Empty, new[] { emptied }).Length == 0)
            {
                AssetDatabase.DeleteAsset(emptied);
            }

            foreach (AddressablesManifest manifest in AddressablesSync.FindManifests().Where(found => found.Examples &&
                         GameFeatureProjects.ProjectOf(AssetDatabase.GetAssetPath(found)) == game))
            {
                Set(manifest, "examples", property => property.boolValue = false);
            }

            report.Add("Feature set: " + target);
        }

        internal static RenderPipelineAsset FindRenderPipeline(string gameFolder)
        {
            return AssetDatabase.FindAssets("t:" + nameof(RenderPipelineAsset), new[] { gameFolder })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>)
                .FirstOrDefault(asset => asset != null);
        }

        private static void Set(UnityEngine.Object asset, string field, Action<SerializedProperty> write)
        {
            using (var serialized = new SerializedObject(asset))
            {
                write(serialized.FindProperty(field));
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssetIfDirty(asset);
        }

        private static void FinishWhenCompiled()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            EditorApplication.update -= FinishWhenCompiled;
            var report = new List<string> { Report };
            if (EditorUtility.scriptCompilationFailed)
            {
                // The next successful compile reloads the domain, and the static constructor resumes.
                report.Add("Stopped: scripts do not compile. Fix the Console's errors; the setup then continues.");
                SessionState.SetString(ReportKey, string.Join("\n", report));
                return;
            }

            string game = PendingGame;
            SessionState.EraseString(PendingKey);
            try
            {
                SetUpFeatureSet(game, report);
                ShellProjectSetup.AddBootstrapScene(report);
                SetUpProject(game, report);
                report.AddRange(AddressablesSync.Sync().Count == 0
                    ? new[] { "Addressables already match" }
                    : new[] { "Addressables synced" });
                AssetDatabase.SaveAssets();
                report.Add($"{game} is ready. Press Play.");
            }
            catch (Exception exception)
            {
                report.Add("Not finished: " + exception.Message + " Press Create Game again after fixing it.");
                Debug.LogException(exception);
            }

            SessionState.SetString(ReportKey, string.Join("\n", report));
        }

        private static void SetUpProject(string game, List<string> report)
        {
            if (GraphicsSettings.defaultRenderPipeline == null)
            {
                RenderPipelineAsset pipeline = FindRenderPipeline("Assets/Game/" + game);
                GraphicsSettings.defaultRenderPipeline = pipeline;
                report.Add(pipeline != null
                    ? "Render pipeline: " + AssetDatabase.GetAssetPath(pipeline)
                    : "Render pipeline: none. Install com.unity.render-pipelines.universal and assign the game's asset.");
            }

            if (!PlayerSettings.runInBackground)
            {
                PlayerSettings.runInBackground = true;
                report.Add("Run In Background on, so Play Mode keeps running while another window is in front");
            }
        }
    }
}
