using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Transition.Editor
{
    [CustomEditor(typeof(UnityTransitionSetup))]
    public sealed class UnityTransitionSetupEditor :
        UnityEditor.Editor
    {
        private const string DefaultConfigName = "TransitionConfig";
        private const string AdaptiveCanvasScalerTypeName =
            "UnityArchitect.Platforms.Unity.UGUI.Presentation." +
            "UGuiAdaptiveCanvasScaler, " +
            "UnityArchitect.Platforms.Unity.UGUI.Presentation";

        private SerializedProperty _transitionConfig;
        private SerializedProperty _transitionVisual;
        private SerializedProperty _inputBlocker;

        private void OnEnable()
        {
            _transitionConfig =
                serializedObject.FindProperty("transitionConfig");
            _transitionVisual =
                serializedObject.FindProperty("transitionVisual");
            _inputBlocker =
                serializedObject.FindProperty("inputBlocker");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Transition Setup owns one visual driver and one input " +
                "blocker beneath the consuming project's persistent " +
                "application root. Create Missing Setup uses the built-in " +
                "CanvasGroup Fade visual when no custom visual is assigned.",
                MessageType.Info);

            EditorGUILayout.PropertyField(
                _transitionConfig,
                new GUIContent("Config"));
            EditorGUILayout.PropertyField(
                _transitionVisual,
                new GUIContent("Visual"));
            EditorGUILayout.PropertyField(
                _inputBlocker,
                new GUIContent("Input Blocker"));
            serializedObject.ApplyModifiedProperties();

            UnityTransitionSetup setup =
                (UnityTransitionSetup)target;
            bool setupComplete =
                setup.Config != null &&
                setup.Visual != null &&
                setup.InputBlocker != null;

            if (setup.transform.parent == null)
            {
                EditorGUILayout.HelpBox(
                    "Transition Setup is currently a scene root. If the " +
                    "composition host uses another application root, move " +
                    "this Setup beneath that root before Play Mode.",
                    MessageType.Warning);
            }

            if (setupComplete && HasInvalidPresentationScale(setup))
            {
                EditorGUILayout.HelpBox(
                    "The Transition presentation has a zero or non-finite " +
                    "effective scale. Use Repair Presentation before Play " +
                    "Mode.",
                    MessageType.Error);
            }

            EditorGUILayout.Space(8f);
            EditorUiLayout.DrawSectionHeader("Setup Actions");

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Create Missing Setup...",
                EditorUiStyles.PrimaryButton);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Repair Presentation",
                EditorUiStyles.CompactButton,
                140f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Validate Setup",
                EditorUiStyles.PrimaryButton);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!setupComplete &&
                    EditorUiLayout.PrimaryButton(
                        "Create Missing Setup...",
                        actionWidth))
                {
                    CreateMissingSetup(setup);
                }

                using (new EditorGUI.DisabledScope(!setupComplete))
                {
                    if (EditorUiLayout.CompactButton(
                            "Repair Presentation",
                            actionWidth))
                    {
                        RepairPresentation(setup);
                    }

                    if (EditorUiLayout.PrimaryButton(
                            "Validate Setup",
                            actionWidth))
                    {
                        ValidateSetup(setup);
                    }
                }
            }
        }

        private void CreateMissingSetup(
            UnityTransitionSetup setup)
        {
            if (setup == null)
            {
                return;
            }

            try
            {
                TransitionConfig config =
                    setup.Config != null
                        ? setup.Config
                        : ResolveOrCreateConfig();

                if (config == null)
                {
                    return;
                }

                UnityTransitionVisual visual =
                    setup.Visual != null
                        ? setup.Visual
                        : FindUniqueInApplicationRoot<
                            UnityTransitionVisual>(
                                setup,
                                "transition visuals");

                UnityTransitionInputBlocker inputBlocker =
                    setup.InputBlocker != null
                        ? setup.InputBlocker
                        : FindUniqueInApplicationRoot<
                            UnityTransitionInputBlocker>(
                                setup,
                                "transition input blockers");

                if (visual == null && inputBlocker == null)
                {
                    CreatePresentationCanvas(
                        setup,
                        config,
                        true,
                        out visual,
                        out inputBlocker);
                }
                else
                {
                    if (inputBlocker == null)
                    {
                        inputBlocker = ResolveOrCreateInputBlocker(
                            setup,
                            visual,
                            config);
                    }

                    if (visual == null)
                    {
                        visual = ResolveOrCreateFadeVisual(
                            inputBlocker,
                            config);
                    }
                }

                NormalizePresentation(
                    visual,
                    inputBlocker,
                    config);

                Undo.RecordObject(
                    setup,
                    "Complete Transition Setup");
                SerializedObject serializedSetup =
                    new SerializedObject(setup);
                serializedSetup.FindProperty("transitionConfig")
                    .objectReferenceValue = config;
                serializedSetup.FindProperty("transitionVisual")
                    .objectReferenceValue = visual;
                serializedSetup.FindProperty("inputBlocker")
                    .objectReferenceValue = inputBlocker;
                serializedSetup.ApplyModifiedProperties();
                EditorUtility.SetDirty(setup);
                EditorSceneManager.MarkSceneDirty(
                    setup.gameObject.scene);
                AssetDatabase.SaveAssets();
                setup.ValidateSetup();
                SchedulePresentationVerification(setup);

                serializedObject.Update();
                Selection.activeObject = visual.gameObject;
                EditorGUIUtility.PingObject(visual.gameObject);
                Debug.Log(
                    $"Completed Transition setup for '{setup.name}'.",
                    setup);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, setup);
                EditorUtility.DisplayDialog(
                    "Transition Setup",
                    exception.Message,
                    "OK");
            }
        }

        private static void RepairPresentation(
            UnityTransitionSetup setup)
        {
            try
            {
                NormalizePresentation(
                    setup.Visual,
                    setup.InputBlocker,
                    setup.Config);
                EditorSceneManager.MarkSceneDirty(
                    setup.gameObject.scene);
                setup.ValidateSetup();
                SchedulePresentationVerification(setup);
                Debug.Log(
                    $"Repaired Transition presentation for '{setup.name}'.",
                    setup);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, setup);
                EditorUtility.DisplayDialog(
                    "Transition Repair",
                    exception.Message,
                    "OK");
            }
        }

        private static TransitionConfig ResolveOrCreateConfig()
        {
            string[] configGuids =
                AssetDatabase.FindAssets("t:TransitionConfig");

            if (configGuids.Length == 1)
            {
                return AssetDatabase.LoadAssetAtPath<TransitionConfig>(
                    AssetDatabase.GUIDToAssetPath(configGuids[0]));
            }

            if (configGuids.Length > 1)
            {
                throw new InvalidOperationException(
                    "Multiple TransitionConfig assets exist. Assign the " +
                    "intended asset before creating the remaining setup.");
            }

            string assetPath = EditorUtility.SaveFilePanelInProject(
                "Create Transition Config",
                DefaultConfigName,
                "asset",
                "Choose where to save the Transition configuration.",
                "Assets");

            if (string.IsNullOrEmpty(assetPath))
            {
                return null;
            }

            TransitionConfig config =
                ScriptableObject.CreateInstance<TransitionConfig>();
            AssetDatabase.CreateAsset(config, assetPath);
            Undo.RegisterCreatedObjectUndo(
                config,
                "Create Transition Config");
            EditorUtility.SetDirty(config);
            return config;
        }

        private static T FindUniqueInApplicationRoot<T>(
            UnityTransitionSetup setup,
            string description)
            where T : Component
        {
            T[] components =
                setup.transform.root.GetComponentsInChildren<T>(true);

            if (components.Length == 0)
            {
                return null;
            }

            if (components.Length > 1)
            {
                throw new InvalidOperationException(
                    $"The application root contains multiple " +
                    $"{description}. Assign the intended component " +
                    "explicitly.");
            }

            return components[0];
        }

        private static UnityTransitionInputBlocker
            ResolveOrCreateInputBlocker(
                UnityTransitionSetup setup,
                UnityTransitionVisual visual,
                TransitionConfig config)
        {
            if (visual is UnityCanvasGroupFadeTransitionVisual fadeVisual)
            {
                if (fadeVisual.CanvasGroup == null)
                {
                    throw new InvalidOperationException(
                        "Assign a CanvasGroup to the Fade Transition " +
                        "Visual before creating its input blocker.");
                }

                UnityTransitionInputBlocker inputBlocker =
                    fadeVisual.GetComponent<
                        UnityTransitionInputBlocker>();

                if (inputBlocker == null)
                {
                    inputBlocker =
                        Undo.AddComponent<
                            UnityTransitionInputBlocker>(
                                fadeVisual.gameObject);
                }

                AssignCanvasGroup(
                    inputBlocker,
                    fadeVisual.CanvasGroup);
                return inputBlocker;
            }

            CreatePresentationCanvas(
                setup,
                config,
                false,
                out _,
                out UnityTransitionInputBlocker blocker);
            return blocker;
        }

        private static UnityTransitionVisual
            ResolveOrCreateFadeVisual(
                UnityTransitionInputBlocker inputBlocker,
                TransitionConfig config)
        {
            if (inputBlocker.CanvasGroup == null)
            {
                throw new InvalidOperationException(
                    "Assign a CanvasGroup to the Transition Input " +
                    "Blocker before creating the default Fade visual.");
            }

            UnityCanvasGroupFadeTransitionVisual fadeVisual =
                inputBlocker.GetComponent<
                    UnityCanvasGroupFadeTransitionVisual>();

            if (fadeVisual == null)
            {
                fadeVisual =
                    Undo.AddComponent<
                        UnityCanvasGroupFadeTransitionVisual>(
                            inputBlocker.gameObject);
            }

            AssignCanvasGroup(
                fadeVisual,
                inputBlocker.CanvasGroup);

            if (config.StartCovered)
            {
                fadeVisual.SetCoveredImmediate();
            }
            else
            {
                fadeVisual.SetRevealedImmediate();
            }

            return fadeVisual;
        }

        private static void CreatePresentationCanvas(
            UnityTransitionSetup setup,
            TransitionConfig config,
            bool includeFadeVisual,
            out UnityTransitionVisual visual,
            out UnityTransitionInputBlocker inputBlocker)
        {
            GameObject canvasObject = includeFadeVisual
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

            Undo.RegisterCreatedObjectUndo(
                canvasObject,
                "Create Transition Presentation");
            canvasObject.transform.SetParent(
                setup.transform,
                false);
            SetUiLayer(canvasObject);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            CanvasScaler scaler =
                canvasObject.GetComponent<CanvasScaler>();
            CanvasGroup canvasGroup =
                canvasObject.GetComponent<CanvasGroup>();
            RectTransform canvasRect =
                canvasObject.GetComponent<RectTransform>();

            ConfigureCanvas(
                canvas,
                scaler,
                canvasRect);
            Component adaptiveScaler =
                EnsureAdaptiveCanvasScaler(canvasObject);

            bool covered = config.StartCovered;
            canvasGroup.alpha = includeFadeVisual
                ? covered ? 1f : 0f
                : 1f;
            canvasGroup.interactable = covered;
            canvasGroup.blocksRaycasts = covered;

            GameObject overlayObject = new GameObject(
                "Overlay",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            Undo.RegisterCreatedObjectUndo(
                overlayObject,
                "Create Transition Presentation");
            overlayObject.transform.SetParent(
                canvasObject.transform,
                false);
            SetUiLayer(overlayObject);

            RectTransform overlayRect =
                overlayObject.GetComponent<RectTransform>();
            ConfigureFullStretch(overlayRect);

            Image overlay = overlayObject.GetComponent<Image>();
            overlay.color = includeFadeVisual
                ? Color.black
                : Color.clear;
            overlay.raycastTarget = true;

            inputBlocker =
                canvasObject.GetComponent<
                    UnityTransitionInputBlocker>();
            AssignCanvasGroup(inputBlocker, canvasGroup);

            if (includeFadeVisual)
            {
                UnityCanvasGroupFadeTransitionVisual fadeVisual =
                    canvasObject.GetComponent<
                        UnityCanvasGroupFadeTransitionVisual>();
                AssignCanvasGroup(fadeVisual, canvasGroup);
                visual = fadeVisual;
            }
            else
            {
                visual = null;
            }

            MarkDirty(
                canvasRect,
                canvas,
                scaler,
                adaptiveScaler,
                canvasGroup,
                inputBlocker,
                overlayRect,
                overlay);
        }

        private static void NormalizePresentation(
            UnityTransitionVisual visual,
            UnityTransitionInputBlocker inputBlocker,
            TransitionConfig config)
        {
            if (visual == null || inputBlocker == null)
            {
                throw new InvalidOperationException(
                    "Transition setup requires both a visual and an " +
                    "input blocker.");
            }

            CanvasGroup canvasGroup = inputBlocker.CanvasGroup;

            if (canvasGroup == null)
            {
                throw new InvalidOperationException(
                    "Transition Input Blocker has no CanvasGroup.");
            }

            Canvas canvas =
                canvasGroup.GetComponentInParent<Canvas>();

            if (canvas == null)
            {
                throw new InvalidOperationException(
                    "Transition Input Blocker has no parent Canvas.");
            }

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            RectTransform canvasRect =
                canvas.transform as RectTransform;

            if (scaler == null || canvasRect == null)
            {
                throw new InvalidOperationException(
                    "Transition Canvas requires a CanvasScaler and " +
                    "RectTransform.");
            }

            Undo.RecordObjects(
                new UnityEngine.Object[]
                {
                    canvas,
                    scaler,
                    canvasRect,
                    canvasGroup
                },
                "Normalize Transition Presentation");

            ConfigureCanvas(canvas, scaler, canvasRect);
            Component adaptiveScaler =
                EnsureAdaptiveCanvasScaler(canvas.gameObject);
            Canvas.ForceUpdateCanvases();
            canvasRect.localPosition = Vector3.zero;
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one;
            canvasGroup.interactable = config.StartCovered;
            canvasGroup.blocksRaycasts = config.StartCovered;

            if (visual is UnityCanvasGroupFadeTransitionVisual fadeVisual)
            {
                if (fadeVisual.CanvasGroup != canvasGroup)
                {
                    AssignCanvasGroup(fadeVisual, canvasGroup);
                }

                if (config.StartCovered)
                {
                    fadeVisual.SetCoveredImmediate();
                }
                else
                {
                    fadeVisual.SetRevealedImmediate();
                }

                EditorUtility.SetDirty(fadeVisual);
            }

            MarkDirty(
                canvas,
                scaler,
                adaptiveScaler,
                canvasRect,
                canvasGroup,
                inputBlocker);

            visual.Validate();
            inputBlocker.Validate();
        }

        private static void SchedulePresentationVerification(
            UnityTransitionSetup setup)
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
                    NormalizePresentation(
                        setup.Visual,
                        setup.InputBlocker,
                        setup.Config);
                    EditorSceneManager.MarkSceneDirty(
                        setup.gameObject.scene);
                    setup.ValidateSetup();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, setup);
                }
            };
        }

        private static bool HasInvalidPresentationScale(
            UnityTransitionSetup setup)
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

        private static void ConfigureCanvas(
            Canvas canvas,
            CanvasScaler scaler,
            RectTransform canvasRect)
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
                    Undo.AddComponent<GraphicRaycaster>(
                        canvas.gameObject);
            }

            raycaster.enabled = true;
            canvasRect.localPosition = Vector3.zero;
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one;

            EditorUtility.SetDirty(raycaster);
        }

        private static Component EnsureAdaptiveCanvasScaler(
            GameObject canvasObject)
        {
            Type adaptiveType = Type.GetType(
                AdaptiveCanvasScalerTypeName,
                false);

            if (adaptiveType == null)
            {
                return null;
            }

            Component existing = canvasObject.GetComponent(adaptiveType);
            return existing != null
                ? existing
                : Undo.AddComponent(canvasObject, adaptiveType);
        }

        private static void ConfigureFullStretch(
            RectTransform rect)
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

        private static void AssignCanvasGroup(
            UnityEngine.Object target,
            CanvasGroup canvasGroup)
        {
            SerializedObject serializedTarget =
                new SerializedObject(target);
            serializedTarget.FindProperty("canvasGroup")
                .objectReferenceValue = canvasGroup;
            serializedTarget.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }

        private static void MarkDirty(
            params UnityEngine.Object[] objects)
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

        private static void ValidateSetup(
            UnityTransitionSetup setup)
        {
            try
            {
                setup.ValidateSetup();
                EditorUtility.DisplayDialog(
                    "Transition Validation",
                    "Transition setup is valid.",
                    "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, setup);
                EditorUtility.DisplayDialog(
                    "Transition Validation",
                    exception.Message,
                    "OK");
            }
        }
    }
}
