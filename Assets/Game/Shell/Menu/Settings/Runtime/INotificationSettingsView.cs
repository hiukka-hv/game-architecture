using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Settings
{
    public interface INotificationSettingsView : IPresenterView
    {
        event Action<bool> ReminderChanged;

        void SetReminderEnabled(bool isEnabled);

        void SetStatus(string value);

        void SetInteractable(bool isInteractable);
    }
}
