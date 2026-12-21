using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// One tab of a <see cref="UGuiTabBar"/>: its button, the page it shows and how it looks when selected,
    /// idle or locked. The bar drives it; it holds no state of its own beyond the serialized locked flag.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/Tab Button")]
    [DisallowMultipleComponent]
    public sealed class UGuiTabButton : MonoBehaviour
    {
        [SerializeField] private Button button;

        [SerializeField]
        [Tooltip("The page shown while this tab is selected.")]
        private GameObject page;

        [SerializeField]
        [Tooltip("Shown only while this tab is selected: the raised frame and the label.")]
        private GameObject[] selectedOnly = new GameObject[0];

        [SerializeField]
        [Tooltip("Shown only while this tab is not selected, such as the idle frame.")]
        private GameObject[] idleOnly = new GameObject[0];

        [SerializeField]
        [Tooltip("Shown only while this tab is locked, such as a lock badge.")]
        private GameObject[] lockedOnly = new GameObject[0];

        [SerializeField]
        [Tooltip("The icon dimmed while locked.")]
        private Graphic icon;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("How opaque the icon is while locked.")]
        private float lockedIconAlpha = 0.5f;

        [SerializeField] private bool locked;

        [SerializeField]
        [Tooltip("The part that rises while selected; not the root, which the bar's layout group places.")]
        private RectTransform face;

        [SerializeField]
        [Tooltip("How far the selected tab rises, in canvas units.")]
        private float selectedRise = 24f;

        [SerializeField]
        [Tooltip("Optional: its preferred width switches so the selected tab is wider than the others.")]
        private LayoutElement layout;

        [SerializeField] private float idleWidth = 208f;
        [SerializeField] private float selectedWidth = 248f;

        private Vector2 _restPosition;
        private bool _hasRest;

        public Button Button => button;
        public GameObject Page => page;
        public bool Locked => locked;

        public void SetLocked(bool value)
        {
            locked = value;
            Show(false);
        }

        /// <summary>Shows the tab as selected or not, and its page with it.</summary>
        public void Show(bool selected)
        {
            selected &= !locked;
            if (page != null)
            {
                page.SetActive(selected);
            }

            foreach (GameObject part in selectedOnly)
            {
                if (part != null)
                {
                    part.SetActive(selected);
                }
            }

            foreach (GameObject part in idleOnly)
            {
                if (part != null)
                {
                    part.SetActive(!selected);
                }
            }

            foreach (GameObject part in lockedOnly)
            {
                if (part != null)
                {
                    part.SetActive(locked);
                }
            }

            if (icon != null)
            {
                icon.color = locked ? new Color(1f, 1f, 1f, lockedIconAlpha) : Color.white;
            }

            if (button != null)
            {
                button.interactable = !locked;
            }

            if (layout != null)
            {
                layout.preferredWidth = selected ? selectedWidth : idleWidth;
            }

            Raise(selected);
        }

        private void Raise(bool selected)
        {
            if (face == null)
            {
                return;
            }

            if (!_hasRest)
            {
                _restPosition = face.anchoredPosition;
                _hasRest = true;
            }

            face.anchoredPosition = _restPosition + (selected ? new Vector2(0f, selectedRise) : Vector2.zero);
        }
    }
}
