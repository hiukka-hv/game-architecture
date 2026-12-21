using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Shows one page at a time and slides to the next by a swipe or, after a while, by itself; the pages repeat
    /// endlessly both ways, such as packs on an offer or event banners. One dot per page marks the shown one; a single
    /// page has no dots and does not move. The pages lie under this object, which needs a raycast target for the swipe;
    /// a swipe that starts on a page's button does not click it. The hidden pages wait off the screen, so no mask is
    /// needed. Runs on real time, so it moves while the game is paused. Main thread only.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/Page Carousel")]
    [DisallowMultipleComponent]
    public sealed class UGuiPageCarousel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float Settled = 0.001f;

        [Tooltip("Seconds a page shows before the next slides in by itself; 0 waits for a swipe.")]
        [SerializeField, Min(0f)] private float autoNextSeconds = 4f;

        [Tooltip("Seconds a slide takes, about.")]
        [SerializeField, Min(0.01f)] private float slideSeconds = 0.3f;

        [Tooltip("Share of a page's width a swipe must cover to change the page.")]
        [SerializeField, Range(0.05f, 0.5f)] private float swipeShare = 0.15f;

        [Tooltip("Space between two pages, on top of what keeps the hidden ones off the screen.")]
        [SerializeField, Min(0f)] private float gap = 60f;

        [Tooltip("Optional: the dot copied for each page; the copies sit beside it, centered on its parent.")]
        [SerializeField] private Image dot;

        [Tooltip("From one dot's center to the next, in canvas units.")]
        [SerializeField, Min(0f)] private float dotSpacing = 54f;

        [Tooltip("The dot of the page on screen.")]
        [SerializeField] private Sprite shownDot;

        [Tooltip("The dots of the other pages.")]
        [SerializeField] private Sprite hiddenDot;

        private readonly List<RectTransform> _pages = new List<RectTransform>();
        private readonly List<Image> _dots = new List<Image>();
        private RectTransform _rect;
        private RectTransform _screen;
        private float _placedStep;
        private float _position;
        private float _target;
        private float _velocity;
        private float _wait;
        private float _dragFrom;
        private bool _dragging;
        private bool _held;
        private bool _locked;

        /// <summary>Raised with the page's index when a page becomes the shown one, the first included.</summary>
        public event Action<int> PageShown;

        /// <summary>The shown page, or the one sliding in; -1 without pages.</summary>
        public int Current => _pages.Count == 0 ? -1 : Wrap(Mathf.RoundToInt(_target), _pages.Count);

        /// <summary>Holds the shown page: no swipe and no automatic next, such as while it is being bought.</summary>
        public bool Locked
        {
            get => _locked;
            set
            {
                _locked = value;
                _wait = 0;
                if (value && _dragging)
                {
                    _dragging = false;
                    SlideTo(Mathf.RoundToInt(_dragFrom));
                }
            }
        }

        private RectTransform Rect => _rect != null ? _rect : _rect = (RectTransform)transform;

        private bool CanMove => _pages.Count > 1 && !_locked;

        public void ValidateConfiguration()
        {
            if (dot != null && (shownDot == null || hiddenDot == null))
            {
                throw new InvalidOperationException($"Page carousel '{name}' has a dot but not both dot sprites.");
            }
        }

        /// <summary>Shows these pages from <paramref name="first"/> on; the caller turns the others off.</summary>
        public void Show(IReadOnlyList<RectTransform> pages, int first = 0)
        {
            _pages.Clear();
            _pages.AddRange(pages);
            _dragging = false;
            _held = false;
            _velocity = 0;
            _position = _target = _pages.Count == 0 ? 0 : Wrap(first, _pages.Count);
            _wait = 0;
            Place();
            ShowDots();
            if (_pages.Count > 0)
            {
                PageShown?.Invoke(Current);
            }
        }

        public void OnPointerDown(PointerEventData eventData) => _held = true;

        public void OnPointerUp(PointerEventData eventData)
        {
            _held = false;
            _wait = 0;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!CanMove)
            {
                return;
            }

            _dragging = true;
            _dragFrom = _target;
            _velocity = 0;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging)
            {
                return;
            }

            // At most one page per swipe, so a page is never skipped.
            _position = _dragFrom - Mathf.Clamp(DragPages(eventData), -1f, 1f);
            Place();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _held = false;
            if (!_dragging)
            {
                return;
            }

            _dragging = false;
            float moved = DragPages(eventData) * Step() / Mathf.Max(1f, Rect.rect.width);
            int next = moved > swipeShare ? -1 : moved < -swipeShare ? 1 : 0;
            SlideTo(Mathf.RoundToInt(_dragFrom) + next);
        }

        private void OnDisable()
        {
            _held = false;
            if (_dragging)
            {
                _dragging = false;
                _position = _target;
            }
        }

        private void Update() => Tick(Time.unscaledDeltaTime);

        internal void Tick(float seconds)
        {
            if (_dragging || _pages.Count == 0)
            {
                return;
            }

            if (!Mathf.Approximately(_position, _target))
            {
                Slide(seconds);
                return;
            }

            // The screen changed size, such as an unfolded phone: the hidden pages stay off it.
            if (!Mathf.Approximately(_placedStep, Step()))
            {
                Place();
            }

            if (!CanMove || _held || autoNextSeconds <= 0)
            {
                return;
            }

            _wait += seconds;
            if (_wait >= autoNextSeconds)
            {
                SlideTo(Mathf.RoundToInt(_target) + 1);
            }
        }

        private void Slide(float seconds)
        {
            if (seconds <= 0)
            {
                return;
            }

            _position = Mathf.SmoothDamp(_position, _target, ref _velocity, slideSeconds / 3f, Mathf.Infinity, seconds);
            if (Mathf.Abs(_position - _target) < Settled)
            {
                // Kept within one round, so the position never grows past what a float holds exactly.
                _position = _target = Current;
                _velocity = 0;
            }

            Place();
        }

        private void SlideTo(int page)
        {
            int before = Current;
            _target = page;
            _wait = 0;
            if (Current != before)
            {
                ShowDots();
                PageShown?.Invoke(Current);
            }
        }

        private void Place()
        {
            float step = _placedStep = Step();
            for (int i = 0; i < _pages.Count; i++)
            {
                RectTransform page = _pages[i];
                page.anchoredPosition = new Vector2(Offset(i, _position, _pages.Count) * step, page.anchoredPosition.y);
            }
        }

        private void ShowDots()
        {
            if (dot == null)
            {
                return;
            }

            int count = _pages.Count > 1 ? _pages.Count : 0;
            if (_dots.Count == 0)
            {
                _dots.Add(dot);
            }

            while (_dots.Count < count)
            {
                _dots.Add(Instantiate(dot, dot.transform.parent, false));
            }

            for (int i = 0; i < _dots.Count; i++)
            {
                Image pageDot = _dots[i];
                pageDot.gameObject.SetActive(i < count);
                pageDot.sprite = i == Current ? shownDot : hiddenDot;
                RectTransform place = pageDot.rectTransform;
                place.anchoredPosition = new Vector2((i - (count - 1) / 2f) * dotSpacing, place.anchoredPosition.y);
            }
        }

        // How many pages the finger moved, in this object's own units whatever the canvas scale.
        private float DragPages(PointerEventData eventData)
        {
            Camera view = eventData.pressEventCamera;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, eventData.position, view, out Vector2 now)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, eventData.pressPosition, view,
                    out Vector2 from) ? (now.x - from.x) / Step() : 0;
        }

        // From one page to the next: far enough that the hidden ones are off the screen, however wide it is.
        private float Step()
        {
            if (_screen == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                _screen = canvas != null ? (RectTransform)canvas.rootCanvas.transform : null;
            }

            float screen = _screen != null ? _screen.rect.width : 0;
            return Mathf.Max(1f, (Mathf.Max(screen, Rect.rect.width) + Rect.rect.width) / 2f + gap);
        }

        /// <summary>Pages between <paramref name="page"/> and the shown spot, the short way around.</summary>
        internal static float Offset(int page, float position, int count) => count < 2 ? 0
            : Mathf.Repeat(page - position + count / 2f, count) - count / 2f;

        private static int Wrap(int page, int count) => ((page % count) + count) % count;
    }
}
