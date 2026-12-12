using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class AccountSettingsView : MonoBehaviour, IAccountSettingsView
    {
        [SerializeField]
        private MonoBehaviour openButton;
        [SerializeField]
        private MonoBehaviour backButton;
        [SerializeField]
        private MonoBehaviour signOutButton;
        [SerializeField]
        private MonoBehaviour statusText;
        [SerializeField]
        private MonoBehaviour providerButtonTemplate;
        [SerializeField]
        private Transform providerRoot;
        [SerializeField]
        private Transform accountActionRoot;
        [SerializeField]
        private Transform localActionRoot;
        [SerializeField]
        private Transform cloudActionRoot;
        [SerializeField]
        private Transform confirmationActionRoot;
        [SerializeField]
        private GameObject confirmationPanel;
        [SerializeField]
        private MonoBehaviour localStatusText;
        [SerializeField]
        private MonoBehaviour cloudStatusText;
        [SerializeField]
        private MonoBehaviour confirmationText;
        [SerializeField]
        private MonoBehaviour primaryButtonTemplate;
        [SerializeField]
        private GameObject accountPanel;
        [SerializeField]
        private GameObject[] settingsContent;
        private readonly Dictionary<string, ProviderRow> _rows = new Dictionary<string, ProviderRow>();
        private readonly Dictionary<string, ProviderRow> _actions = new Dictionary<string, ProviderRow>();
        private bool _isListening;
        private string _status;
        private string _localStatus;
        private string _cloudStatus;
        private string _confirmation;

        public event Action OpenRequested;
        public event Action BackRequested;
        public event Action SignOutRequested;
        public event Action<string> SignInRequested;
        public event Action<string> CloudActionRequested;

        public void ValidateConfiguration()
        {
            Require<IActionButtonView>(openButton);
            Require<IActionButtonView>(backButton);
            Require<IActionButtonView>(signOutButton);
            Require<IActionButtonView>(providerButtonTemplate);
            Require<IUiTextContent>(statusText);
            Require<IUiTextContent>(localStatusText);
            Require<IUiTextContent>(cloudStatusText);
            Require<IUiTextContent>(confirmationText);
            Require<IActionButtonView>(primaryButtonTemplate);
            if (accountActionRoot == null || localActionRoot == null || cloudActionRoot == null ||
                confirmationActionRoot == null || confirmationPanel == null)
            {
                throw new InvalidOperationException("Progress section references are incomplete.");
            }
            if (providerRoot == null || accountPanel == null || settingsContent == null)
            {
                throw new InvalidOperationException("Account panel references are incomplete.");
            }
            foreach (GameObject content in settingsContent)
            {
                if (content == null)
                {
                    throw new InvalidOperationException("An account panel content reference is missing.");
                }
            }
        }

        public void SetPanelOpen(bool isOpen)
        {
            ValidateConfiguration();
            accountPanel.SetActive(isOpen);
            foreach (GameObject content in settingsContent)
            {
                content.SetActive(!isOpen);
            }
            openButton.gameObject.SetActive(!isOpen);
        }

        public void SetStatus(string value)
        {
            if (_status != value)
            {
                Require<IUiTextContent>(statusText).SetLiteralText(value);
                _status = value;
            }
        }

        public void SetProgress(string local, string cloud, string confirmation, bool isConfirmationVisible)
        {
            SetText(localStatusText, local, ref _localStatus);
            SetText(cloudStatusText, cloud, ref _cloudStatus);
            SetText(confirmationText, confirmation, ref _confirmation);
            if (confirmationPanel.activeSelf != isConfirmationVisible)
            {
                confirmationPanel.SetActive(isConfirmationVisible);
            }
        }

        private static void SetText(MonoBehaviour target, string value, ref string previous)
        {
            if (value != previous)
            {
                Require<IUiTextContent>(target).SetLiteralText(value);
                previous = value;
            }
        }

        public void SetSignOut(string label, bool isInteractable)
        {
            IActionButtonView button = Require<IActionButtonView>(signOutButton);
            button.SetLabel(label);
            button.SetInteractable(isInteractable);
        }

        public void ClearProviders()
        {
            foreach (ProviderRow row in _rows.Values)
            {
                row.Button.Clicked -= row.Handler;
                if (row.Instance == null)
                {
                    continue;
                }
                row.Instance.gameObject.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(row.Instance.gameObject);
                }
                else
                {
                    DestroyImmediate(row.Instance.gameObject);
                }
            }
            _rows.Clear();
        }

        public void SetProvider(string id, string label, bool isInteractable)
        {
            if (!_rows.TryGetValue(id, out ProviderRow row))
            {
                MonoBehaviour instance = Instantiate(providerButtonTemplate, providerRoot, false);
                IActionButtonView button = Require<IActionButtonView>(instance);
                Action handler = () => SignInRequested?.Invoke(id);
                row = new ProviderRow(instance, button, handler);
                _rows.Add(id, row);
                button.Clicked += handler;
                instance.gameObject.SetActive(true);
            }
            if (row.Label != label)
            {
                row.Button.SetLabel(label);
                row.Label = label;
            }
            row.Button.SetInteractable(isInteractable);
        }

        public void SetProvidersVisible(bool isVisible)
        {
            providerRoot.gameObject.SetActive(isVisible);
            foreach (ProviderRow row in _rows.Values)
            {
                row.Instance.gameObject.SetActive(isVisible);
            }
        }

        public void SetCloudAction(string id, string label, bool isVisible, bool isInteractable)
        {
            if (!_actions.TryGetValue(id, out ProviderRow row))
            {
                if (!isVisible)
                {
                    return;
                }
                Transform root = id == "local" ? localActionRoot :
                    id == "restore" || id == "cancel" ? accountActionRoot :
                    id == "confirm" || id == "later" || id == "initial" ? confirmationActionRoot : cloudActionRoot;
                MonoBehaviour template = id == "save" || id == "confirm" || id == "initial"
                    ? primaryButtonTemplate : providerButtonTemplate;
                MonoBehaviour instance = Instantiate(template, root, false);
                instance.name = "Action_" + id;
                IActionButtonView button = Require<IActionButtonView>(instance);
                Action handler = () => CloudActionRequested?.Invoke(id);
                row = new ProviderRow(instance, button, handler);
                _actions.Add(id, row);
                button.Clicked += handler;
            }
            row.Instance.gameObject.SetActive(isVisible);
            if (id == "restore" || id == "cancel")
            {
                bool hasVisibleAction = false;
                foreach (Transform child in accountActionRoot)
                {
                    hasVisibleAction |= child.gameObject.activeSelf;
                }
                accountActionRoot.gameObject.SetActive(hasVisibleAction);
            }
            if (row.Label != label)
            {
                row.Button.SetLabel(label);
                row.Label = label;
            }
            row.Button.SetInteractable(isInteractable);
        }

        private void OnEnable()
        {
            ValidateConfiguration();
            if (!_isListening)
            {
                Require<IActionButtonView>(openButton).Clicked += OnOpen;
                Require<IActionButtonView>(backButton).Clicked += OnBack;
                Require<IActionButtonView>(signOutButton).Clicked += OnSignOut;
                _isListening = true;
            }
        }

        private void OnDisable()
        {
            if (_isListening)
            {
                Require<IActionButtonView>(openButton).Clicked -= OnOpen;
                Require<IActionButtonView>(backButton).Clicked -= OnBack;
                Require<IActionButtonView>(signOutButton).Clicked -= OnSignOut;
                _isListening = false;
            }
        }

        private void OnDestroy()
        {
            foreach (ProviderRow row in _actions.Values)
            {
                row.Button.Clicked -= row.Handler;
            }
            _actions.Clear();
            ClearProviders();
        }
        private void OnOpen() => OpenRequested?.Invoke();
        private void OnBack() => BackRequested?.Invoke();
        private void OnSignOut() => SignOutRequested?.Invoke();

        private static T Require<T>(MonoBehaviour value) where T : class => value as T ??
            throw new InvalidOperationException($"Account control must implement {typeof(T).Name}.");

        private sealed class ProviderRow
        {
            internal ProviderRow(MonoBehaviour instance, IActionButtonView button, Action handler)
            {
                Instance = instance;
                Button = button;
                Handler = handler;
            }
            internal MonoBehaviour Instance { get; }
            internal IActionButtonView Button { get; }
            internal Action Handler { get; }
            internal string Label { get; set; }
        }
    }
}
