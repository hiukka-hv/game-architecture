using NUnit.Framework;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class UGuiTabBarTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void Select_ShowsOnlyThePageOfTheSelectedTab()
        {
            UGuiTabBar bar = Bar(false, false, false);

            Assert.That(bar.Select(1), Is.True);

            Assert.That(PageShown(bar, 0), Is.False);
            Assert.That(PageShown(bar, 1), Is.True);
            Assert.That(PageShown(bar, 2), Is.False);
            Assert.That(bar.SelectedIndex, Is.EqualTo(1));
        }

        [Test]
        public void Select_ALockedTab_KeepsTheCurrentOne()
        {
            UGuiTabBar bar = Bar(false, true, false);
            bar.Select(2);

            Assert.That(bar.Select(1), Is.False);

            Assert.That(bar.SelectedIndex, Is.EqualTo(2));
            Assert.That(PageShown(bar, 2), Is.True);
            Assert.That(PageShown(bar, 1), Is.False);
        }

        [Test]
        public void Select_RaisesSelectedOncePerChange()
        {
            UGuiTabBar bar = Bar(false, false);
            int raised = 0;
            bar.Selected += _ => raised++;

            bar.Select(0);
            bar.Select(0);
            bar.Select(1);

            Assert.That(raised, Is.EqualTo(2));
        }

        [Test]
        public void Select_SwapsTheIdleFrameAndWidensTheSelectedTab()
        {
            UGuiTabBar bar = Bar(false, false);
            var idle = new GameObject("Idle");
            Transform tab = _root.transform.Find("Tab0");
            idle.transform.SetParent(tab);
            LayoutElement layout = tab.gameObject.AddComponent<LayoutElement>();
            var serialized = new SerializedObject(tab.GetComponent<UGuiTabButton>());
            serialized.FindProperty("layout").objectReferenceValue = layout;
            SerializedProperty parts = serialized.FindProperty("idleOnly");
            parts.arraySize = 1;
            parts.GetArrayElementAtIndex(0).objectReferenceValue = idle;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            bar.Select(0);
            Assert.That(idle.activeSelf, Is.False);
            Assert.That(layout.preferredWidth, Is.EqualTo(248f));

            bar.Select(1);
            Assert.That(idle.activeSelf, Is.True);
            Assert.That(layout.preferredWidth, Is.EqualTo(208f));
        }

        [Test]
        public void Select_KeepsTheLeavingPageUntilTheSlideEnds()
        {
            UGuiTabBar bar = Bar(false, false, false);
            bar.Select(0);

            bar.Select(1);
            Assert.That(PageShown(bar, 0), Is.True, "the old page slides out");
            Assert.That(PageShown(bar, 1), Is.True);

            bar.Select(2);
            Assert.That(PageShown(bar, 0), Is.False, "a new change ends the running slide");
            Assert.That(PageShown(bar, 1), Is.True, "the page left now slides out");
            Assert.That(PageShown(bar, 2), Is.True);
        }

        private UGuiTabBar Bar(params bool[] locked)
        {
            _root = new GameObject("TabBar", typeof(RectTransform));
            var tabs = new UGuiTabButton[locked.Length];
            for (int i = 0; i < locked.Length; i++)
            {
                var page = new GameObject($"Page{i}", typeof(RectTransform));
                page.transform.SetParent(_root.transform);
                var tabObject = new GameObject($"Tab{i}", typeof(RectTransform), typeof(Button));
                tabObject.transform.SetParent(_root.transform);
                tabs[i] = tabObject.AddComponent<UGuiTabButton>();
                var tab = new SerializedObject(tabs[i]);
                tab.FindProperty("button").objectReferenceValue = tabObject.GetComponent<Button>();
                tab.FindProperty("page").objectReferenceValue = page;
                tab.FindProperty("locked").boolValue = locked[i];
                tab.ApplyModifiedPropertiesWithoutUndo();
            }

            UGuiTabBar bar = _root.AddComponent<UGuiTabBar>();
            var serialized = new SerializedObject(bar);
            SerializedProperty list = serialized.FindProperty("tabs");
            list.arraySize = tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return bar;
        }

        private bool PageShown(UGuiTabBar bar, int index) =>
            _root.transform.Find($"Page{index}").gameObject.activeSelf;
    }
}
