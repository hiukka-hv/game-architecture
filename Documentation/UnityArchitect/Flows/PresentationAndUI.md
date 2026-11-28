---
document_id: "UA-FLOW-PRESENTATION"
title: "Presentation and UI"
document_type: "flow"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-28T20:16:01.6641190Z"
project_fingerprint: "e81cb0772f3a63090b46275f18b715853d72b90687853fef73940ebfdf50b0a2"
source_scope:
  - "Assets/UnityArchitect/Modules/Presentation/README.md"
  - "Assets/UnityArchitect/Modules/UINavigation/README.md"
  - "Assets/Game/Runtime/Persistent/ApplicationUi/README.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
---
# Presentation and UI

## Ownership model

- `UnityUIScope` coordinates UI lifecycle within a valid UI scope.
- Each UI object owns its own motion, localization participation and sensory feedback configuration.
- UI Navigation owns screen/popup routing and route-local UI lifetime.
- Application UI owns cross-route surfaces such as connectivity presentation, toast, banner and app-level dialogs.
- UGUI is the current implementation. Base presentation contracts remain separated from Localization, MVP, Audio, Haptics and Game policy through thin integrations/adapters.
- Nested prefab children discover their nearest valid scope; they do not require a parent button or screen to proxy localization ownership.

## Typical hierarchy

```text
Canvas
├── FullScreenLayer        # may ignore Safe Area for backgrounds
└── SafeArea
    ├── Screens
    ├── Popups
    └── Overlay
```

Canvas scaling and Safe Area adaptation are presentation infrastructure. Full-screen backgrounds can remain outside the Safe Area subtree while interactive content stays inside it.

## Indexed implementation types

- `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationMigrationService`
- `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationMigrationWindow`
- `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizedFontProfileEditor`
- `UnityArchitect.Platforms.Unity.Localization.Editor.Tests.LocalizationMigrationServiceTests`
- `UnityArchitect.Platforms.Unity.Localization.Editor.Tests.LocalizationOwnerSelectionTests`
- `UnityArchitect.Platforms.Unity.Localization.Editor.Tests.LocalizedFontProfileEditorTests`
- `UnityArchitect.Platforms.Unity.Localization.Editor.UnityLocalizationScopeEditor`
- `UnityArchitect.Platforms.Unity.Localization.Editor.UnityLocalizedTextEditor`
- `UnityArchitect.Platforms.Unity.Localization.LocalizedFontProfile`
- `UnityArchitect.Platforms.Unity.Localization.Tests.UnityLocalizedTextTests`
- `UnityArchitect.Platforms.Unity.Localization.UnityLocalizationScope`
- `UnityArchitect.Platforms.Unity.Localization.UnityLocalizedText`
- `UnityArchitect.Platforms.Unity.MVP.Editor.ViewRootEditor`
- `UnityArchitect.Platforms.Unity.MVP.IPresenter`
- `UnityArchitect.Platforms.Unity.MVP.IPresenterView`
- `UnityArchitect.Platforms.Unity.MVP.IView`
- `UnityArchitect.Platforms.Unity.MVP.PresenterBinder`
- `UnityArchitect.Platforms.Unity.MVP.PresenterCollection`
- `UnityArchitect.Platforms.Unity.MVP.Tests.PresenterTests`
- `UnityArchitect.Platforms.Unity.MVP.Tests.ViewRootEditorTests`
- `UnityArchitect.Platforms.Unity.MVP.Tests.ViewRootTests`
- `UnityArchitect.Platforms.Unity.MVP.Tests.ViewRootUnityLifecycleTests`
- `UnityArchitect.Platforms.Unity.MVP.ViewRoot`
- `UnityArchitect.Platforms.Unity.Presentation.MVP.Tests.UnityMvpUiScopeParticipantTests`
- `UnityArchitect.Platforms.Unity.Presentation.MVP.UnityMvpUiScopeParticipant`
- `UnityArchitect.Platforms.Unity.Presentation.Tests.UnityUIScopeTests`
- `UnityArchitect.Platforms.Unity.Presentation.UnityUIScope`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor.UGuiToggleVisualStateViewEditor`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiActionButtonMotionConfigTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiActionButtonMotionTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiActionButtonViewTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiAdaptiveCanvasScalerTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiButtonSensoryFeedbackTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiDropdownViewTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiLoadingSpinnerTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiSafeAreaFitterTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiSafeAreaUtilityTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiSliderViewTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiSwitchViewTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiToggleViewTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiToggleVisualStateViewTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests.UGuiVirtualizedListViewTests`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiActionButtonMotion`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiActionButtonMotionConfig`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiActionButtonView`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiAdaptiveCanvasScaler`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiButtonSensoryFeedback`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiDropdownView`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiLoadingSpinner`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiSafeAreaFitter`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiSafeAreaUtility`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiSliderView`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiSwitchView`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiTextContent`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiToggleView`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiToggleVisualStateView`
- `UnityArchitect.Platforms.Unity.UGUI.Presentation.UGuiVirtualizedListView`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.PopupRoutePropertyDrawer`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.ScreenRoutePropertyDrawer`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationCatalogEditor`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationCatalogEditorUtility`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationPopupAuthoringCoordinator`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationPopupAuthoringRequest`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationPopupAuthoringResult`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationPopupAuthoringService`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationPopupAuthoringWindow`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationPopupRegistrationService`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationRouteContext`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationRouteEditorUtility`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationRouteMigrationUtility`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationRoutePicker`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UINavigationRouteRenameWindow`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UnityUINavigationInstallerEditor`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UnityUINavigationPopupEditor`
- `UnityArchitect.Platforms.Unity.UINavigation.Editor.UnityUINavigationScreenEditor`
- `UnityArchitect.Platforms.Unity.UINavigation.PopupRouteAttribute`
- `UnityArchitect.Platforms.Unity.UINavigation.ScreenRouteAttribute`
- `UnityArchitect.Platforms.Unity.UINavigation.Tests.UINavigationPopupAuthoringServiceTests`
- `UnityArchitect.Platforms.Unity.UINavigation.Tests.UINavigationRouteEditorUtilityTests`
- `UnityArchitect.Platforms.Unity.UINavigation.Tests.UINavigationServiceInitializationTests`
- `UnityArchitect.Platforms.Unity.UINavigation.Tests.UnityUINavigationResidentScopeLifecycleTests`
- `UnityArchitect.Platforms.Unity.UINavigation.Tests.UnityUINavigationSceneLifetimeTests`
- `UnityArchitect.Platforms.Unity.UINavigation.Tests.UnityUINavigationScopeLifecycleBridgeTests`
- `UnityArchitect.Platforms.Unity.UINavigation.UINavigationCatalog`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUIFadeNavigationTransition`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationInstaller`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationPopup`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationSceneLifetime`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationScopeLifecycleBridge`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationScreen`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationTarget`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationTargetProvider`
- `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationTransition`
- `UnityArchitect.Systems.Presentation.AsyncInteractionGate`
- `UnityArchitect.Systems.Presentation.IActionButtonView`
- `UnityArchitect.Systems.Presentation.ILocalizedUiTextContent`
- `UnityArchitect.Systems.Presentation.IOptionSelectorView`
- `UnityArchitect.Systems.Presentation.ISliderView`
- `UnityArchitect.Systems.Presentation.IToggleView`
- `UnityArchitect.Systems.Presentation.IUiScopeParticipant`
- `UnityArchitect.Systems.Presentation.IUiSensoryFeedbackService`
- `UnityArchitect.Systems.Presentation.IUiTextContent`
- `UnityArchitect.Systems.Presentation.Tests.ActionButtonViewContractTests`
- `UnityArchitect.Systems.Presentation.Tests.AsyncInteractionGateTests`
- `UnityArchitect.Systems.Presentation.Tests.OptionSelectorViewContractTests`
- `UnityArchitect.Systems.Presentation.Tests.SliderViewContractTests`
- `UnityArchitect.Systems.Presentation.Tests.ToggleViewContractTests`
- `UnityArchitect.Systems.Presentation.Tests.UiSensoryFeedbackContractTests`
- `UnityArchitect.Systems.UINavigation.IUINavigationPreloader`
- `UnityArchitect.Systems.UINavigation.IUINavigationTarget`
- `UnityArchitect.Systems.UINavigation.IUIPopupService`
- `UnityArchitect.Systems.UINavigation.IUIScreenNavigator`
- `UnityArchitect.Systems.UINavigation.UINavigationModule`
- `UnityArchitect.Systems.UINavigation.UINavigationRequest`
- `UnityArchitect.Systems.UINavigation.UINavigationService`
- `UnityArchitect.Systems.UINavigation.UINavigationSnapshot`
