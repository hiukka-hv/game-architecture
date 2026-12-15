using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Shop
{
    /// <summary>
    /// The Shop popup: a list of pack rows under a Layout Group, a status line and Restore / Close buttons. Rows are
    /// copies of an inactive template row; they are reused when the list is drawn again.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopView : MonoBehaviour, IShopView
    {
        [SerializeField, Tooltip("Parent of the pack rows; holds the Layout Group.")]
        private RectTransform packList;

        [SerializeField, Tooltip("Inactive row copied for each pack.")]
        private ShopPackView packTemplate;

        [SerializeField]
        private MonoBehaviour statusText;

        [SerializeField]
        private MonoBehaviour restoreButton;

        [SerializeField]
        private MonoBehaviour closeButton;

        private readonly List<ShopPackView> _rows = new List<ShopPackView>();
        private bool _isListening;

        public event Action<string> PurchaseRequested;
        public event Action RestoreRequested;
        public event Action CloseRequested;

        public IReadOnlyList<ShopPackView> Rows => _rows;

        public void ValidateConfiguration()
        {
            if (packList == null || packTemplate == null)
            {
                throw new InvalidOperationException($"Shop view '{name}' needs its pack list and row template.");
            }

            packTemplate.ValidateConfiguration();
            Resolve<IUiTextContent>(statusText, nameof(statusText));
            Resolve<IActionButtonView>(restoreButton, nameof(restoreButton));
            Resolve<IActionButtonView>(closeButton, nameof(closeButton));
        }

        public void SetPacks(IReadOnlyList<ShopPackItem> packs)
        {
            if (packs == null)
            {
                throw new ArgumentNullException(nameof(packs));
            }

            while (_rows.Count < packs.Count)
            {
                ShopPackView row = Instantiate(packTemplate, packList);
                row.name = packTemplate.name;
                row.PurchaseRequested += OnPurchaseRequested;
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < packs.Count;
                _rows[i].gameObject.SetActive(used);
                if (used)
                {
                    _rows[i].Show(packs[i]);
                }
            }
        }

        public void SetStatus(string value) =>
            Resolve<IUiTextContent>(statusText, nameof(statusText)).SetLiteralText(value);

        public void SetRestoreBusy(bool isBusy) => Restore().SetBusy(isBusy);

        public void SetCloseBusy(bool isBusy) => Close().SetBusy(isBusy);

        public void SetRestoreInteractable(bool isInteractable) => Restore().SetInteractable(isInteractable);

        public void SetCloseInteractable(bool isInteractable) => Close().SetInteractable(isInteractable);

        private void Awake()
        {
            if (packTemplate != null)
            {
                packTemplate.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            Restore().Clicked += OnRestoreClicked;
            Close().Clicked += OnCloseClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            Restore().Clicked -= OnRestoreClicked;
            Close().Clicked -= OnCloseClicked;
            _isListening = false;
        }

        private IActionButtonView Restore() => Resolve<IActionButtonView>(restoreButton, nameof(restoreButton));

        private IActionButtonView Close() => Resolve<IActionButtonView>(closeButton, nameof(closeButton));

        private T Resolve<T>(MonoBehaviour value, string fieldName) where T : class =>
            value as T ?? throw new InvalidOperationException(
                $"Shop view '{name}' field '{fieldName}' must implement {typeof(T).Name}.");

        private void OnPurchaseRequested(string packId) => PurchaseRequested?.Invoke(packId);

        private void OnRestoreClicked() => RestoreRequested?.Invoke();

        private void OnCloseClicked() => CloseRequested?.Invoke();
    }
}
