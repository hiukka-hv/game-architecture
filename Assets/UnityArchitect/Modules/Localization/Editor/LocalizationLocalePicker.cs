using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationLocalePicker : PopupWindowContent
    {
        private const string SearchControlName = "LocaleSearch";

        private sealed class LocaleOption
        {
            public string Code;
            public string DisplayName;
            public string NativeName;
            public int CommonOrder = int.MaxValue;
            public GUIContent Primary;
            public GUIContent Secondary;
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
        private readonly EditorUiList.SearchFilter<LocaleOption> _filter;
        private string _search = string.Empty;
        private Vector2 _scroll;
        private bool _focusSearchPending = true;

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
            _filter = new EditorUiList.SearchFilter<LocaleOption>(MatchesSearch);
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(380f, 430f);
        }

        public override void OnOpen()
        {
            _focusSearchPending = true;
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

            if (_focusSearchPending &&
                current.rawType == EventType.MouseDown)
            {
                _focusSearchPending = false;
            }

            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField(
                "Add Language",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Search by language name or locale code.",
                EditorStyles.miniLabel);

            using (EditorUiProperty.AuthoringBusyScope())
            {
                GUI.SetNextControlName(SearchControlName);
                _search = EditorGUILayout.TextField(
                    _search,
                    EditorStyles.toolbarSearchField);
                if (GUI.enabled &&
                    _focusSearchPending &&
                    current.type == EventType.Repaint)
                {
                    EditorGUI.FocusTextInControl(SearchControlName);
                    _focusSearchPending = false;
                    editorWindow?.Repaint();
                }

                EditorGUILayout.Space(3f);
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                bool drewCommonHeader = false;
                bool drewAllHeader = false;
                int visibleCount = 0;

                IReadOnlyList<int> visible =
                    _filter.GetVisibleIndices(_options, _search);
                for (int visibleIndex = 0;
                     visibleIndex < visible.Count;
                     visibleIndex++)
                {
                    LocaleOption option = _options[visible[visibleIndex]];

                    if (option.CommonOrder != int.MaxValue && !drewCommonHeader)
                    {
                        DrawSection("Common Languages");
                        drewCommonHeader = true;
                    }
                    else if (option.CommonOrder == int.MaxValue &&
                             !drewAllHeader)
                    {
                        DrawSection("All Languages");
                        drewAllHeader = true;
                    }

                    visibleCount++;
                    if (EditorUiList.SelectableRow(
                            option.Primary,
                            option.Secondary,
                            null,
                            false))
                    {
                        Select(option.Code);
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
        }

        private bool MatchesSearch(LocaleOption option, string search)
        {
            if (_excludedLocales.Contains(option.Code))
            {
                return false;
            }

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
            for (int index = 0; index < result.Count; index++)
            {
                LocaleOption option = result[index];
                string native = string.IsNullOrEmpty(option.NativeName)
                    ? option.Code
                    : option.NativeName;
                option.Primary = new GUIContent(
                    option.DisplayName,
                    $"{option.DisplayName} ({option.Code}) · {native}");
                option.Secondary = new GUIContent(
                    string.Equals(
                        native,
                        option.DisplayName,
                        StringComparison.OrdinalIgnoreCase)
                        ? option.Code
                        : $"{option.Code} · {native}",
                    native);
            }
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

        private void Select(string value)
        {
            if (IsAuthoringBusy())
            {
                return;
            }

            _onSelected(value);
            editorWindow.Close();
            GUIUtility.ExitGUI();
        }

        private static bool IsAuthoringBusy() =>
            EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling ||
            EditorApplication.isUpdating;
    }
}
