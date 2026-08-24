using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class OptionSelectorViewContractTests
    {
        [Test]
        public void View_WhenDriven_ExposesOptionsAndSemanticUserChanges()
        {
            RecordingOptionSelectorView view =
                new RecordingOptionSelectorView();
            int selectedIndex = -1;
            int changeCount = 0;
            view.SelectedIndexChanged += index =>
            {
                selectedIndex = index;
                changeCount++;
            };

            view.SetOptions(new[] { "English", "Vietnamese" });
            view.SetSelectedIndex(1);
            view.SetInteractable(false);
            view.SetVisible(false);

            Assert.That(
                view.Options,
                Is.EqualTo(new[] { "English", "Vietnamese" }));
            Assert.That(view.SelectedIndex, Is.EqualTo(1));
            Assert.That(view.IsInteractable, Is.False);
            Assert.That(view.IsVisible, Is.False);
            Assert.That(changeCount, Is.Zero);

            view.RaiseSelectedIndexChanged(0);

            Assert.That(changeCount, Is.EqualTo(1));
            Assert.That(selectedIndex, Is.EqualTo(0));
        }

        private sealed class RecordingOptionSelectorView :
            IOptionSelectorView
        {
            public event Action<int> SelectedIndexChanged;

            public IReadOnlyList<string> Options { get; private set; } =
                Array.Empty<string>();

            public int SelectedIndex { get; private set; } = -1;

            public bool IsInteractable { get; private set; } = true;

            public bool IsVisible { get; private set; } = true;

            public void SetOptions(IReadOnlyList<string> options)
            {
                Options = options;
            }

            public void SetSelectedIndex(int index)
            {
                SelectedIndex = index;
            }

            public void SetInteractable(bool isInteractable)
            {
                IsInteractable = isInteractable;
            }

            public void SetVisible(bool isVisible)
            {
                IsVisible = isVisible;
            }

            public void RaiseSelectedIndexChanged(int index)
            {
                SelectedIndexChanged?.Invoke(index);
            }
        }
    }
}
