using System;
using NUnit.Framework;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class ToggleViewContractTests
    {
        [Test]
        public void View_WhenDriven_ExposesStateAndSemanticUserChanges()
        {
            RecordingToggleView view = new RecordingToggleView();
            bool changedValue = false;
            int changeCount = 0;
            view.ValueChanged += value =>
            {
                changedValue = value;
                changeCount++;
            };

            view.SetIsOn(true);
            view.SetInteractable(false);
            view.SetVisible(false);

            Assert.That(view.IsOn, Is.True);
            Assert.That(view.IsInteractable, Is.False);
            Assert.That(view.IsVisible, Is.False);
            Assert.That(changeCount, Is.Zero);

            view.RaiseValueChanged(true);

            Assert.That(changeCount, Is.EqualTo(1));
            Assert.That(changedValue, Is.True);
        }

        private sealed class RecordingToggleView : IToggleView
        {
            public event Action<bool> ValueChanged;

            public bool IsOn { get; private set; }

            public bool IsInteractable { get; private set; } = true;

            public bool IsVisible { get; private set; } = true;

            public void SetIsOn(bool isOn)
            {
                IsOn = isOn;
            }

            public void SetInteractable(bool isInteractable)
            {
                IsInteractable = isInteractable;
            }

            public void SetVisible(bool isVisible)
            {
                IsVisible = isVisible;
            }

            public void RaiseValueChanged(bool isOn)
            {
                ValueChanged?.Invoke(isOn);
            }
        }
    }
}
