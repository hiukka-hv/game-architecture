using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Shop
{
    /// <summary>
    /// The Shop popup: pack rows under Layout Groups, a status line and Restore / Close buttons. Rows are copies of
    /// an inactive template row, chosen by the pack's Shop style: a styled section has its own template and list
    /// (such as a coin grid), any other pack uses the default row. Rows are reused when the list is drawn again.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopView : MonoBehaviour, IShopView
    {
        [SerializeField, Tooltip("Parent of the pack rows; holds the Layout Group.")]
        private RectTransform packList;

        [SerializeField, Tooltip("Inactive row copied for each pack.")]
        private ShopPackView packTemplate;

        [SerializeField, Tooltip("Rows for packs with a Shop style; each template names its style.")]
        private List<ShopSection> sections = new List<ShopSection>();

        [SerializeField, Tooltip("Optional; a game whose Shop shows no status leaves it empty.")]
        private MonoBehaviour statusText;

        [SerializeField]
        private MonoBehaviour restoreButton;

        [SerializeField]
        private MonoBehaviour closeButton;

        private readonly List<ShopPackView> _rows = new List<ShopPackView>();
        private readonly Dictionary<ShopPackView, List<ShopPackView>> _rowsByTemplate =
            new Dictionary<ShopPackView, List<ShopPackView>>();
        private bool _isListening;

        public event Action<string> PurchaseRequested;
        public event Action RestoreRequested;
        public event Action CloseRequested;

        public IReadOnlyList<ShopPackView> Rows => _rows;

        public RectTransform PackAnchor(string packId)
        {
            foreach (ShopPackView row in _rows)
            {
                if (row != null && row.PackId == packId)
                {
                    return (RectTransform)row.transform;
                }
            }

            return null;
        }

        public void ValidateConfiguration()
        {
            if (packList == null || packTemplate == null)
            {
                throw new InvalidOperationException($"Shop view '{name}' needs its pack list and row template.");
            }

            packTemplate.ValidateConfiguration();
            foreach (ShopSection section in sections)
            {
                if (section == null || section.list == null || section.template == null)
                {
                    throw new InvalidOperationException($"Shop view '{name}' has a section without its list or " +
                        "row template.");
                }

                section.template.ValidateConfiguration();
            }

            if (statusText != null)
            {
                Resolve<IUiTextContent>(statusText, nameof(statusText));
            }

            Resolve<IActionButtonView>(restoreButton, nameof(restoreButton));
            Resolve<IActionButtonView>(closeButton, nameof(closeButton));
        }

        public void SetPacks(IReadOnlyList<ShopPackItem> packs)
        {
            if (packs == null)
            {
                throw new ArgumentNullException(nameof(packs));
            }

            var used = new Dictionary<ShopPackView, int>();
            _rows.Clear();
            foreach (ShopPackItem pack in packs)
            {
                ShopSection section = SectionOf(pack.Style);
                ShopPackView template = section?.template ?? packTemplate;
                if (!_rowsByTemplate.TryGetValue(template, out List<ShopPackView> rows))
                {
                    _rowsByTemplate[template] = rows = new List<ShopPackView>();
                }

                used.TryGetValue(template, out int index);
                used[template] = index + 1;
                if (index == rows.Count)
                {
                    ShopPackView row = Instantiate(template, section?.list ?? packList);
                    row.name = template.name;
                    row.PurchaseRequested += OnPurchaseRequested;
                    rows.Add(row);
                }

                rows[index].gameObject.SetActive(true);
                rows[index].Show(pack);
                _rows.Add(rows[index]);
            }

            foreach (KeyValuePair<ShopPackView, List<ShopPackView>> entry in _rowsByTemplate)
            {
                used.TryGetValue(entry.Key, out int count);
                for (int i = count; i < entry.Value.Count; i++)
                {
                    entry.Value[i].gameObject.SetActive(false);
                }
            }
        }

        public void SetStatus(string value)
        {
            if (statusText != null)
            {
                Resolve<IUiTextContent>(statusText, nameof(statusText)).SetLiteralText(value);
            }
        }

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

            foreach (ShopSection section in sections.Where(section => section?.template != null))
            {
                section.template.gameObject.SetActive(false);
            }
        }

        private ShopSection SectionOf(string style) => string.IsNullOrEmpty(style)
            ? null
            : sections.FirstOrDefault(section => section?.template != null && section.template.Style == style);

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

    /// <summary>A part of the Shop that draws the packs of one style, such as a grid of coin packs.</summary>
    [Serializable]
    public sealed class ShopSection
    {
        [Tooltip("Parent of the rows; holds the Layout Group.")]
        public RectTransform list;

        [Tooltip("Inactive row copied for each pack of the template's style.")]
        public ShopPackView template;
    }
}
