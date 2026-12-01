using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.EditorUi.Tests
{
    public sealed class EditorUiContractTests
    {
        private const float LineHeight = 18f;
        private const float LabelWidth = 120f;
        private const float ActionWidth = 80f;
        private const float MessageHeight = 36f;
        private const int InteractionReadyFrameLimit = 10;
        private const string TextFieldControlName =
            "UnityArchitect.EditorUi.Tests.TextField";
        private const string TextAreaControlName =
            "UnityArchitect.EditorUi.Tests.TextArea";
        private const string DoubleFieldControlName =
            "UnityArchitect.EditorUi.Tests.DoubleField";

        private static readonly float[] Widths =
        {
            240f,
            280f,
            320f,
            480f,
            680f,
            780f
        };

        private EditorUiInteractionWindow _interactionWindow;
        private EditorWindow _previousFocusedWindow;

        [TearDown]
        public void TearDown()
        {
            if (_interactionWindow != null)
            {
                _interactionWindow.Close();
                _interactionWindow = null;
            }

            if (_previousFocusedWindow != null)
            {
                _previousFocusedWindow.Focus();
                _previousFocusedWindow = null;
            }
        }

        [UnityTest]
        public IEnumerator FocusedFields_WhenClicked_AcquireFocusAndAcceptInput()
        {
            if (Application.isBatchMode)
            {
                Assert.Ignore(
                    "Native EditorWindow input dispatch requires an " +
                    "interactive Unity Editor.");
            }

            _previousFocusedWindow = EditorWindow.focusedWindow;
            _interactionWindow =
                ScriptableObject.CreateInstance<EditorUiInteractionWindow>();
            _interactionWindow.titleContent =
                new GUIContent("Editor UI Interaction Probe");
            _interactionWindow.position =
                new Rect(100f, 100f, 420f, 180f);
            _interactionWindow.ShowUtility();
            _interactionWindow.Focus();

            int frameCount = 0;
            while (!_interactionWindow.HasUsableFieldPositions &&
                   frameCount < InteractionReadyFrameLimit)
            {
                frameCount++;
                _interactionWindow.Repaint();
                yield return null;
            }

            Assert.That(
                _interactionWindow.HasUsableFieldPositions,
                Is.True,
                "The interaction probe did not receive a usable repaint.");

            SendClick(
                _interactionWindow,
                _interactionWindow.TextFieldPosition);
            _interactionWindow.Repaint();
            yield return null;

            Assert.That(
                _interactionWindow.FocusedControlName,
                Is.EqualTo(TextFieldControlName));
            string previousText = _interactionWindow.TextFieldValue;
            SendKey(_interactionWindow, 'x', KeyCode.X);
            _interactionWindow.Repaint();
            yield return null;
            Assert.That(
                _interactionWindow.TextFieldValue,
                Is.Not.EqualTo(previousText));

            SendClick(
                _interactionWindow,
                _interactionWindow.TextAreaPosition);
            _interactionWindow.Repaint();
            yield return null;

            Assert.That(
                _interactionWindow.FocusedControlName,
                Is.EqualTo(TextAreaControlName));
            string previousAreaText = _interactionWindow.TextAreaValue;
            SendKey(_interactionWindow, 'y', KeyCode.Y);
            _interactionWindow.Repaint();
            yield return null;
            Assert.That(
                _interactionWindow.TextAreaValue,
                Is.Not.EqualTo(previousAreaText));

            SendClick(
                _interactionWindow,
                _interactionWindow.DoubleFieldPosition);
            _interactionWindow.Repaint();
            yield return null;

            Assert.That(
                _interactionWindow.FocusedControlName,
                Is.EqualTo(DoubleFieldControlName));
            double previousNumber = _interactionWindow.DoubleFieldValue;
            SendKey(_interactionWindow, '2', KeyCode.Alpha2);
            SendClick(
                _interactionWindow,
                _interactionWindow.TextFieldPosition);
            _interactionWindow.Repaint();
            yield return null;
            Assert.That(
                _interactionWindow.DoubleFieldValue,
                Is.Not.EqualTo(previousNumber));
        }

        [Test]
        public void PropertyLayout_WithoutAction_WhenMinimumControlCannotFit_Stacks()
        {
            EditorUiProperty.Layout layout = EditorUiProperty.CalculateLayout(
                new Rect(12f, 8f, 320f, 0f), LineHeight, LabelWidth, false, 0f, minimumControlWidth: 250f);
            Assert.That(layout.IsStacked, Is.True);
            Assert.That(layout.Control.width, Is.EqualTo(320f));
            AssertInside(layout.Bounds, layout.Control);
        }

        [TestCase(0f)]
        [TestCase(0.5f)]
        public void ListLayout_WhenWidthIsTiny_SelectionOriginStaysBounded(float width)
        {
            EditorUiList.RowLayout layout = EditorUiList.CalculateRowLayout(new Rect(4f, 7f, width, 0f), LineHeight, true);
            Assert.That(layout.Selection.xMin, Is.InRange(layout.Bounds.xMin, layout.Bounds.xMax));
            Assert.That(layout.Selection.xMax, Is.LessThanOrEqualTo(layout.Bounds.xMax));
        }

        private sealed class StringTarget : ScriptableObject
        {
            public string value = "old";
        }

        private sealed class NumericTarget : ScriptableObject
        {
            public int value;
        }

        [Test]
        public void ApplyStringToTargets_WhenLaterTargetIsInvalid_DoesNotChangeEarlierTarget()
        {
            StringTarget first = ScriptableObject.CreateInstance<StringTarget>();
            NumericTarget invalid = ScriptableObject.CreateInstance<NumericTarget>();
            try
            {
                Assert.Throws<ArgumentException>(() => EditorUiProperty.ApplyStringToTargets(
                    new UnityEngine.Object[] { first, invalid }, "value", "new", "Test selection"));
                Assert.That(first.value, Is.EqualTo("old"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(invalid);
            }
        }

        [Test]
        public void ApplyStringToTargets_WhenDuplicateOrUnchanged_OnlyChangesUniqueTarget()
        {
            StringTarget first = ScriptableObject.CreateInstance<StringTarget>();
            StringTarget unchanged = ScriptableObject.CreateInstance<StringTarget>();
            unchanged.value = "new";
            try
            {
                Assert.That(EditorUiProperty.ApplyStringToTargets(
                    new UnityEngine.Object[] { first, null, first, unchanged }, "value", "new", "Test selection"), Is.EqualTo(1));
                Assert.That(first.value, Is.EqualTo("new"));
                Assert.That(unchanged.value, Is.EqualTo("new"));
                Assert.That(EditorUiProperty.ApplyStringToTargets(
                    new UnityEngine.Object[] { first, unchanged }, "value", "new", "Test selection"), Is.Zero);
            }
            finally
            {
                Undo.ClearUndo(first);
                Undo.ClearUndo(unchanged);
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(unchanged);
            }
        }

        [TestCaseSource(nameof(Widths))]
        public void PropertyLayout_ForSupportedWidth_StaysBounded(
            float width)
        {
            EditorUiProperty.Layout layout =
                EditorUiProperty.CalculateLayout(
                    new Rect(12f, 8f, width, 0f),
                    LineHeight,
                    LabelWidth,
                    true,
                    ActionWidth,
                    MessageHeight);

            Assert.That(layout.Height, Is.GreaterThan(0f));
            Assert.That(layout.IsStacked, Is.EqualTo(width < 320f));
            AssertInside(layout.Bounds, layout.Label);
            AssertInside(layout.Bounds, layout.Control);
            AssertInside(layout.Bounds, layout.Action);
            AssertInside(layout.Bounds, layout.Message);
            AssertNoOverlap(layout.Label, layout.Control);
            AssertNoOverlap(layout.Label, layout.Action);
            AssertNoOverlap(layout.Label, layout.Message);
            AssertNoOverlap(layout.Control, layout.Action);
            AssertNoOverlap(layout.Control, layout.Message);
            AssertNoOverlap(layout.Action, layout.Message);
            Assert.That(
                EditorUiProperty.GetHeight(
                    width,
                    LineHeight,
                    LabelWidth,
                    true,
                    ActionWidth,
                    MessageHeight),
                Is.EqualTo(layout.Height));
        }

        [TestCaseSource(nameof(Widths))]
        public void ListLayout_ForSupportedWidth_StaysBounded(
            float width)
        {
            EditorUiList.RowLayout layout =
                EditorUiList.CalculateRowLayout(
                    new Rect(4f, 7f, width, 0f),
                    LineHeight,
                    true,
                    68f);

            Assert.That(
                layout.Bounds.height,
                Is.EqualTo(EditorUiMetrics.ListTwoLineHeight));
            AssertInside(layout.Bounds, layout.Selection);
            AssertInside(layout.Bounds, layout.Primary);
            AssertInside(layout.Bounds, layout.Secondary);
            AssertInside(layout.Bounds, layout.Badge);
            AssertNoOverlap(layout.Selection, layout.Primary);
            AssertNoOverlap(layout.Selection, layout.Secondary);
            AssertNoOverlap(layout.Selection, layout.Badge);
            AssertNoOverlap(layout.Primary, layout.Secondary);
            AssertNoOverlap(layout.Primary, layout.Badge);
            AssertNoOverlap(layout.Secondary, layout.Badge);
        }

        [TestCaseSource(nameof(Widths))]
        public void ListLayout_WithOversizedBadge_PreservesIdentity(
            float width)
        {
            EditorUiList.RowLayout layout =
                EditorUiList.CalculateRowLayout(
                    new Rect(4f, 7f, width, 0f),
                    LineHeight,
                    true,
                    width * 2f);

            AssertInside(layout.Bounds, layout.Primary);
            AssertInside(layout.Bounds, layout.Badge);
            AssertNoOverlap(layout.Primary, layout.Badge);
            Assert.That(
                layout.Primary.width,
                Is.GreaterThanOrEqualTo(
                    EditorUiMetrics.ListMinimumPrimaryWidth));
        }

        [TestCaseSource(nameof(Widths))]
        public void PropertyLayout_WithoutLabel_DoesNotReserveLabelSpace(
            float width)
        {
            EditorUiProperty.Layout layout =
                EditorUiProperty.CalculateLayout(
                    new Rect(0f, 0f, width, 0f),
                    LineHeight,
                    0f,
                    false,
                    0f);

            Assert.That(layout.Label.width, Is.EqualTo(0f));
            Assert.That(layout.Control.width, Is.EqualTo(width));
        }

        [Test]
        public void ButtonWidth_PreservesContentAndMinimum()
        {
            var style = new GUIStyle
            {
                padding = new RectOffset(4, 4, 0, 0)
            };
            var content = new GUIContent("Long Action");
            float contentWidth = style.CalcSize(content).x +
                                 EditorUiMetrics.ButtonHorizontalPadding;

            Assert.That(
                EditorUiLayout.MeasureButtonWidth(content, style, 12f),
                Is.GreaterThanOrEqualTo(contentWidth));
            Assert.That(
                EditorUiLayout.MeasureButtonWidth(content, style, 180f),
                Is.EqualTo(180f));
        }

        [Test]
        public void ButtonGroupWidth_UsesLongestFullLabelAcrossStyles()
        {
            var compactStyle = new GUIStyle
            {
                padding = new RectOffset(3, 3, 0, 0)
            };
            var primaryStyle = new GUIStyle
            {
                padding = new RectOffset(8, 8, 0, 0)
            };
            const string compactLabel = "Validate";
            const string primaryLabel =
                "Open Localization Manager";

            float width = EditorUiLayout.AccumulateButtonGroupWidth(
                0f,
                compactLabel,
                compactStyle,
                64f);
            width = EditorUiLayout.AccumulateButtonGroupWidth(
                width,
                primaryLabel,
                primaryStyle);

            float compactWidth = EditorUiLayout.MeasureButtonWidth(
                new GUIContent(compactLabel),
                compactStyle,
                64f);
            float primaryWidth = EditorUiLayout.MeasureButtonWidth(
                new GUIContent(primaryLabel),
                primaryStyle);

            Assert.That(
                width,
                Is.EqualTo(Mathf.Max(compactWidth, primaryWidth)));
        }

        [Test]
        public void ButtonGroupWidth_LongerLabelExpandsWholeGroup()
        {
            var style = new GUIStyle
            {
                padding = new RectOffset(4, 4, 0, 0)
            };
            float shortWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                0f,
                "Add",
                style);
            float longWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                0f,
                "Install / Update to Recommended",
                style);

            Assert.That(longWidth, Is.GreaterThan(shortWidth));
        }

        [Test]
        public void ButtonGroupWidth_AfterWarmup_DoesNotAllocate()
        {
            var style = new GUIStyle
            {
                padding = new RectOffset(4, 4, 0, 0)
            };
            EditorUiLayout.AccumulateButtonGroupWidth(
                0f,
                "Open Localization Manager",
                style);

            long allocationBefore =
                GC.GetAllocatedBytesForCurrentThread();
            float total = 0f;
            for (int index = 0; index < 1_000; index++)
            {
                float width = EditorUiLayout.AccumulateButtonGroupWidth(
                    0f,
                    "Validate",
                    style,
                    64f);
                width = EditorUiLayout.AccumulateButtonGroupWidth(
                    width,
                    "Open Localization Manager",
                    style);
                total += width;
            }

            long allocatedBytes =
                GC.GetAllocatedBytesForCurrentThread() - allocationBefore;

            Assert.That(total, Is.GreaterThan(0f));
            Assert.That(allocatedBytes, Is.EqualTo(0L));
        }

        [Test]
        public void CenteredPopupAnchor_ForLargeHost_IsCentered()
        {
            Rect anchor = EditorUiLayout.CalculateCenteredPopupAnchor(
                new Vector2(680f, 460f),
                new Vector2(480f, 440f));

            Assert.That(anchor.x, Is.EqualTo(100f));
            Assert.That(anchor.y, Is.EqualTo(10f));
            Assert.That(anchor.width, Is.EqualTo(480f));
            Assert.That(anchor.height, Is.EqualTo(0f));
        }

        [Test]
        public void CenteredPopupAnchor_ForSmallHost_ClampsToOrigin()
        {
            Rect anchor = EditorUiLayout.CalculateCenteredPopupAnchor(
                new Vector2(240f, 200f),
                new Vector2(480f, 440f));

            Assert.That(anchor.x, Is.EqualTo(0f));
            Assert.That(anchor.y, Is.EqualTo(0f));
        }

        [Test]
        public void SearchFilter_WithSameIdentity_ReusesSnapshot()
        {
            string[] source = { "alpha", "beta", "gamma" };
            int matchCalls = 0;
            var filter = new EditorUiList.SearchFilter<string>(
                (value, search) =>
                {
                    matchCalls++;
                    return value.IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) >= 0;
                });

            IReadOnlyList<int> first =
                filter.GetVisibleIndices(source, "a", 5);
            IReadOnlyList<int> second =
                filter.GetVisibleIndices(source, "a", 5);

            Assert.That(second, Is.SameAs(first));
            Assert.That(first.Count, Is.EqualTo(3));
            Assert.That(matchCalls, Is.EqualTo(source.Length));
            Assert.That(filter.Generation, Is.EqualTo(1));
        }

        [Test]
        public void SearchFilter_AfterInvalidation_RebuildsOnce()
        {
            string[] source = { "alpha", "beta", "gamma" };
            int matchCalls = 0;
            var filter = new EditorUiList.SearchFilter<string>(
                (value, search) =>
                {
                    matchCalls++;
                    return value.IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) >= 0;
                });

            filter.GetVisibleIndices(source, "et");
            filter.Invalidate();
            IReadOnlyList<int> rebuilt =
                filter.GetVisibleIndices(source, "et");
            filter.GetVisibleIndices(source, "et");

            Assert.That(rebuilt.Count, Is.EqualTo(1));
            Assert.That(matchCalls, Is.EqualTo(source.Length * 2));
            Assert.That(filter.Generation, Is.EqualTo(2));
        }

        [Test]
        public void SelectorContent_ForLoadingAssignedValue_PreservesIdentity()
        {
            var content = new GUIContent();

            GUIContent result = EditorUiProperty.UpdateSelectorContent(
                content,
                "iap.premium",
                "Select Product…",
                EditorUiProperty.SelectorState.Loading,
                "Catalog refresh is pending.");

            Assert.That(result, Is.SameAs(content));
            Assert.That(result.text, Is.EqualTo("iap.premium"));
            Assert.That(
                result.tooltip,
                Is.EqualTo("Catalog refresh is pending."));
        }

        [Test]
        public void SelectorContent_ForMixedValue_UsesMixedMarker()
        {
            var content = new GUIContent("stale", "stale");

            EditorUiProperty.UpdateSelectorContent(
                content,
                string.Empty,
                "Select…",
                EditorUiProperty.SelectorState.Mixed);

            Assert.That(content.text, Is.EqualTo("—"));
            Assert.That(content.tooltip, Is.Empty);
        }

        [TestCase(EditorUiProperty.SelectorState.Ambiguous)]
        [TestCase(EditorUiProperty.SelectorState.Error)]
        public void SelectorContent_ForInvalidAssignedValue_PreservesIdentity(
            EditorUiProperty.SelectorState state)
        {
            var content = new GUIContent();

            EditorUiProperty.UpdateSelectorContent(
                content,
                "assigned.id",
                "Select…",
                state,
                "Actionable error");

            Assert.That(content.text, Is.EqualTo("assigned.id"));
            Assert.That(content.tooltip, Is.EqualTo("Actionable error"));
        }

        [Test]
        public void PureGeometry_AfterWarmup_DoesNotAllocate()
        {
            EditorUiProperty.CalculateLayout(
                new Rect(0f, 0f, 320f, 0f),
                LineHeight,
                LabelWidth,
                true,
                ActionWidth,
                MessageHeight);
            EditorUiList.CalculateRowLayout(
                new Rect(0f, 0f, 320f, 0f),
                LineHeight,
                true,
                68f);
            EditorUiLayout.CalculateCenteredPopupAnchor(
                new Vector2(680f, 460f),
                new Vector2(480f, 440f));

            long allocationBefore =
                GC.GetAllocatedBytesForCurrentThread();
            float heightTotal = 0f;
            for (int index = 0; index < 1_000; index++)
            {
                EditorUiProperty.Layout property =
                    EditorUiProperty.CalculateLayout(
                        new Rect(0f, 0f, 320f, 0f),
                        LineHeight,
                        LabelWidth,
                        true,
                        ActionWidth,
                        MessageHeight);
                EditorUiList.RowLayout row =
                    EditorUiList.CalculateRowLayout(
                        new Rect(0f, 0f, 320f, 0f),
                        LineHeight,
                        true,
                        68f);
                Rect popup = EditorUiLayout.CalculateCenteredPopupAnchor(
                    new Vector2(680f, 460f),
                    new Vector2(480f, 440f));
                heightTotal += property.Height + row.Bounds.height +
                               popup.x + popup.y;
            }

            long allocatedBytes =
                GC.GetAllocatedBytesForCurrentThread() - allocationBefore;

            Assert.That(heightTotal, Is.GreaterThan(0f));
            Assert.That(allocatedBytes, Is.EqualTo(0L));
        }

        private static void AssertInside(Rect bounds, Rect child)
        {
            const float tolerance = 0.001f;
            Assert.That(child.width, Is.GreaterThanOrEqualTo(0f));
            Assert.That(child.height, Is.GreaterThanOrEqualTo(0f));
            Assert.That(child.xMin, Is.GreaterThanOrEqualTo(
                bounds.xMin - tolerance));
            Assert.That(child.yMin, Is.GreaterThanOrEqualTo(
                bounds.yMin - tolerance));
            Assert.That(child.xMax, Is.LessThanOrEqualTo(
                bounds.xMax + tolerance));
            Assert.That(child.yMax, Is.LessThanOrEqualTo(
                bounds.yMax + tolerance));
        }

        private static void AssertNoOverlap(Rect left, Rect right)
        {
            if (left.width <= 0f ||
                left.height <= 0f ||
                right.width <= 0f ||
                right.height <= 0f)
            {
                return;
            }

            Assert.That(left.Overlaps(right), Is.False);
        }

        private static void SendClick(
            EditorWindow window,
            Rect position)
        {
            Vector2 mousePosition = new Vector2(
                position.xMax - 8f,
                position.center.y);
            window.SendEvent(
                new Event
                {
                    type = EventType.MouseDown,
                    mousePosition = mousePosition,
                    button = 0,
                    clickCount = 1
                });
            window.SendEvent(
                new Event
                {
                    type = EventType.MouseUp,
                    mousePosition = mousePosition,
                    button = 0,
                    clickCount = 1
                });
        }

        private static void SendKey(
            EditorWindow window,
            char character,
            KeyCode keyCode)
        {
            window.SendEvent(
                new Event
                {
                    type = EventType.KeyDown,
                    character = character,
                    keyCode = keyCode
                });
            window.SendEvent(
                new Event
                {
                    type = EventType.KeyUp,
                    character = character,
                    keyCode = keyCode
                });
        }

        private sealed class EditorUiInteractionWindow : EditorWindow
        {
            private static readonly GUIContent TextFieldLabel =
                new GUIContent("Text");
            private static readonly GUIContent DoubleFieldLabel =
                new GUIContent("Number");

            public string TextFieldValue { get; private set; } = "text";

            public string TextAreaValue { get; private set; } = "area";

            public double DoubleFieldValue { get; private set; } = 1d;

            public Rect TextFieldPosition { get; private set; }

            public Rect TextAreaPosition { get; private set; }

            public Rect DoubleFieldPosition { get; private set; }

            public string FocusedControlName { get; private set; }

            public bool HasUsableFieldPositions =>
                TextFieldPosition.width > 100f &&
                TextAreaPosition.width > 100f &&
                DoubleFieldPosition.width > 100f;

            private void OnGUI()
            {
                float previousLabelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 100f;
                try
                {
                    TextFieldValue = EditorUiLayout.DrawFocusedTextField(
                        TextFieldLabel,
                        TextFieldValue,
                        TextFieldControlName);
                    Rect textFieldPosition = GUILayoutUtility.GetLastRect();

                    TextAreaValue = EditorUiLayout.DrawFocusedTextArea(
                        GUIContent.none,
                        TextAreaValue,
                        TextAreaControlName,
                        44f);
                    Rect textAreaPosition = GUILayoutUtility.GetLastRect();

                    DoubleFieldValue = EditorUiLayout.DrawFocusedDoubleField(
                        DoubleFieldLabel,
                        DoubleFieldValue,
                        DoubleFieldControlName);
                    Rect doubleFieldPosition = GUILayoutUtility.GetLastRect();

                    FocusedControlName = GUI.GetNameOfFocusedControl();
                    if (Event.current.type == EventType.Repaint)
                    {
                        TextFieldPosition = textFieldPosition;
                        TextAreaPosition = textAreaPosition;
                        DoubleFieldPosition = doubleFieldPosition;
                    }
                }
                finally
                {
                    EditorGUIUtility.labelWidth = previousLabelWidth;
                }
            }
        }
    }
}
