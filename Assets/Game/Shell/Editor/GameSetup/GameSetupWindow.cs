using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Bootstrap;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Tools > Unity Architect > Game Setup: lists what a game can copy from its template, examples and the shell,
    /// with each source's state, and creates the missing copies the user picks. Replace, Link and Copy Again act on
    /// one row at a time and ask first; nothing ever writes over a file the game's record does not list.
    /// </summary>
    internal sealed partial class GameSetupWindow : EditorWindow
    {
        private string _game;
        private List<GameSetupRow> _rows = new List<GameSetupRow>();
        private readonly List<string> _report = new List<string>();
        private Vector2 _scroll;

        [MenuItem("Tools/Unity Architect/Game Setup")]
        public static void Open()
        {
            GetWindow<GameSetupWindow>("Game Setup").Show();
        }

        private void OnEnable()
        {
            _game = string.IsNullOrEmpty(_game) ? GuessGame() : _game;
            Reload();
        }

        private static string GuessGame()
        {
            return GameFeatureProjectBuildValidator.FindFeatureSetPaths()
                .Where(path => AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path)?.Layer == GameFeatureLayer.Game)
                .Select(GameFeatureProjects.ProjectOf).FirstOrDefault(project => project != null && project != "Shell");
        }

        private void Reload()
        {
            if (!IsGameName(_game))
            {
                _rows = new List<GameSetupRow>();
                return;
            }

            GameSetupRecord record = AssetDatabase.LoadAssetAtPath<GameSetupRecord>(GameSetupPlanner.RecordPath(_game));
            GameFeatureSet featureSet = GameSetupWiring.FindGameFeatureSet(_game);
            List<GameSetupSource> sources = GameSetupSources.Find(GameFeatureProjectBuildValidator.FindFeatureSetPaths(),
                _game);
            _rows = GameSetupPlanner.Plan(sources, _game, record, featureSet != null ? featureSet.Configs : null);
        }

        internal static bool IsGameName(string game)
        {
            return !string.IsNullOrEmpty(game) && game != "Shell" && char.IsUpper(game[0]) &&
                   game.All(char.IsLetterOrDigit);
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string game = EditorGUILayout.TextField("Game", _game);
                if (game != _game)
                {
                    _game = game;
                    Reload();
                }

                if (GUILayout.Button("Refresh", GUILayout.Width(70)))
                {
                    Reload();
                }
            }

            if (!IsGameName(_game))
            {
                EditorGUILayout.HelpBox("Type the game's folder name under Assets/Game, in PascalCase.",
                    MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawSamples();
            foreach (IGrouping<string, GameSetupRow> group in _rows.GroupBy(row => row.Source.Label))
            {
                DrawGroup(group);
            }

            DrawReport();
            EditorGUILayout.EndScrollView();
            int count = GameSetupPlanner.ToCreate(_rows).Count;
            using (new EditorGUI.DisabledScope(count == 0))
            {
                if (GUILayout.Button($"Create {count} Missing Copies", GUILayout.Height(28)))
                {
                    CreateSelected();
                }
            }
        }

        private void DrawGroup(IGrouping<string, GameSetupRow> group)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(group.Key, EditorStyles.boldLabel);
            foreach (GameSetupRow row in group)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(row.State != GameSetupState.Missing))
                    {
                        row.Selected = EditorGUILayout.ToggleLeft(row.Source.Name, row.Selected, GUILayout.Width(260));
                    }

                    EditorGUILayout.LabelField(row.State.ToString(), GUILayout.Width(110));
                    EditorGUILayout.LabelField(new GUIContent(row.CopyPath, row.Source.Path));
                    DrawRowAction(row);
                }
            }
        }

        private void DrawRowAction(GameSetupRow row)
        {
            switch (row.State)
            {
                case GameSetupState.TemplateUpdated:
                case GameSetupState.BothChanged:
                    if (GUILayout.Button("Replace", GUILayout.Width(80)))
                    {
                        ReplaceRow(row);
                    }

                    break;
                case GameSetupState.CopyDeleted:
                    if (GUILayout.Button("Copy Again", GUILayout.Width(80)))
                    {
                        Run(() => GameSetupCopier.CopyAgain(row, _rows, _game, LoadRecord()), new[] { row });
                    }

                    break;
                case GameSetupState.NameTaken:
                case GameSetupState.GameHasOwn:
                    if (GUILayout.Button("Link…", GUILayout.Width(80)))
                    {
                        LinkRow(row);
                    }

                    break;
                default:
                    GUILayout.Space(84);
                    break;
            }
        }

        private void DrawReport()
        {
            if (_report.Count > 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(string.Join("\n", _report), MessageType.None);
            }
        }

        private void CreateSelected()
        {
            List<GameSetupRow> chosen = GameSetupPlanner.ToCreate(_rows);
            var preview = new StringBuilder($"Game Setup will create {chosen.Count} files:\n\n");
            foreach (GameSetupRow row in chosen.Take(30))
            {
                preview.AppendLine(row.CopyPath);
            }

            if (chosen.Count > 30)
            {
                preview.AppendLine($"… and {chosen.Count - 30} more");
            }

            preview.AppendLine("\nNo existing file is changed except the game's feature set, Addressables manifest " +
                               "and setup record, which only gain entries.");
            if (EditorUtility.DisplayDialog("Create Copies", preview.ToString(), "Create", "Cancel"))
            {
                Run(() => GameSetupCopier.Create(_rows, _game, LoadRecord()), chosen);
            }
        }

        private void ReplaceRow(GameSetupRow row)
        {
            GameSetupGitState git = GameSetupGit.Check(row.CopyPath);
            if (git == GameSetupGitState.Dirty)
            {
                EditorUtility.DisplayDialog("Replace", $"{row.CopyPath} has changes git does not hold. Commit or " +
                    "discard them first, so Replace cannot lose them.", "OK");
                return;
            }

            string warning = row.State == GameSetupState.BothChanged
                ? "The game edited this copy too: Replace drops those edits."
                : "The game did not edit this copy.";
            if (git == GameSetupGitState.Unknown)
            {
                warning += "\nGit could not tell whether the copy is committed.";
            }

            if (EditorUtility.DisplayDialog("Replace", $"Write {row.Source.Path} over {row.CopyPath}?\n\n{warning}\n" +
                    "The copy keeps its GUID, so references to it still hold.", "Replace", "Cancel"))
            {
                Run(() => GameSetupCopier.Replace(row, _rows, _game, LoadRecord()), Array.Empty<GameSetupRow>());
            }
        }

        private void LinkRow(GameSetupRow row)
        {
            string picked = EditorUtility.OpenFilePanel("Link the game's copy of " + row.Source.Name,
                $"Assets/Game/{_game}", System.IO.Path.GetExtension(row.Source.Path).TrimStart('.'));
            string assetPath = string.IsNullOrEmpty(picked) ? null : FileUtil.GetProjectRelativePath(picked);
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            if (GameFeatureProjects.ProjectOf(assetPath) != _game)
            {
                EditorUtility.DisplayDialog("Link", $"{assetPath} is not inside Assets/Game/{_game}.", "OK");
                return;
            }

            Run(() => GameSetupCopier.Link(row, assetPath, LoadRecord(), _game), Array.Empty<GameSetupRow>());
        }

        private GameSetupRecord LoadRecord()
        {
            return AssetDatabase.LoadAssetAtPath<GameSetupRecord>(GameSetupPlanner.RecordPath(_game));
        }

        private void Run(Action action, IReadOnlyList<GameSetupRow> wire)
        {
            _report.Clear();
            try
            {
                action();
                _report.Add("Done.");
            }
            catch (Exception exception)
            {
                _report.Add("Nothing was written: " + exception.Message);
                Debug.LogException(exception);
                Reload();
                return;
            }

            try
            {
                _report.AddRange(GameSetupWiring.Wire(wire, _game, LoadRecord()));
                AssetDatabase.SaveAssets();
            }
            catch (Exception exception)
            {
                _report.Add("The copies were made, but wiring them failed: " + exception.Message);
                Debug.LogException(exception);
            }

            Reload();
        }
    }
}
