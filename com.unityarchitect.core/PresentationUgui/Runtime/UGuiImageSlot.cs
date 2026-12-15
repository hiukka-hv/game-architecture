using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Sizes an <see cref="Image"/> from its sprite whenever the sprite changes, so art set by code or data keeps
    /// its proportions: <see cref="ImageSlotSize.Native"/> uses the sprite's pixel size and
    /// <see cref="ImageSlotSize.FitInBox"/> shrinks that size into <see cref="Box"/>. The sprite saved in the prefab
    /// is the demo shown while editing and until code sets another. Runs in the Editor too; main thread only.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/Image Slot")]
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    public sealed class UGuiImageSlot : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Native: the sprite's pixel size. Fit In Box: that size, shrunk to fit the box.")]
        private ImageSlotSize size = ImageSlotSize.FitInBox;

        [SerializeField]
        [Tooltip("The largest size the art may take, in canvas units. Used by Fit In Box.")]
        private Vector2 box = new Vector2(400f, 400f);

        [SerializeField]
        [Tooltip("Grows the art up to the box when it is smaller. Used by Fit In Box.")]
        private bool growToBox;

        private Image _image;
        private Sprite _sized;
        private Vector2 _sizedBox;

        public Vector2 Box => box;
        public ImageSlotSize Size => size;
        public Image Image => _image != null ? _image : _image = GetComponent<Image>();

        /// <summary>Shows <paramref name="sprite"/> at its size; null hides the image.</summary>
        public void Set(Sprite sprite)
        {
            Image.sprite = sprite;
            Image.enabled = sprite != null;
            Apply();
        }

        /// <summary>The size the slot gives <paramref name="sprite"/>, in canvas units.</summary>
        public Vector2 SizeFor(Sprite sprite)
        {
            if (sprite == null)
            {
                return ((RectTransform)transform).sizeDelta;
            }

            Vector2 native = sprite.rect.size / Mathf.Max(0.0001f, Image.pixelsPerUnitMultiplier);
            if (size == ImageSlotSize.Native || native.x <= 0f || native.y <= 0f)
            {
                return native;
            }

            float scale = Mathf.Min(box.x / native.x, box.y / native.y);
            return native * (growToBox ? scale : Mathf.Min(1f, scale));
        }

        /// <summary>Sizes the image for its current sprite.</summary>
        public void Apply()
        {
            Sprite sprite = Image.sprite;
            _sized = sprite;
            _sizedBox = box;
            if (sprite == null)
            {
                return;
            }

            Image.preserveAspect = true;
            var rect = (RectTransform)transform;
            Vector2 target = SizeFor(sprite);
            if (rect.anchorMin == rect.anchorMax && rect.sizeDelta != target)
            {
                rect.sizeDelta = target;
            }
        }

        private void OnEnable() => Apply();

        private void LateUpdate()
        {
            if (Image.sprite != _sized || _sizedBox != box)
            {
                Apply();
            }
        }

#if UNITY_EDITOR
        private void OnValidate() => _sized = null;
#endif
    }

    /// <summary>How <see cref="UGuiImageSlot"/> sizes its art.</summary>
    public enum ImageSlotSize
    {
        Native,
        FitInBox,
    }
}
