using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    [AddComponentMenu(
        "Unity Architect/Presentation/UGUI/Virtualized List View")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ScrollRect))]
    public sealed class UGuiVirtualizedListView : MonoBehaviour
    {
        [SerializeField]
        private ScrollRect scrollRect;

        [SerializeField]
        private RectTransform viewport;

        [SerializeField]
        private RectTransform content;

        [SerializeField]
        private RectTransform itemTemplate;

        [SerializeField]
        [Min(1f)]
        private float itemHeight = 64f;

        [SerializeField]
        [Min(0f)]
        private float spacing = 8f;

        [SerializeField]
        [Min(0)]
        private int extraVisibleItems = 2;

        private readonly List<RectTransform> _pooledItems =
            new List<RectTransform>();

        private Action<RectTransform, int> _bindItem;
        private int _itemCount;
        private int _firstVisibleIndex = -1;
        private bool _isListening;
        private bool _isRefreshing;

        public int ItemCount => _itemCount;

        public void ValidateConfiguration()
        {
            EnsureReferences();

            if (scrollRect == null ||
                viewport == null ||
                content == null ||
                itemTemplate == null)
            {
                throw new InvalidOperationException(
                    $"Virtualized list view '{name}' requires a ScrollRect, " +
                    "viewport, content, and item template.");
            }

            if (!ReferenceEquals(scrollRect.viewport, viewport) ||
                !ReferenceEquals(scrollRect.content, content))
            {
                throw new InvalidOperationException(
                    $"Virtualized list view '{name}' references must match " +
                    "its ScrollRect viewport and content.");
            }

            if (!ReferenceEquals(itemTemplate.parent, content))
            {
                throw new InvalidOperationException(
                    $"Virtualized list view '{name}' item template must be " +
                    "a direct child of its content.");
            }

            if (itemHeight <= 0f || spacing < 0f || extraVisibleItems < 0)
            {
                throw new InvalidOperationException(
                    $"Virtualized list view '{name}' requires a positive " +
                    "item height, non-negative spacing, and non-negative " +
                    "extra visible item count.");
            }
        }

        public void SetItems(
            int itemCount,
            Action<RectTransform, int> bindItem)
        {
            if (itemCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(itemCount));
            }

            if (itemCount > 0 && bindItem == null)
            {
                throw new ArgumentNullException(nameof(bindItem));
            }

            ValidateConfiguration();

            _itemCount = itemCount;
            _bindItem = bindItem;
            _firstVisibleIndex = -1;
            scrollRect.StopMovement();
            Vector2 position = content.anchoredPosition;
            position.y = 0f;
            content.anchoredPosition = position;
            UpdateContentHeight();
            RefreshVisibleItems();
        }

        public void ClearItems()
        {
            _itemCount = 0;
            _bindItem = null;
            _firstVisibleIndex = -1;

            if (scrollRect != null)
            {
                scrollRect.StopMovement();
            }

            if (content != null)
            {
                content.SetSizeWithCurrentAnchors(
                    RectTransform.Axis.Vertical,
                    0f);
            }

            SetPoolActive(false);
        }

        public void RefreshVisibleItems()
        {
            ValidateConfiguration();

            if (_isRefreshing)
            {
                return;
            }

            _isRefreshing = true;
            try
            {
                UpdateContentHeight();
                EnsurePoolCapacity();
                BindVisibleItems(true);
            }
            finally
            {
                _isRefreshing = false;
            }
        }

        public void ScrollToIndex(int index)
        {
            ValidateConfiguration();

            if (index < 0 || index >= _itemCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            float maximumOffset = Mathf.Max(
                0f,
                content.rect.height - viewport.rect.height);
            float offset = Mathf.Clamp(
                index * GetItemStride(),
                0f,
                maximumOffset);
            Vector2 position = content.anchoredPosition;
            position.y = offset;
            content.anchoredPosition = position;
            scrollRect.StopMovement();
            BindVisibleItems(true);
        }

        private void Reset()
        {
            scrollRect = GetComponent<ScrollRect>();
            viewport = scrollRect != null
                ? scrollRect.viewport
                : null;
            content = scrollRect != null
                ? scrollRect.content
                : null;
        }

        private void OnEnable()
        {
            EnsureReferences();
            Subscribe();

            if (_itemCount > 0 && _bindItem != null)
            {
                RefreshVisibleItems();
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!isActiveAndEnabled ||
                _isRefreshing ||
                _itemCount == 0 ||
                _bindItem == null)
            {
                return;
            }

            _firstVisibleIndex = -1;
            RefreshVisibleItems();
        }

        private void OnScrollValueChanged(Vector2 _)
        {
            BindVisibleItems(false);
        }

        private void EnsureReferences()
        {
            if (scrollRect == null)
            {
                scrollRect = GetComponent<ScrollRect>();
            }

            if (viewport == null && scrollRect != null)
            {
                viewport = scrollRect.viewport;
            }

            if (content == null && scrollRect != null)
            {
                content = scrollRect.content;
            }
        }

        private void Subscribe()
        {
            if (_isListening || scrollRect == null)
            {
                return;
            }

            scrollRect.onValueChanged.AddListener(OnScrollValueChanged);
            _isListening = true;
        }

        private void Unsubscribe()
        {
            if (!_isListening || scrollRect == null)
            {
                return;
            }

            scrollRect.onValueChanged.RemoveListener(OnScrollValueChanged);
            _isListening = false;
        }

        private void UpdateContentHeight()
        {
            if (content == null)
            {
                return;
            }

            float totalHeight = _itemCount == 0
                ? 0f
                : (_itemCount * itemHeight) +
                  ((_itemCount - 1) * spacing);
            content.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Vertical,
                totalHeight);
        }

        private void EnsurePoolCapacity()
        {
            int requiredCount = CalculateRequiredPoolSize();
            while (_pooledItems.Count < requiredCount)
            {
                RectTransform item = Instantiate(itemTemplate, content);
                item.name = $"{itemTemplate.name} (Pooled)";
                item.gameObject.SetActive(false);
                _pooledItems.Add(item);
            }
        }

        private int CalculateRequiredPoolSize()
        {
            if (_itemCount == 0)
            {
                return 0;
            }

            int visibleCount = Mathf.Max(
                1,
                Mathf.CeilToInt(viewport.rect.height / GetItemStride()));
            return Mathf.Min(
                _itemCount,
                visibleCount + extraVisibleItems + 1);
        }

        private void BindVisibleItems(bool force)
        {
            if (_itemCount == 0 || _bindItem == null)
            {
                SetPoolActive(false);
                _firstVisibleIndex = -1;
                return;
            }

            int nextFirstIndex = CalculateFirstVisibleIndex();
            if (!force && nextFirstIndex == _firstVisibleIndex)
            {
                return;
            }

            _firstVisibleIndex = nextFirstIndex;
            float stride = GetItemStride();

            for (int poolIndex = 0;
                 poolIndex < _pooledItems.Count;
                 poolIndex++)
            {
                RectTransform item = _pooledItems[poolIndex];
                int dataIndex = _firstVisibleIndex + poolIndex;
                bool isVisible = dataIndex < _itemCount;
                item.gameObject.SetActive(isVisible);

                if (!isVisible)
                {
                    continue;
                }

                Vector2 position = item.anchoredPosition;
                position.y = -(dataIndex * stride);
                item.anchoredPosition = position;
                Vector2 size = item.sizeDelta;
                size.y = itemHeight;
                item.sizeDelta = size;
                _bindItem(item, dataIndex);
            }
        }

        private int CalculateFirstVisibleIndex()
        {
            float offset = Mathf.Max(0f, content.anchoredPosition.y);
            int index = Mathf.FloorToInt(offset / GetItemStride());
            return Mathf.Clamp(index, 0, Mathf.Max(0, _itemCount - 1));
        }

        private float GetItemStride()
        {
            return itemHeight + spacing;
        }

        private void SetPoolActive(bool isActive)
        {
            for (int index = 0; index < _pooledItems.Count; index++)
            {
                _pooledItems[index].gameObject.SetActive(isActive);
            }
        }
    }
}
