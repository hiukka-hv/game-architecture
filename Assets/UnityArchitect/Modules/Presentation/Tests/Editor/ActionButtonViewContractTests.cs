using NUnit.Framework;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class ActionButtonViewContractTests
    {
        [Test]
        public void TextContent_WhenDriven_OwnsLiteralMutation()
        {
            RecordingTextContent content = new RecordingTextContent();

            content.SetLiteralText("Ready");

            Assert.That(content.Value, Is.EqualTo("Ready"));
        }

        [Test]
        public void View_WhenDriven_ExposesEngineIndependentStateAndClick()
        {
            RecordingActionButtonView view =
                new RecordingActionButtonView();
            int clickCount = 0;
            view.Clicked += () => clickCount++;

            view.SetLabel("Start");
            view.SetInteractable(false);
            view.SetBusy(true);
            view.SetVisible(false);
            view.RaiseClick();

            Assert.That(view.Label, Is.EqualTo("Start"));
            Assert.That(view.IsInteractable, Is.False);
            Assert.That(view.IsBusy, Is.True);
            Assert.That(view.IsVisible, Is.False);
            Assert.That(clickCount, Is.EqualTo(1));
        }

        private sealed class RecordingActionButtonView :
            IActionButtonView
        {
            public event System.Action Clicked;

            public string Label { get; private set; } = string.Empty;
            public bool IsInteractable { get; private set; } = true;
            public bool IsBusy { get; private set; }
            public bool IsVisible { get; private set; } = true;

            public void SetLabel(string value)
            {
                Label = value;
            }

            public void SetInteractable(bool isInteractable)
            {
                IsInteractable = isInteractable;
            }

            public void SetBusy(bool isBusy)
            {
                IsBusy = isBusy;
            }

            public void SetVisible(bool isVisible)
            {
                IsVisible = isVisible;
            }

            public void RaiseClick()
            {
                Clicked?.Invoke();
            }
        }

        private sealed class RecordingTextContent : IUiTextContent
        {
            public string Value { get; private set; } = string.Empty;

            public void SetLiteralText(string value)
            {
                Value = value;
            }
        }
    }
}
