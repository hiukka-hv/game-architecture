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
    /// input). Each section is a title that opens and folds it; runs of values or toggles sit two per line, an action
    /// row puts its buttons side by side and a choice opens a searchable list under it. Text is plain QA text, not
    /// localized.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class GameDebugView : MonoBehaviour, IGameDebugView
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
            for (int index = 0; index < pages.Count; index++)
            {
                DebugPage page = pages[index];
                string section = page.Id;
                if (!Expanded.ContainsKey(section))
                {
                    Expanded[section] = index == 0;
                }

                AddSectionTitle(page.DisplayName, section);
                AddControls(page.Controls, section);
            }

            RefreshValues();
        }

        public void RefreshValues()
        {
            foreach (Row row in _rows)
            {
                bool visible = IsVisible(row);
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

        private void Clear()
        {
            // Built rows and grid lines are direct children of the content; the templates stay.
            var templates = new HashSet<GameObject> { titleRow, valueRow, buttonRow, toggleRow, textFieldRow };
            foreach (Transform child in content)
            {
                if (!templates.Contains(child.gameObject))
                {
                    if (Application.isPlaying)
                    {
                        Destroy(child.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(child.gameObject);
                    }
                }
            }

            _rows.Clear();
            _openChoice = null;
            _filter = string.Empty;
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
            public Row(GameObject root, DebugControl control, string section)
            {
                Root = root;
                Control = control;
                Section = section;
            }

            public GameObject Root { get; }
            public DebugControl Control { get; }

            /// <summary>The section the row belongs to; null for a section title, which is always shown.</summary>
            public string Section { get; }

            /// <summary>An extra condition, such as an open choice list.</summary>
            public Func<bool> Extra { get; set; }
            public Action Refresh { get; set; }
            public Action<bool> SetInteractable { get; set; }
        }
    }
}
