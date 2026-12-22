# Inspector Fields

A serialized field that names something registered elsewhere (a localization
key, a popup route, an Addressables address, an ad placement…) never stays a
plain text field. Give it the module's picker attribute, so the Inspector
offers only ids that exist and a typo cannot ship.

## Rules

- **E1** Before adding a serialized `string` that holds an id, key, route, address or
  name, find its attribute in the table below and add it next to
  `[SerializeField]`.
- **E2** Add the attribute's assembly to the asmdef that declares the field.
- **E3** Keep a default value when the field has one; the picker shows it as selected.
- **E4** When a kind of id has no attribute yet, add the attribute and its drawer to
  the module that owns the id instead of leaving a text field, and add it to
  this table. A drawer that picks from a list subclasses `IdListPropertyDrawer`
  (`Game.Editor`) and only says where the ids come from.

## Picker attributes

| Field holds | Attribute | Namespace (assembly of the same name) |
| --- | --- | --- |
| Localization key | `[LocalizationKey]` | `UnityArchitect.Platforms.Unity.Localization` |
| Popup route | `[PopupRoute]`, or `[PopupRoute(typeof(Target))]` to require a target type | `UnityArchitect.Platforms.Unity.UINavigation` |
| Screen route | `[ScreenRoute]` | `UnityArchitect.Platforms.Unity.UINavigation` |
| Addressables address | `[ResourceAddress(typeof(AssetType))]` | `UnityArchitect.Platforms.Unity.Resource` |
| Audio clip address | `[AudioAddress]` | `UnityArchitect.Platforms.Unity.Audio` |
| Ad placement id | `[AdvertisingPlacementId(AdvertisingBehavior.Rewarded)]` (or another behavior) | `UnityArchitect.Platforms.Unity.Advertising` |
| IAP product id | `[IAPProductId]` | `UnityArchitect.Platforms.Unity.IAP` |
| Remote config key | `[RemoteConfigKey]`, or `[RemoteConfigKey(RemoteConfigValueType.X)]` | `UnityArchitect.Platforms.Unity.RemoteConfig` |
| Save key | `[SaveKey]` | `UnityArchitect.Platforms.Unity.Save` |
| Currency id | `[CurrencyId]` | `Game.Rewards` (`UnityArchitect.Game`) |
| Tracking placement | `[TrackingPlacement(TrackingPlacementKind.Iap)]` (or another kind) | `Game.Tracking` (`UnityArchitect.Game`) |
| Reward presentation style | `[RewardPresentationStyleId]` | `Game.Rewards` (`UnityArchitect.Game`) |
| Reward kind (currency or a handler's kind) | `[RewardKind]` | `Game.Rewards` (`UnityArchitect.Game`) |
| Reward source | `[RewardSourceId]` | `Game.Rewards` (`UnityArchitect.Game`) |
| Privacy purpose id | `[PrivacyPurposeId]` | `UnityArchitect.Platforms.Unity.Privacy` |
| Input map / action id | `[InputMapId]`, `[InputActionId(nameof(mapField))]` | `UnityArchitect.Platforms.Unity.Input` |
| Texture importer platform name | `[TexturePlatformName]` | `UnityArchitect.Platforms.Unity.Optimization.Editor` (Editor-only) |
| Scene name, tag, layer | `[SceneName]`, `[TagSelector]`, `[LayerSelector]` | `UnityArchitect.Platforms.Unity.Inspector` |

Example:

```csharp
[SerializeField, LocalizationKey] private string titleKey = string.Empty;
[SerializeField, PopupRoute] private string offerPopupRoute = "shop.offer";
```

Fields that hold free text the player never sees as an id (an id the asset
itself defines, a display name, a note) stay plain strings.
