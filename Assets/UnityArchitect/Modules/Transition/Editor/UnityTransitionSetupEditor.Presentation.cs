using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Transition.Editor
{
    public sealed partial class UnityTransitionSetupEditor
    {
        private static void CreatePresentationCanvas(
            UnityTransitionSetup setup,
            TransitionConfig config,
            bool includeFadeVisual,
            out UnityTransitionVisual visual,
            out UnityTransitionInputBlocker inputBlocker)
        {
            GameObject canvasObject = CreateCanvasObject(includeFadeVisual);
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create Transition Presentation");
            canvasObject.transform.SetParent(setup.transform, false);
            SetUiLayer(canvasObject);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            CanvasGroup canvasGroup = canvasObject.GetComponent<CanvasGroup>();
            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();

            ConfigureCanvas(canvas, scaler, canvasRect);
            Component adaptiveScaler = EnsureAdaptiveCanvasScaler(canvasObject);

            bool covered = config.StartCovered;
            canvasGroup.alpha = includeFadeVisual && !covered ? 0f : 1f;
            canvasGroup.interactable = covered;
            canvasGroup.blocksRaycasts = covered;

            Image overlay = CreateOverlay(canvasObject, includeFadeVisual, out RectTransform overlayRect);

            inputBlocker = canvasObject.GetComponent<UnityTransitionInputBlocker>();
            AssignCanvasGroup(inputBlocker, canvasGroup);
            visual = null;

            if (includeFadeVisual)
            {
                var fadeVisual = canvasObject.GetComponent<UnityCanvasGroupFadeTransitionVisual>();
                AssignCanvasGroup(fadeVisual, canvasGroup);
                visual = fadeVisual;
            }

            MarkDirty(canvasRect, canvas, scaler, adaptiveScaler, canvasGroup, inputBlocker, overlayRect, overlay);
        }

        private static GameObject CreateCanvasObject(bool includeFadeVisual)
        {
            return includeFadeVisual
                ? new GameObject(
                    "TransitionCanvas",
                    typeof(RectTransform),
                    typeof(Canvas),
                    typeof(CanvasScaler),
                    typeof(GraphicRaycaster),
                    typeof(CanvasGroup),
                    typeof(UnityTransitionInputBlocker),
                    typeof(UnityCanvasGroupFadeTransitionVisual))
                : new GameObject(
                    "TransitionInputCanvas",
                    typeof(RectTransform),
                    typeof(Canvas),
                    typeof(CanvasScaler),
                    typeof(GraphicRaycaster),
                    typeof(CanvasGroup),
                    typeof(UnityTransitionInputBlocker));
        }

        private static Image CreateOverlay(GameObject canvasObject, bool includeFadeVisual, out RectTransform overlayRect)
        {
            var overlayObject = new GameObject("Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Undo.RegisterCreatedObjectUndo(overlayObject, "Create Transition Presentation");
            overlayObject.transform.SetParent(canvasObject.transform, false);
            SetUiLayer(overlayObject);

            overlayRect = overlayObject.GetComponent<RectTransform>();
            ConfigureFullStretch(overlayRect);

            Image overlay = overlayObject.GetComponent<Image>();
            overlay.color = includeFadeVisual ? Color.black : Color.clear;
            overlay.raycastTarget = true;
            return overlay;
        }

        private static void NormalizePresentation(
            UnityTransitionVisual visual,
            UnityTransitionInputBlocker inputBlocker,
            TransitionConfig config)
        {
            if (visual == null || inputBlocker == null)
            {
                throw new InvalidOperationException("Transition setup requires both a visual and an input blocker.");
            }

            CanvasGroup canvasGroup = inputBlocker.CanvasGroup;
            RequireCanvasParts(canvasGroup, out Canvas canvas, out CanvasScaler scaler, out RectTransform canvasRect);

            Undo.RecordObjects(
                new UnityEngine.Object[] { canvas, scaler, canvasRect, canvasGroup },
                "Normalize Transition Presentation");

            ConfigureCanvas(canvas, scaler, canvasRect);
            Component adaptiveScaler = EnsureAdaptiveCanvasScaler(canvas.gameObject);
            Canvas.ForceUpdateCanvases();
            canvasRect.localPosition = Vector3.zero;
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one;
            canvasGroup.interactable = config.StartCovered;
            canvasGroup.blocksRaycasts = config.StartCovered;

            if (visual is UnityCanvasGroupFadeTransitionVisual fadeVisual)
            {
                NormalizeFadeVisual(fadeVisual, canvasGroup, config.StartCovered);
            }

            MarkDirty(canvas, scaler, adaptiveScaler, canvasRect, canvasGroup, inputBlocker);

            visual.Validate();
            inputBlocker.Validate();
        }

        private static void RequireCanvasParts(
            CanvasGroup canvasGroup,
            out Canvas canvas,
            out CanvasScaler scaler,
            out RectTransform canvasRect)
        {
            if (canvasGroup == null)
            {
                throw new InvalidOperationException("Transition Input Blocker has no CanvasGroup.");
            }

            canvas = canvasGroup.GetComponentInParent<Canvas>();

            if (canvas == null)
            {
                throw new InvalidOperationException("Transition Input Blocker has no parent Canvas.");
            }

            scaler = canvas.GetComponent<CanvasScaler>();
            canvasRect = canvas.transform as RectTransform;

            if (scaler == null || canvasRect == null)
            {
                throw new InvalidOperationException("Transition Canvas requires a CanvasScaler and RectTransform.");
            }
        }

        private static void NormalizeFadeVisual(
            UnityCanvasGroupFadeTransitionVisual fadeVisual,
            CanvasGroup canvasGroup,
            bool startCovered)
        {
            if (fadeVisual.CanvasGroup != canvasGroup)
            {
                AssignCanvasGroup(fadeVisual, canvasGroup);
            }

            if (startCovered)
            {
                fadeVisual.SetCoveredImmediate();
            }
            else
            {
                fadeVisual.SetRevealedImmediate();
            }

            EditorUtility.SetDirty(fadeVisual);
        }

        private static void SchedulePresentationVerification(UnityTransitionSetup setup)
        {
            EditorApplication.delayCall += () =>
            {
                if (setup == null ||
                    setup.Config == null ||
                    setup.Visual == null ||
                    setup.InputBlocker == null)
                {
                    return;
                }

                try
                {
                    NormalizePresentation(setup.Visual, setup.InputBlocker, setup.Config);
                    EditorSceneManager.MarkSceneDirty(setup.gameObject.scene);
                    setup.ValidateSetup();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, setup);
                }
            };
        }

        private static bool HasInvalidPresentationScale(UnityTransitionSetup setup)
        {
            CanvasGroup canvasGroup =
                setup.InputBlocker != null
                    ? setup.InputBlocker.CanvasGroup
                    : null;

            if (canvasGroup == null)
            {
                return false;
            }

            Vector3 scale = canvasGroup.transform.lossyScale;
            return !IsFiniteNonZero(scale.x) ||
                   !IsFiniteNonZero(scale.y);
        }

        private static bool IsFiniteNonZero(float value)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value) &&
                   !Mathf.Approximately(value, 0f);
        }

        private static void ConfigureCanvas(Canvas canvas, CanvasScaler scaler, RectTransform canvasRect)
        {
            canvas.enabled = true;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            scaler.enabled = true;
            scaler.uiScaleMode =
                CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode =
                CanvasScaler.ScreenMatchMode.Expand;
            scaler.matchWidthOrHeight = 0f;

            GraphicRaycaster raycaster =
                canvas.GetComponent<GraphicRaycaster>();

            if (raycaster == null)
            {
                raycaster =
                    Undo.AddComponent<GraphicRaycaster>(canvas.gameObject);
            }

            raycaster.enabled = true;
            canvasRect.localPosition = Vector3.zero;
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one;

            EditorUtility.SetDirty(raycaster);
        }

        private static Component EnsureAdaptiveCanvasScaler(GameObject canvasObject)
        {
            Type adaptiveType = Type.GetType(AdaptiveCanvasScalerTypeName, false);

            if (adaptiveType == null)
            {
                return null;
            }

            Component existing = canvasObject.GetComponent(adaptiveType);
            return existing != null
                ? existing
                : Undo.AddComponent(canvasObject, adaptiveType);
        }

        private static void ConfigureFullStretch(RectTransform rect)
        {
            rect.localPosition = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void AssignCanvasGroup(UnityEngine.Object target, CanvasGroup canvasGroup)
        {
            SerializedObject serializedTarget =
                new SerializedObject(target);
            serializedTarget.FindProperty("canvasGroup")
                .objectReferenceValue = canvasGroup;
            serializedTarget.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }

        private static void MarkDirty(params UnityEngine.Object[] objects)
        {
            for (int index = 0; index < objects.Length; index++)
            {
                UnityEngine.Object item = objects[index];

                if (item != null)
                {
                    EditorUtility.SetDirty(item);
                }
            }
        }

        private static void SetUiLayer(GameObject gameObject)
        {
            int uiLayer = LayerMask.NameToLayer("UI");

            if (uiLayer >= 0)
            {
                gameObject.layer = uiLayer;
            }
        }
    }
}
