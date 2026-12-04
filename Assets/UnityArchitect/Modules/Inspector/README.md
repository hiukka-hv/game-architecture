# Inspector

Reusable Inspector attributes and Editor tools: field attributes, Hierarchy decoration and the Asset Finder.
The runtime assembly (`UnityArchitect.Platforms.Unity.Inspector`) holds only attributes; everything else is
Editor-only and depends on `EditorUi`. The module registers no service and changes nothing at run time.

## Attributes

```csharp
using UnityArchitect.Platforms.Unity.Inspector;
using UnityEngine;

public sealed class Spawner : MonoBehaviour
{
    [Title("Spawning", "What is created and how often.")]
    [SerializeField, Required] private GameObject prefab;
    [SerializeField, MinMaxRange(0f, 30f)] private Vector2 delaySeconds = new Vector2(1f, 3f);

    [SerializeField] private bool limited;
    [SerializeField, ShowIf(nameof(limited))] private int limit = 5;

    [SerializeField, TagSelector] private string targetTag;
    [SerializeField, LayerSelector] private int spawnLayer;
    [SerializeField, SceneName] private string homeScene;
    [SerializeField, Expandable] private ScriptableObject settings;

    [SerializeReference, SubclassSelector] private ISpawnRule rule;

    [Button(playModeOnly: true)]
    private void SpawnNow() { }
}
```

| Attribute | Effect |
|---|---|
| `ReadOnlyField` | Shows the value, not editable |
| `ShowIf`, `HideIf`, `EnableIf` | Reads a field, property or parameterless method of the same object; optional expected value |
| `Required` | Error line while a reference, string or managed reference is empty |
| `MinMaxRange` | Minimum and maximum slider for `Vector2` or `Vector2Int` |
| `Title` | Section title above a field |
| `Expandable` | Edits a referenced `ScriptableObject` in place |
| `SubclassSelector` | Type picker for `[SerializeReference]` |
| `TagSelector`, `LayerSelector`, `SceneName` | Pickers for tags, layers and Build Settings scenes |
| `Button` | Inspector button for a parameterless method |

Limits:

- Unity applies one property drawer per field, so do not combine two attributes that change how the same field is drawn.
  `Title` is a decorator and combines freely.
- `Button` is drawn by fallback editors. A type with its own custom editor must call `InspectorButtons.Draw(targets)`.
- A conditional attribute naming a member that does not exist leaves the field visible and marks its label with `(?)`.

## Hierarchy

Header bands for objects named like `--- Systems ---` (create one with *GameObject > Unity Architect > Hierarchy
Header*), component icons, an active toggle with Undo, a missing-script warning and a marker on objects carrying
Unity Architect components. Each part can be switched off under *Preferences > Unity Architect > Hierarchy*. Header
objects are ordinary GameObjects; keep gameplay objects as their siblings rather than children.

## Asset Finder

*Tools > Unity Architect > Assets > Asset Finder*, or right-click an asset and choose **Find References In Project**.

- **References:** assets that use the selected one and assets it uses. Selecting a user lists the objects and fields
  that hold the reference. Scenes are inspected only while open; the tool never opens or closes a scene.
- **Search:** by name, path, Addressables address and type.
- **Missing:** broken references and missing scripts in prefabs, assets and open scenes.
- **Unused:** assets with no serialized reference that are not Addressable and not under `Resources`, `Editor`,
  `Plugins` or `StreamingAssets`. Code that loads by path or GUID is invisible to it, so review before deleting. The
  tool deletes nothing.

The index is built on request and reports when assets have changed since.
