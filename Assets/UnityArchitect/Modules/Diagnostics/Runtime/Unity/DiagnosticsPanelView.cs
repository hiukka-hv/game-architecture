using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityArchitect.Core.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    // Binds DiagnosticsPanel.uxml to the host. It rebuilds the lists when the host marks the
    // view dirty and otherwise only rewrites values, so a focused field keeps its focus.
    internal sealed partial class DiagnosticsPanelView
    {
        internal const string SelectedClass = "diag-button--selected";
        internal const string WarningClass = "diag--warning";
        internal const string ErrorClass = "diag--error";

        private readonly UnityRuntimeDebugHost _host;
        private readonly VisualElement _root;
        private readonly VisualElement _launcher;
        private readonly Button _fpsButton;
        private readonly Button _errorsButton;
        private readonly VisualElement _overlay;
        private readonly VisualElement _panel;
        private readonly Label _emptyLabel;
        private readonly VisualElement _navigation;
        private readonly VisualElement _groups;
        private readonly Button _previousButton;
        private readonly Button _pageButton;
        private readonly Button _nextButton;
        private readonly VisualElement _pagePicker;
        private readonly TextField _pageSearch;
        private readonly ScrollView _pageList;
        private readonly Label _pageEmpty;
        private readonly VisualElement _pageBody;
        private readonly TextField _search;
        private readonly Label _status;
        private readonly ScrollView _content;
        private readonly Label _footer;
        private readonly VisualElement _choicePicker;
        private readonly Label _choiceTitle;
        private readonly TextField _choiceSearch;
        private readonly ScrollView _choiceList;
        private readonly Label _choiceEmpty;
        private Rect _appliedSafeArea;
        private Vector2 _appliedPanelSize;
        private bool? _appliedBusy;

        public DiagnosticsPanelView(VisualElement root, UnityRuntimeDebugHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _launcher = Require<VisualElement>("launcher");
            _fpsButton = Require<Button>("fps-button");
            _errorsButton = Require<Button>("errors-button");
            _overlay = Require<VisualElement>("overlay");
            _panel = Require<VisualElement>("panel");
            _emptyLabel = Require<Label>("empty-label");
            _navigation = Require<VisualElement>("navigation");
            _groups = Require<VisualElement>("groups");
            _previousButton = Require<Button>("previous-button");
            _pageButton = Require<Button>("page-button");
            _nextButton = Require<Button>("next-button");
            _pagePicker = Require<VisualElement>("page-picker");
            _pageSearch = Require<TextField>("page-search");
            _pageList = Require<ScrollView>("page-list");
            _pageEmpty = Require<Label>("page-empty");
            _pageBody = Require<VisualElement>("page-body");
            _search = Require<TextField>("search-field");
            _status = Require<Label>("status-label");
            _content = Require<ScrollView>("content");
            _rows = Require<VisualElement>("rows");
            _rowsEmpty = Require<Label>("rows-empty");
            _footer = Require<Label>("footer-label");
            _choicePicker = Require<VisualElement>("choice-picker");
            _choiceTitle = Require<Label>("choice-title");
            _choiceSearch = Require<TextField>("choice-search");
            _choiceList = Require<ScrollView>("choice-list");
            _choiceEmpty = Require<Label>("choice-empty");

            _pageSearch.textEdition.placeholder = "Search pages…";
            _search.textEdition.placeholder = "Search…";
            _choiceSearch.textEdition.placeholder = "Search items…";
            _fpsButton.clicked += host.OpenHub;
            _errorsButton.clicked += host.OpenErrors;
            Require<Button>("close-button").clicked += host.CloseHub;
            Require<Button>("copy-button").clicked += host.CopySelectedPageSnapshot;
            Require<Button>("reload-button").clicked += host.ReloadValues;
            Require<Button>("choice-back-button").clicked += host.CloseChoice;
            _previousButton.clicked += () => host.MovePage(-1);
            _nextButton.clicked += () => host.MovePage(1);
            _pageButton.clicked += host.TogglePagePicker;
            _search.RegisterValueChangedCallback(change => host.SetSearch(change.newValue));
            _pageSearch.RegisterValueChangedCallback(change => host.SetPageSearch(change.newValue));
            _choiceSearch.RegisterValueChangedCallback(change => host.SetChoiceSearch(change.newValue));
        }

        internal VisualElement Root => _root;

        public void Sync(bool valuesRefreshed)
        {
            ApplySafeArea();
            bool dirty = _host.ConsumeViewDirty();
            if (dirty)
            {
                Rebuild();
            }
            else if (valuesRefreshed && IsShowingRows)
            {
                RefreshRows();
            }

            if (dirty || valuesRefreshed)
            {
                SetText(_footer, _host.BuildFooterStatus());
            }

            SetText(_fpsButton, _host.FpsText);
            SetText(_errorsButton, _host.ErrorText);
            Show(_errorsButton, !string.IsNullOrEmpty(_host.ErrorText));
            if (_appliedBusy != _host.IsBusy)
            {
                _appliedBusy = _host.IsBusy;
                _navigation.SetEnabled(!_host.IsBusy);
                _pageBody.SetEnabled(!_host.IsBusy);
                _choicePicker.SetEnabled(!_host.IsBusy);
            }

            Show(_status, _host.ShowsStatus);
            SetText(_status, _host.GetStatusSummary());
            _status.EnableInClassList(ErrorClass, _host.OperationFailed);
        }

        private bool IsShowingRows =>
            _host.IsHubOpen && _host.OpenChoiceControl == null && !_host.Navigation.IsPickerOpen &&
            _host.Pages != null && _host.Pages.Count > 0;

        internal void Rebuild()
        {
            bool open = _host.IsHubOpen;
            Show(_launcher, !open && _host.ShowsLauncher);
            Show(_overlay, open);
            if (!open)
            {
                return;
            }

            DebugChoice choice = _host.OpenChoiceControl;
            Show(_panel, choice == null);
            Show(_choicePicker, choice != null);
            if (choice != null)
            {
                BuildChoicePicker(choice);
                return;
            }

            RuntimeDebugPageRegistry pages = _host.Pages;
            bool hasPages = pages != null && pages.Count > 0;
            Show(_emptyLabel, !hasPages);
            Show(_navigation, hasPages);
            bool picker = hasPages && _host.Navigation.IsPickerOpen;
            Show(_pagePicker, picker);
            Show(_pageBody, hasPages && !picker);
            if (!hasPages)
            {
                return;
            }

            BuildNavigation(pages);
            if (picker)
            {
                BuildPageList(pages);
            }
            else
            {
                _search.SetValueWithoutNotify(_host.Search);
                BuildRows(pages.GetOrCreatePage(_host.Navigation.SelectedPage));
            }
        }

        private void BuildNavigation(RuntimeDebugPageRegistry pages)
        {
            _groups.Clear();
            int selected = _host.Navigation.SelectedPage;
            DebugPageGroup selectedGroup = pages.GetGroup(selected);
            for (int index = 0; index < pages.GroupCount; index++)
            {
                DebugPageGroup group = pages.GetGroupAt(index);
                Button item = CreateItem(_groups, UnityRuntimeDebugHost.GetGroupDisplayName(group));
                item.EnableInClassList(SelectedClass, group == selectedGroup);
                item.SetEnabled(pages.GetPageCount(group) > 0);
                item.clicked += () => _host.SelectGroup(group);
            }

            bool stepping = pages.GetPageCount(selectedGroup) > 1;
            _previousButton.SetEnabled(stepping);
            _nextButton.SetEnabled(stepping);
            _pageButton.text = pages.GetDisplayName(selected);
            _pageButton.EnableInClassList(SelectedClass, _host.Navigation.IsPickerOpen);
        }

        private void BuildPageList(RuntimeDebugPageRegistry pages)
        {
            _pageSearch.SetValueWithoutNotify(_host.PageSearch);
            _pageList.Clear();
            DebugPageGroup group = pages.GetGroup(_host.Navigation.SelectedPage);
            int count = pages.GetPageCount(group);
            int shown = 0;
            for (int position = 0; position < count; position++)
            {
                int index = pages.GetPageIndex(group, position);
                if (!_host.PageMatches(index))
                {
                    continue;
                }

                Button item = CreateItem(_pageList, pages.GetDisplayName(index));
                item.EnableInClassList(SelectedClass, index == _host.Navigation.SelectedPage);
                item.clicked += () => _host.SelectPage(index);
                shown++;
            }

            Show(_pageEmpty, shown == 0);
        }

        private void BuildChoicePicker(DebugChoice choice)
        {
            _choiceTitle.text = choice.Label;
            _choiceSearch.SetValueWithoutNotify(_host.ChoiceSearch);
            _choiceList.Clear();
            IReadOnlyList<string> options;
            int selected;
            try
            {
                options = choice.Options();
                selected = choice.Selected();
            }
            catch (Exception exception)
            {
                _host.ReportControlFailure(choice, choice.Label, exception);
                Show(_choiceEmpty, true);
                return;
            }

            string query = _host.ChoiceSearch;
            int shown = 0;
            for (int index = 0; index < options.Count; index++)
            {
                if (options[index].IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                int option = index;
                Button item = CreateItem(_choiceList, (index == selected ? "✓ " : "") + options[index]);
                item.EnableInClassList(SelectedClass, index == selected);
                ApplySeverity(item, choice, index);
                item.clicked += () => _host.SelectChoiceOption(option);
                shown++;
            }

            Show(_choiceEmpty, shown == 0);
        }

        // The overlay covers the whole screen; the safe area becomes padding so nothing sits
        // under a notch or the home indicator.
        private void ApplySafeArea()
        {
            Rect safeArea = Screen.safeArea;
            Vector2 panelSize = _root.layout.size;
            if (float.IsNaN(panelSize.x) || panelSize.x <= 0f || panelSize.y <= 0f ||
                (safeArea == _appliedSafeArea && panelSize == _appliedPanelSize))
            {
                return;
            }

            _appliedSafeArea = safeArea;
            _appliedPanelSize = panelSize;
            Vector2 screen = new Vector2(Screen.width, Screen.height);
            Vector4 insets = GetSafeAreaInsets(safeArea, screen, panelSize);
            _overlay.style.paddingLeft = insets.x;
            _overlay.style.paddingTop = insets.y;
            _overlay.style.paddingRight = insets.z;
            _overlay.style.paddingBottom = insets.w;

            DiagnosticsUiConfig config = _host.Config;
            float pixelToPanel = screen.x > 0f ? panelSize.x / screen.x : 1f;
            PlaceLauncher(_launcher, config.FpsCorner, insets, config.FpsOffset * pixelToPanel);
            float fontSize = config.FpsFontSize * pixelToPanel;
            _fpsButton.style.fontSize = fontSize;
            _errorsButton.style.fontSize = fontSize;
        }

        // Returns left, top, right and bottom insets in panel units.
        internal static Vector4 GetSafeAreaInsets(Rect safeArea, Vector2 screenSize, Vector2 panelSize)
        {
            if (screenSize.x <= 0f || screenSize.y <= 0f)
            {
                return Vector4.zero;
            }

            float scaleX = panelSize.x / screenSize.x;
            float scaleY = panelSize.y / screenSize.y;
            return new Vector4(
                Mathf.Max(0f, safeArea.xMin) * scaleX,
                Mathf.Max(0f, screenSize.y - safeArea.yMax) * scaleY,
                Mathf.Max(0f, screenSize.x - safeArea.xMax) * scaleX,
                Mathf.Max(0f, safeArea.yMin) * scaleY);
        }

        internal static void PlaceLauncher(VisualElement launcher, RuntimeDebugCorner corner,
            Vector4 insets, Vector2 offset)
        {
            bool right = corner == RuntimeDebugCorner.TopRight || corner == RuntimeDebugCorner.BottomRight;
            bool bottom = corner == RuntimeDebugCorner.BottomLeft || corner == RuntimeDebugCorner.BottomRight;
            launcher.style.left = right ? new StyleLength(StyleKeyword.Auto) : insets.x + offset.x;
            launcher.style.right = right ? insets.z + offset.x : new StyleLength(StyleKeyword.Auto);
            launcher.style.top = bottom ? new StyleLength(StyleKeyword.Auto) : insets.y + offset.y;
            launcher.style.bottom = bottom ? insets.w + offset.y : new StyleLength(StyleKeyword.Auto);
        }

        private Button CreateItem(VisualElement parent, string text)
        {
            Button item = Clone<Button>(_host.Config.ItemTemplate, "item");
            item.text = text;
            parent.Add(item);
            return item;
        }

        // Moves the named element out of its TemplateContainer so flex rules apply to it directly.
        private static T Clone<T>(VisualTreeAsset template, string name) where T : VisualElement
        {
            T element = template.Instantiate().Q<T>(name);
            if (element == null)
            {
                throw new InvalidOperationException($"Template '{template.name}' has no '{name}' element.");
            }

            element.RemoveFromHierarchy();
            return element;
        }

        private T Require<T>(string name) where T : VisualElement
        {
            return _root.Q<T>(name) ??
                throw new InvalidOperationException($"Diagnostics panel template has no '{name}' element.");
        }

        private static void ApplySeverity(VisualElement element, DebugChoice choice, int index)
        {
            DebugSeverity severity = choice.Severity == null || index < 0 ? DebugSeverity.Info : choice.Severity(index);
            element.EnableInClassList(WarningClass, severity == DebugSeverity.Warning);
            element.EnableInClassList(ErrorClass, severity == DebugSeverity.Error);
        }

        private static void Show(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void SetText(TextElement element, string text)
        {
            if (!string.Equals(element.text, text, StringComparison.Ordinal))
            {
                element.text = text;
            }
        }
    }
}
