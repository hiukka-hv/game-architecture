---
document_id: "UA-MODULE-MVP"
title: "MVP"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Runtime Verified"
last_verified_at: "2026-10-13T13:53:56.4441101Z"
project_fingerprint: "a82da5b2fd868f366fcea743e15afbf093f78bbd1f3311f626b5659fc731ba29"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/MVP/README.md"
---
# MVP

Scene-owned presenter composition, deterministic lifecycle, binder validation, and focused Unity Editor authoring for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Runtime Verified**.
- Inventory campaign: `1`.
- Public types: **8**.
- Public API entries: **40**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/MVP/README.md](../../../Assets/UnityArchitect/Modules/MVP/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

No `IModule` composition record is attributed to this owner in the manifest. This can be valid for a Game-owned shell or a contract-only surface.

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.MVP` | module | compiled-metadata | 6 | 37 |
| `UnityArchitect.Platforms.Unity.MVP.Editor` | module | compiled-metadata | 1 | 3 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/MVP/Editor`
- `Assets/UnityArchitect/Modules/MVP/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.mvp` | `0.1.0-beta.5` | Scene-owned presenter composition, deterministic lifecycle, binder validation, and focused Unity Editor authoring for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 23 | Fresh reference candidate |
| `missing` | 13 | No compiled-reference candidate |
| `passive-owning-contract-review` | 4 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.MVP.IPresenter`
- `UnityArchitect.Platforms.Unity.MVP.Presenter`1`
- `UnityArchitect.Platforms.Unity.MVP.ViewRoot`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:a83d00d0f1152a89e86b1d4257ec227e1d0ef411ed3b7faa74a05f07bb12bae0` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IPresenter` | method | public | `public abstract System.Void Activate()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IPresenter.cs` | `missing` |
| `api:6e4dc551ce05cd09661f91bc5e5502b839623bbfeb88e9faa032c0a47240ec9b` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IPresenter` | method | public | `public abstract System.Void Deactivate()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IPresenter.cs` | `missing` |
| `api:d40397702699ab552c136c22880691faf312ea6551f501917198e067df297096` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IPresenter` | method | public | `public abstract System.Void Initialize()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IPresenter.cs` | `missing` |
| `api:ed537326b96bf0663201d512d2ea39576e383e89b192f37854109b6e4d0ab49a` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IPresenter` | property | public | ` abstractSystem.Boolean IsActive { public get; }` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IPresenter.cs` | `passive-owning-contract-review` |
| `api:d4f07a03a1c99052818b9ac25879dc079ee1dfc853afbed396d249b1a0329687` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IPresenter` | property | public | ` abstractSystem.Boolean IsDisposed { public get; }` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IPresenter.cs` | `passive-owning-contract-review` |
| `api:edc492c71bedc5d3ee026be644c79ca6f90d161c231bdacc6d98acb932eaa122` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IPresenter` | property | public | ` abstractSystem.Boolean IsInitialized { public get; }` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IPresenter.cs` | `passive-owning-contract-review` |
| `api:7556184b3f6b6922cbb214186a218ba811fea4a529a35ed0ab558df5dc6cbfbe` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IPresenter` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.MVP.IPresenter : System.IDisposable` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IPresenter.cs` | `fresh-reference-candidate` |
| `api:c2d5daa605afba6404b3959208dd16a340d585923de519b6fa1a9f9f5362a2a7` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IPresenterView` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.MVP.IPresenterView` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IPresenterView.cs` | `fresh-reference-candidate` |
| `api:a00821a44b31300f4ab4877a197ff2008998e7c14b3a9f4e6b62ffd6d44b8122` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IView` | method | public | `public abstract System.Void Hide()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IView.cs` | `missing` |
| `api:f41cf9d64d824fc24fb51315974bd25c0e2748917bb011acbf74f4663e7669b0` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IView` | method | public | `public abstract System.Void Show()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IView.cs` | `missing` |
| `api:4fa66fe7aa1ba896df65ddc88f48dfc99fa45ec39c3add5aa1a7969c1b4eab02` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IView` | property | public | ` abstractSystem.Boolean IsVisible { public get; }` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IView.cs` | `passive-owning-contract-review` |
| `api:ddf2602fa47d8fe13fbdbc31a46fab9e70b5d560a3c225602932f31d88f92f4f` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.IView` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.MVP.IView : UnityArchitect.Platforms.Unity.MVP.IPresenterView` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/IView.cs` | `fresh-reference-candidate` |
| `api:c3cf3977caee465d9ce43c66ed2d922dbf7ce84071bc1e2bdb04d8772a43ee25` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.PresenterBinder` | constructor | protected | `protected ctor()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/PresenterBinder.cs` | `fresh-reference-candidate` |
| `api:b7b27fd03da3cf4abcf496f20ae0d0ada7a8dda445cab67a66efed9460de00a0` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.PresenterBinder` | method | protected | `protected abstract UnityArchitect.Platforms.Unity.MVP.IPresenter CreatePresenter(System.IServiceProvider serviceProvider)` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/PresenterBinder.cs` | `missing` |
| `api:5ba7322b59bdfad161e1c7e1b96165e9459c9b2c5eeda483c50e59c95b02d6e0` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.PresenterBinder` | type | public | `public abstract class UnityArchitect.Platforms.Unity.MVP.PresenterBinder : UnityEngine.MonoBehaviour` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/PresenterBinder.cs` | `fresh-reference-candidate` |
| `api:e32991e0dcf3c0eb6589f3776dddcb5b49adeb59b19c3b44bc176e29e0dfb63d` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | constructor | protected | `protected ctor(!0 view)` | `` | `fresh-reference-candidate` |
| `api:2f8e4af3b385319d04e82eea5f3afe05575c63ce4182619dc242aa15d0e99542` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | method | protected | `protected virtual System.Void OnActivate()` | `` | `missing` |
| `api:ec737cd6fdcb7d2f53e7fff253b622e47686d444d14910ec67a951cf18c45b84` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | method | protected | `protected virtual System.Void OnDeactivate()` | `` | `missing` |
| `api:4dd369f9a7291f76030f4666de6ea76277d6f874258c962b24ef5eb483151a9d` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | method | protected | `protected virtual System.Void OnDispose()` | `` | `missing` |
| `api:db31eef4d7250a8c8a6c2e18c7033b17d21caaf91cd1286c2f338badb4cce3b8` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | method | protected | `protected virtual System.Void OnInitialize()` | `` | `missing` |
| `api:7fe8804f4dfc45d3cb0ead67a4cede69320f552cf643f51afbaa818e720cb892` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | method | public | `public sealed override System.Void Activate()` | `` | `fresh-reference-candidate` |
| `api:3a924108e4f5a13e3b6711650c701f7883ccdaf340aaa189bf6a4201987a6b6d` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | method | public | `public sealed override System.Void Deactivate()` | `` | `fresh-reference-candidate` |
| `api:5ec6d1990df0d6d38ebda412df3ef09065f619bbd300a9f1ea3b249d2e62de76` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | method | public | `public sealed override System.Void Dispose()` | `` | `fresh-reference-candidate` |
| `api:4b304996ecf1ea3368d27e97c94815e6cf3c8072f167fb17d009e3dd48456a8e` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | method | public | `public sealed override System.Void Initialize()` | `` | `fresh-reference-candidate` |
| `api:f56676cce268ed1f73e530ed9383307753beea3fe7d332a736893125805a6c01` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | property | public | ` sealed overrideSystem.Boolean IsActive { public get; protected set; }` | `` | `fresh-reference-candidate` |
| `api:05d508ec35b92fe5b48aedbe3832dc14db1ef9cced3088f4e4b498781a718f98` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | property | public | ` sealed overrideSystem.Boolean IsDisposed { public get; protected set; }` | `` | `fresh-reference-candidate` |
| `api:036f74b1d8cc1dc62dae4a9df0967eaea5e90e31d3ac496e9e032768e62670be` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | property | public | ` sealed overrideSystem.Boolean IsInitialized { public get; protected set; }` | `` | `fresh-reference-candidate` |
| `api:fb7ff116638f2e7922fad8bfbaa2a18d728ff4ce0ab26b66b74d08d859a2ff5a` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | property | protected | `!0 View { protected get; }` | `` | `fresh-reference-candidate` |
| `api:b89b0609876ee8c7ccf750b90b35aff29a7a39041329dbba99a7045210f6ec88` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.Presenter`1` | type | public | `public abstract class UnityArchitect.Platforms.Unity.MVP.Presenter`1 : System.IDisposable, UnityArchitect.Platforms.Unity.MVP.IPresenter where TView : class, UnityArchitect.Platforms.Unity.MVP.IPresenterView` | `` | `fresh-reference-candidate` |
| `api:d699c6b055ea85a3a7ac1f9508312b570acbfbf66f10287c6acf1c1e5024332e` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.ViewRoot` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/ViewRoot.cs` | `missing` |
| `api:380592883ed3ae3f2503997ae740def18530203217cfeb2c6b77e8a157203464` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.ViewRoot` | method | public | `public sealed override System.Void Dispose()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/ViewRoot.cs` | `fresh-reference-candidate` |
| `api:3e2447c36b4b744b30ef5aba2dadc5053b2963ede41972de085133b7c4c7df6b` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.ViewRoot` | method | public | `public sealed override System.Void Enter()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/ViewRoot.cs` | `fresh-reference-candidate` |
| `api:78489777b7957e1c646dfb962fabe5b6c57820f0db00424f27d33391718ab55e` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.ViewRoot` | method | public | `public sealed override System.Void Exit()` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/ViewRoot.cs` | `fresh-reference-candidate` |
| `api:2c6f346dd091f5df6a965a24d77a6072cf01699909e03074eaafc66ad79c00bc` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.ViewRoot` | method | public | `public sealed override System.Void Initialize(System.IServiceProvider serviceProvider)` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/ViewRoot.cs` | `fresh-reference-candidate` |
| `api:6fae03f36fcc3809b42746f3f7f5a7247d49e66a9e2cb78eb2964d088ca824df` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.ViewRoot` | property | public | `System.Boolean IsDisposed { public get; }` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/ViewRoot.cs` | `fresh-reference-candidate` |
| `api:94da44675de9aaefd245afb25d73913781eb2057765e4390ca17b7dc2c1a9fb9` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.ViewRoot` | property | public | `System.Boolean IsInitialized { public get; }` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/ViewRoot.cs` | `fresh-reference-candidate` |
| `api:6c351c9faf8089a668996f376928434e215a83b5ca125d9516765db87abc2e7e` | `UnityArchitect.Platforms.Unity.MVP` | `UnityArchitect.Platforms.Unity.MVP.ViewRoot` | type | public | `public sealed class UnityArchitect.Platforms.Unity.MVP.ViewRoot : UnityEngine.MonoBehaviour, System.IDisposable, UnityArchitect.Core.Lifecycle.IScopeLifecycleParticipant` | `Assets/UnityArchitect/Modules/MVP/Runtime/Unity/ViewRoot.cs` | `fresh-reference-candidate` |
| `api:5a8c92b556139b8e4587cff0914d9199c96a10c17dff2910a0d5bf84e2e408b6` | `UnityArchitect.Platforms.Unity.MVP.Editor` | `UnityArchitect.Platforms.Unity.MVP.Editor.ViewRootEditor` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/MVP/Editor/ViewRootEditor.cs` | `missing` |
| `api:de0bbc10c7462a3dc08bd7bc86c2dde3cb94dcec204dd8708019850ed5ecab74` | `UnityArchitect.Platforms.Unity.MVP.Editor` | `UnityArchitect.Platforms.Unity.MVP.Editor.ViewRootEditor` | method | public | `public override System.Void OnInspectorGUI()` | `Assets/UnityArchitect/Modules/MVP/Editor/ViewRootEditor.cs` | `missing` |
| `api:03682495a9356a86d6099517c44b78095a4fc7e9a13b6eb20ea4bb7a24464da7` | `UnityArchitect.Platforms.Unity.MVP.Editor` | `UnityArchitect.Platforms.Unity.MVP.Editor.ViewRootEditor` | type | public | `public sealed class UnityArchitect.Platforms.Unity.MVP.Editor.ViewRootEditor : UnityEditor.Editor` | `Assets/UnityArchitect/Modules/MVP/Editor/ViewRootEditor.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
