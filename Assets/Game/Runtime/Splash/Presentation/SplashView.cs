using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Splash
{
    [DisallowMultipleComponent]
    public sealed partial class SplashView : MonoBehaviour, IView
    {
        [Header("References")]
        [SerializeField]
        private CanvasGroup canvasGroup;

        [SerializeField]
        private Image iconImage;

        [SerializeField]
        private TextMeshProUGUI nameText;

        [SerializeField]
        private RectTransform iconTransform;

        [SerializeField]
        private RectTransform nameTransform;

        [Header("Enter Animation")]
        [Min(0f)]
        [SerializeField]
        private float backgroundEnterDuration;

        [Min(0f)]
        [SerializeField]
        private float iconEnterDuration;

        [Min(0f)]
        [SerializeField]
        private float nameEnterDuration;

        [Min(0f)]
        [SerializeField]
        private float iconEnterDelay;

        [Min(0f)]
        [SerializeField]
        private float nameEnterDelay;

        [Min(0f)]
        [SerializeField]
        private float iconStartScale;

        [Min(0f)]
        [SerializeField]
        private float nameStartScale;

        [Header("Exit Animation")]
        [Min(0f)]
        [SerializeField]
        private float backgroundExitDuration;

        [Min(0f)]
        [SerializeField]
        private float iconExitDuration;

        [Min(0f)]
        [SerializeField]
        private float nameExitDuration;

        [Min(0f)]
        [SerializeField]
        private float iconExitDelay;

        [Min(0f)]
        [SerializeField]
        private float nameExitDelay;

        [Min(0f)]
        [SerializeField]
        private float iconExitScale;

        [Min(0f)]
        [SerializeField]
        private float nameExitScale;

        private Sprite _applicationIconSprite;
        private float _titleFontSizeMax;

        public bool IsVisible =>
            gameObject.activeSelf &&
            canvasGroup != null &&
            canvasGroup.alpha > 0.001f;

        private void Awake()
        {
            ValidateReferences();
            ValidateConfiguration();

            Hide();
        }

        private void OnDestroy()
        {
            ReleaseApplicationIcon();
        }

        internal void ApplyBranding(Texture2D texture)
        {
            ValidateReferences();

            if (_titleFontSizeMax <= 0f)
            {
                _titleFontSizeMax = Mathf.Max(
                    1f,
                    nameText.enableAutoSizing ? nameText.fontSizeMax : nameText.fontSize);
            }

            nameText.richText = false;
            nameText.enableAutoSizing = true;
            nameText.fontSizeMax = _titleFontSizeMax;
            nameText.fontSizeMin = Mathf.Min(18f, _titleFontSizeMax);
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            nameText.text = Application.productName;

            if (_applicationIconSprite != null &&
                _applicationIconSprite.texture != texture)
            {
                ReleaseApplicationIcon();
            }

            if (texture != null && _applicationIconSprite == null)
            {
                // FullRect does not require readable texture pixels or an imported Sprite.
                _applicationIconSprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                _applicationIconSprite.name = "Splash Application Icon";
                _applicationIconSprite.hideFlags = HideFlags.DontSave;
            }

            iconImage.overrideSprite = null;
            iconImage.sprite = _applicationIconSprite;
            iconImage.type = Image.Type.Simple;
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
            iconImage.enabled = _applicationIconSprite != null;
        }

        private void ReleaseApplicationIcon()
        {
            Sprite ownedSprite = _applicationIconSprite;
            _applicationIconSprite = null;
            if (ownedSprite == null)
            {
                return;
            }

            if (iconImage != null && iconImage.sprite == ownedSprite)
            {
                iconImage.sprite = null;
            }

            if (Application.isPlaying)
            {
                Destroy(ownedSprite);
            }
            else
            {
                DestroyImmediate(ownedSprite);
            }
        }

        public void Show()
        {
            gameObject.SetActive(true);
            ApplyEnteredState();
        }

        public void Hide()
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            SetGraphicAlpha(iconImage, 0f);

            SetGraphicAlpha(nameText, 0f);

            gameObject.SetActive(false);
        }
    }
}
