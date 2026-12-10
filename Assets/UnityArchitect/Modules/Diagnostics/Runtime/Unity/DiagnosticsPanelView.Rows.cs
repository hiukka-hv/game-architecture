using System;
using System.Collections.Generic;
using UnityEngine.UIElements;
using UnityArchitect.Core.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    internal sealed partial class DiagnosticsPanelView
    {
        // A label longer than this exceeds UI Toolkit's per-element mesh budget.
        internal const int MaximumTextLength = 12000;

        private readonly VisualElement _rows;
        private readonly Label _rowsEmpty;
        private readonly List<DebugControl> _visible = new List<DebugControl>();
        private readonly List<Row> _boundRows = new List<Row>();
        private DebugPage _shownPage;

        internal IReadOnlyList<DebugControl> VisibleControls => _visible;
        internal VisualElement Rows => _rows;

        private void BuildRows(DebugPage page)
        {
            if (!ReferenceEquals(page, _shownPage))
            {
                _shownPage = page;
                _content.scrollOffset = UnityEngine.Vector2.zero;
            }

            _rows.Clear();
            _boundRows.Clear();
            CollectVisible(page, _visible);
            foreach (DebugControl control in _visible)
            {
                Row row = CreateRow(control);
                _rows.Add(row.Element);
                _boundRows.Add(row);
                Refresh(row);
            }

            Show(_rowsEmpty, _visible.Count == 0);
        }

        private void RefreshRows()
        {
            DebugPage page = _host.Pages.GetOrCreatePage(_host.Navigation.SelectedPage);
            List<DebugControl> visible = new List<DebugControl>(_visible.Count);
            CollectVisible(page, visible);
            if (!ReferenceEquals(page, _shownPage) || !SameControls(visible, _visible))
            {
                BuildRows(page);
                return;
            }

            foreach (Row row in _boundRows)
            {
                Refresh(row);
            }
        }

        private void CollectVisible(DebugPage page, List<DebugControl> visible)
        {
            visible.Clear();
            foreach (DebugControl control in page.Controls)
            {
                if (_host.ControlMatches(control))
                {
                    visible.Add(control);
                }
            }
        }

        private static bool SameControls(List<DebugControl> left, List<DebugControl> right)
        {
            if (left.Count != right.Count)
            {
                return false;
            }

            for (int index = 0; index < left.Count; index++)
            {
                if (!ReferenceEquals(left[index], right[index]))
                {
                    return false;
                }
            }
            return true;
        }

        private Row CreateRow(DebugControl control)
        {
            Row row = new Row(control, Clone<VisualElement>(_host.Config.RowTemplate, "row"));
            row.Label.text = control.Label;
            switch (control)
            {
                case DebugHeader _:
                    row.Element.AddToClassList("diag-row--header");
                    break;
                case DebugValue _:
                    row.Element.AddToClassList("diag-row--value");
                    break;
                case DebugButton button:
                    row.Element.AddToClassList("diag-row--button");
                    row.Button.EnableInClassList("diag-button--danger", button.IsDestructive);
                    row.Button.clicked += () => _host.PressButton(button);
                    break;
                case DebugToggle toggle:
                    row.Element.AddToClassList("diag-row--toggle");
                    row.Button.clicked += () => Guard(toggle, () => _host.SetToggle(toggle, !toggle.GetValue()));
                    break;
                case DebugSlider slider:
                    row.Element.AddToClassList("diag-row--slider");
                    row.Slider.lowValue = slider.Minimum;
                    row.Slider.highValue = slider.Maximum;
                    row.Slider.RegisterValueChangedCallback(change => Guard(slider, () =>
                    {
                        _host.ApplySliderValue(slider, change.previousValue, change.newValue);
                        row.Label.text = $"{slider.Label}: {change.newValue:0.00}";
                    }));
                    break;
                case DebugTextField field:
                    row.Element.AddToClassList("diag-row--text-field");
                    row.TextField.textEdition.placeholder = field.Placeholder;
                    row.TextField.RegisterValueChangedCallback(change =>
                        Guard(field, () => _host.SetTextValue(field, change.newValue)));
                    break;
                case DebugTextArea area:
                    row.Element.AddToClassList("diag-row--text-area");
                    row.Element.EnableInClassList("diag-row--expand", area.Expand);
                    break;
                case DebugChoice choice:
                    row.Element.AddToClassList("diag-row--choice");
                    row.Button.clicked += () => _host.OpenChoice(choice);
                    break;
                case DebugActionRow actions:
                    row.Element.AddToClassList("diag-row--actions");
                    foreach (DebugButton button in actions.Buttons)
                    {
                        Button item = CreateItem(row.Actions, button.Label);
                        item.EnableInClassList("diag-button--danger", button.IsDestructive);
                        item.clicked += () => _host.PressButton(button);
                    }
                    break;
            }

            return row;
        }

        // Reads the control's current state into its row. A failing provider is reported once
        // and leaves the row as it was.
        private void Refresh(Row row)
        {
            DebugControl control = row.Control;
            try
            {
                switch (control)
                {
                    case DebugValue value:
                        SetText(row.Value, _host.GetCachedValue(value));
                        break;
                    case DebugButton button:
                        SetText(row.Button, _host.GetButtonText(button));
                        break;
                    case DebugToggle toggle:
                        bool on = toggle.GetValue();
                        SetText(row.Button, on ? "ON" : "OFF");
                        row.Button.EnableInClassList("diag-button--on", on);
                        break;
                    case DebugSlider slider:
                        float current = slider.GetValue();
                        row.Slider.SetValueWithoutNotify(current);
                        SetText(row.Label, $"{slider.Label}: {current:0.00}");
                        break;
                    case DebugTextField field:
                        if (row.TextField.focusController?.focusedElement != row.TextField)
                        {
                            row.TextField.SetValueWithoutNotify(field.GetValue());
                        }
                        break;
                    case DebugTextArea area:
                        SetText(row.Text, LimitText(_host.GetCachedText(area)));
                        break;
                    case DebugChoice choice:
                        RefreshChoice(row, choice);
                        break;
                    case DebugActionRow actions:
                        for (int index = 0; index < actions.Buttons.Count; index++)
                        {
                            SetText((Button)row.Actions[index], _host.GetButtonText(actions.Buttons[index]));
                        }
                        break;
                }
            }
            catch (Exception exception)
            {
                _host.ReportControlFailure(control, control.Label, exception);
            }
        }

        // Provider setters run inside UI Toolkit callbacks, where an exception would escape the panel.
        private void Guard(DebugControl control, Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                _host.ReportControlFailure(control, control.Label, exception);
            }
        }

        private static void RefreshChoice(Row row, DebugChoice choice)
        {
            IReadOnlyList<string> options = choice.Options();
            int selected = choice.Selected();
            SetText(row.Button, UnityRuntimeDebugHost.GetChoiceText(options, selected));
            ApplySeverity(row.Button, choice, selected >= 0 && selected < options.Count ? selected : -1);
        }

        internal static string LimitText(string text)
        {
            return text.Length <= MaximumTextLength
                ? text
                : text.Substring(0, MaximumTextLength) + "\n… truncated";
        }

        private sealed class Row
        {
            public Row(DebugControl control, VisualElement element)
            {
                Control = control;
                Element = element;
                Label = element.Q<Label>("row-label");
                Value = element.Q<Label>("row-value");
                Button = element.Q<Button>("row-button");
                Slider = element.Q<Slider>("row-slider");
                TextField = element.Q<TextField>("row-text-field");
                Text = element.Q<Label>("row-text");
                Actions = element.Q<VisualElement>("row-actions");
            }

            public DebugControl Control { get; }
            public VisualElement Element { get; }
            public Label Label { get; }
            public Label Value { get; }
            public Button Button { get; }
            public Slider Slider { get; }
            public TextField TextField { get; }
            public Label Text { get; }
            public VisualElement Actions { get; }
        }
    }
}
