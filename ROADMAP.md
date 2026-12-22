# Gregtorio — Development Roadmap

**Specification:** revision 0.4 consolidated  
**Current baseline:** Primitive Industry automated bootstrap verified. Manual playtest and balance review pending. Windows verification pending.
Read [GDD.md](GDD.md), [ARCHITECTURE.md](ARCHITECTURE.md) and [AGENTS.md](AGENTS.md).

## 1. Delivery strategy

Build a small end-to-end simulation first, then expand the content. Version labels below are proposed milestone identifiers, not release dates or completed releases. Earlier 16-week estimate is an optimistic planning reference from the initial design only; scope has changed, no delivery schedule is committed. Work in small changes with testable acceptance criteria. Separate feature completeness from balancing and art polish.

### Milestone sequence

| Milestone | Deliverable | Dependency |
|---|---|---|
| 0.0.1 | Project foundation, world and placement | None |
| 0.0.2 | Resource and personal inventory, mining/crafting | 0.0.1 |
| 0.0.3 | Generic machines and recipe processing | 0.0.2 |
| 0.0.4 | Watts-based power distribution | 0.0.3 |
| 0.0.5 | Physical logistics graph and controller | 0.0.4 |
| 0.0.6 | Unified item/liquid/gas storage + terminal | 0.0.5 |
| 0.0.7 | Importers, exporters, interfaces and stock targets | 0.0.6 |
| 0.0.8 | Integrated industrial gameplay slice | 0.0.7 |
| 0.0.9 | On-demand autocrafting prototype | 0.0.8 |
| 0.1.0 | Playable alpha | Stable earlier milestones |
| 0.2+ | Deep chemistry/metallurgy, multiblocks, planets, optional combat | Stable alpha |

Implement minimal vertical tests throughout, including persistence early; do not defer all save work until alpha.

## 2. Milestone work packages and gates

### 0.0.1 — Foundation

- [x] Initialize Git and .NET solution; pin compatible Godot and SDK versions.
- [x] Create standalone Core, Game host and test project, plus minimal content loader.
- [x] Implement fixed tick and initial command API.
- [x] Seeded terrain, world chunks, occupancy and planet-aware coordinates.
- [x] Render original placeholder terrain; player movement, camera and tile preview.
- [x] Place/remove a test entity with collision checks and a minimal durable world snapshot.
- [x] Document launch, build, headless test and known limitations.

**Exit:** game launches, player moves/zooms, terrain reproduces from seed, footprint collisions reject atomically, cross-chunk coordinates work, headless tests run independently of Godot. No real factory completeness required.

### 0.0.1.1 — Browser support

- [x] Shared Core WebAssembly client, browser saves and Chromium playtest.
- [x] Verify public GitHub Pages deployment after repository Pages activation.

### 0.0.2 — Resources

- [x] Stable resource/material registries and definition validator.
- [x] Basic solid inventory, starter ores/fuel/water source data.
- [x] Manual mining, extraction depletion and basic recipes/crafting.
- [x] Inventory panel, resource tooltips and visible action feedback.
- [x] Serialize resource definitions by stable IDs and inventory quantities.

**Exit:** gather starter resources and craft at least one placeable structure legitimately; no inaccessible prerequisites or free-debug-only production. Test counts, overflow and insufficient input.

### 0.0.3 — Machines

- [x] Generic recipe processor, local buffers, fuel/energy abstractions and progress.
- [x] Stone furnace, manual crusher, workbench, crate, kiln and fuel miner per [Primitive Industry](PRIMITIVE_INDUSTRY.md).
- [x] Manual buffer feed/removal and original functional sprites.
- [x] Handle blocked outputs, cancellation and mid-batch saves.

- [x] Deterministic fresh-world bootstrap and resource ledger.
- [ ] Designer playtest and pacing review.

**Exit:** inputs yield correct outputs once; missing ingredients, blocked outputs and stop/resume behave safely. Manual feed works before logistics. Energy implementation may initially be a test-controlled provider until 0.0.4.

### 0.0.4 — Electricity

- [ ] Generator with accessible black-start fuel path.
- [ ] Pole placement, auto wiring, coverage and independent electrical components.
- [ ] Watts-based generation/consumption, battery energy, allocation and brownout.
- [ ] Power panel and coverage/status display.

**Exit:** connect generator and furnace/other consumers via poles, disconnect and restore, and observe supply changes. No tier/voltage/amperage compatibility logic. Energy balance and overlap/island tests pass.

### 0.0.5 — Logistics connectivity

- [ ] Dedicated cable tiles, orthogonal connectivity and device ports.
- [ ] Controller and online/offline state via separate electric power.
- [ ] Graph rebuilding on add/remove, including split and merge.
- [ ] Original cable junction visuals and connected-component overlay.

**Exit:** a cable-connected controller can identify connected devices, while an adjacent disconnected machine cannot access them. Removing/reconnecting cross-chunk cable produces correct graph components. No physical movement of individual items.

### 0.0.6 — Unified storage

- [ ] Drive/cell state, individual canonical inventory and per-component derived index.
- [ ] Item and fluid/gas cells from this first usable network implementation.
- [ ] Total capacities, craftable expansion, full storage and safe removal.
- [ ] Searchable terminal with units, categories and connectivity/availability.
- [ ] Water and gas test resources; safe terminal liquid/gas container or transfer path.
- [ ] Persist cells and verify index reconstruction.

**Exit:** deposit/retrieve solids and transfer liquids/gases; install crafted storage expansion; cable split, offline drive, merge and restart preserve contents. Capacity is enforced independently by kind.

### 0.0.7 — Machine integration

- [ ] Importer, exporter and bidirectional interface with explicit ports.
- [ ] Resource filters, buffer targets and bounded transfer speeds.
- [ ] Continuous and maintain-stock modes; production stats and blocked reasons.
- [ ] Atomic transfers, fair contention and reservation accounting.
- [ ] Test simultaneous machines, full stores, stale connectivity and restricted power.

**Exit:** mine/produce ore, supply crusher/furnace inputs, return products and maintain target stock automatically; run a liquid-producing/consuming machine through the same cable topology. No belts, inserters or separate fluid pipes. Ensure generators can recover without needing an already-online logistics network.

### 0.0.8 — Vertical slice

- [ ] Make first generator, controller, solid/fluid cells, adapters and machines craftable from starting resources.
- [ ] Add basic alloying, metal forming, circuits, extraction and water-related production.
- [ ] Integrate power, resource discovery, diagnostics and production UI.
- [ ] Prototype a simple technology/quest introduction to validate progression.
- [ ] Playtest from a new seed without developer cheats.
- [ ] Benchmark 1,000 machines and report measured UPS/tick time, CPU and allocation metrics.

**Exit:** a new player builds a working automated factory using an early network, expands capacity and manufactures a more advanced component. Manual intervention is not required for ongoing routine transfers. A full factory saves/reloads and continues correctly.

### 0.0.9 — Autocrafting experiment

- [ ] Recipe graph and deterministic selected recipes.
- [ ] Dependency expansion, availability check, cycle detection and bounded requests.
- [ ] Reserve ingredients, dispatch batches to compatible interfaces and track output.
- [ ] Clear waiting/cancel/recovery reasons; preserve inventory when graph/power changes.
- [ ] Request UI and a small set of multi-step recipes.

**Exit:** request intermediate and final components with correct reservations; missing machines/ingredients are reported; changes or cancellation cannot duplicate or delete resources. Complex alternative/catalyst planning can remain later scope. If this experiment is unstable, defer its public release and preserve stock maintenance as the playable path.

### 0.1.0 — Playable alpha

- [ ] Complete planned primitive-to-industrial progression and clear research unlocks.
- [ ] Balance starter recipes, storage capacity, transfer and power with playtesting.
- [ ] Player-visible UI for placement, machines, terminal, power, network and research.
- [ ] Save migrations, recovery/backup behavior, settings and input cleanup.
- [ ] Performance tests, regression suite and fresh-install Windows build verification.
- [ ] Original usable art and license/provenance checks.

**Exit:** fulfill acceptance criteria below; publish accurate known limitations. Combat, additional planets and advanced simulations are not required for alpha.

## 3. Alpha acceptance checklist

- [ ] A new player can explore, mine, craft and place structures on a procedural world.
- [ ] Generate power and distribute it independently from logistics.
- [ ] Bootstrap a usable network sufficiently early without inaccessible recipes.
- [ ] Store and transfer items, liquids and gases through a physical cable network.
- [ ] Craft/install storage upgrades and see correct inventory availability/capacity.
- [ ] Supply machine inputs and collect outputs via configured adapters.
- [ ] Maintain a stock of an intermediate using autonomous production.
- [ ] Diagnose blocked recipes, offline networks, storage saturation and energy shortages.
- [ ] Disconnect/reconnect both networks without resource or energy duplication.
- [ ] Save/reload mid-production with identical committed state.
- [ ] Provide repeatable headless tests and measured performance rather than unsupported claims.
- [ ] No mandatory enemies, belts, inserters or voltage tiers in the alpha.

Suggested baseline content is 15 starter materials, ~100 resources/form items, ~150 recipes and ~15 machine types as longer prototype goals, not minimum shipping quotas. Prefer a coherent working loop to unused data entries.

## 4. Post-alpha roadmap

- **0.2:** metallurgy/chemical processing, refining and by-products, additional research.
- **0.3:** multiblock validation and large industrial structures; advanced power.
- **0.4:** second planet and logistics isolation; travel and explicit cargo transport; offscreen factory continuity.
- **Later:** more planetary environments, fusion and advanced computation, more sophisticated crafting planner, optional hostile mode, mod support tooling, scale optimizations.

Multiplayer, dedicated mod browser and advanced thermodynamic models remain deferred. Do not add trains as a default substitute for the removed belt system; distinct long-distance transport is an open future design. Planets are confirmed but sequencing/number at each release remains flexible.

## 5. Risk register

| Risk | Mitigation |
|---|---|
| Scope comparable to enormous modpacks | Small vertical slice, procedural material forms, strict milestone gates |
| Primitive network unlock deadlock | Bootstrap dependency audit and new-game acceptance test |
| Item/fluid loss on graph changes | Canonical cell ownership, atomic transactions, topology regression tests |
| Unpowered network prevents refueling | Manual/independent black-start path |
| Shared inventory causes starvation | Bounded buffers, fair scheduler, clear stock targets |
| Expensive topology rebuilds | Dirty affected components, benchmark realistic splits before optimizing |
| Offscreen planet sim cost | Separate rendering, active sets, benchmark multi-planet jobs later |
| Save incompatibility | Stable content IDs, migration, atomic writes and backup |
| Unreadable industrial UI | Test overlays and status explanations at multiple zoom levels |
| Unoriginal assets or excessive copying | Original content/art and license/provenance review |

## 6. Working priorities

Start with 0.0.1. Build the first functioning scene and headless simulation before adding a full recipe catalog. Revisit this roadmap after measured implementation milestones, not after speculative feature brainstorming. Update progress checkboxes only when demonstrated.
