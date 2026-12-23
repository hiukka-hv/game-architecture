using UnityEditor;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// The loop order part of the catalog inspector: Generate Loop Order, whether the stored rounds still match the
    /// settings, and a foldout listing the rounds. Owned by the catalog inspector; editor main thread only.
    /// </summary>
    internal sealed class LevelLoopOrderView
    {
        private readonly LevelCatalog _catalog;
        private bool _open;

        public LevelLoopOrderView(LevelCatalog catalog)
        {
            _catalog = catalog;
        }

        public void Draw()
        {
            if (_catalog.LoopOrder != LevelLoopOrder.Shuffle || !_catalog.Loops)
            {
                return;
            }

            EditorGUILayout.LabelField("Loop Order", EditorStyles.boldLabel);
            if (GUILayout.Button(new GUIContent("Generate Loop Order", "Stores Loop Round Count shuffled rounds of " +
                    "levels Loop From..Level Count from Shuffle Seed. Players meet them in order, then from round 1.")))
            {
                if (_catalog.LoopRounds.Count == 0 || EditorUtility.DisplayDialog("Generate loop order",
                        "Replace the stored loop order? Players already in the loop will meet different levels.",
                        "Generate", "Cancel"))
                {
                    LevelLoopOrderGenerator.Apply(_catalog);
                }
            }

            if (_catalog.LoopRounds.Count == 0)
            {
                EditorGUILayout.HelpBox("No loop order yet. Press Generate Loop Order.", MessageType.Error);
                return;
            }

            if (!_catalog.LoopOrderMatchesSettings)
            {
                EditorGUILayout.HelpBox("Level Count, Loop From or Shuffle Seed changed since the loop order was " +
                    "generated. Keep it so players keep their levels, or generate again.", MessageType.Warning);
            }

            _open = EditorGUILayout.Foldout(_open, $"{_catalog.LoopRounds.Count} rounds", true);
            if (!_open)
            {
                return;
            }

            for (int round = 0; round < _catalog.LoopRounds.Count; round++)
            {
                int[] levels = _catalog.LoopRounds[round].levels ?? System.Array.Empty<int>();
                EditorGUILayout.LabelField($"Round {round + 1}", string.Join(", ", levels), EditorStyles.wordWrappedLabel);
            }
        }
    }
}
