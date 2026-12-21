using System;
using System.Collections;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// A row of tabs where one is selected at a time and only its page is shown, such as the home screen's bottom
    /// bar. Starts on the default tab when enabled; a locked tab cannot be selected. Changing tab slides the new page in
    /// from the side of its tab while the old one slides out (unscaled time, so it runs while the game is paused).
    /// Each page should clip to its own bounds (a RectMask2D on its root): a background wider than the screen would
    /// otherwise show over the page beside it during the slide. Main thread only.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/Tab Bar")]
    [DisallowMultipleComponent]
    public sealed class UGuiTabBar : MonoBehaviour
    {
        [SerializeField] private UGuiTabButton[] tabs = Array.Empty<UGuiTabButton>();

        [SerializeField]
        [Tooltip("The tab selected when the screen opens.")]
        private int defaultTab;

        [SerializeField]
        [Tooltip("Seconds a page takes to slide in when the tab changes; 0 switches at once.")]
        private float slideDuration = 0.25f;

        private const float MaxStep = 1f / 30f;

        private int _selected = -1;
        private Coroutine _slide;
        private GameObject _leaving;
        private RectTransform _entering;

        /// <summary>Raised with the tab's index each time another tab is selected.</summary>
        public event Action<int> Selected;

        public int SelectedIndex => _selected;
        public int Count => tabs.Length;

        private void Awake()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                if (tabs[i] != null && tabs[i].Button != null)
                {
                    tabs[i].Button.onClick.AddListener(() => Select(index));
                }
            }
        }

        private void OnDisable() => FinishSlide();

        private void OnEnable()
        {
            _selected = -1;
            Select(defaultTab);
        }

        /// <summary>Selects the tab at <paramref name="index"/>; false when it is out of range or locked.</summary>
        public bool Select(int index)
        {
            if (index < 0 || index >= tabs.Length || tabs[index] == null || tabs[index].Locked)
            {
                return false;
            }

            if (index == _selected)
            {
                return true;
            }

            int previous = _selected;
            FinishSlide();
            _selected = index;
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] != null)
                {
                    tabs[i].Show(i == index);
                }
            }

            GameObject from = previous >= 0 && tabs[previous] != null ? tabs[previous].Page : null;
            GameObject to = tabs[index].Page;
            var entering = to != null ? to.transform as RectTransform : null;
            if (slideDuration > 0f && from != null && from != to && from.transform is RectTransform
                && entering != null && isActiveAndEnabled)
            {
                _slide = StartCoroutine(Slide(from, entering, index > previous ? 1f : -1f));
            }

            Selected?.Invoke(index);
            return true;
        }

        private IEnumerator Slide(GameObject from, RectTransform to, float side)
        {
            _leaving = from;
            _entering = to;
            from.SetActive(true);
            var leaving = (RectTransform)from.transform;
            float width = to.rect.width;
            MoveTo(to, side * width);
            MoveTo(leaving, 0f);
            // The frame the new page turns on in is slow (layout, text, its background): the slide starts after it,
            // and a slow frame later moves it one short step instead of jumping ahead.
            yield return null;
            for (float time = 0f; time < slideDuration; time += Mathf.Min(Time.unscaledDeltaTime, MaxStep))
            {
                float eased = 1f - Mathf.Pow(1f - time / slideDuration, 3f);
                float x = side * width * (1f - eased);
                MoveTo(to, x);
                MoveTo(leaving, x - side * width);
                yield return null;
            }

            _slide = null;
            FinishSlide();
        }

        private void FinishSlide()
        {
            if (_slide != null)
            {
                StopCoroutine(_slide);
                _slide = null;
            }

            if (_entering != null)
            {
                MoveTo(_entering, 0f);
                _entering = null;
            }

            if (_leaving != null)
            {
                MoveTo((RectTransform)_leaving.transform, 0f);
                _leaving.SetActive(false);
                _leaving = null;
            }
        }

        private static void MoveTo(RectTransform page, float x) =>
            page.anchoredPosition = new Vector2(x, page.anchoredPosition.y);
    }
}
