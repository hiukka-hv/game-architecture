using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Diagnostics;

namespace UnityArchitect.Core.Tests
{
    public sealed class DebugPageTests
    {
        [Test]
        public void Constructor_WhenInputIsValid_TrimsIdentityAndCopiesControls()
        {
            DebugHeader header = new DebugHeader("  Status  ");
            List<DebugControl> controls = new List<DebugControl> { header };

            DebugPage page = new DebugPage(
                "  health  ",
                "  Health  ",
                controls);
            controls.Clear();

            Assert.That(page.Id, Is.EqualTo("health"));
            Assert.That(page.DisplayName, Is.EqualTo("Health"));
            Assert.That(page.Controls, Has.Count.EqualTo(1));
            Assert.That(page.Controls[0], Is.SameAs(header));
            Assert.That(header.Label, Is.EqualTo("Status"));
        }

        [Test]
        public void Constructor_WhenInputIsInvalid_RejectsBeforeCreatingPage()
        {
            Assert.Throws<ArgumentException>(
                () => new DebugPage(" ", "Health", Array.Empty<DebugControl>()));
            Assert.Throws<ArgumentException>(
                () => new DebugPage("health", " ", Array.Empty<DebugControl>()));
            Assert.Throws<ArgumentNullException>(
                () => new DebugPage("health", "Health", null));
            Assert.Throws<ArgumentException>(
                () => new DebugPage(
                    "health",
                    "Health",
                    new DebugControl[] { null }));
        }

        [Test]
        public void DebugValue_WhenCallbackReturnsNull_NormalizesToEmptyText()
        {
            DebugValue value = new DebugValue("Value", () => null);

            Assert.That(value.GetValue(), Is.Empty);
        }

        [Test]
        public void DebugButton_WhenExecuted_ForwardsCancellationAndValidatesTask()
        {
            using (CancellationTokenSource cancellation =
                   new CancellationTokenSource())
            {
                CancellationToken receivedToken = default;
                Task completedTask = Task.CompletedTask;
                DebugButton button = new DebugButton(
                    "Reset",
                    token =>
                    {
                        receivedToken = token;
                        return completedTask;
                    },
                    true);

                Task returnedTask = button.ExecuteAsync(cancellation.Token);

                Assert.That(returnedTask, Is.SameAs(completedTask));
                Assert.That(receivedToken, Is.EqualTo(cancellation.Token));
                Assert.That(button.IsDestructive, Is.True);
            }

            DebugButton invalidButton = new DebugButton("Invalid", _ => null);
            Assert.Throws<InvalidOperationException>(
                () => invalidButton.ExecuteAsync());
        }

        [Test]
        public void DebugToggle_WhenReadOrChanged_ForwardsValuesAndValidatesTask()
        {
            bool receivedValue = false;
            CancellationToken receivedToken = default;
            Task completedTask = Task.CompletedTask;
            DebugToggle toggle = new DebugToggle(
                "Enabled",
                () => true,
                (value, token) =>
                {
                    receivedValue = value;
                    receivedToken = token;
                    return completedTask;
                });

            using (CancellationTokenSource cancellation =
                   new CancellationTokenSource())
            {
                Task returnedTask = toggle.SetValueAsync(
                    true,
                    cancellation.Token);

                Assert.That(toggle.GetValue(), Is.True);
                Assert.That(returnedTask, Is.SameAs(completedTask));
                Assert.That(receivedValue, Is.True);
                Assert.That(receivedToken, Is.EqualTo(cancellation.Token));
            }

            DebugToggle invalidToggle = new DebugToggle(
                "Invalid",
                () => false,
                (_, __) => null);
            Assert.Throws<InvalidOperationException>(
                () => invalidToggle.SetValueAsync(true));
        }

        [Test]
        public void DebugSlider_WhenValueIsFinite_ClampsBeforeMutation()
        {
            List<float> receivedValues = new List<float>();
            DebugSlider slider = new DebugSlider(
                "Volume",
                0f,
                1f,
                () => 0.25f,
                receivedValues.Add);

            slider.SetValue(-1f);
            slider.SetValue(0.5f);
            slider.SetValue(2f);

            Assert.That(slider.Minimum, Is.EqualTo(0f));
            Assert.That(slider.Maximum, Is.EqualTo(1f));
            Assert.That(slider.GetValue(), Is.EqualTo(0.25f));
            Assert.That(receivedValues, Is.EqualTo(new[] { 0f, 0.5f, 1f }));
        }

        [Test]
        public void DebugSlider_WhenValueIsNotFinite_RejectsBeforeMutation()
        {
            int mutationCount = 0;
            DebugSlider slider = new DebugSlider(
                "Volume",
                0f,
                1f,
                () => 0.5f,
                _ => mutationCount++);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => slider.SetValue(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => slider.SetValue(float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => slider.SetValue(float.NegativeInfinity));
            Assert.That(mutationCount, Is.Zero);
        }

        [Test]
        public void DebugSlider_WhenRangeIsInvalid_RejectsConfiguration()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSlider(float.NaN, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSlider(0f, float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSlider(1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSlider(2f, 1f));
        }

        [Test]
        public void DebugTextField_WhenTextIsNull_NormalizesBoundaryValues()
        {
            string receivedValue = null;
            DebugTextField textField = new DebugTextField(
                "Name",
                () => null,
                value => receivedValue = value,
                null);

            textField.SetValue(null);

            Assert.That(textField.GetValue(), Is.Empty);
            Assert.That(textField.Placeholder, Is.Empty);
            Assert.That(receivedValue, Is.Empty);
        }

        [Test]
        public void Build_WhenControlsAreAdded_PreservesOrderAndPageSnapshot()
        {
            DebugPageBuilder builder = new DebugPageBuilder("tools", "Tools")
                .Header("Status")
                .Value("Value", () => "Ready")
                .Button("Run", _ => Task.CompletedTask)
                .Toggle("Enabled", () => true, (_, __) => Task.CompletedTask)
                .Slider("Volume", 0f, 1f, () => 0.5f, _ => { })
                .TextField("Name", () => "Player", _ => { }, "Enter name");

            DebugPage page = builder.Build();
            builder.Header("Later");

            Assert.That(page.Controls, Has.Count.EqualTo(6));
            Assert.That(page.Controls[0], Is.TypeOf<DebugHeader>());
            Assert.That(page.Controls[1], Is.TypeOf<DebugValue>());
            Assert.That(page.Controls[2], Is.TypeOf<DebugButton>());
            Assert.That(page.Controls[3], Is.TypeOf<DebugToggle>());
            Assert.That(page.Controls[4], Is.TypeOf<DebugSlider>());
            Assert.That(page.Controls[5], Is.TypeOf<DebugTextField>());
            Assert.That(builder.Build().Controls, Has.Count.EqualTo(7));
        }

        private static DebugSlider CreateSlider(float minimum, float maximum)
        {
            return new DebugSlider(
                "Volume",
                minimum,
                maximum,
                () => 0f,
                _ => { });
        }
    }
}
