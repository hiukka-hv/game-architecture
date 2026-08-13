using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationLocalePicker : PopupWindowContent
    {
        private sealed class LocaleOption
        {
            public string Code;
            public string DisplayName;
            public string NativeName;
            public int CommonOrder = int.MaxValue;
        }

        private static readonly string[] CommonLocaleCodes =
        {
            "en",
            "vi",
            "ja",
            "ko",
            "zh-CN",
            "zh-TW",
            "fr",
            "de",
            "es",
            "pt-BR",
            "ru",
            "it",
            "id",
            "th",
            "tr",
            "pl",
            "nl",
            "ar",
            "hi"
        };

        private readonly Action<string> _onSelected;
        private readonly HashSet<string> _excludedLocales;
        private readonly List<LocaleOption> _options;
        private string _search = string.Empty;
        private Vector2 _scroll;

        public LocalizationLocalePicker(
            IReadOnlyList<string> excludedLocales,
            Action<string> onSelected)
        {
            _onSelected = onSelected ??
                          throw new ArgumentNullException(nameof(onSelected));
            _excludedLocales = new HashSet<string>(
                excludedLocales ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            _options = BuildOptions();
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(380f, 430f);
        }

        public override void OnOpen()
        {
            EditorApplication.delayCall += () =>
            {
                if (editorWindow != null)
                {
                    editorWindow.Focus();
                    editorWindow.Repaint();
                }
            };
        }

        public override void OnGUI(Rect rect)
        {
            Event current = Event.current;
            if (current.type == EventType.KeyDown &&
                current.keyCode == KeyCode.Escape)
            {
                editorWindow.Close();
                current.Use();
                return;
            }

            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField(
                "Add Language",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Search by language name or locale code.",
                EditorStyles.miniLabel);

            GUI.SetNextControlName("LocaleSearch");
            _search = EditorGUILayout.TextField(
                _search,
                EditorStyles.toolbarSearchField);
            if (current.type == EventType.Repaint &&
                string.IsNullOrEmpty(_search))
            {
                EditorGUI.FocusTextInControl("LocaleSearch");
            }

            EditorGUILayout.Space(3f);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            bool drewCommonHeader = false;
            bool drewAllHeader = false;
            int visibleCount = 0;

            for (int index = 0; index < _options.Count; index++)
            {
                LocaleOption option = _options[index];
                if (_excludedLocales.Contains(option.Code) ||
                    !MatchesSearch(option))
                {
                    continue;
                }

                if (option.CommonOrder != int.MaxValue && !drewCommonHeader)
                {
                    DrawSection("Common Languages");
                    drewCommonHeader = true;
                }
                else if (option.CommonOrder == int.MaxValue && !drewAllHeader)
                {
                    DrawSection("All Languages");
                    drewAllHeader = true;
                }

                visibleCount++;
                GUIContent content = new GUIContent(
                    $"{option.DisplayName} ({option.Code})",
                    string.IsNullOrEmpty(option.NativeName)
                        ? option.Code
                        : option.NativeName);
                if (GUILayout.Button(
                        content,
                        EditorStyles.miniButton,
                        GUILayout.Height(24f)))
                {
                    string selected = option.Code;
                    editorWindow.Close();
                    _onSelected(selected);
                    GUIUtility.ExitGUI();
                }
            }

            if (visibleCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "No available language matches this search.",
                    MessageType.Info);
            }
            EditorGUILayout.EndScrollView();
        }

        private bool MatchesSearch(LocaleOption option)
        {
            string search = _search?.Trim();
            if (string.IsNullOrEmpty(search))
            {
                return true;
            }

            return Contains(option.Code, search) ||
                   Contains(option.DisplayName, search) ||
                   Contains(option.NativeName, search);
        }

        private static bool Contains(string value, string search)
        {
            return (value?.IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private static void DrawSection(string title)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private static List<LocaleOption> BuildOptions()
        {
            Dictionary<string, LocaleOption> options =
                new Dictionary<string, LocaleOption>(
                    StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < CommonLocaleCodes.Length; index++)
            {
                string code = CommonLocaleCodes[index];
                LocaleOption option = CreateOption(code);
                option.CommonOrder = index;
                options[code] = option;
            }

            CultureInfo[] cultures = CultureInfo.GetCultures(
                CultureTypes.NeutralCultures);
            for (int index = 0; index < cultures.Length; index++)
            {
                CultureInfo culture = cultures[index];
                if (string.IsNullOrWhiteSpace(culture.Name) ||
                    options.ContainsKey(culture.Name))
                {
                    continue;
                }

                options.Add(
                    culture.Name,
                    new LocaleOption
                    {
                        Code = culture.Name,
                        DisplayName = culture.EnglishName,
                        NativeName = culture.NativeName
                    });
            }

            List<LocaleOption> result =
                new List<LocaleOption>(options.Values);
            result.Sort(CompareOptions);
            return result;
        }

        private static LocaleOption CreateOption(string code)
        {
            try
            {
                CultureInfo culture = CultureInfo.GetCultureInfo(code);
                return new LocaleOption
                {
                    Code = code,
                    DisplayName = culture.EnglishName,
                    NativeName = culture.NativeName
                };
            }
            catch (CultureNotFoundException)
            {
                return new LocaleOption
                {
                    Code = code,
                    DisplayName = GetKnownDisplayName(code),
                    NativeName = string.Empty
                };
            }
        }

        private static string GetKnownDisplayName(string code)
        {
            switch (code)
            {
                case "zh-CN":
                    return "Chinese (Simplified)";
                case "zh-TW":
                    return "Chinese (Traditional)";
                case "pt-BR":
                    return "Portuguese (Brazil)";
                default:
                    return code;
            }
        }

        private static int CompareOptions(
            LocaleOption left,
            LocaleOption right)
        {
            int common = left.CommonOrder.CompareTo(right.CommonOrder);
            if (common != 0)
            {
                return common;
            }

            int display = string.Compare(
                left.DisplayName,
                right.DisplayName,
                StringComparison.OrdinalIgnoreCase);
            return display != 0
                ? display
                : string.Compare(
                    left.Code,
                    right.Code,
                    StringComparison.OrdinalIgnoreCase);
        }
    }
}
