using System;
using NUnit.Framework;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class SliderViewContractTests
    {
        [Test]
        public void View_WhenDriven_ExposesStateAndSemanticUserChanges()
        {
            RecordingSliderView view = new RecordingSliderView();
            float changedValue = -1f;
            int changeCount = 0;
            view.ValueChanged += value =>
            {
                changedValue = value;
                changeCount++;
            };

            view.SetValue(0.75f);
            view.SetInteractable(false);
            view.SetVisible(false);

            Assert.That(view.Value, Is.EqualTo(0.75f));
            Assert.That(view.IsInteractable, Is.False);
            Assert.That(view.IsVisible, Is.False);
            Assert.That(changeCount, Is.Zero);

            view.RaiseValueChanged(0.5f);

            Assert.That(changeCount, Is.EqualTo(1));
            Assert.That(changedValue, Is.EqualTo(0.5f));
        }

        private sealed class RecordingSliderView : ISliderView
        {
            public event Action<float> ValueChanged;

            public float Value { get; private set; }

            public bool IsInteractable { get; private set; } = true;

            public bool IsVisible { get; private set; } = true;

            public void SetValue(float value)
            {
                Value = value;
            }

            public void SetInteractable(bool isInteractable)
            {
                IsInteractable = isInteractable;
            }

            public void SetVisible(bool isVisible)
            {
                IsVisible = isVisible;
            }

            public void RaiseValueChanged(float value)
            {
                ValueChanged?.Invoke(value);
            }
        }
    }
}
