# Gregtorio — Technical Architecture

**Revision:** 0.4 consolidated  
**Status:** Design contract, not implemented code.  
**Authority:** [GDD.md](GDD.md) governs gameplay decisions; this document specifies proposed engineering implementation. [ROADMAP.md](ROADMAP.md) defines delivery order.

## 1. Architecture principles

- Godot 4 .NET + C# for presentation; a standalone plain .NET simulation library with no Godot dependency.
- Data-driven content with stable namespaced IDs; game state separated from content and rendering.
- Fixed-step deterministic simulation on one authoritative thread initially. Render interpolation is cosmetic. Add parallel work only after measured bottlenecks; preserve stable reduction/commit order.
- Chunk streaming controls visual presentation, not whether factories simulate.
- Physical adjacency logistics and area-based electrical topology are independent. Never create belts, inserters or voltage tiers in the core.
- No per-resource Godot node and no physics objects traveling through cables. Store amounts in integer inventories.
- Favor resource conservation, simple debugging, testable APIs and clearly explained failure states over premature optimization.

## 2. Planned repository layout

```text
Gregtorio/
  AGENTS.md
  GDD.md
  ARCHITECTURE.md
  ROADMAP.md
  Gregtorio.sln
  src/
    Gregtorio.Game/
      project.godot
      Scenes/ Rendering/ UI/ Input/ Audio/
    Gregtorio.Core/
      Simulation/ World/ Entities/ Resources/ Machines/
      Electricity/ Logistics/ Autocrafting/ Research/ Planets/
    Gregtorio.Content/
    Gregtorio.Persistence/
  content/base/
    materials/ resources/ machines/ recipes/ technologies/
    ore_veins/ planets/
  assets/sprites/
  tests/Gregtorio.Core.Tests/
  benchmarks/
  tools/
  mods/
```

Folder names are proposals; this documentation archive does not create source-code projects. Use project-relative paths and pin a mutually compatible Godot .NET and SDK version when establishing the project. Document actual installation/build commands in a README once verified.

### Dependencies

- Core: standard library only where practical; no presentation dependencies.
- Content: loads and validates definitions, produces immutable registries for Core.
- Persistence: serializes snapshots and reconstructs Core via validated loading APIs.
- Game: references Core, Content and Persistence; scene/UI code reads snapshots and submits commands.
- Tests: Core plus Content/Persistence as relevant; headless tests must not require Godot.
- Benchmarks: Core workloads without rendering.

## 3. Simulation contract

Proposed target 60 ticks/second (16.67 ms/tick), fixed integer tick count. Use game-time seconds for UI, ticks or fixed-point work for simulation. A deterministic seed and ordered PRNG streams control generation and stochastic recipes. Use stable sorting/IDs where container iteration can affect outcomes. Accumulated time cannot advance world state from the render thread; on overload report slow simulation rather than silently skipping production ticks.

Tick order:
1. Validate and commit queued player commands (build, remove, configure, craft, inventory transfer).
2. Rebuild dirty connectivity, coverage and device assignments from topology changes.
3. Compute current power requests and generation; discharge/charge batteries and allocate electricity.
4. Evaluate logistics availability; import completed outputs; supply machine inputs; update reservations and job plans.
5. Advance powered machines, extraction, generation state and research; commit completed outputs to bounded local buffers.
6. Reconcile statistics, invariant checks and deferred events. Publish presentation snapshots/deltas.

Power generation fueled by logistics uses fuel available at the start of the power step; newly imported fuel is available next tick. Logistics can make newly completed outputs visible the next tick. This intentional ordering avoids circular instantaneous feedback. Save snapshots only at a committed tick boundary. Inputs are never consumed twice.

### State boundaries

Commands are validated against authoritative state, returning success/blocked reason. Examples: PlaceEntity, RotateEntity, RemoveEntity, SetRecipe, ConfigureAdapter, InstallCell, TransferResource, RequestCraft. Screens never mutate simulation objects directly. Use event/delta emissions for changed chunks, entity state, resource counts, topology and diagnostics. Derived data may be rebuilt from canonical state.

## 4. World, entities and occupancy

A planet owns chunks; each chunk contains terrain, resource deposits, occupancy and relevant spatial indexes. Suggested 32×32 tile chunks, with mathematical floor division for negative coordinates; define a stable PlanetId and TileCoord. Store sparse chunks and generate immutable baseline terrain from seed; persist mutations. Initial procedural algorithm must guarantee accessible starting ores, water, fuel and wood/alternatives without needing later technology.

Canonical entity state includes stable EntityId, content definition ID, planet, anchor position, facing and per-system state. An occupancy index maps each footprint tile to its entity. Placement validates all footprint tiles atomically and updates the index; removal clears them once. Cable, pole, drive and machine cannot share an occupied ground tile. Terrain/resource layers are distinct. Dedicated logistics cable tiles are traversable by the player by proposed default. Wires are graph edges, not occupied tiles.

Multi-tile footprints and behavior components are data-defined. A machine may have explicit allowed I/O port tiles and sides; adapter must be adjacent to a valid port and a cable-connected device. Cross-planet and cross-chunk coordinates must not be conflated. Topology lookup uses canonical world state even for unloaded rendering chunks.

Game rendering: chunked tile layers, batch repeated sprites, instantiate interactive scene nodes only when needed. Draw cable junctions based on adjacency; draw overhead wires separately; support overlay and placement previews. Original placeholder artwork is acceptable early.

## 5. Data and content

Use human-readable JSON with schema/version validation. Immutable registry maps namespaced stable strings (e.g. base:copper_ingot) to runtime numeric indices. Persist stable IDs across saves; rebuild numeric maps at load. Definitions may be extended by mods later; resolve duplicates and missing references with explicit errors rather than silently changing a recipe.

| Definition | Required semantics |
|---|---|
| Material | ID, display name, forms, relevant properties, appearance |
| Resource | ID, category (item/liquid/gas), quantity unit, display metadata |
| Recipe | ID, inputs, outputs, machine family, duration, power, unlock, optional future constraints |
| Machine | ID, footprint, category, ports, buffers, operating/idle demand, recipe families |
| Storage cell | ID, category, capacity, recipe/unlock |
| Pole | ID, footprint, coverage, wire reach |
| Generator/battery | ID, rated output, energy/fuel or storage parameters |
| Technology | ID, prerequisites, costs, unlocked content |
| Planet/vein | ID, generation rules, environment, deposits |

Illustrative game balance definition (not a real process or locked recipe):
```json
{
  "id": "base:press_copper_plate",
  "machineFamily": "press",
  "inputs": [{ "resource": "base:copper_ingot", "amount": 1 }],
  "outputs": [{ "resource": "base:copper_plate", "amount": 1 }],
  "durationTicks": 180,
  "operatingWatts": 5000,
  "technology": "base:metal_forming"
}
```

Content validation: unique IDs, valid units, positive amounts/durations, arithmetic bounds, compatible output buffers, referenced resources and machines, known unlocks; identify unreachable bootstrap content, research cycles and suspicious recipe cycles. Material form generation expands templates once in stable order with explicit overrides. Do not copy external recipe databases or art. Units: solids in individual items, liquids in millilitres, gases in standardized millilitres (display standard litres); quantities signed checked 64-bit nonnegative integers. No mixing different kinds by summing incomparable units. Reserve exotic resource kind extension without implementation requirement.

## 6. Machines

Machine state tracks selected recipe, input/output buffers, active batch, work completed, requested/delivered power, reservations and blocked reason. Explicit state machine: Idle → Ready → Running ↔ Paused → Completed/BlockedOutput → Idle. Starting a batch atomically reserves sufficient output capacity and moves inputs to an in-process record; progress only advances with allocated power. On completion commit outputs once and consume the in-process record. Probability outputs, when supported, are sampled and persisted once per batch; reserve safe capacity. On reconfiguration/removal, finish or safely cancel batch and restore held inputs, never duplicate them; MVP may disallow changes until valid drain/cancel is available. If downstream storage is full, output remains local and future production pauses. Fuel/water extraction deplete finite deposits according to explicit recipe/vein rules.

Use active machine lists or dirty queues (idle entities are not polled heavily); resource index changes can wake blocked machines. Detailed temperature/pressure and multiblock validation may be incremental extensions.

## 7. Electrical network

Power graph vertices represent poles; edges represent automatic or explicitly created overhead connections. Suggested edge rule: Euclidean distance between canonical pole anchors at most the smaller compatible reach; same planet only. Coverage is rectangular tile area, indexed spatially. Even-sized coverage has documented deterministic centering; machine attachment is based on footprint intersection, select stable preferred pole/connected island. Consumers/producers are attached endpoints, never bridges. Pole edges should not be inferred solely from overlapping supply areas. Recompute affected components on pole placement/removal or changes, not every tick.

Components aggregate producer capacity, demand and battery energy; no voltage tiers or per-wire current, distance loss or transfer limits. Use watts for rate and integer/fixed-point energy accounting (e.g. watt-ticks at 60 Hz, converted to joules/Wh by UI). Persist any fractional accumulators. Limit actual generation by demand/storage headroom and fuel available; unused potential is not free stored energy.

Suggested allocation: calculate available generation and bounded discharge; satisfy controller/critical logistics demand first; distribute remaining power proportionally among production consumers with stable rounding; charge batteries from surplus up to rates/capacity. Model network devices as eligible only when receiving their operating threshold; prevent partially served inactive controllers from counting as powered. Brownout processing uses actual delivered/required fraction, not time advancement alone. Battery charge and discharge cannot create energy or occur circularly in one tick. Exact thresholds and priority classes are provisional. Power reports include potential capacity, actual generation, requested and delivered demand, satisfaction and stored energy.

## 8. Logistics network

### Connectivity

A distinct per-planet graph contains cables and compatible device ports; edges connect orthogonal adjacent tiles or explicit neighbor ports. Endpoints do not relay unless their definition explicitly supports pass-through. A building or power wire never bridges disconnected cable components. Build graph from world occupancy, not the renderer. On topology mutations, discover affected connected components (BFS/DFS baseline; optimize after profiling); deterministic component identifiers or explicit topology revisions allow stale UI selections to be rejected safely. Topology changes across chunk edges are included. Never use add-only union-find without split handling.

A component is operational if it contains an adequately powered controller and the relevant endpoint is powered (proposed rule). Isolated drives retain data; their resource availability is zero. Multiple powered controllers are allowed provisionally. Cable topology is independent of electricity; an unpowered cable-connected controller cannot borrow electricity through data cable.

### Storage ownership

Each cell has a stable instance ID, category, capacity and canonical resource map. Drives own installed cells. A component maintains an aggregate index for accessible online cells; index is derived and never persisted as independently owned stock. Expose total connected capacity, online capacity, stored and available quantities (after reservations). Use deterministic allocation (stable cell ID initially) and exact updates on transfers. A storage index split/merge must rebuild by enumerating actual cells. Offline cells retain resources regardless of controller/power. Prevent uninstalling a nonempty cell or drive in MVP; provide safe emptying with capacity checks. Never discard inventory to make a smaller upgrade fit.

### Transactions

All cross-inventory moves are atomic. Validate source availability, destination type/capacity, reservation, device power and same live component at commit time. Move at most the agreed quantity or fail without mutations; batch operations requiring all ingredients use all-or-nothing transactions. Update actual cell/buffer and derived indexes in one authoritative tick. Transfer rates use fixed-point credits per adapter, with bounded accumulation; solids, liquids and gases have separate documented rates or budgets. No cable channel limits or in-flight traveling item entities. Blocked outputs apply backpressure, not deletion.

Importers read configured output ports only; exporters write configured input ports and respect fill targets; interfaces can do both with explicit resource/recipe selection. Provide fair scheduling (stable round-robin or equivalent) to prevent monopolizing shared capacity. Cycles must not produce resource duplication. Diagnostics: no cable, no controller, no power, no storage for kind, storage full, incompatible port, missing resource, rate limited, target reached.

### Planning and stock maintenance

MVP stock target counts accessible unreserved inventory plus expected committed inbound batches; reserve inputs/space and avoid excessive scheduling across parallel machines. Continuous mode operates whenever compatible inputs/capacity/power are present. Later planner expands chosen recipe dependencies, detects cycles/missing routes, maintains reservations, handles catalysts/by-products explicitly and schedules only existing compatible machines. Revalidate on topology split, power loss, machine removal or recipe change. Jobs wait/pause/replan/cancel with clear causes; release invalid reservations without destroying canonical contents. No on-demand recipe planner in the first connectivity milestone.

## 9. Persistence, recovery and planets

Versioned save manifest: schema version, content versions/fingerprint, world seed, sim tick, next entity/instance IDs, PRNG states, player state, researched technologies, planets and chunk mutations, entities and footprint, local buffers, in-process batches, cells, fuel/energy, adapter configuration, job/reservation ownership and explicit transport shipments once implemented. Derived graphs, indexes and display snapshots are rebuilt and validated after loading. Write temp file, validate and atomically replace an existing save where supported; keep a recoverable backup. Never overwrite an unreadable or incompatible save silently. Define migration functions by schema version. Compression and chunk files are proposed; small readable first saves are fine.

Rules: exact round-trip resource counts, energy and progress; no generation when loading; saved seed/PRNG preserved. Keep all active factory simulation running on a shared world tick even when rendered planet changes. Space transport later uses explicit departure, cargo reservation, transit and arrival records; no direct sharing across planet-local graphs. Test identical coordinates on distinct planets, unloaded-world production and save/load during transit when implemented.

## 10. Verification and performance

Required core tests:
- negative chunk coordinates, deterministic terrain and placement collision; cross-chunk placement/removal
- content parser failures, missing references, bootstrap dependency reachability
- machine input/output conservation, blocked output, pause/restart and save mid-batch
- power islands, overlapping coverage without bridging, battery conservation, no generation brownout, restored power
- cable split/merge, controller loss, drive offline/reconnect, full storage and incompatible categories
- simultaneous adapters contending at bounded capacity and rates, exact transfer accounting, no double reservation
- stock maintenance, job cancellation and cycles when implemented
- cross-planet isolation, save/load round trip, missing content rejection.

Proposed performance goals: 60 fixed UPS, 60+ rendering FPS on target PCs; benchmark 1,000 machines initially and 100,000 as a mature stress scenario. Earlier million individual conveyor items benchmark is obsolete; replace it with millions of **stored units**, e.g. 1,000,000 items distributed over many distinct resources, alongside realistic active transfers and network splits. These are targets, not measured promises. Include idle vs busy workload, large cable graph mutation cost, storage index memory and allocations, and multi-planet offscreen updates. Profile before adding incremental graphs, batching, packed arrays, worker threads or simulation-frequency reductions.

## 11. Engineering decisions still open

Exact SDK/Godot minor version, tile sizes, save format and compression, target machine counts, pole geometries, cell capacities, adapter transfer granularity, power thresholds, fairness tuning and fully specified autocrafting planner. Choose reversible defaults, record them and add tests. Changes to a confirmed design need explicit approval.
