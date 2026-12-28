using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    internal sealed class GameCreatePanel
    {
        private const string NoExample = "Empty game";

        private readonly List<GameContentSample> _samples = GameContentSamples.Find();
        private int _example;

        internal bool HasSamples => _samples.Count > 0;

        internal string TitleOf(string folder, string name)
        {
            GameContentSample found = _samples.FirstOrDefault(sample => sample.Folder == folder);
            return found == null ? name : GameContentSamples.TitleOf(found, _samples);
        }

        internal void Draw(string game)
        {
            List<GameContentSample> examples = _samples.Where(sample => sample.IsExample).ToList();
            string[] choices = new[] { NoExample }
                .Concat(examples.Select(sample => GameContentSamples.TitleOf(sample, _samples))).ToArray();
            _example = EditorGUILayout.Popup("Start from", Math.Min(_example, choices.Length - 1), choices);
            string example = _example == 0 ? null : examples[_example - 1].Name;
            string problem = GameCreator.FindProblem(game, example, _samples);
            using (new EditorGUI.DisabledScope(problem != null))
            {
                if (GUILayout.Button("Create Game", GUILayout.Height(32)))
                {
                    GameCreator.Create(game, example, _samples);
                    GUIUtility.ExitGUI();
                }
            }

            if (problem != null)
            {
                EditorGUILayout.HelpBox(problem, MessageType.Info);
            }

            if (GameCreator.Report.Length > 0)
            {
                EditorGUILayout.HelpBox(GameCreator.Report, MessageType.None);
            }
        }
    }
}
