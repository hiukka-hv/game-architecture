using System;
using System.Collections.Generic;
using TMPro;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Presentation;
using UnityEngine;

namespace Game.GameDebug
{
    /// <summary>
    /// Builds the Debug popup's rows from section pages, using the inactive row templates under the content root:
    /// a title, a value (label and text), a button, a toggle (label and shared Toggle) and a text field (label and
    /// input). Text is plain QA text, not localized.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameDebugView : MonoBehaviour, IGameDebugView
    {
        [SerializeField] private MonoBehaviour closeButton;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private RectTransform content;

        [Header("Row templates (inactive children of the content)")]
        [SerializeField] private GameObject titleRow;
        [SerializeField] private GameObject valueRow;
        [SerializeField] private GameObject buttonRow;
        [SerializeField] private GameObject toggleRow;
        [SerializeField] private GameObject textFieldRow;

        [SerializeField] private Color statusColor = Color.white;
        [SerializeField] private Color errorColor = new Color(1f, 0.45f, 0.4f);

        private readonly List<Row> _rows = new List<Row>();
        private IActionButtonView _close;
        private bool _busy;

        public event Action CloseRequested;
        public event Action<DebugButton> ButtonRequested;
        public event Action<DebugToggle, bool> ToggleRequested;
        public event Action<DebugChoice, int> ChoiceRequested;

        public void ValidateConfiguration()
        {
            _close = closeButton as IActionButtonView ?? throw Missing(nameof(closeButton), "IActionButtonView");
            Require(statusText, nameof(statusText));
            Require(content, nameof(content));
            foreach (GameObject template in new[] { titleRow, valueRow, buttonRow, toggleRow, textFieldRow })
            {
                Require(template, "row template");
            }
        }

        public void ShowPages(IReadOnlyList<DebugPage> pages)
        {
            Clear();
            foreach (DebugPage page in pages)
            {
                AddTitle(page.DisplayName);
                foreach (DebugControl control in page.Controls)
                {
                    AddControl(control);
                }
            }

            RefreshValues();
        }

        public void RefreshValues()
        {
            foreach (Row row in _rows)
            {
                bool visible = row.Control?.VisibleWhen == null || row.Control.VisibleWhen();
                row.Root.SetActive(visible);
                if (visible)
                {
                    row.Refresh?.Invoke();
                }
            }
        }

        public void SetStatus(string text, bool isError)
        {
            statusText.text = text ?? string.Empty;
            statusText.color = isError ? errorColor : statusColor;
        }

        public void SetBusy(bool isBusy)
        {
            _busy = isBusy;
            foreach (Row row in _rows)
            {
                row.SetInteractable?.Invoke(!isBusy);
            }
        }

        private void OnEnable()
        {
            ValidateConfiguration();
            _close.Clicked += OnCloseClicked;
        }

        private void OnDisable()
        {
            if (_close != null)
            {
                _close.Clicked -= OnCloseClicked;
            }
        }

        private void OnCloseClicked() => CloseRequested?.Invoke();

        private void AddControl(DebugControl control)
        {
            switch (control)
            {
                case DebugHeader header:
                    AddTitle(header.Label);
                    break;
                case DebugButton button:
                    AddButton(button);
                    break;
                case DebugToggle toggle:
                    AddToggle(toggle);
                    break;
                case DebugTextField field:
                    AddTextField(field);
                    break;
                case DebugChoice choice:
                    AddChoice(choice);
                    break;
                case DebugValue value:
                    AddValue(value.Label, value.GetValue, control);
                    break;
                default:
                    AddValue(control.Label, () => "(not shown in the Debug popup)", control);
                    break;
            }
        }

        private void AddTitle(string text)
        {
            GameObject root = Spawn(titleRow);
            root.GetComponentInChildren<TMP_Text>(true).text = text;
            _rows.Add(new Row(root, null));
        }

        private void AddValue(string label, Func<string> read, DebugControl control)
        {
            GameObject root = Spawn(valueRow);
            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            texts[0].text = label;
            _rows.Add(new Row(root, control) { Refresh = () => texts[texts.Length - 1].text = read() });
        }

        private void AddButton(DebugButton button)
        {
            GameObject root = Spawn(buttonRow);
            IActionButtonView view = Find<IActionButtonView>(root);
            view.SetLabel(button.Label);
            view.Clicked += () => ButtonRequested?.Invoke(button);
            _rows.Add(new Row(root, button) { SetInteractable = view.SetInteractable });
        }

        // A choice is a button that shows the selected option and moves to the next one on each press.
        private void AddChoice(DebugChoice choice)
        {
            GameObject root = Spawn(buttonRow);
            IActionButtonView view = Find<IActionButtonView>(root);
            view.Clicked += () =>
            {
                IReadOnlyList<string> options = choice.Options();
                if (options.Count > 0)
                {
                    ChoiceRequested?.Invoke(choice, (choice.Selected() + 1) % options.Count);
                }
            };
            _rows.Add(new Row(root, choice)
            {
                Refresh = () => view.SetLabel($"{choice.Label}: {SelectedOption(choice)}  >"),
                SetInteractable = view.SetInteractable,
            });
        }

        private static string SelectedOption(DebugChoice choice)
        {
            IReadOnlyList<string> options = choice.Options();
            int index = choice.Selected();
            return index >= 0 && index < options.Count ? options[index] : "none";
        }

        private void AddToggle(DebugToggle toggle)
        {
            GameObject root = Spawn(toggleRow);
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
            _rows.Add(new Row(root, toggle)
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

        private void AddTextField(DebugTextField field)
        {
            GameObject root = Spawn(textFieldRow);
            root.GetComponentInChildren<TMP_Text>(true).text = field.Label;
            TMP_InputField input = root.GetComponentInChildren<TMP_InputField>(true);
            if (input.placeholder is TMP_Text placeholder)
            {
                placeholder.text = field.Placeholder;
            }

            input.onEndEdit.AddListener(field.SetValue);
            _rows.Add(new Row(root, field)
            {
                Refresh = () => input.SetTextWithoutNotify(field.GetValue()),
                SetInteractable = value => input.interactable = value,
            });
        }

        private GameObject Spawn(GameObject template)
        {
            GameObject row = Instantiate(template, content);
            row.name = template.name;
            row.SetActive(true);
            return row;
        }

        private void Clear()
        {
            foreach (Row row in _rows)
            {
                Destroy(row.Root);
            }

            _rows.Clear();
        }

        private T Find<T>(GameObject root) where T : class
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour is T found)
                {
                    return found;
                }
            }

            throw Missing(root.name, typeof(T).Name);
        }

        private void Require(UnityEngine.Object value, string field)
        {
            if (value == null)
            {
                throw Missing(field, "a reference");
            }
        }

        private InvalidOperationException Missing(string field, string what) =>
            new InvalidOperationException($"Debug popup view '{name}': '{field}' needs {what}.");

        private sealed class Row
        {
            public Row(GameObject root, DebugControl control)
            {
                Root = root;
                Control = control;
            }

            public GameObject Root { get; }
            public DebugControl Control { get; }
            public Action Refresh { get; set; }
            public Action<bool> SetInteractable { get; set; }
        }
    }
}
