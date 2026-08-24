using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiVirtualizedListViewTests
    {
        private const float ItemHeight = 20f;
        private const float Spacing = 5f;

        private readonly List<int> _boundIndices = new List<int>();

        private GameObject _root;
        private ScrollRect _scrollRect;
        private RectTransform _viewport;
        private RectTransform _content;
        private RectTransform _itemTemplate;
        private UGuiVirtualizedListView _view;

        [SetUp]
        public void SetUp()
        {
            _boundIndices.Clear();
            _root = new GameObject(
                "Virtualized List",
                typeof(RectTransform),
                typeof(ScrollRect));
            _root.SetActive(false);
            _scrollRect = _root.GetComponent<ScrollRect>();

            _viewport = CreateRect("Viewport", _root.transform);
            _viewport.sizeDelta = new Vector2(200f, 100f);
            _content = CreateRect("Content", _viewport);
            _content.sizeDelta = new Vector2(200f, 0f);
            _itemTemplate = CreateRect("Item Template", _content);
            _itemTemplate.sizeDelta = new Vector2(200f, ItemHeight);
            _itemTemplate.gameObject.SetActive(false);

            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.viewport = _viewport;
            _scrollRect.content = _content;

            _view = _root.AddComponent<UGuiVirtualizedListView>();
            SerializedObject serialized = new SerializedObject(_view);
            serialized.FindProperty("scrollRect").objectReferenceValue =
                _scrollRect;
            serialized.FindProperty("viewport").objectReferenceValue =
                _viewport;
            serialized.FindProperty("content").objectReferenceValue =
                _content;
            serialized.FindProperty("itemTemplate").objectReferenceValue =
                _itemTemplate;
            serialized.FindProperty("itemHeight").floatValue = ItemHeight;
            serialized.FindProperty("spacing").floatValue = Spacing;
            serialized.FindProperty("extraVisibleItems").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_root);
        }

        [Test]
        public void ValidateConfiguration_WhenConfigured_DoesNotThrow()
        {
            Assert.That(
                () => _view.ValidateConfiguration(),
                Throws.Nothing);
        }

        [Test]
        public void ValidateConfiguration_WhenTemplateMissing_ThrowsActionable()
        {
            SerializedObject serialized = new SerializedObject(_view);
            serialized.FindProperty("itemTemplate").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => _view.ValidateConfiguration());

            Assert.That(exception.Message, Does.Contain("item template"));
        }

        [Test]
        public void SetItems_WhenConfigured_CreatesBoundedVisiblePool()
        {
            _view.SetItems(10, BindItem);

            List<RectTransform> pooledItems = GetPooledItems();
            Assert.That(_view.ItemCount, Is.EqualTo(10));
            Assert.That(_content.rect.height, Is.EqualTo(245f).Within(0.01f));
            Assert.That(pooledItems, Has.Count.EqualTo(6));
            Assert.That(CountActive(pooledItems), Is.EqualTo(6));
            Assert.That(_boundIndices, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }));
        }

        [Test]
        public void SetItems_WhenInputInvalid_RejectsBeforeMutation()
        {
            _view.SetItems(3, BindItem);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => _view.SetItems(-1, BindItem));
            Assert.Throws<ArgumentNullException>(
                () => _view.SetItems(1, null));

            Assert.That(_view.ItemCount, Is.EqualTo(3));
        }

        [Test]
        public void RefreshVisibleItems_WhenCalled_RebindsCurrentPool()
        {
            _view.SetItems(10, BindItem);
            _boundIndices.Clear();

            _view.RefreshVisibleItems();

            Assert.That(_boundIndices, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }));
        }

        [Test]
        public void ScrollToIndex_WhenValid_ClampsAndRebindsVisibleRange()
        {
            _view.SetItems(10, BindItem);
            _boundIndices.Clear();

            _view.ScrollToIndex(7);

            Assert.That(
                _content.anchoredPosition.y,
                Is.EqualTo(145f).Within(0.01f));
            Assert.That(_boundIndices, Is.EqualTo(new[] { 5, 6, 7, 8, 9 }));
        }

        [Test]
        public void ScrollToIndex_WhenOutOfRange_Throws()
        {
            _view.SetItems(3, BindItem);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => _view.ScrollToIndex(-1));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => _view.ScrollToIndex(3));
        }

        [Test]
        public void ClearItems_WhenCalled_ResetsStateAndHidesPool()
        {
            _view.SetItems(10, BindItem);
            List<RectTransform> pooledItems = GetPooledItems();

            _view.ClearItems();

            Assert.That(_view.ItemCount, Is.Zero);
            Assert.That(_content.rect.height, Is.Zero.Within(0.01f));
            Assert.That(CountActive(pooledItems), Is.Zero);
        }

        [Test]
        public void SetItems_WhenEmpty_AcceptsNullBinder()
        {
            _view.SetItems(0, null);

            Assert.That(_view.ItemCount, Is.Zero);
            Assert.That(_content.rect.height, Is.Zero.Within(0.01f));
            Assert.That(GetPooledItems(), Is.Empty);
        }

        private static RectTransform CreateRect(
            string name,
            Transform parent)
        {
            GameObject value = new GameObject(name, typeof(RectTransform));
            value.transform.SetParent(parent, false);
            return value.GetComponent<RectTransform>();
        }

        private void BindItem(RectTransform _, int index)
        {
            _boundIndices.Add(index);
        }

        private List<RectTransform> GetPooledItems()
        {
            List<RectTransform> values = new List<RectTransform>();
            for (int index = 0; index < _content.childCount; index++)
            {
                RectTransform child =
                    (RectTransform)_content.GetChild(index);
                if (!ReferenceEquals(child, _itemTemplate))
                {
                    values.Add(child);
                }
            }

            return values;
        }

        private static int CountActive(IReadOnlyList<RectTransform> items)
        {
            int count = 0;
            for (int index = 0; index < items.Count; index++)
            {
                if (items[index].gameObject.activeSelf)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
