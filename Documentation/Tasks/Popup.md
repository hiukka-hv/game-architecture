# Making a popup

## When

A new popup, or a change to a popup's layout, opening or closing. Steps shared with screens and widgets (layout,
fonts, renders) follow [UI Layout](../UILayout.md).

## What already exists

- Popups to use or extend: [Capabilities](../Capabilities.md#screens-popups-and-ui-parts) (connectivity, Shop,
  pack offer, level result, pause). Reuse one before making a new one.
- Commands ([Automation](../../Tools/UnityArchitect.Automation/README.md#editor-commands)): `popup.create`,
  `popup.check`, `prefab.check`, `prefab.render`, `addressables.register`.
- Opening: a `[SerializeField, PopupRoute]` field on the opener's binder and `IUIPopupService.PresentAsync`
  (`MenuPresenterBinder`, `ShopOpenButton`). Closing: `IUIPopupService.DismissAsync` (`SettingsPresenter`).
- The prefab shape: [popup prefab standard](../../Assets/UnityArchitect/Modules/UINavigation/README.md#popup-prefab-standard).

## Where

`<Function>/Prefabs/<Name>Popup.prefab` with its scripts in `<Function>/Runtime` (D13, D16); its address is the file
name (D10); its route is in the function's `UINavigationCatalog`.

## Steps

1. Choose the function folder and its catalog. When the function has no catalog, create one in `<Function>/Configs`
   and list it in the `popupCatalogs` of the game's feature set. Give the route the form the catalog's other routes
   use.
2. A popup with logic of its own: write the View, Presenter and Binder in `<Function>/Runtime`
   ([MVP](../../Assets/UnityArchitect/Modules/MVP/README.md#authoring-a-feature)), then compile through the bridge.
   A popup that only shows content and uses existing parts (`RewardClaimButton`, close button) needs no scripts:
   use the `NavigationOnly` mode.
3. `popup.create` with the name, function folder, catalog, group, mode, route, and the view and binder types when
   step 2 wrote them. When it refuses because the catalog is broken (a route or prefab in two catalogs), stop and
   report it to the user; do not move the popup to another catalog to get around it.
4. `addressables.register` the prefab in its owner's manifest, in the group of its scene
   ([Grouping Addressable assets](Addressables.md)).
5. Build the layout under `View/VisualRoot` with `prefab.apply` (F1–F38), as the screen guide's steps 2 to 5 say,
   then `font.apply` with the prefab and `apply` (F28).
6. Open it from a `[PopupRoute]` field set to the new route; close it with `DismissAsync`.
7. `popup.check` and `prefab.check`, then `prefab.render` at the three sizes with the mockup; fix until the
   mockup-size render overlays the mockup (F40).
8. The tests from `find_tests.py`, then `check_source.py`.

## Rules

B5, C8, D1, D10, D13, D16, D29, E1, F1–F42, H1–H11, K1–K16, L1–L13.

Creating the popup also rewrites the hash line of `AddressableAssetSettings.asset`; that line changes with any
group change. A render shows the saved prefab: texts a presenter fills at run time are empty in it.

## Check before handing over

- `popup.check` and `prefab.check` report nothing.
- The renders at the three sizes are shown to the user next to the mockup.
- `play.run` opens the popup from its opener and closes it with its close button, with a screenshot of each and no
  error logged.
