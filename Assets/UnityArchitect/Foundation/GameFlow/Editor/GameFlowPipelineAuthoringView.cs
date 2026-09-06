using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.GameFlow.Editor
{
    internal sealed class GameFlowPipelineAuthoringView
    {
        private enum StepPickerMode
        {
            None = 0,
            Insert = 1,
            Replace = 2
        }

        private const int StepPickerControlId = 184739;
        private static readonly GUIContent StepMenuContent =
            new GUIContent(
                "\u22ee",
                "Open actions for this pipeline step.");

        private readonly SerializedObject _pipelineObject;
        private readonly SerializedProperty _phases;
        private readonly IReadOnlyList<Type> _stepTypes;
        private readonly string[] _stepTypeNames;
        private readonly Dictionary<int, ReorderableList>
            _stepLists =
                new Dictionary<int, ReorderableList>();
        private readonly GUIContent _stepPrimaryContent = new GUIContent();
        private readonly GUIContent _stepSecondaryContent = new GUIContent();
        private readonly GUIContent _validationHeaderContent =
            new GUIContent();
        private string[] _phaseNames = Array.Empty<string>();
        private string _selectedStepAssetPath = string.Empty;
        private string _selectedStepFailureSummary = string.Empty;

        private DefaultAsset _stepFolder;
        private GameFlowStep _existingStep;
        private UnityEditor.Editor _selectedStepEditor;
        private GameFlowStep _selectedStepEditorTarget;
        private GameFlowFailurePreset _failurePreset =
            GameFlowFailurePreset.Required;

        private int _selectedPhaseIndex;
        private int _insertIndex;
        private int _selectedStepTypeIndex;
        private int _selectedTimelinePhaseIndex = -1;
        private int _selectedTimelineStepIndex = -1;
        private int _replacePhaseIndex = -1;
        private int _replaceStepIndex = -1;
        private StepPickerMode _stepPickerMode;
        private string _newStepName;
        private float _newStepWeight = 1f;
        private GameFlowPipelineValidationReport _validationReport;
        private bool _validationRefreshPending;
        private bool _showValidation = true;
        private bool _showAuthoring = true;
        private bool _showCreate;
        private bool _showExisting;

        public GameFlowPipelineAuthoringView(
            SerializedObject pipelineObject)
        {
            _pipelineObject = pipelineObject
                ?? throw new ArgumentNullException(
                    nameof(pipelineObject));
            _phases =
                pipelineObject.FindProperty("phases")
                ?? throw new InvalidOperationException(
                    "GameFlowPipelineConfig does not expose a phases array.");

            _stepTypes =
                GameFlowPipelineAuthoringUtility
                    .FindStepTypes();
            _stepTypeNames =
                new string[_stepTypes.Count];

            for (int index = 0;
                 index < _stepTypes.Count;
                 index++)
            {
                _stepTypeNames[index] =
                    GameFlowPipelineAuthoringUtility
                        .GetStepTypeDisplayName(
                            _stepTypes[index]);
            }

            GameFlowPipelineConfig pipeline =
                pipelineObject.targetObject
                    as GameFlowPipelineConfig;
            _stepFolder =
                GameFlowPipelineAuthoringUtility
                    .FindDefaultStepFolder(pipeline);
            UpdateDefaultStepName();
            RebuildValidationReport();
            Undo.undoRedoPerformed += ScheduleValidationRefresh;
            Undo.postprocessModifications += OnPostprocessModifications;
            EditorApplication.projectChanged += ScheduleValidationRefresh;
        }

        public void Draw(
            GameFlowPipelineConfig pipeline)
        {
            if (pipeline == null)
            {
                throw new ArgumentNullException(nameof(pipeline));
            }

            HandleStepPicker();

            EditorGUILayout.HelpBox(
                "Phases run from top to bottom. Step assets remain " +
                "standalone so failure policy, timeout, retry, and progress " +
                "can be reviewed before startup composition changes.",
                MessageType.Info);

            GameFlowPipelineValidationReport report =
                _validationReport;
            EditorGUI.BeginChangeCheck();
            DrawValidation(report);
            DrawTimeline(report);
            DrawSelectedStepDetails();
            DrawAuthoring();
            if (EditorGUI.EndChangeCheck())
            {
                ScheduleValidationRefresh();
            }
        }

        public void Dispose()
        {
            Undo.undoRedoPerformed -= ScheduleValidationRefresh;
            Undo.postprocessModifications -= OnPostprocessModifications;
            EditorApplication.projectChanged -= ScheduleValidationRefresh;
            EditorApplication.delayCall -= RebuildValidationReport;
            DestroySelectedStepEditor();
        }

        private void DrawValidation(
            GameFlowPipelineValidationReport report)
        {
            _showValidation =
                EditorGUILayout.Foldout(
                    _showValidation,
                    _validationHeaderContent,
                    true);

            if (!_showValidation)
            {
                return;
            }

            EditorGUI.indentLevel++;

            for (int index = 0;
                 index < report.Messages.Count;
                 index++)
            {
                GameFlowValidationMessage message =
                    report.Messages[index];
                EditorGUILayout.HelpBox(
                    message.Message,
                    GameFlowPipelineValidationUtility
                        .ToMessageType(message.Severity));
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4f);
        }

        private void DrawTimeline(
            GameFlowPipelineValidationReport report)
        {
            EditorUiLayout.DrawSectionHeader("Startup Timeline");

            if (_phases.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "The pipeline has no phases. Add a phase, then insert at " +
                    "least one step before running the game.",
                    MessageType.Warning);
            }

            for (int phaseIndex = 0;
                 phaseIndex < _phases.arraySize;
                 phaseIndex++)
            {
                DrawPhase(phaseIndex);
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication
                           .isPlayingOrWillChangePlaymode))
            {
                if (EditorUiLayout.PrimaryButton("Add Phase"))
                {
                    RunMutation(
                        () =>
                            GameFlowPipelineAuthoringUtility
                                .AddPhase(_pipelineObject));
                }
            }

            EditorGUILayout.Space(8f);
        }

        private void DrawPhase(
            int phaseIndex)
        {
            SerializedProperty phase =
                _phases.GetArrayElementAtIndex(
                    phaseIndex);
            SerializedProperty name =
                phase.FindPropertyRelative("name");
            SerializedProperty executionMode =
                phase.FindPropertyRelative(
                    "executionMode");
            SerializedProperty condition =
                phase.FindPropertyRelative("condition");
            SerializedProperty scope =
                phase.FindPropertyRelative("scope");
            SerializedProperty steps =
                phase.FindPropertyRelative("steps");

            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    phase.isExpanded =
                        EditorGUILayout.Foldout(
                            phase.isExpanded,
                            $"{phaseIndex + 1}. " +
                            (string.IsNullOrWhiteSpace(
                                 name.stringValue)
                                ? "Unnamed Phase"
                                : name.stringValue),
                            true);

                    DrawPhaseButtons(
                        phaseIndex,
                        steps.arraySize);
                }

                if (!phase.isExpanded)
                {
                    return;
                }

                EditorGUI.indentLevel++;
                using (new EditorGUI.DisabledScope(
                           EditorApplication
                               .isPlayingOrWillChangePlaymode))
                {
                    EditorGUILayout.PropertyField(
                        name,
                        new GUIContent("Name"));
                    EditorGUILayout.PropertyField(
                        executionMode,
                        new GUIContent("Execution"));
                    EditorGUILayout.PropertyField(
                        condition);
                    EditorGUILayout.PropertyField(
                        scope);
                }

                EditorGUILayout.Space(3f);
                EditorUiLayout.DrawSectionHeader(
                    $"Steps · {steps.arraySize}");

                DrawStepList(
                    phaseIndex,
                    steps);

                if (steps.arraySize == 0)
                {
                    EditorGUILayout.HelpBox(
                        "This phase requires at least one step.",
                        MessageType.Warning);
                }

                EditorGUI.indentLevel--;
            }
        }

        private void DrawPhaseButtons(
            int phaseIndex,
            int stepCount)
        {
            using (new EditorGUI.DisabledScope(
                       EditorApplication
                           .isPlayingOrWillChangePlaymode))
            {
                if (EditorUiLayout.CompactButton(
                        "+",
                        28f,
                        "Add a step to this phase."))
                {
                    StartInsertPicker(
                        phaseIndex,
                        stepCount);
                }

                using (new EditorGUI.DisabledScope(
                           phaseIndex <= 0))
                {
                    if (EditorUiLayout.CompactButton(
                            "↑",
                            28f,
                            "Move this phase up."))
                    {
                        RunMutation(
                            () =>
                                GameFlowPipelineAuthoringUtility
                                    .MovePhase(
                                        _pipelineObject,
                                        phaseIndex,
                                        phaseIndex - 1));
                    }
                }

                using (new EditorGUI.DisabledScope(
                           phaseIndex >=
                           _phases.arraySize - 1))
                {
                    if (EditorUiLayout.CompactButton(
                            "↓",
                            28f,
                            "Move this phase down."))
                    {
                        RunMutation(
                            () =>
                                GameFlowPipelineAuthoringUtility
                                    .MovePhase(
                                        _pipelineObject,
                                        phaseIndex,
                                        phaseIndex + 1));
                    }
                }

                if (EditorUiLayout.CompactButton(
                        "×",
                        28f,
                        "Remove this phase."))
                {
                    RunMutation(
                        () =>
                            GameFlowPipelineAuthoringUtility
                                .RemovePhase(
                                    _pipelineObject,
                                    phaseIndex));
                }
            }
        }

        private void DrawStepList(
            int phaseIndex,
            SerializedProperty steps)
        {
            if (!_stepLists.TryGetValue(
                    phaseIndex,
                    out ReorderableList list) ||
                list.serializedProperty.propertyPath !=
                steps.propertyPath)
            {
                list =
                    CreateStepList(
                        phaseIndex,
                        steps);
                _stepLists[phaseIndex] =
                    list;
            }

            list.draggable =
                !EditorApplication
                    .isPlayingOrWillChangePlaymode;
            list.DoLayoutList();

            Rect listRect =
                GUILayoutUtility.GetLastRect();
            HandleStepDrop(
                listRect,
                phaseIndex,
                steps.arraySize,
                true);

            Rect dropRect =
                GUILayoutUtility.GetRect(
                    0f,
                    26f,
                    GUILayout.ExpandWidth(true));
            GUI.Box(
                dropRect,
                GUIContent.none,
                EditorStyles.helpBox);
            GUI.Label(
                dropRect,
                "Drop GameFlowStep Asset Here",
                EditorStyles.centeredGreyMiniLabel);
            HandleStepDrop(
                dropRect,
                phaseIndex,
                steps.arraySize,
                true);
        }

        private ReorderableList CreateStepList(
            int phaseIndex,
            SerializedProperty steps)
        {
            ReorderableList list =
                new ReorderableList(
                    _pipelineObject,
                    steps,
                    true,
                    false,
                    false,
                    false)
                {
                    elementHeight =
                        EditorUiList.GetRowHeight(true) + 2f,
                    footerHeight = 0f
                };

            list.drawElementCallback =
                (rect, stepIndex, active, focused) =>
                    DrawCompactStepRow(
                        rect,
                        phaseIndex,
                        stepIndex,
                        steps);

            list.onSelectCallback =
                selected =>
                {
                    _selectedTimelinePhaseIndex =
                        phaseIndex;
                    _selectedTimelineStepIndex =
                        selected.index;
                    SyncSelectedStepEditor();
                };

            list.onReorderCallback =
                reordered =>
                {
                    _selectedTimelinePhaseIndex =
                        phaseIndex;
                    _selectedTimelineStepIndex =
                        reordered.index;
                    _pipelineObject
                        .ApplyModifiedProperties();
                    EditorUtility.SetDirty(
                        _pipelineObject.targetObject);
                    SyncSelectedStepEditor();
                };

            if (_selectedTimelinePhaseIndex ==
                phaseIndex)
            {
                list.index =
                    Mathf.Clamp(
                        _selectedTimelineStepIndex,
                        -1,
                        steps.arraySize - 1);
            }

            return list;
        }

        private void DrawCompactStepRow(
            Rect rect,
            int phaseIndex,
            int stepIndex,
            SerializedProperty steps)
        {
            if (stepIndex < 0 ||
                stepIndex >= steps.arraySize)
            {
                return;
            }

            SerializedProperty stepProperty =
                steps.GetArrayElementAtIndex(
                    stepIndex);
            GameFlowStep step =
                stepProperty.objectReferenceValue
                    as GameFlowStep;

            rect.y += 3f;
            rect.height = EditorUiList.GetRowHeight(true);

            const float menuWidth = 24f;
            const float spacing = 3f;
            Rect menuRect =
                new Rect(
                    rect.xMax - menuWidth,
                    rect.y +
                    (rect.height - EditorGUIUtility.singleLineHeight) * 0.5f,
                    menuWidth,
                    EditorGUIUtility.singleLineHeight);
            Rect contentRect = new Rect(
                rect.x,
                rect.y,
                Mathf.Max(0f, menuRect.x - rect.x - spacing),
                rect.height);
            GameFlowStepValidationSnapshot snapshot = null;
            bool hasSnapshot =
                _validationReport.TryGetStepSnapshot(step, out snapshot);
            bool hasError = step == null ||
                            !hasSnapshot ||
                            !snapshot.IsSavedAsset;
            bool hasWarning = !hasError && snapshot.UsageCount > 1;
            float badgeWidth = hasError || hasWarning ? 18f : 0f;
            EditorUiList.RowLayout rowLayout =
                EditorUiList.CalculateRowLayout(
                    contentRect,
                    EditorGUIUtility.singleLineHeight,
                    true,
                    badgeWidth);

            if (step == null)
            {
                EditorUiProperty.UpdateContent(
                    _stepPrimaryContent,
                    "Missing Step",
                    "The pipeline contains a missing step reference.");
                EditorUiProperty.UpdateContent(
                    _stepSecondaryContent,
                    "Reference required");
            }
            else
            {
                EditorUiProperty.UpdateContent(
                    _stepPrimaryContent,
                    step.name,
                    step.GetType().FullName);
                EditorUiProperty.UpdateContent(
                    _stepSecondaryContent,
                    hasSnapshot
                        ? snapshot.SummaryLabel
                        : "Validation pending");
            }

            GUI.Label(
                rowLayout.Primary,
                _stepPrimaryContent,
                EditorUiStyles.ListPrimary);
            GUI.Label(
                rowLayout.Secondary,
                _stepSecondaryContent,
                EditorUiStyles.ListSecondary);

            if (hasError)
            {
                DrawStatusIcon(
                    rowLayout.Badge,
                    "console.erroricon.sml",
                    step == null
                        ? "Missing step reference."
                        : "Step is not a saved project asset.");
            }
            else if (hasWarning)
            {
                DrawStatusIcon(
                    rowLayout.Badge,
                    "console.warnicon.sml",
                    snapshot.UsageTooltip);
            }

            if (GUI.Button(
                    menuRect,
                    StepMenuContent,
                    EditorStyles.miniButton))
            {
                ShowStepMenu(
                    phaseIndex,
                    stepIndex,
                    step);
            }
        }

        private void ShowStepMenu(
            int phaseIndex,
            int stepIndex,
            GameFlowStep step)
        {
            GenericMenu menu =
                new GenericMenu();

            if (step == null)
            {
                menu.AddDisabledItem(
                    new GUIContent("Edit Details"));
                menu.AddDisabledItem(
                    new GUIContent("Ping Asset"));
                menu.AddDisabledItem(
                    new GUIContent("Clone"));
            }
            else
            {
                menu.AddItem(
                    new GUIContent("Edit Details"),
                    false,
                    () =>
                        SelectTimelineStep(
                            phaseIndex,
                            stepIndex));
                menu.AddItem(
                    new GUIContent("Ping Asset"),
                    false,
                    () =>
                        EditorGUIUtility.PingObject(
                            step));

                if (EditorApplication
                    .isPlayingOrWillChangePlaymode)
                {
                    menu.AddDisabledItem(
                        new GUIContent("Clone"));
                }
                else
                {
                    menu.AddItem(
                        new GUIContent("Clone"),
                        false,
                        () =>
                            RunMutation(
                                () =>
                                {
                                    GameFlowStep clone =
                                        GameFlowPipelineAuthoringUtility
                                            .CloneStepAsset(
                                                step,
                                                _stepFolder);
                                    GameFlowPipelineAuthoringUtility
                                        .InsertStep(
                                            _pipelineObject,
                                            phaseIndex,
                                            stepIndex + 1,
                                            clone);
                                    SelectTimelineStep(
                                        phaseIndex,
                                        stepIndex + 1);
                                }));
                }
            }

            menu.AddSeparator(string.Empty);

            if (EditorApplication
                .isPlayingOrWillChangePlaymode)
            {
                menu.AddDisabledItem(
                    new GUIContent("Replace..."));
                menu.AddDisabledItem(
                    new GUIContent("Remove"));
            }
            else
            {
                menu.AddItem(
                    new GUIContent("Replace..."),
                    false,
                    () =>
                        StartStepPicker(
                            phaseIndex,
                            stepIndex,
                            step));
                menu.AddItem(
                    new GUIContent("Remove"),
                    false,
                    () =>
                        RunMutation(
                            () =>
                                GameFlowPipelineAuthoringUtility
                                    .RemoveStep(
                                        _pipelineObject,
                                        phaseIndex,
                                        stepIndex)));
            }

            menu.ShowAsContext();
        }

        private void DrawSelectedStepDetails()
        {
            GameFlowStep step =
                GetSelectedTimelineStep();
            if (step == null)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorUiLayout.DrawSectionHeader(
                        "Selected Step Details");
                    if (EditorUiLayout.CompactButton("Ping", 48f))
                    {
                        EditorGUIUtility.PingObject(step);
                    }
                }

                EditorGUILayout.LabelField(
                    "Asset",
                    _selectedStepAssetPath,
                    EditorStyles.miniLabel);
                EditorGUILayout.LabelField(
                    "Policy",
                    _selectedStepFailureSummary);

                SyncSelectedStepEditor();
                if (_selectedStepEditor != null)
                {
                    EditorGUILayout.Space(3f);
                    using (new EditorGUI.DisabledScope(
                               EditorApplication
                                   .isPlayingOrWillChangePlaymode))
                    {
                        _selectedStepEditor
                            .OnInspectorGUI();
                    }
                }
            }

            EditorGUILayout.Space(6f);
        }

        private void DrawAuthoring()
        {
            _showAuthoring =
                EditorGUILayout.Foldout(
                    _showAuthoring,
                    "Step Authoring",
                    true);
            if (!_showAuthoring)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox))
            {
                if (_phases.arraySize == 0)
                {
                    EditorGUILayout.HelpBox(
                        "Add a phase before inserting step assets.",
                        MessageType.Warning);
                    return;
                }

                ClampAuthoringSelection();

                _selectedPhaseIndex =
                    EditorGUILayout.Popup(
                        "Target Phase",
                        _selectedPhaseIndex,
                        _phaseNames);

                int stepCount =
                    GetStepCount(
                        _selectedPhaseIndex);
                _insertIndex =
                    EditorGUILayout.IntSlider(
                        "Insert Position",
                        Mathf.Clamp(
                            _insertIndex,
                            0,
                            stepCount),
                        0,
                        stepCount);

                _stepFolder =
                    (DefaultAsset)
                    EditorGUILayout.ObjectField(
                        "Step Folder",
                        _stepFolder,
                        typeof(DefaultAsset),
                        false);

                DrawCreateStep();
                DrawExistingStep();
            }
        }

        private void DrawCreateStep()
        {
            EditorGUILayout.Space(4f);
            _showCreate =
                EditorGUILayout.Foldout(
                    _showCreate,
                    "Create & Insert Step",
                    true);
            if (!_showCreate)
            {
                return;
            }

            EditorGUI.indentLevel++;

            if (_stepTypes.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "No concrete GameFlowStep type was discovered.",
                    MessageType.Error);
                EditorGUI.indentLevel--;
                return;
            }

            int previousTypeIndex =
                _selectedStepTypeIndex;
            _selectedStepTypeIndex =
                EditorGUILayout.Popup(
                    "Step Type",
                    _selectedStepTypeIndex,
                    _stepTypeNames);
            if (previousTypeIndex !=
                _selectedStepTypeIndex)
            {
                UpdateDefaultStepName();
            }

            _newStepName =
                EditorGUILayout.TextField(
                    "Asset Name",
                    _newStepName);
            _failurePreset =
                (GameFlowFailurePreset)
                EditorGUILayout.EnumPopup(
                    "Failure Preset",
                    _failurePreset);
            _newStepWeight =
                EditorGUILayout.FloatField(
                    "Progress Weight",
                    _newStepWeight);

            bool canCreate =
                CanCreateStep(
                    out string createError);
            if (!canCreate)
            {
                EditorGUILayout.HelpBox(
                    createError,
                    MessageType.Warning);
            }

            using (new EditorGUI.DisabledScope(
                       !canCreate ||
                       EditorApplication
                           .isPlayingOrWillChangePlaymode))
            {
                if (EditorUiLayout.PrimaryButton("Create & Insert"))
                {
                    RunMutation(
                        () =>
                        {
                            GameFlowStep step =
                                GameFlowPipelineAuthoringUtility
                                    .CreateStepAsset(
                                        _stepTypes[
                                            _selectedStepTypeIndex],
                                        _newStepName,
                                        _stepFolder,
                                        _failurePreset,
                                        _newStepWeight);
                            GameFlowPipelineAuthoringUtility
                                .InsertStep(
                                    _pipelineObject,
                                    _selectedPhaseIndex,
                                    _insertIndex,
                                    step);
                            Selection.activeObject = step;
                        });
                }
            }

            EditorGUI.indentLevel--;
        }

        private void DrawExistingStep()
        {
            EditorGUILayout.Space(4f);
            _showExisting =
                EditorGUILayout.Foldout(
                    _showExisting,
                    "Insert Existing Step",
                    true);
            if (!_showExisting)
            {
                return;
            }

            EditorGUI.indentLevel++;
            _existingStep =
                (GameFlowStep)
                EditorGUILayout.ObjectField(
                    "Step Asset",
                    _existingStep,
                    typeof(GameFlowStep),
                    false);

            using (new EditorGUI.DisabledScope(
                       _existingStep == null ||
                       EditorApplication
                           .isPlayingOrWillChangePlaymode))
            {
                if (EditorUiLayout.PrimaryButton("Insert Existing"))
                {
                    GameFlowStep step =
                        _existingStep;
                    RunMutation(
                        () =>
                            GameFlowPipelineAuthoringUtility
                                .InsertStep(
                                    _pipelineObject,
                                    _selectedPhaseIndex,
                                    _insertIndex,
                                    step));
                }
            }

            EditorGUI.indentLevel--;
        }

        private void SelectTimelineStep(
            int phaseIndex,
            int stepIndex)
        {
            _selectedTimelinePhaseIndex =
                phaseIndex;
            _selectedTimelineStepIndex =
                stepIndex;

            foreach (KeyValuePair<
                         int,
                         ReorderableList> entry
                     in _stepLists)
            {
                entry.Value.index =
                    entry.Key == phaseIndex
                        ? stepIndex
                        : -1;
            }

            SyncSelectedStepEditor();
        }

        private GameFlowStep GetSelectedTimelineStep()
        {
            if (_selectedTimelinePhaseIndex < 0 ||
                _selectedTimelinePhaseIndex >=
                _phases.arraySize)
            {
                return null;
            }

            SerializedProperty steps =
                _phases
                    .GetArrayElementAtIndex(
                        _selectedTimelinePhaseIndex)
                    .FindPropertyRelative("steps");

            if (_selectedTimelineStepIndex < 0 ||
                _selectedTimelineStepIndex >=
                steps.arraySize)
            {
                return null;
            }

            return steps
                .GetArrayElementAtIndex(
                    _selectedTimelineStepIndex)
                .objectReferenceValue
                as GameFlowStep;
        }

        private void SyncSelectedStepEditor()
        {
            GameFlowStep step =
                GetSelectedTimelineStep();
            if (_selectedStepEditor != null &&
                _selectedStepEditorTarget == step)
            {
                return;
            }

            DestroySelectedStepEditor();

            _selectedStepEditorTarget = step;
            if (step != null)
            {
                RefreshSelectedStepSummary(step);
                _selectedStepEditor =
                    UnityEditor.Editor.CreateEditor(
                        step);
            }
            else
            {
                _selectedStepAssetPath = string.Empty;
                _selectedStepFailureSummary = string.Empty;
            }
        }

        private void DestroySelectedStepEditor()
        {
            if (_selectedStepEditor != null)
            {
                UnityEngine.Object.DestroyImmediate(
                    _selectedStepEditor);
            }

            _selectedStepEditor = null;
            _selectedStepEditorTarget = null;
        }

        private void StartStepPicker(
            int phaseIndex,
            int stepIndex,
            GameFlowStep current)
        {
            _stepPickerMode =
                StepPickerMode.Replace;
            _replacePhaseIndex =
                phaseIndex;
            _replaceStepIndex =
                stepIndex;

            EditorGUIUtility.ShowObjectPicker<
                GameFlowStep>(
                    current,
                    false,
                    string.Empty,
                    StepPickerControlId);
        }

        private void StartInsertPicker(
            int phaseIndex,
            int insertIndex)
        {
            _stepPickerMode =
                StepPickerMode.Insert;
            _replacePhaseIndex =
                phaseIndex;
            _replaceStepIndex =
                insertIndex;

            EditorGUIUtility.ShowObjectPicker<
                GameFlowStep>(
                    null,
                    false,
                    string.Empty,
                    StepPickerControlId);
        }

        private void HandleStepPicker()
        {
            Event currentEvent =
                Event.current;
            if (currentEvent == null ||
                currentEvent.type !=
                EventType.ExecuteCommand ||
                currentEvent.commandName !=
                "ObjectSelectorClosed" ||
                EditorGUIUtility
                    .GetObjectPickerControlID() !=
                StepPickerControlId)
            {
                return;
            }

            GameFlowStep selected =
                EditorGUIUtility
                    .GetObjectPickerObject()
                as GameFlowStep;
            int phaseIndex =
                _replacePhaseIndex;
            int stepIndex =
                _replaceStepIndex;
            StepPickerMode pickerMode =
                _stepPickerMode;

            _replacePhaseIndex = -1;
            _replaceStepIndex = -1;
            _stepPickerMode =
                StepPickerMode.None;
            currentEvent.Use();

            if (selected == null ||
                phaseIndex < 0 ||
                stepIndex < 0 ||
                pickerMode ==
                StepPickerMode.None)
            {
                return;
            }

            RunMutation(
                () =>
                {
                    if (pickerMode ==
                        StepPickerMode.Insert)
                    {
                        GameFlowPipelineAuthoringUtility
                            .InsertStep(
                                _pipelineObject,
                                phaseIndex,
                                stepIndex,
                                selected);
                    }
                    else
                    {
                        GameFlowPipelineAuthoringUtility
                            .ReplaceStep(
                                _pipelineObject,
                                phaseIndex,
                                stepIndex,
                                selected);
                    }

                    SelectTimelineStep(
                        phaseIndex,
                        stepIndex);
                });
        }

        private void HandleStepDrop(
            Rect dropRect,
            int phaseIndex,
            int insertIndex,
            bool emphasize)
        {
            Event currentEvent =
                Event.current;
            if (currentEvent == null ||
                !dropRect.Contains(
                    currentEvent.mousePosition) ||
                (currentEvent.type !=
                     EventType.DragUpdated &&
                 currentEvent.type !=
                     EventType.DragPerform))
            {
                return;
            }

            bool canMutate =
                !EditorApplication
                    .isPlayingOrWillChangePlaymode;
            GameFlowStep[] draggedSteps =
                Array.Empty<GameFlowStep>();
            bool valid =
                canMutate &&
                TryGetDraggedSteps(
                    out draggedSteps);

            DragAndDrop.visualMode =
                valid
                    ? DragAndDropVisualMode.Copy
                    : DragAndDropVisualMode.Rejected;

            if (valid &&
                emphasize &&
                currentEvent.type ==
                EventType.DragUpdated)
            {
                EditorGUI.DrawRect(
                    dropRect,
                    new Color(
                        0.2f,
                        0.55f,
                        1f,
                        0.18f));
            }

            if (currentEvent.type ==
                EventType.DragUpdated)
            {
                currentEvent.Use();
                return;
            }

            if (!valid)
            {
                currentEvent.Use();
                return;
            }

            DragAndDrop.AcceptDrag();
            currentEvent.Use();

            RunMutation(
                () =>
                {
                    int targetIndex =
                        insertIndex;

                    for (int index = 0;
                         index < draggedSteps.Length;
                         index++)
                    {
                        GameFlowPipelineAuthoringUtility
                            .InsertStep(
                                _pipelineObject,
                                phaseIndex,
                                targetIndex,
                                draggedSteps[index]);
                        targetIndex++;
                    }

                    SelectTimelineStep(
                        phaseIndex,
                        targetIndex - 1);
                });
        }

        private static bool TryGetDraggedSteps(
            out GameFlowStep[] steps)
        {
            UnityEngine.Object[] references =
                DragAndDrop.objectReferences;
            if (references == null ||
                references.Length == 0)
            {
                steps =
                    Array.Empty<GameFlowStep>();
                return false;
            }

            steps =
                new GameFlowStep[
                    references.Length];

            for (int index = 0;
                 index < references.Length;
                 index++)
            {
                GameFlowStep step =
                    references[index]
                    as GameFlowStep;
                if (step == null ||
                    !AssetDatabase.Contains(step))
                {
                    steps =
                        Array.Empty<GameFlowStep>();
                    return false;
                }

                steps[index] = step;
            }

            return true;
        }

        private static void DrawStatusIcon(
            Rect rect,
            string iconName,
            string tooltip)
        {
            GUIContent icon =
                EditorGUIUtility.IconContent(
                    iconName);
            icon.tooltip = tooltip;
            GUI.Label(
                rect,
                icon);
        }

        private void RunMutation(
            Action operation)
        {
            // Object picker callbacks can arrive after Play Mode begins.
            if (!IsAuthoringMutationAllowed(
                    EditorApplication
                        .isPlayingOrWillChangePlaymode))
            {
                _pipelineObject.Update();
                return;
            }

            _pipelineObject
                .ApplyModifiedProperties();

            Undo.IncrementCurrentGroup();
            int undoGroup =
                Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(
                "Edit Game Flow Pipeline");

            try
            {
                operation();
                Undo.CollapseUndoOperations(
                    undoGroup);
                _pipelineObject.Update();
                _stepLists.Clear();
                ScheduleValidationRefresh();
                SyncSelectedStepEditor();
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(
                    undoGroup);
                _pipelineObject.Update();
                _stepLists.Clear();
                ScheduleValidationRefresh();
                SyncSelectedStepEditor();

                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Game Flow Authoring",
                    exception.Message,
                    "OK");
                return;
            }

            GUIUtility.ExitGUI();
        }

        private UndoPropertyModification[] OnPostprocessModifications(
            UndoPropertyModification[] modifications)
        {
            if (modifications == null)
            {
                return modifications;
            }

            for (int index = 0; index < modifications.Length; index++)
            {
                UnityEngine.Object target =
                    modifications[index].currentValue?.target;
                if (target == _pipelineObject.targetObject ||
                    target is GameFlowStep step &&
                    _validationReport.TryGetStepSnapshot(step, out _))
                {
                    ScheduleValidationRefresh();
                    break;
                }
            }

            return modifications;
        }

        private void ScheduleValidationRefresh()
        {
            if (_validationRefreshPending)
            {
                return;
            }

            _validationRefreshPending = true;
            EditorApplication.delayCall += RebuildValidationReport;
        }

        private void RebuildValidationReport()
        {
            EditorApplication.delayCall -= RebuildValidationReport;
            _validationRefreshPending = false;
            GameFlowPipelineConfig pipeline =
                _pipelineObject?.targetObject as GameFlowPipelineConfig;
            if (pipeline == null)
            {
                return;
            }

            _validationReport =
                GameFlowPipelineValidationUtility.Analyze(pipeline);
            _validationHeaderContent.text =
                $"Validation · {_validationReport.PhaseCount} phase(s) · " +
                $"{_validationReport.StepCount} step(s) · " +
                $"weight {_validationReport.TotalProgressWeight:0.###}";
            RebuildPhaseNames();
            RefreshSelectedStepSummary(GetSelectedTimelineStep());
            InternalEditorUtility.RepaintAllViews();
        }

        private static bool IsAuthoringMutationAllowed(
            bool isPlayingOrWillChangePlaymode)
        {
            return !isPlayingOrWillChangePlaymode;
        }

        private bool CanCreateStep(
            out string error)
        {
            if (_selectedStepTypeIndex < 0 ||
                _selectedStepTypeIndex >=
                _stepTypes.Count)
            {
                error = "Select a step type.";
                return false;
            }

            return GameFlowPipelineAuthoringUtility
                .TryValidateStepAssetInput(
                    _stepTypes[
                        _selectedStepTypeIndex],
                    _newStepName,
                    _stepFolder,
                    _newStepWeight,
                    out error);
        }

        private void ClampAuthoringSelection()
        {
            _selectedPhaseIndex =
                Mathf.Clamp(
                    _selectedPhaseIndex,
                    0,
                    Mathf.Max(
                        0,
                        _phases.arraySize - 1));

            _selectedStepTypeIndex =
                Mathf.Clamp(
                    _selectedStepTypeIndex,
                    0,
                    Mathf.Max(
                        0,
                        _stepTypes.Count - 1));

            int stepCount =
                GetStepCount(
                    _selectedPhaseIndex);
            _insertIndex =
                Mathf.Clamp(
                    _insertIndex,
                    0,
                    stepCount);
        }

        private void RebuildPhaseNames()
        {
            string[] names =
                new string[_phases.arraySize];

            for (int index = 0;
                 index < _phases.arraySize;
                 index++)
            {
                string phaseName =
                    _phases.GetArrayElementAtIndex(index)
                        .FindPropertyRelative("name")
                        .stringValue;
                names[index] =
                    $"{index + 1}. " +
                    (string.IsNullOrWhiteSpace(phaseName)
                        ? "Unnamed Phase"
                        : phaseName);
            }

            _phaseNames = names;
        }

        private void RefreshSelectedStepSummary(GameFlowStep step)
        {
            if (step == null)
            {
                _selectedStepAssetPath = string.Empty;
                _selectedStepFailureSummary = string.Empty;
                return;
            }

            _selectedStepAssetPath = AssetDatabase.GetAssetPath(step);
            _selectedStepFailureSummary =
                GameFlowPipelineValidationUtility.GetFailureSummary(step);
        }

        private int GetStepCount(
            int phaseIndex)
        {
            if (phaseIndex < 0 ||
                phaseIndex >= _phases.arraySize)
            {
                return 0;
            }

            return _phases
                .GetArrayElementAtIndex(phaseIndex)
                .FindPropertyRelative("steps")
                .arraySize;
        }

        private void UpdateDefaultStepName()
        {
            if (_stepTypes.Count == 0 ||
                _selectedStepTypeIndex < 0 ||
                _selectedStepTypeIndex >=
                _stepTypes.Count)
            {
                _newStepName = "NewStep";
                return;
            }

            _newStepName =
                GameFlowPipelineAuthoringUtility
                    .GetDefaultStepName(
                        _stepTypes[
                            _selectedStepTypeIndex]);
        }
    }
}
