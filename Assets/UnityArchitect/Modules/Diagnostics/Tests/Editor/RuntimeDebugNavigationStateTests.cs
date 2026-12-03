using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics.Tests
{
    [TestFixture]
    public sealed class RuntimeDebugNavigationStateTests
    {
        [Test]
        public void Navigation_WhenSelectingAndMoving_WrapsWithoutOpeningPages()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            Assert.That(navigation.TogglePicker(3), Is.True);
            Assert.That(navigation.SelectPage(2, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
            Assert.That(navigation.IsPickerOpen, Is.False);

            Assert.That(navigation.MoveSelection(1, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.Zero);
            Assert.That(navigation.MoveSelection(-1, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
        }

        [Test]
        public void Navigation_WhenDismissing_ClosesPickerBeforeHubOwner()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            Assert.That(navigation.DismissPicker(), Is.False);
            Assert.That(navigation.TogglePicker(2), Is.True);
            Assert.That(navigation.DismissPicker(), Is.True);
            Assert.That(navigation.IsPickerOpen, Is.False);
            Assert.That(navigation.DismissPicker(), Is.False);
        }

        [Test]
        public void Navigation_WhenMovingWithinGroup_WrapsInsidePageRange()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            navigation.SelectPage(3, 5);

            Assert.That(
                navigation.MoveSelection(1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
            Assert.That(
                navigation.MoveSelection(-1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(3));

            navigation.SelectPage(0, 5);

            Assert.That(
                navigation.MoveSelection(1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
        }
    }
}
