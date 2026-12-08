using UnityEditor;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// A foldout that lists, for a range of player levels, which catalog level and address each one plays, so loop
    /// and shuffle settings can be checked before shipping. Owned by the catalog inspector; editor main thread only.
    /// </summary>
    internal sealed class LevelCatalogPreview
    {
        private const int MaxRows = 200;
        private readonly LevelCatalog _catalog;
        private bool _open;
        private int _from = 1;
        private int _to = 40;
        private Vector2 _scroll;

        public LevelCatalogPreview(LevelCatalog catalog)
        {
            _catalog = catalog;
        }

        public void Draw()
        {
            _open = EditorGUILayout.Foldout(_open, "Preview: player level → catalog level", true);
            if (!_open)
            {
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _from = Mathf.Max(1, EditorGUILayout.IntField("From", _from));
                _to = Mathf.Clamp(EditorGUILayout.IntField("To", _to), _from, _from + MaxRows - 1);
            }

            if (_catalog.Count == 0)
            {
                EditorGUILayout.HelpBox("The catalog has no levels.", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MaxHeight(300f));
            for (int number = _from; number <= _to; number++)
            {
                EditorGUILayout.LabelField($"Level {number}", Describe(number));
            }

            EditorGUILayout.EndScrollView();
        }

        private string Describe(int number)
        {
            if (!_catalog.Has(number))
            {
                return "— campaign ended (no loop)";
            }

            try
            {
                int catalogNumber = _catalog.IndexOf(number) + 1;
                string address = _catalog.AddressAt(catalogNumber);
                string missing = LevelEditorActions.PrefabAt(address) == null ? "  ✖ missing" : string.Empty;
                return $"#{catalogNumber}  {address}{missing}";
            }
            catch (System.FormatException)
            {
                return "invalid address format";
            }
        }
    }
}
