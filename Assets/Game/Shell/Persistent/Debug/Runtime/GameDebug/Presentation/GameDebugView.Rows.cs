using System;
using System.Collections.Generic;
using TMPro;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace Game.GameDebug
{
    public sealed partial class GameDebugView
    {
        private const int SearchFromOptions = 7;
        private const float GridSpacing = 12f;

        // Which sections are open, kept for the session so the popup reopens as it was left.
        private static readonly Dictionary<string, bool> Expanded = new Dictionary<string, bool>(StringComparer.Ordinal);

        private DebugChoice _openChoice;
        private string _filter = string.Empty;

        internal static void ResetSections()
        {
            Expanded.Clear();
            _lastTab = null;
        }

        private bool IsVisible(Row row)
        {
            if (row.Section != null && !IsSectionOpen(row.Section))
            {
                return false;
            }

            return (row.Control?.VisibleWhen == null || row.Control.VisibleWhen()) && (row.Extra == null || row.Extra());
        }

        private bool IsSectionOpen(string section) => HasTabs
            ? string.Equals(section, _tab, StringComparison.Ordinal)
            : Expanded.TryGetValue(section, out bool open) && open;

        // Values and toggles that follow each other sit two per line; everything else takes a whole line.
        private void AddControls(IReadOnlyList<DebugControl> controls, string section)
        {
            for (int index = 0; index < controls.Count; index++)
            {
                DebugControl control = controls[index];
                bool pairs = IsCell(control) && index + 1 < controls.Count
                    && controls[index + 1].GetType() == control.GetType();
                if (pairs)
                {
                    Transform line = AddLine(section);
                    AddControl(control, section, line);
                    AddControl(controls[index + 1], section, line);
                    index++;
                    continue;
                }

                AddControl(control, section, content);
            }
        }

        private static bool IsCell(DebugControl control) => control is DebugValue || control is DebugToggle;

        private void AddControl(DebugControl control, string section, Transform parent)
        {
            switch (control)
            {
                case DebugHeader header:
                    AddText(header.Label, section);
                    break;
                case DebugButton button:
                    AddButton(button, button, section, parent);
                    break;
                case DebugActionRow actions:
                    Transform line = AddLine(section, actions);
                    foreach (DebugButton button in actions.Buttons)
                    {
                        AddButton(button, actions, section, line);
                    }

                    break;
                case DebugToggle toggle:
                    AddToggle(toggle, section, parent);
                    break;
                case DebugTextField field:
                    AddTextField(field, section, parent);
                    break;
                case DebugChoice choice:
                    AddChoice(choice, section);
                    break;
                case DebugValue value:
                    AddValue(value.Label, value.GetValue, control, section, parent);
                    break;
                default:
                    AddValue(control.Label, () => "(not shown in the Debug popup)", control, section, parent);
                    break;
            }
        }

        private void AddSectionTitle(string text, string section)
        {
            GameObject root = Spawn(titleRow, content);
            TMP_Text label = root.GetComponentInChildren<TMP_Text>(true);
            AddTap(root, () =>
            {
                Expanded[section] = !IsSectionOpen(section);
                RefreshValues();
            });
            _rows.Add(new Row(root, null, null)
            {
                Refresh = () => label.text = (IsSectionOpen(section) ? "-  " : "+  ") + text,
            });
        }

        // Makes the whole row take the tap: its own graphic catches it, or a clear image when it has none.
        private static void AddTap(GameObject root, Action tapped)
        {
            Graphic hit = root.GetComponent<Graphic>();
            if (hit == null)
            {
                hit = root.AddComponent<Image>();
                hit.color = Color.clear;
            }

            hit.raycastTarget = true;
            root.AddComponent<GameDebugTap>().Tapped += tapped;
        }

        private void AddText(string text, string section)
        {
            GameObject root = Spawn(titleRow, content);
            root.GetComponentInChildren<TMP_Text>(true).text = text;
            _rows.Add(new Row(root, null, section));
        }

        // A horizontal line that holds cells side by side; it shows while any of its cells does.
        private Transform AddLine(string section, DebugControl control = null)
        {
            var root = new GameObject("Line", typeof(RectTransform));
            root.transform.SetParent(content, false);
            var layout = root.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = GridSpacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            int first = _rows.Count;
            var row = new Row(root, control, section);
            row.Extra = () =>
            {
                for (int index = first + 1; index < _rows.Count && _rows[index].Root.transform.parent == root.transform;
                     index++)
                {
                    if (IsVisible(_rows[index]))
                    {
                        return true;
                    }
                }

                return false;
            };
            _rows.Add(row);
            return root.transform;
        }

        private void AddValue(string label, Func<string> read, DebugControl control, string section, Transform parent)
        {
            GameObject root = Spawn(valueRow, parent);
            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            texts[0].text = label;
            _rows.Add(new Row(root, control, section) { Refresh = () => texts[texts.Length - 1].text = read() });
        }

        private void AddButton(DebugButton button, DebugControl owner, string section, Transform parent)
        {
            GameObject root = Spawn(buttonRow, parent);
            IActionButtonView view = Find<IActionButtonView>(root);
            view.SetLabel(button.Label);
            view.Clicked += () => ButtonRequested?.Invoke(button);
            _rows.Add(new Row(root, ReferenceEquals(owner, button) ? button : null, section)
            {
                SetInteractable = view.SetInteractable,
            });
        }

        private void AddToggle(DebugToggle toggle, string section, Transform parent)
        {
            GameObject root = Spawn(toggleRow, parent);
            root.GetComponentInChildren<TMP_Text>(true).text = toggle.Label;
            IToggleView view = Find<IToggleView>(root);
            bool refreshing = false;
            view.ValueChanged += value =>
            {
                if (!refreshing)
                {
                    ToggleRequested?.Invoke(toggle, value);
                }
            };
            AddTap(root, () =>
            {
                if (!_busy)
                {
                    ToggleRequested?.Invoke(toggle, !toggle.GetValue());
                }
            });
            _rows.Add(new Row(root, toggle, section)
            {
                Refresh = () =>
                {
                    refreshing = true;
                    view.SetIsOn(toggle.GetValue());
                    refreshing = false;
                },
                SetInteractable = view.SetInteractable,
            });
        }

        private void AddTextField(DebugTextField field, string section, Transform parent)
        {
            GameObject root = Spawn(textFieldRow, parent);
            root.GetComponentInChildren<TMP_Text>(true).text = field.Label;
            TMP_InputField input = root.GetComponentInChildren<TMP_InputField>(true);
            if (input.placeholder is TMP_Text placeholder)
            {
                placeholder.text = field.Placeholder;
            }

            if (field.IsNumber)
            {
                input.contentType = TMP_InputField.ContentType.IntegerNumber;
            }

            input.onEndEdit.AddListener(field.SetValue);
            _rows.Add(new Row(root, field, section)
            {
                Refresh = () => input.SetTextWithoutNotify(field.GetValue()),
                SetInteractable = value => input.interactable = value,
            });
        }

        // A choice shows its selected option; pressing it opens the options under it, with a search field when the
        // list is long. Picking an option closes the list.
        private void AddChoice(DebugChoice choice, string section)
        {
            GameObject root = Spawn(buttonRow, content);
            IActionButtonView view = Find<IActionButtonView>(root);
            view.Clicked += () =>
            {
                _openChoice = ReferenceEquals(_openChoice, choice) ? null : choice;
                _filter = string.Empty;
                RefreshValues();
            };
            _rows.Add(new Row(root, choice, section)
            {
                Refresh = () => view.SetLabel($"{choice.Label}: {SelectedOption(choice)}"
                    + (ReferenceEquals(_openChoice, choice) ? "  ^" : "  v")),
                SetInteractable = view.SetInteractable,
            });

            IReadOnlyList<string> options = choice.Options();
            if (options.Count >= SearchFromOptions)
            {
                AddChoiceSearch(choice, section);
            }

            for (int index = 0; index < options.Count; index++)
            {
                AddChoiceOption(choice, options[index], index, section);
            }
        }

        private void AddChoiceSearch(DebugChoice choice, string section)
        {
            GameObject root = Spawn(textFieldRow, content);
            root.GetComponentInChildren<TMP_Text>(true).text = "Search";
            TMP_InputField input = root.GetComponentInChildren<TMP_InputField>(true);
            input.onValueChanged.AddListener(value =>
            {
                _filter = value ?? string.Empty;
                RefreshValues();
            });
            _rows.Add(new Row(root, choice, section)
            {
                Extra = () => ReferenceEquals(_openChoice, choice),
                Refresh = () => input.SetTextWithoutNotify(_filter),
            });
        }

        private void AddChoiceOption(DebugChoice choice, string option, int index, string section)
        {
            GameObject root = Spawn(buttonRow, content);
            IActionButtonView view = Find<IActionButtonView>(root);
            view.Clicked += () =>
            {
                _openChoice = null;
                ChoiceRequested?.Invoke(choice, index);
                RefreshValues();
            };
            _rows.Add(new Row(root, choice, section)
            {
                Extra = () => ReferenceEquals(_openChoice, choice)
                    && option.IndexOf(_filter, StringComparison.OrdinalIgnoreCase) >= 0,
                Refresh = () => view.SetLabel(index == choice.Selected() ? $"* {option}" : option),
                SetInteractable = view.SetInteractable,
            });
        }

        private static string SelectedOption(DebugChoice choice)
        {
            IReadOnlyList<string> options = choice.Options();
            int index = choice.Selected();
            return index >= 0 && index < options.Count ? options[index] : "none";
        }

        private GameObject Spawn(GameObject template, Transform parent)
        {
            GameObject row = Instantiate(template, parent);
            row.name = template.name;
            row.SetActive(true);
            if (parent != content)
            {
                LayoutElement cell = row.GetComponent<LayoutElement>();
                if (cell == null)
                {
                    cell = row.AddComponent<LayoutElement>();
                }

                cell.preferredWidth = 0f;
                cell.flexibleWidth = 1f;
            }

            return row;
        }
    }
}
