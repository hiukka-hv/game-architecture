using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Time;
using TMPro;
using UnityArchitect.Systems.Tutorial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    /// <summary>
    /// Shows the steps of an <see cref="ITutorialService"/> from a prefab: a shade with a hole on the target, a bubble
    /// whose tail points at the target, an optional mascot and tapping hand, and a tap-to-continue line. Each step's
    /// style name picks one of the prefab's <see cref="TutorialStyle"/>s; a Shape style lights only the target's
    /// outline. It blocks taps by the step's input policy
    /// (taps inside the hole pass through), reports taps as tutorial signals, ticks the service, and pauses game time
    /// for steps that ask. It only places parts of its prefab; it creates none. Main thread only.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed partial class TutorialOverlay : MonoBehaviour, ICanvasRaycastFilter
    {
        [Tooltip("Full-screen graphic that blocks taps; its raycasts pass through the hole.")]
        [SerializeField] private Graphic blocker;
        [Tooltip("Four shade images around the hole: above, below, left, right.")]
        [SerializeField] private Image[] shade = new Image[4];
        [SerializeField] private RectTransform bubble;
        [Tooltip("The bubble frame; flipped upside down when the bubble sits below the target.")]
        [SerializeField] private RectTransform bubbleFrame;
        [SerializeField] private UnityLocalizedText bubbleText;
        [Tooltip("Where the frame's tail is, as a fraction of the bubble's width from the left. With a separate tail, " +
            "where the bubble likes it: 0.5 centres the bubble on the target.")]
        [SerializeField, Range(0f, 1f)] private float tailX = 0.5f;
        [Tooltip("When above zero, the bubble shrinks to fit its text, down to this height, in canvas units; its prefab " +
            "height is the most. Zero keeps the prefab height.")]
        [SerializeField, Min(0f)] private float bubbleMinHeight;
        [SerializeField] private RectTransform mascot;
        [Tooltip("Mascot position against the bubble centre, in canvas units. With a target its vertical part points " +
            "away from the target, so the mascot never covers it.")]
        [SerializeField] private Vector2 mascotOffset = new Vector2(120f, -200f);
        [Tooltip("Keeps the mascot on the tail's side of the bubble, as the mascot offset is set (mirrored when the " +
            "bubble turns below its target), instead of moving it away from the target. Put the offset to the side of " +
            "the tail so the mascot does not cover the target.")]
        [SerializeField] private bool mascotBesideTail;
        [SerializeField] private RectTransform hand;
        [SerializeField] private GameObject continueLine;
        [Tooltip("Space between the target and the bubble, and around the target inside the hole, in canvas units.")]
        [SerializeField, Min(0f)] private float spacing = 24f;
        [Tooltip("Seconds of one hand tap, and how far it moves, in canvas units.")]
        [SerializeField, Min(0.1f)] private float handPeriod = 0.9f;
        [SerializeField, Min(0f)] private float handTravel = 28f;
        [Tooltip("Seconds a step that allows only its target waits for that target; after it, taps reach the game.")]
        [SerializeField, Min(0f)] private float missingTargetSeconds = 1f;
        [Tooltip("The looks steps choose by name; the first is used for an empty or unknown name.")]
        [SerializeField] private List<TutorialStyle> styles = new List<TutorialStyle> { new TutorialStyle() };

        private readonly List<ITutorialTargetResolver> _resolvers = new List<ITutorialTargetResolver>();
        private RectTransform _area;
        private Canvas _canvas;
        private ITutorialService _service;
        private IGameClock _clock;
        private IGamePauseHandle _pause;
        private TutorialStep _step;
        private TutorialStyle _style;
        private Rect? _hole;
        private float _missingFor;
        private bool _isTargetMissing;
        private bool _pressStarted;
        private bool _bubbleBelow;
        private RectTransform _textRect;
        private TMP_Text _textMesh;
        private Vector2 _textOffset;
        private float _bubbleHeight;
        private float _textPadding;
        private string _fittedText;

        /// <summary>Starts showing the service's steps; the clock, when given, pauses game time for steps that ask.</summary>
        public void Bind(ITutorialService service, IGameClock clock = null)
        {
            Unbind();
            _service = service;
            _clock = clock;
            _service.StepShown += OnStepShown;
            _service.StepHidden += OnStepHidden;
            if (_service.CurrentStep != null)
            {
                OnStepShown(_service.CurrentStep);
            }
        }

        public void Unbind()
        {
            if (_service != null)
            {
                _service.StepShown -= OnStepShown;
                _service.StepHidden -= OnStepHidden;
            }

            _service = null;
            _clock = null;
            Close();
        }

        /// <summary>Adds a resolver for targets known only at run time; resolvers added later are asked first.</summary>
        public void AddResolver(ITutorialTargetResolver resolver) => _resolvers.Insert(0, resolver);

        public void RemoveResolver(ITutorialTargetResolver resolver) => _resolvers.Remove(resolver);

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (_step == null || _step.Input == TutorialInputPolicy.None)
            {
                return false;
            }

            return _step.Input == TutorialInputPolicy.BlockAll || (!_isTargetMissing && !InHole(screenPoint));
        }

        private void Awake()
        {
            _area = (RectTransform)transform;
            _canvas = GetComponentInParent<Canvas>();
            Close();
        }

        private void OnDestroy()
        {
            Unbind();
            ReleaseShape();
        }

        private void Update()
        {
            if (_service == null)
            {
                return;
            }

            _service.Tick(Time.unscaledDeltaTime);
            if (_step == null)
            {
                return;
            }

            _hole = ResolveHole();
            TrackMissingTarget(Time.unscaledDeltaTime);
            Layout();
            ReadTap();
        }

        private void OnStepShown(TutorialStep step)
        {
            _step = step;
            _style = StyleOf(step.Style);
            _pressStarted = false;
            _missingFor = 0f;
            _isTargetMissing = false;
            bubbleText.SetLocalizationKey(step.TextKey);
            _fittedText = null;
            transform.SetAsLastSibling();
            if (step.PausesGame && _clock != null && _pause == null)
            {
                _pause = _clock.AcquirePause();
            }

            _hole = ResolveHole();
            Layout();
        }

        // A target can show up a little after its step; one that never does must not leave every tap blocked.
        private void TrackMissingTarget(float seconds)
        {
            _missingFor = _hole.HasValue || _step.Input != TutorialInputPolicy.TargetOnly ? 0f : _missingFor + seconds;
            bool isMissing = _missingFor > missingTargetSeconds;
            if (isMissing == _isTargetMissing)
            {
                return;
            }

            _isTargetMissing = isMissing;
            _service.SetTargetMissing(isMissing);
            if (isMissing)
            {
                Debug.LogWarning($"Tutorial '{_service.CurrentTutorialId}' cannot find its target " +
                    $"'{_step.TargetId}'; taps reach the game until it shows up.", this);
            }
        }

        private void OnStepHidden(TutorialStep step)
        {
            if (_step == step)
            {
                Close();
            }
        }

        private void Close()
        {
            _step = null;
            _hole = null;
            _pause?.Dispose();
            _pause = null;
            SetParts(false, false, false, false);
            HideShapeShade();
            for (int i = 0; i < shade.Length; i++)
            {
                if (shade[i] != null)
                {
                    shade[i].enabled = false;
                }
            }
        }

        // A tap counts when its press began while the step showed: inside the hole it is a tap on the target.
        private void ReadTap()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null)
            {
                return;
            }

            if (pointer.press.wasPressedThisFrame)
            {
                _pressStarted = true;
            }

            if (!_pressStarted || !pointer.press.wasReleasedThisFrame)
            {
                return;
            }

            _pressStarted = false;
            bool onTarget = InHole(pointer.position.ReadValue());
            _service.Raise(new TutorialSignal(onTarget ? TutorialSignal.TapTargetName : TutorialSignal.TapAnywhereName,
                _step?.TargetId));
        }

        private Rect? ResolveHole()
        {
            if (_step == null || !_step.HasTarget)
            {
                return null;
            }

            foreach (ITutorialTargetResolver resolver in _resolvers)
            {
                if (resolver.TryResolve(_step.TargetId, out Rect rect))
                {
                    return rect;
                }
            }

            TutorialTarget target = TutorialTarget.Find(_step.TargetId);
            return target != null && target.TryGetScreenRect(out Rect found) ? found : (Rect?)null;
        }

        private bool InHole(Vector2 screenPoint)
        {
            if (_hole == null)
            {
                return false;
            }

            Rect hole = _hole.Value;
            float pad = spacing * (_canvas != null ? _canvas.scaleFactor : 1f);
            return Rect.MinMaxRect(hole.xMin - pad, hole.yMin - pad, hole.xMax + pad, hole.yMax + pad)
                .Contains(screenPoint);
        }

        private TutorialStyle StyleOf(string name)
        {
            foreach (TutorialStyle style in styles)
            {
                if (style.name == name)
                {
                    return style;
                }
            }

            return styles.Count > 0 ? styles[0] : new TutorialStyle();
        }

        private void SetParts(bool open, bool mascotOn, bool handOn, bool continueOn)
        {
            blocker.enabled = open;
            bubble.gameObject.SetActive(open);
            mascot.gameObject.SetActive(mascotOn);
            hand.gameObject.SetActive(handOn);
            continueLine.SetActive(continueOn);
        }

        private void Layout()
        {
            CaptureBubble();
            Rect area = _area.rect;
            Rect? focus = _hole.HasValue ? ToLocal(_hole.Value) : (Rect?)null;
            if (focus.HasValue)
            {
                Rect f = focus.Value;
                focus = Rect.MinMaxRect(f.xMin - spacing, f.yMin - spacing, f.xMax + spacing, f.yMax + spacing);
            }

            bool tapAnywhere = _step.Completion is TapAnywhereCondition;
            SetParts(true, _style.showMascot, _style.showHand && focus.HasValue, _style.showContinue && tapAnywhere);
            if (!LayoutShapeShade())
            {
                LayoutShade(area, focus);
            }

            FitBubble();
            LayoutBubble(area, focus);
            if (_style.showMascot)
            {
                bool targetBelow = focus.HasValue && focus.Value.center.y < bubble.anchoredPosition.y;
                mascot.anchoredPosition = mascotBesideTail
                    ? MascotBesideTail(bubble.anchoredPosition, mascotOffset, _bubbleBelow)
                    : MascotPosition(bubble.anchoredPosition, mascotOffset, focus.HasValue, targetBelow);
                if (bubbleTail != null && focus.HasValue)
                {
                    mascot.anchoredPosition = MascotSide(mascot.anchoredPosition, area, focus.Value);
                }
            }

            if (_style.showHand && focus.HasValue)
            {
                float tap = Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI / handPeriod));
                hand.anchoredPosition = focus.Value.center + new Vector2(1f, -1f) * (tap * handTravel);
            }
        }

        private void LayoutShade(Rect area, Rect? focus)
        {
            Rect hole = focus ?? new Rect(area.center, Vector2.zero);
            bool on = _style.shade > 0f;
            SetShade(0, on, area.xMin, hole.yMax, area.xMax, area.yMax);
            SetShade(1, on, area.xMin, area.yMin, area.xMax, hole.yMin);
            SetShade(2, on, area.xMin, hole.yMin, hole.xMin, hole.yMax);
            SetShade(3, on, hole.xMax, hole.yMin, area.xMax, hole.yMax);
        }

        private void SetShade(int index, bool on, float xMin, float yMin, float xMax, float yMax)
        {
            Image image = shade[index];
            image.enabled = on && xMax > xMin && yMax > yMin;
            Color color = image.color;
            color.a = _style.shade;
            image.color = color;
            image.rectTransform.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
            image.rectTransform.sizeDelta = new Vector2(xMax - xMin, yMax - yMin);
        }

        // Near a target the bubble takes the side with more room and its tail sits over the target.
        private void LayoutBubble(Rect area, Rect? focus)
        {
            Vector2 size = bubble.rect.size;
            bool near = _style.placement == TutorialBubblePlacement.NearTarget && focus.HasValue;
            bool below = near && focus.Value.center.y > area.center.y && !FitsAboveHand(area, focus.Value, size.y);
            Vector2 position;
            if (near)
            {
                Rect f = focus.Value;
                float away = spacing + TailLength(below) + size.y * 0.5f;
                float y = below ? f.yMin - away : f.yMax + away;
                position = new Vector2(f.center.x - (tailX - 0.5f) * size.x, y);
            }
            else
            {
                position = new Vector2(Mathf.Lerp(area.xMin, area.xMax, _style.anchor.x),
                    Mathf.Lerp(area.yMin, area.yMax, _style.anchor.y));
            }

            position.x = Mathf.Clamp(position.x, area.xMin + size.x * 0.5f, area.xMax - size.x * 0.5f);
            position.y = Mathf.Clamp(position.y, area.yMin + size.y * 0.5f, area.yMax - size.y * 0.5f);
            bubble.anchoredPosition = position;
            _bubbleBelow = below;
            if (bubbleTail != null)
            {
                LayoutTail(position, size, near ? focus.Value.center.x : (float?)null, below);
                return;
            }

            bubbleFrame.localScale = new Vector3(1f, below ? -1f : 1f, 1f);
            // The text keeps its place on the frame's body, which moves to the other side of the tail when flipped.
            _textRect.anchoredPosition = new Vector2(_textOffset.x, below ? -_textOffset.y : _textOffset.y);
        }

        /// <summary>
        /// Where the mascot sits for a bubble at <paramref name="bubble"/>. Without a target the offset applies as set;
        /// with one its vertical part points away from the target: up when the target is below the bubble, down when
        /// it is above.
        /// </summary>
        public static Vector2 MascotPosition(Vector2 bubble, Vector2 offset, bool hasTarget, bool targetBelow)
        {
            if (!hasTarget)
            {
                return bubble + offset;
            }

            float away = Mathf.Abs(offset.y);
            return bubble + new Vector2(offset.x, targetBelow ? away : -away);
        }

        /// <summary>
        /// Where the mascot sits when it keeps to the tail's side: the offset as set, its vertical part mirrored when
        /// the bubble is flipped, so the mascot stays on the side its tail points to.
        /// </summary>
        public static Vector2 MascotBesideTail(Vector2 bubble, Vector2 offset, bool bubbleFlipped)
        {
            return bubble + new Vector2(offset.x, bubbleFlipped ? -offset.y : offset.y);
        }

        // Sizes the bubble to its text once per text: the text's inset in the prefab stays the padding.
        private void FitBubble()
        {
            if (bubbleMinHeight <= 0f || _textMesh == null || _textMesh.text == _fittedText)
            {
                return;
            }

            _fittedText = _textMesh.text;
            float width = _textRect.rect.width;
            float textHeight = _textMesh.GetPreferredValues(_fittedText, width, 0f).y;
            float height = Mathf.Clamp(textHeight + _textPadding, bubbleMinHeight, _bubbleHeight);
            bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        private void CaptureBubble()
        {
            if (_textRect != null)
            {
                return;
            }

            _textRect = (RectTransform)bubbleText.transform;
            _textMesh = bubbleText.GetComponent<TMP_Text>();
            _textOffset = _textRect.anchoredPosition;
            _bubbleHeight = bubble.rect.height;
            _textPadding = _bubbleHeight - _textRect.rect.height;
        }

        private Rect ToLocal(Rect screen)
        {
            Camera camera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screen.min, camera, out Vector2 min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screen.max, camera, out Vector2 max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
