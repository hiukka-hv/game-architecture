# Capabilities

What the core (`main`) and the `level-base` template already give a game, by what a game needs. Before building
anything, look here: use what exists, extend it in its owner, or build new. Each row is checked against the code;
update the row in the same task that adds or changes a capability.

Layers: **Core** = `Assets/UnityArchitect` (Foundation, Modules, Providers); **Shell** = `Assets/Game/Shell` on
`main`; **Template** = `template/level-base`. All ship to games as packages.

| Column | Meaning |
| --- | --- |
| Need | What a game wants to do, in its words |
| Use | The types or assets to start from |
| Where | Folder of the owner |
| Layer | Core, Shell or Template |
| How | Link to the README section that shows setup and extension |

## App start and flow
Bootstrap, startup pipeline, splash, loading, scenes and transitions, pause and quit.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Screens, popups and UI parts
Navigation, popups, MVP, text and localization, tabs, carousels, layout.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Currency and rewards
Wallet, granting, claims, reward flights and counters.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Purchases
Store, packs, Shop, offers outside the Shop, Remove Ads, restore.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Ads
Interstitial, rewarded, banner, placements, ad-free.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Levels and gameplay
Modes, campaigns, level loading, win and loss, results, level tools.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Tutorial and guidance

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Save, progress and accounts
Local save, player progress, cloud, identity.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Settings and privacy
Settings popup, consent, privacy and terms.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Sound and haptics

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Analytics and tracking

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Remote config and notifications

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Assets, loading and pooling
Addressables, resources, object pools, feature sets.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Infrastructure
Events, logging, diagnostics, time and scheduling, threading, input, quality, network, editor tools.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |

## Proposing a new capability

A game that builds something new answers first: would another game need it? If yes, propose it for the core or
the template: what it does, which game values stay in configs, which layer owns it. Promote it only with approval.
If no, keep it in the game. [Reusable Parts](ReusableParts.md) keeps the rules for shared UI, Shop and reward parts.
