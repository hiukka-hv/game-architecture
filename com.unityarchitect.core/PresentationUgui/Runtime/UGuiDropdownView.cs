using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// uGUI dropdown that implements <see cref="IOptionSelectorView"/>.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/UGUI/Dropdown View")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Dropdown))]
    public sealed class UGuiDropdownView :
        MonoBehaviour,
        IOptionSelectorView
    {
        [SerializeField]
        private TMP_Dropdown dropdown;

        private bool _requestedInteractable = true;
        private bool _isListening;

        public event Action<int> SelectedIndexChanged;

        public TMP_Dropdown Dropdown => dropdown;

        public int SelectedIndex =>
            dropdown == null || dropdown.options.Count == 0
                ? -1
                : dropdown.value;

        public bool IsInteractable => _requestedInteractable;

        public bool IsVisible => gameObject.activeSelf;

        public void ValidateConfiguration()
        {
            EnsureDropdown();
        }

        public void SetOptions(IReadOnlyList<string> options)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            List<TMP_Dropdown.OptionData> optionData =
                new List<TMP_Dropdown.OptionData>(options.Count);
            for (int index = 0; index < options.Count; index++)
            {
                string option = options[index];
                if (option == null)
                {
                    throw new ArgumentException(
                        $"Dropdown option at index {index} is null.",
                        nameof(options));
                }

                optionData.Add(new TMP_Dropdown.OptionData(option));
            }

            EnsureDropdown();
            int nextIndex = optionData.Count == 0
                ? 0
                : Mathf.Clamp(dropdown.value, 0, optionData.Count - 1);
            dropdown.ClearOptions();
            dropdown.AddOptions(optionData);
            dropdown.SetValueWithoutNotify(nextIndex);
            dropdown.RefreshShownValue();
        }

        public void SetSelectedIndex(int index)
        {
            EnsureDropdown();
            int optionCount = dropdown.options.Count;
            if (optionCount == 0)
            {
                if (index != -1)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(index),
                        index,
                        "An empty dropdown accepts only index -1.");
                }

                dropdown.SetValueWithoutNotify(0);
                dropdown.RefreshShownValue();
                return;
            }

            if (index < 0 || index >= optionCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    index,
                    $"Dropdown index must be between 0 and {optionCount - 1}.");
            }

            dropdown.SetValueWithoutNotify(index);
            dropdown.RefreshShownValue();
        }

        public void SetInteractable(bool isInteractable)
        {
            EnsureDropdown();
            if (_requestedInteractable == isInteractable &&
                dropdown.interactable == isInteractable)
            {
                return;
            }

            _requestedInteractable = isInteractable;
            dropdown.interactable = isInteractable;
        }

        public void SetVisible(bool isVisible)
        {
            if (gameObject.activeSelf != isVisible)
            {
                gameObject.SetActive(isVisible);
            }
        }

        private void Reset()
        {
            dropdown = GetComponent<TMP_Dropdown>();
        }

        private void OnEnable()
        {
            EnsureDropdown();
            if (!_isListening)
            {
                dropdown.onValueChanged.AddListener(OnValueChanged);
                _isListening = true;
            }

            dropdown.interactable = _requestedInteractable;
        }

        private void OnDisable()
        {
            if (_isListening && dropdown != null)
            {
                dropdown.onValueChanged.RemoveListener(OnValueChanged);
                _isListening = false;
            }
        }

        private void OnValueChanged(int index)
        {
            if (!_requestedInteractable ||
                index < 0 ||
                index >= dropdown.options.Count)
            {
                return;
            }

            SelectedIndexChanged?.Invoke(index);
        }

        private void EnsureDropdown()
        {
            if (dropdown == null)
            {
                dropdown = GetComponent<TMP_Dropdown>();
            }

            if (dropdown == null)
            {
                throw new InvalidOperationException(
                    $"Dropdown view '{name}' requires a TMP_Dropdown.");
            }
        }
    }
}
