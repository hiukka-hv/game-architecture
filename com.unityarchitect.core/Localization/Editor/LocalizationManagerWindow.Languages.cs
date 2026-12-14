using System;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    public sealed partial class LocalizationManagerWindow : EditorWindow
    {
        private static readonly GUIContent LanguageHeaderContent = new GUIContent(
            "Display Name", "Shown to players in language pickers. Leave empty to use the culture name.");
        private static GUIStyle _centeredHeader;

        private void DrawLanguagesTab()
        {
            EditorUiPage.Hint("Every language listed here is available to the app and to every translation key.");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Add",
                        EditorUiMetrics.StandardActionWidth,
                        "Add a language from the locale picker."))
                {
                    PopupWindow.Show(
                        GUILayoutUtility.GetLastRect(),
                        new LocalizationLocalePicker(
                            _document.GetLocaleNames(),
                            locale =>
                            {
                                if (this != null)
                                {
                                    AddLocale(locale);
                                }
                            }));
                }

                    if (EditorUiLayout.CompactButton(
                        _showCustomLocale
                            ? "Hide"
                            : "Custom",
                        EditorUiMetrics.StandardActionWidth,
                        "Show or hide custom locale entry."))
                {
                    _showCustomLocale = !_showCustomLocale;
                }
            }

            if (_showCustomLocale)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        _customLocale = EditorGUILayout.TextField("Locale Code", _customLocale);
                        using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_customLocale)))
                        {
                            if (EditorUiLayout.CompactButton("Add", 56f))
                            {
                                AddLocale(_customLocale);
                            }
                        }
                    }

                    string custom = _customLocale?.Trim();
                    if (!string.IsNullOrEmpty(custom) &&
                        !IsKnownCulture(custom))
                    {
                        EditorGUILayout.HelpBox(
                            "This custom locale is valid for project-defined " +
                            "content, but formatting will use invariant " +
                            "culture and Google Translation may reject it.",
                            MessageType.Warning);
                    }
                }
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _languageScroll = EditorGUILayout.BeginScrollView(_languageScroll);
            _localeList?.DoLayoutList();
            EditorGUILayout.EndScrollView();
        }

        private void RebuildLocaleList()
        {
            if (_document == null)
            {
                _localeList = null;
                _localeNames = Array.Empty<string>();
                return;
            }

            _localeNames = _document.GetLocaleNames();
            _localeList = new ReorderableList(
                _document.Locales,
                typeof(LocalizationEditorLocale),
                true,
                true,
                false,
                false)
            {
                elementHeight = EditorGUIUtility.singleLineHeight + 6f,
                drawHeaderCallback = DrawLocaleHeader,
                drawElementCallback = DrawLocaleRow,
                onReorderCallback = _ =>
                {
                    _status = "Language order changed in memory.";
                    _document.Touch();
                    _localeNames = _document.GetLocaleNames();
                    RebuildKeyRows();
                    RefreshDirtyState();
                }
            };
        }

        private static void DrawLocaleHeader(Rect rect)
        {
            // Rows start after the drag handle; the header has to start at the same place.
            rect.xMin += ReorderableList.Defaults.dragHandleWidth - ReorderableList.Defaults.padding;
            GetLocaleColumnRects(
                rect,
                out Rect localeRect,
                out Rect languageRect,
                out Rect defaultRect,
                out Rect fallbackRect,
                out Rect removeRect);
            EditorGUI.LabelField(localeRect, "Locale");
            if (languageRect.width > 0f)
            {
                EditorGUI.LabelField(languageRect, LanguageHeaderContent);
            }
            EditorGUI.LabelField(defaultRect, defaultRect.width >= 48f ? "Default" : "Def", CenteredHeader);
            EditorGUI.LabelField(fallbackRect, fallbackRect.width >= 52f ? "Fallback" : "Back", CenteredHeader);
        }

        private void DrawLocaleRow(Rect rect, int index, bool isActive, bool isFocused)
        {
            if (index < 0 || index >= _document.Locales.Count)
            {
                return;
            }

            rect.y += 3f;
            rect.height = EditorGUIUtility.singleLineHeight;
            GetLocaleColumnRects(
                rect,
                out Rect localeRect,
                out Rect languageRect,
                out Rect defaultRect,
                out Rect fallbackRect,
                out Rect removeRect);

            LocalizationEditorLocale locale = _document.Locales[index];
            EditorGUI.LabelField(localeRect, locale.Locale);
            if (languageRect.width > 0f)
            {
                DrawLocaleDisplayName(languageRect, locale);
            }

            bool isDefault = string.Equals(locale.Locale, _document.DefaultLocale, StringComparison.OrdinalIgnoreCase);
            if (EditorGUI.Toggle(CenterToggle(defaultRect), isDefault) && !isDefault)
            {
                _document.DefaultLocale = locale.Locale;
                MarkDocumentChanged();
            }

            bool isFallback = string.Equals(
                locale.Locale,
                _document.FallbackLocale,
                StringComparison.OrdinalIgnoreCase);
            if (EditorGUI.Toggle(CenterToggle(fallbackRect), isFallback) && !isFallback)
            {
                _document.FallbackLocale = locale.Locale;
                MarkDocumentChanged();
            }

            GUIContent removeContent = removeRect.width >= 60f
                ? RemoveLocaleContent
                : RemoveLocaleCompactContent;
            if (GUI.Button(removeRect, removeContent))
            {
                RemoveLocale(locale);
                GUIUtility.ExitGUI();
            }
        }

        // Empty keeps the culture name, shown as a placeholder.
        private void DrawLocaleDisplayName(Rect rect, LocalizationEditorLocale locale)
        {
            EditorGUI.BeginChangeCheck();
            string next = EditorGUI.TextField(rect, locale.DisplayName ?? string.Empty);
            if (EditorGUI.EndChangeCheck())
            {
                locale.DisplayName = next;
                ScheduleDocumentRefresh();
            }

            if (string.IsNullOrEmpty(next) && Event.current.type == EventType.Repaint)
            {
                Rect placeholder = new Rect(rect.x + 3f, rect.y, rect.width - 3f, rect.height);
                using (new EditorGUI.DisabledScope(true))
                {
                    GUI.Label(placeholder, GetLocaleDisplayName(locale.Locale));
                }
            }
        }

        private static GUIStyle CenteredHeader =>
            _centeredHeader ??= new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter };

        private static Rect CenterToggle(Rect column)
        {
            float size = EditorGUIUtility.singleLineHeight;
            return new Rect(column.x + (column.width - size) * 0.5f, column.y, size, column.height);
        }

        private static void GetLocaleColumnRects(
            Rect rect,
            out Rect localeRect,
            out Rect languageRect,
            out Rect defaultRect,
            out Rect fallbackRect,
            out Rect removeRect)
        {
            const float gap = EditorUiMetrics.SectionSpacing;
            bool showLanguage = rect.width >= 380f;
            float defaultWidth = rect.width >= 300f ? 60f : 38f;
            float fallbackWidth = rect.width >= 300f ? 60f : 42f;
            float removeWidth = rect.width >= 340f ? 64f : 42f;
            int gapCount = showLanguage ? 4 : 3;
            float availableForText = Mathf.Max(
                0f,
                rect.width - defaultWidth - fallbackWidth - removeWidth -
                gap * gapCount);
            float localeWidth = showLanguage
                ? Mathf.Min(72f, availableForText)
                : availableForText;
            float languageWidth = showLanguage
                ? Mathf.Max(0f, availableForText - localeWidth)
                : 0f;
            float x = rect.x;

            localeRect = new Rect(x, rect.y, localeWidth, rect.height);
            x += localeWidth + gap;
            languageRect = showLanguage
                ? new Rect(x, rect.y, languageWidth, rect.height)
                : new Rect(x, rect.y, 0f, rect.height);
            if (showLanguage)
            {
                x += languageWidth + gap;
            }
            defaultRect = new Rect(x, rect.y, defaultWidth, rect.height);
            x += defaultWidth + gap;
            fallbackRect = new Rect(x, rect.y, fallbackWidth, rect.height);
            x += fallbackWidth + gap;
            removeRect = new Rect(x, rect.y, removeWidth, rect.height);
        }

        private void AddLocale(string requestedLocale)
        {
            Execute(
                () =>
                {
                    string locale = requestedLocale?.Trim();
                    if (string.IsNullOrEmpty(locale) ||
                        _document.FindLocale(locale) != null)
                    {
                        throw new InvalidOperationException("New locale must be non-empty and unique.");
                    }

                    LocalizationEditorLocale added =
                        new LocalizationEditorLocale { Locale = locale };
                    _document.Locales.Add(added);
                    _customLocale = string.Empty;
                    _status = $"Locale '{locale}' added in memory.";
                });
        }

        private void RemoveLocale(LocalizationEditorLocale locale)
        {
            if (_document.Locales.Count <= 1)
            {
                _status = "At least one locale is required.";
                return;
            }
            if (string.Equals(locale.Locale, _document.FallbackLocale, StringComparison.OrdinalIgnoreCase))
            {
                _status =
                    "Choose another fallback locale before removing the " +
                    "current fallback.";
                return;
            }
            if (!EditorUtility.DisplayDialog(
                    "Remove Locale",
                    $"Remove '{locale.Locale}' and all of its values?",
                    "Remove",
                    "Cancel"))
            {
                return;
            }

            Execute(
                () =>
                {
                    string removed = locale.Locale;
                    _document.Locales.Remove(locale);
                    if (string.Equals(removed, _document.DefaultLocale, StringComparison.OrdinalIgnoreCase))
                    {
                        _document.DefaultLocale = _document.FallbackLocale;
                    }
                    if (string.Equals(removed, _translationSource, StringComparison.OrdinalIgnoreCase))
                    {
                        _translationSource = _document.FallbackLocale;
                    }
                    _status = $"Locale '{removed}' removed in memory.";
                });
        }

        private int FindLocaleIndex(string locale)
        {
            for (int index = 0; index < _document.Locales.Count; index++)
            {
                if (string.Equals(_document.Locales[index].Locale, locale, StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }
            return -1;
        }

        private static string GetLocaleDisplayName(string locale)
        {
            try
            {
                return CultureInfo.GetCultureInfo(locale).DisplayName;
            }
            catch (CultureNotFoundException)
            {
                return "Custom locale";
            }
        }

        private static bool IsKnownCulture(string locale)
        {
            try
            {
                CultureInfo.GetCultureInfo(locale);
                return true;
            }
            catch (CultureNotFoundException)
            {
                return false;
            }
        }
    }
}
