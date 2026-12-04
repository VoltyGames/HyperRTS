# Architecture plan

Findings from the October 2026 architecture review and the refactors they call for. Working notes, not
documentation: update or delete items as they land.

## Keep

- One intent channel (`PlayerCommand`) for input, AI and network, with server-side ownership checks.
- `OrderWriter`, the damage queue and the stat-modifier pipeline: one path per concern.
- `EntityWriter` methods (authoring `Add…` or shared `*Setup`): bakers and tests build identical entities.
- `ModuleLayoutTests` with an empty back-edge allowlist.
- Discovered validation rules and debug layers.

## Declined

| # | Why |
| --- | --- |
| E2 | A per-frame "command types present" singleton; scanning a few command buffers is cheap |
| E3 | The contract already gives steering to the active order, and to combat only while `AttackTarget` is enabled |
| E11 | Only the ability id and cooldown replicate already; a split saves chunk memory only, and a cost waits for a game design that needs one |
| E12 (rewrite) | The AI is already split by concern across partial files; an AI group with a blackboard adds structure without a need |
| E13 | No profile shows the single-threaded damage and sound writers matter; revisit with large-battle profiling |
| E20 | Each interaction write is a different action in its natural owner |
| E26 (deferred) | No game template, catalog column or cheat needs an extension point yet; add one per menu when the first does |
| E27 (rest) | Turning every cheat into a recorded command is a lot of machinery for an editor-only tool |
| Session phases | `NetworkStatus` covers what lobby and connection UI need |

## Open

| # | Finding | Fix |
| --- | --- | --- |
| E16 | `TestWorld` loads only engine systems | `TestWorld(params Assembly[] extra)`; test kits as an assembly |
| E25 | CI validation never opens map scenes | `ProjectValidator.Scenes(paths)` opening each scene and SubScene |

Phase D (CI with scene validation, `TestWorld` for game assemblies, a determinism test) covers these.
