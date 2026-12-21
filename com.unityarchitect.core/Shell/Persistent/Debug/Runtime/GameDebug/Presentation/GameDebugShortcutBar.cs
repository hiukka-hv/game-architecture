using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityArchitect.Platforms.Unity.Diagnostics;
using UnityArchitect.Systems.Logging;
using UnityEngine;
using UnityEngine.UI;

namespace Game.GameDebug
{
    /// <summary>
    /// Shows the scenes' <see cref="GameDebugShortcut"/>s as a narrow column of buttons in the bottom-left corner of
    /// the debug canvas, beside the game's own bottom buttons and below the Debug popup.
    /// <see cref="GameDebugInstaller"/> creates it only when debug is allowed; it builds its buttons in code, so no
    /// scene or prefab carries them. The whole column hides while <see cref="DebugOverlay.Shortcuts"/> is hidden in
    /// <see cref="DebugOverlaySettings"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameDebugShortcutBar : MonoBehaviour
    {
        private static readonly Vector2 ButtonSize = new Vector2(148f, 88f);
        private const float Margin = 4f;
        private const float Spacing = 8f;

        private readonly List<(GameDebugShortcut Shortcut, Button Button)> _buttons =
            new List<(GameDebugShortcut, Button)>();

        private GameDebugShortcuts _shortcuts;
        private ILogService _log;
        private DebugOverlaySettings _overlays;
        private CancellationTokenSource _lifetime;
        private int _version = -1;
        private bool _running;

        internal int ButtonCount => _buttons.Count;

        internal static GameDebugShortcutBar Create(Transform canvas, GameDebugShortcuts shortcuts, ILogService log,
            DebugOverlaySettings overlays = null)
        {
            var root = new GameObject("DebugShortcuts", typeof(RectTransform), typeof(VerticalLayoutGroup));
            var rect = (RectTransform)root.transform;
            rect.SetParent(canvas, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(Margin, Margin);
            rect.sizeDelta = new Vector2(ButtonSize.x, 0f);
            var layout = root.GetComponent<VerticalLayoutGroup>();
            layout.spacing = Spacing;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            GameDebugShortcutBar bar = root.AddComponent<GameDebugShortcutBar>();
            bar._shortcuts = shortcuts ?? throw new ArgumentNullException(nameof(shortcuts));
            bar._log = log;
            bar._overlays = overlays;
            bar.Refresh();
            return bar;
        }

        private void OnEnable() => _lifetime = new CancellationTokenSource();

        private void OnDisable()
        {
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            _lifetime = null;
        }

        private void Update() => Refresh();

        internal void Refresh()
        {
            if (_shortcuts == null)
            {
                return;
            }

            if (_version != _shortcuts.Version)
            {
                Rebuild();
            }

            bool barShown = _overlays == null || _overlays.IsShown(DebugOverlay.Shortcuts);
            float height = 0f;
            foreach ((GameDebugShortcut shortcut, Button button) in _buttons)
            {
                bool visible = barShown && shortcut.IsVisible;
                button.gameObject.SetActive(visible);
                button.interactable = !_running;
                height += visible ? ButtonSize.y + Spacing : 0f;
            }

            ((RectTransform)transform).sizeDelta = new Vector2(ButtonSize.x, Mathf.Max(0f, height - Spacing));
        }

        private void Rebuild()
        {
            foreach ((GameDebugShortcut _, Button button) in _buttons)
            {
                button.gameObject.SetActive(false);
                Destroy(button.gameObject);
            }

            _buttons.Clear();
            foreach (GameDebugShortcut shortcut in _shortcuts.Current)
            {
                _buttons.Add((shortcut, CreateButton(shortcut)));
            }

            _version = _shortcuts.Version;
        }

        private Button CreateButton(GameDebugShortcut shortcut)
        {
            var root = new GameObject(shortcut.Label, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)root.transform;
            rect.SetParent(transform, false);
            rect.sizeDelta = ButtonSize;
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var textRect = (RectTransform)text.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var label = text.GetComponent<TextMeshProUGUI>();
            label.text = shortcut.Label;
            label.fontSize = 34f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;

            var button = root.GetComponent<Button>();
            button.onClick.AddListener(() => RunAsync(shortcut).Forget());
            return button;
        }

        private async UniTaskVoid RunAsync(GameDebugShortcut shortcut)
        {
            if (_running)
            {
                return;
            }

            _running = true;
            try
            {
                await shortcut.ExecuteAsync(_lifetime?.Token ?? CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _log?.Error($"Debug shortcut '{shortcut.Label}' failed.", exception);
            }
            finally
            {
                _running = false;
            }
        }
    }
}
