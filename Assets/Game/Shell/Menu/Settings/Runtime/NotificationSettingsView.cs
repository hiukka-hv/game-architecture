using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class NotificationSettingsView :
        MonoBehaviour,
        INotificationSettingsView
    {
        [SerializeField]
        private MonoBehaviour reminderToggle;

        [SerializeField]
        private MonoBehaviour statusText;

        private IToggleView _reminderToggle;
        private IUiTextContent _statusText;
        private bool _isListening;

        public event Action<bool> ReminderChanged;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void SetReminderEnabled(bool isEnabled)
        {
            ResolveReferences();
            _reminderToggle.SetIsOn(isEnabled);
        }

        public void SetStatus(string value)
        {
            ResolveReferences();
            _statusText.SetLiteralText(value);
        }

        public void SetInteractable(bool isInteractable)
        {
            ResolveReferences();
            _reminderToggle.SetInteractable(isInteractable);
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _reminderToggle.ValueChanged += HandleReminderChanged;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _reminderToggle.ValueChanged -= HandleReminderChanged;
            _isListening = false;
        }

        private void ResolveReferences()
        {
            _reminderToggle = Resolve<IToggleView>(
                reminderToggle,
                nameof(reminderToggle));
            _statusText = Resolve<IUiTextContent>(
                statusText,
                nameof(statusText));
        }

        private T Resolve<T>(MonoBehaviour value, string fieldName)
            where T : class
        {
            if (value is T resolved)
            {
                return resolved;
            }

            throw new InvalidOperationException(
                $"Notification settings view '{name}' field '{fieldName}' " +
                $"must implement {typeof(T).Name}.");
        }

        private void HandleReminderChanged(bool isEnabled)
        {
            ReminderChanged?.Invoke(isEnabled);
        }
    }
}
