using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    /// <summary>
    /// Lays a mockup image over the prefab open in Prefab Mode, stretched over its root canvas, so positions, sizes
    /// and text can be matched by eye. The overlay is a temporary object that is never saved into the prefab; it
    /// goes away when the window closes, the overlay is turned off or the prefab closes. Editor only.
    /// </summary>
    public sealed class UGuiMockupOverlayWindow : EditorWindow
    {
        private const string OverlayName = "~MockupOverlay";

        [SerializeField] private Texture2D mockup;
        [SerializeField] private float opacity = 0.5f;
        [SerializeField] private bool show = true;
        [SerializeField] private bool difference;

        private GameObject _overlay;

        [MenuItem("Tools/Unity Architect/UI/Mockup Overlay")]
        public static void Open() => GetWindow<UGuiMockupOverlayWindow>("Mockup Overlay");

        private void OnEnable()
        {
            PrefabStage.prefabStageClosing += OnStageClosing;
            EditorApplication.update += Keep;
        }

        private void OnDisable()
        {
            PrefabStage.prefabStageClosing -= OnStageClosing;
            EditorApplication.update -= Keep;
            Remove();
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Open the screen or popup prefab in Prefab Mode, pick its mockup (the canvas " +
                "reference size, e.g. 1080 x 1920) and set the Game view to that size.", MessageType.Info);
            mockup = (Texture2D)EditorGUILayout.ObjectField("Mockup", mockup, typeof(Texture2D), false);
            show = EditorGUILayout.Toggle("Show", show);
            opacity = EditorGUILayout.Slider("Opacity", opacity, 0f, 1f);
            difference = EditorGUILayout.Toggle(new GUIContent("Tint", "Tints the mockup red so its edges stand out."),
                difference);
            if (PrefabStageUtility.GetCurrentPrefabStage() == null)
            {
                EditorGUILayout.HelpBox("No prefab is open in Prefab Mode.", MessageType.Warning);
            }
        }

        private void OnStageClosing(PrefabStage stage) => Remove();

        // Keeps the overlay on top of the open prefab and in step with the window's settings.
        private void Keep()
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            Canvas canvas = stage != null ? stage.prefabContentsRoot.GetComponentInParent<Canvas>(true)
                ?? stage.prefabContentsRoot.GetComponentInChildren<Canvas>(true) : null;
            if (!show || mockup == null || canvas == null)
            {
                Remove();
                return;
            }

            if (_overlay == null || _overlay.transform.parent != canvas.rootCanvas.transform)
            {
                Remove();
                _overlay = new GameObject(OverlayName, typeof(RectTransform), typeof(Canvas), typeof(RawImage))
                {
                    hideFlags = HideFlags.DontSave | HideFlags.NotEditable,
                };
                SceneManager.MoveGameObjectToScene(_overlay, stage.scene);
                var rect = (RectTransform)_overlay.transform;
                rect.SetParent(canvas.rootCanvas.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                var layer = _overlay.GetComponent<Canvas>();
                layer.overrideSorting = true;
                layer.sortingOrder = short.MaxValue;
            }

            _overlay.transform.SetAsLastSibling();
            var image = _overlay.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = mockup;
            Color tint = difference ? new Color(1f, 0.35f, 0.35f) : Color.white;
            tint.a = opacity;
            if (image.color != tint)
            {
                image.color = tint;
                SceneView.RepaintAll();
            }
        }

        private void Remove()
        {
            if (_overlay != null)
            {
                DestroyImmediate(_overlay);
            }

            _overlay = null;
        }
    }
}
