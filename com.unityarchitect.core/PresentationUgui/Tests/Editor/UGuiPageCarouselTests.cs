using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class UGuiPageCarouselTests
    {
        private readonly List<int> _shown = new List<int>();
        private GameObject _root;
        private UGuiPageCarousel _carousel;
        private RectTransform[] _pages;

        [SetUp]
        public void SetUp()
        {
            _shown.Clear();
            _root = new GameObject("Carousel", typeof(RectTransform), typeof(UGuiPageCarousel));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(800, 400);
            _carousel = _root.GetComponent<UGuiPageCarousel>();
            _carousel.PageShown += _shown.Add;
            _pages = new[] { Page("A"), Page("B") };
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void AutoNext_RepeatsThePagesEndlessly()
        {
            _carousel.Show(_pages);
            Run(14f);

            Assert.That(_shown, Is.EqualTo(new[] { 0, 1, 0, 1 }));
        }

        [TestCase(-400f, 1)]
        [TestCase(400f, 1)]
        [TestCase(-60f, 0)]
        public void Swipe_ChangesThePageEitherWayOrComesBack(float pixels, int expected)
        {
            _carousel.Show(_pages);
            Swipe(pixels);
            Run(1f);

            Assert.That(_carousel.Current, Is.EqualTo(expected));
            Assert.That(_pages[expected].anchoredPosition.x, Is.EqualTo(0).Within(1f));
        }

        [Test]
        public void SwipesTheSameWay_GoAroundWithoutAnEnd()
        {
            _carousel.Show(_pages);
            for (int i = 0; i < 5; i++)
            {
                Swipe(-400f);
                Run(1f);
            }

            Assert.That(_shown, Is.EqualTo(new[] { 0, 1, 0, 1, 0, 1 }));
        }

        [Test]
        public void Locked_OrHeld_StaysOnItsPage()
        {
            _carousel.Show(_pages);
            _carousel.Locked = true;
            Swipe(-400f);
            Run(10f);
            Assert.That(_carousel.Current, Is.Zero);

            _carousel.Locked = false;
            _carousel.OnPointerDown(null);
            Run(10f);
            Assert.That(_carousel.Current, Is.Zero);

            _carousel.OnPointerUp(null);
            Run(5f);
            Assert.That(_carousel.Current, Is.EqualTo(1));
        }

        [Test]
        public void OnePage_DoesNotMove()
        {
            _carousel.Show(new[] { _pages[0] });
            Swipe(-400f);
            Run(10f);

            Assert.That(_shown, Is.EqualTo(new[] { 0 }));
            Assert.That(_pages[0].anchoredPosition.x, Is.Zero);
        }

        [Test]
        public void Dots_AreCopiedForThePagesAndCentered()
        {
            Image dot = Dot();
            _carousel.Show(new[] { _pages[0], _pages[1], Page("C") });

            Transform row = dot.transform.parent;
            Assert.That(row.childCount, Is.EqualTo(3));
            Assert.That(new[] { X(row, 0), X(row, 1), X(row, 2) }, Is.EqualTo(new[] { -54f, 0f, 54f }));

            _carousel.Show(_pages);
            Assert.That(row.childCount, Is.EqualTo(3), "the third dot is kept for later");
            Assert.That(row.GetChild(2).gameObject.activeSelf, Is.False);
            Assert.That(new[] { X(row, 0), X(row, 1) }, Is.EqualTo(new[] { -27f, 27f }));

            _carousel.Show(new[] { _pages[0] });
            Assert.That(dot.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void ValidateConfiguration_NeedsBothDotSprites()
        {
            Assert.DoesNotThrow(() => _carousel.ValidateConfiguration());

            Dot();
            Assert.Throws<System.InvalidOperationException>(() => _carousel.ValidateConfiguration());
        }

        private Image Dot()
        {
            var row = new GameObject("Dots", typeof(RectTransform)).transform;
            row.SetParent(_root.transform, false);
            Image dot = new GameObject("Dot", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dot.transform.SetParent(row, false);
            var serialized = new SerializedObject(_carousel);
            serialized.FindProperty("dot").objectReferenceValue = dot;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return dot;
        }

        private static float X(Transform row, int index) =>
            ((RectTransform)row.GetChild(index)).anchoredPosition.x;

        private void Run(float seconds)
        {
            for (float time = 0; time < seconds; time += 0.02f)
            {
                _carousel.Tick(0.02f);
            }
        }

        private void Swipe(float pixels)
        {
            var pointer = new PointerEventData(null) { pressPosition = Vector2.zero, position = Vector2.zero };
            _carousel.OnBeginDrag(pointer);
            pointer.position = new Vector2(pixels, 0);
            _carousel.OnDrag(pointer);
            _carousel.OnEndDrag(pointer);
        }

        private RectTransform Page(string name)
        {
            var page = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            page.SetParent(_root.transform, false);
            return page;
        }
    }
}
