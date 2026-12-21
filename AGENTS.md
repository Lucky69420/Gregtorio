# AGENTS.md — Gregtorio development instructions

## Mission and source of truth

Build Gregtorio as an original industrial automation sandbox with a 2D top-down perspective, using Godot 4 .NET + C#. The user approves major gameplay choices; implementation details and balance remain flexible. Before coding, read [GDD.md](GDD.md), [ARCHITECTURE.md](ARCHITECTURE.md), and [ROADMAP.md](ROADMAP.md). Respect subsequent explicit user decisions and update relevant documents when authorized changes supersede them. If documents conflict, prioritize the latest explicit user direction, then confirmed GDD decisions, then technical specifications and provisional roadmap. Ask before changing a confirmed gameplay decision.

## Non-negotiable direction

- Industrial pixel art, original assets and interface design; references to existing games inform genre/depth only.
- Deep manufacturing complexity (metallurgy, chemistry, multi-stage component recipes and multiple planets).
- Universal watts-based electric power; standalone pole/wire distribution, no voltage tiers, transformers, amperage compatibility or voltage-based overclocking.
- Shared-inventory logistics, unlocked early, with physical dedicated cable tiles and explicit connectivity.
- Items, liquids and gases use logistics from the first usable network. No required separate pipe network.
- Storage inventory expandable through crafted/produced upgrades.
- Importers, exporters and interfaces, not conveyor belts or inserters.
- Optional combat; no mandatory enemy-gated progression.
- Multiple explorable planets, each with independent infrastructure. Single-player and Windows-first are proposed initial delivery defaults.

## Project approach

1. Inspect the repository and current status; do not assume scaffolding or features are implemented.
2. Select the smallest useful slice of the current roadmap, communicate scope and verify acceptance criteria.
3. Preserve existing changes; inspect diffs, do not overwrite unrelated work, reset branches, publish or push without authorization.
4. Keep pure simulation in Gregtorio.Core. Godot code handles rendering, input, UI, audio and command submission. Keep Content/Persistence outside presentation as planned.
5. Favor straightforward typed C# and standard library abstractions; no heavyweight dependencies without justification. Pin actual toolchain compatibility in project files and README.
6. Move tunable resources, recipes, capacities, costs, power values, machine definitions and research into validated data rather than hard-coding per-machine special cases.
7. Update tests and docs for changed behavior. Report exactly what was tested and limitations; never claim an unrun build succeeded.

## Core invariants

- Authoritative fixed ticks; deterministic ordering and seeded randomness. Render frame rate does not change production. No direct UI mutation of Core.
- Planet-aware tile occupancy; no overlapping physical structures. Overhead power wires are not physical logistics tiles. Cable adjacency is orthogonal.
- Both graphs independent: power poles connect within reach and supply nearby endpoints; logistics requires a physical connected component. Devices cannot bridge networks implicitly.
- Single owner of every stored resource (cell, buffer, player inventory, in-process batch, shipment). Aggregate resource index is derived, never a second inventory.
- Nonnegative checked integer resource quantities; separate units and capacities by category. Watts are rates, battery energy is quantity.
- Transfers validate capacity, power, connectivity, resource availability and reservation at commit time; failures leave state unchanged or use explicit permitted partial transfer semantics.
- Network split, merge, device power loss, removal and save/load never destroy or duplicate resources. Empty-only cell removal is the initial proposed policy.
- Recipe inputs and outputs are accounted once. Output backpressure blocks work; power loss pauses or slows it without free progress. Do not consume fuel/materials to run a nonproductive cycle unless explicitly modeled.
- Preserve state and PRNG on save; rebuild caches from canonical state. Do not change save schema without migration policy.
- No per-item Godot nodes, per-frame topology recomputation, or blanket scanning of all world tiles each tick.
- Offscreen factories continue operating; cross-planet transfers require explicit transport, not teleporting via shared storage.

## Code and content conventions

- Use stable namespaced content IDs; allocate runtime indices only after validation. Define data schema and units. Test unknown IDs, duplicate definitions and invalid amounts.
- Prefer PascalCase for public types/members, clear names, bounded APIs and nullable checks. Match existing repository formatting if present. Keep comments focused on contracts and nonobvious logic.
- Keep generated content stable, reviewable and reproducible. Make original placeholder art or use documented appropriately licensed assets; do not bring in another game's sprites, text, levels, sounds or recipes.
- New UI controls must function and report clear failure reasons; visual status should not rely on color alone. Game interfaces remain visually distinct.
- Avoid introducing old removed systems as scaffolding: simulate logistics with direct atomic resource transfers and separate power graph from the start.

## Testing expectations

For every changed system, add focused deterministic headless tests. Cover happy path, failure, conservation and topology changes where applicable. Once solution exists, expected workflow is to run its documented .NET build/test commands at solution root, verify content validation and launch Godot .NET or a supported headless game check. Do not invent executable paths or claim a toolchain exists until checked. Test UI/build manually or with available tooling when possible; report unavailable checks and exact commands for the developer.

Record measured performance for optimization claims and compare against a reproducible baseline. Keep benchmark results labeled hardware/workload-dependent. If the task is blocked by engine/SDK availability, produce useful non-runtime work and clearly state what needs local verification.

## Completion checklist

- Requested change is implemented, scoped and documented.
- Confirmed design decisions are preserved.
- Relevant tests written and run where environment permits; failures disclosed.
- Save compatibility and resource/energy invariants considered.
- Diff reviewed for unrelated changes, generated caches, secrets and copied assets.
- Roadmap items marked complete only with evidence.
- Final summary describes changed files, behavior, test results and any decisions or limitations.

## First task recommendation

Implement milestone 0.0.1: repository scaffold, pinned toolchain, standalone simulation, basic JSON validation, deterministic world/occupancy, player/camera and placement, tests and README. No source project is included in this specification package. Do not jump ahead to complete autocrafting, advanced chemistry or multi-planet travel until foundation gates are met.
