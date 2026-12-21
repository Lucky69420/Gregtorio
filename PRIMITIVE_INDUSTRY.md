# Gregtorio v0.0.3 — Primitive Industry Specification

**Status:** PROPOSED — for designer review; no gameplay code or content data changed by this document.  
**Baseline:** resources branch, commit ac1416ae4bb009001df1d9da57bdfcb1fc97caf5 (v0.0.2).  
**Authority:** [GDD.md](GDD.md), [ARCHITECTURE.md](ARCHITECTURE.md), [ROADMAP.md](ROADMAP.md), [AGENTS.md](AGENTS.md). Latest explicit designer decisions override this proposal.  
**Target:** milestone 0.0.3, generic machines and recipe processing, before electrical distribution (0.0.4).

All costs, sizes, durations, fuel values, deposit additions, controls and implementation choices below are provisional. Confirmed design remains unchanged: 2D industrial pixel art; Godot 4 .NET/C# desktop and the existing shared-Core browser client; no voltage tiers, belts or inserters; separate watts-based electricity later; early physical-cable item/liquid/gas logistics later; optional combat and multiple planets. Do not mark the milestone complete from this specification.

## 1. Baseline and intended experience

The resources branch currently defines five materials (iron, copper, carbon, timber, rock), five mined solids (iron ore, copper ore, coal, wood, stone), water as a liquid source, and the inert 2×3 test rig. The pack holds 64 individual solid units. Mining extracts one unit per click, four per deposit tile, with eight-tile reach along each axis. The starter clearing has four tiles of each solid deposit, or 16 units per kind. Current hand recipes are keyed by output ID and produce one item; the building catalog stores only ID and footprint. Core commands, deterministic 60 Hz simulation, placement, depletion and schema-2 saves already exist. Desktop and WebAssembly clients share Core; neither client should implement its own recipe logic.

Player loop: gather stone, wood, iron and coal → hand-craft a furnace and workbench → smelt inefficiently → form iron components → construct a manual crusher → improve ore recovery → make charcoal → build a fuel-powered miner → stockpile components for the electrical milestone.

This is a deliberately small industrial slice, not a complete metallurgy simulation. The milestone ends with meaningful manufacturing, local buffers, fuel, backpressure and persistence. No electricity generation or logistics devices are needed to complete it. The crusher is hand-cranked for this milestone; this is a proposed adjustment to the roadmap's powered crusher example. Its processing system must support an injectable power/work provider so the electrical variant can be added without rewriting the machine engine. The workbench serves as the initial manual assembler. Do not implement real watts distribution before 0.0.4.

### Scope priorities

- P0: generic recipe engine, stone furnace, workbench, manual crusher, crate, resource forms, save migration and both clients' machine UI.
- P1: charcoal kiln, fuel-powered mechanical miner, expanded starter deposits, full bootstrap playtest. Required for the complete slice specified here; implement after P0 tests pass.
- Deferred: electric furnace/crusher/miner, coal generator, power poles, batteries, electrical assembler, liquid processing, alloys beyond illustrative future examples, network storage and adapters, research gates, enemies and additional planets. Water remains inspectable and non-solid; do not put it in the pack.

## 2. Buildings and placement

All IDs below use the base: namespace. A crafted building item represents exactly one placeable entity; placement consumes it and removal returns it only after safe draining. Existing test_rig ID, footprint, recipe and inert behavior remain for compatibility; hide from recommended progression, not from saves. Use existing orthogonal footprint/rotation rules, no overlapping occupants, no placement on water or the player. A new machine has empty buffers, no free fuel or resources. All ordinary buildings should be placed on clear non-deposit ground by default (proposed rule for new types only); preserve old rig placement rules. The miner is the deliberate exception.

| Building ID (base:) | Footprint | Input capacity | Output capacity | Fuel capacity | Function |
|---|---:|---:|---:|---:|---|
| stone_furnace | 2×2 | 16 | 16 | 8 | Raw/crushed ore smelting |
| workbench | 2×1 | 16 | 16 | — | Manual metal forming and woodworking |
| manual_crusher | 2×2 | 16 | 16 | — | Hand-cranked ore crushing |
| storage_crate | 1×1 | 128 shared | — | — | Local solid inventory, no processing |
| charcoal_kiln | 2×2 | 16 | 16 | 8 | Wood carbonization |
| mechanical_miner | 3×3 | — | 16 | 8 | Fuel-powered extraction from footprint |

Capacities count individual items across all resource types in a buffer, not slots or stacks. Fuel has a distinct inventory. A crate has a single inventory, no shared-network behavior. Ports and machine family are data-defined for future adapters, but no adapters are implemented now. The miner needs at least one nondepleted eligible solid deposit in its footprint, all other placement rules still apply. It can cover mixed eligible deposits but processes a selected resource filter (iron ore, copper ore, coal or stone; wood is manually harvested). A 3×3 miner need not have nine deposit tiles. No resource is created merely by placing it.

## 3. Material registry and item forms

Preserve existing stable IDs, colors and material associations. Add forms only where meaningful; use explicit allowlists and generate stable IDs in deterministic order. Generated forms are content definitions, not automatic conversion recipes. Names below are ID suffixes; retain the existing raw IDs rather than renaming them.

| Material | Existing IDs | New forms in 0.0.3 |
|---|---|---|
| iron | iron_ore | crushed_iron_ore, iron_ingot, iron_plate, iron_rod, iron_gear, iron_bolt |
| copper | copper_ore | crushed_copper_ore, copper_ingot, copper_plate, copper_rod, copper_wire |
| carbon | coal | charcoal |
| timber | wood | plank, stick |
| rock | stone | no new form required |
| water (liquid source) | water | no solid form |

Add all six building items with sensible material references (stone furnace/charcoal kiln → rock; workbench/crate → timber; crusher/miner → iron). Keep test_rig's existing iron association. Each item must have a unique stable ID, display name, material and category. Use the existing solid pack capacity of 64; no backpack upgrades in this slice. Crushed ore is an intermediate concentrate, not a pure metal dust. Avoid introducing both dust and crushed ore with identical purpose in the primitive era.

### Future materials (not required or obtainable in 0.0.3)

Tin: ore, crushed ore, dust, ingot, plate; bronze: dust, ingot, plate, rod, gear; steel: dust, ingot, plate, rod, gear, bolt; clay: raw clay, brick, refractory brick. Later alloy furnace example: 3 copper dust + 1 tin dust → 4 bronze dust, then smelt; this is a game abstraction, not a finalized recipe. Steel requires a later carbon/heat process. Do not add unreachable tin/bronze/steel/clay recipes to the live bootstrap or alter the existing world to require them. Later materials may use templates for plates/rods/wire/gears, with explicit exceptions and unlocks.

## 4. Hand-crafting recipes

All recipes in this section use the personal pack; each produces one building item. They require no machine, research or power. Existing test rig recipe remains 2 stone + 2 iron ore + 1 wood → 1 test rig. Building costs are deliberately staged so no machine requires its own output to construct.

| Recipe ID (base:) | Inputs | Output |
|---|---|---|
| craft_stone_furnace | 8 stone | 1 stone_furnace |
| craft_workbench | 4 wood + 2 stone | 1 workbench |
| craft_storage_crate | 4 wood | 1 storage_crate |
| craft_manual_crusher | 4 iron_plate + 2 iron_rod + 1 iron_gear + 4 stone | 1 manual_crusher |
| craft_charcoal_kiln | 6 stone + 2 iron_plate | 1 charcoal_kiln |
| craft_mechanical_miner | 6 iron_plate + 2 iron_gear + 2 iron_rod + 2 copper_plate + 4 wood | 1 mechanical_miner |

Retain instantaneous hand-crafting for these assembly recipes. Check all inputs and net output capacity before mutating the pack. No recipe can use items from a crate or machine implicitly. Placement is a separate command; crafting does not auto-place. Craft menu lists actual available recipes, not just the test rig.

## 5. Processing recipes

Each row is one complete batch. Times are integer simulation ticks at 60 Hz. All quantities are solid units. Manual work requires the player's active work command; fuel work consumes one heat credit per productive tick. Output quantities may exceed input count (rods, wires, planks), so the current single-output crafting model must be extended rather than assuming output amount is always one. No probabilistic outputs, waste, catalysts or temperature simulation yet.

| Recipe ID (base:) | Machine | Inputs | Outputs | Ticks / seconds |
|---|---|---|---|---:|
| smelt_raw_iron | stone_furnace | 2 iron_ore | 1 iron_ingot | 240 / 4 |
| smelt_raw_copper | stone_furnace | 2 copper_ore | 1 copper_ingot | 240 / 4 |
| crush_iron | manual_crusher | 1 iron_ore | 1 crushed_iron_ore | 120 / 2 |
| crush_copper | manual_crusher | 1 copper_ore | 1 crushed_copper_ore | 120 / 2 |
| smelt_crushed_iron | stone_furnace | 1 crushed_iron_ore | 1 iron_ingot | 240 / 4 |
| smelt_crushed_copper | stone_furnace | 1 crushed_copper_ore | 1 copper_ingot | 240 / 4 |
| form_iron_plate | workbench | 1 iron_ingot | 1 iron_plate | 120 / 2 |
| form_iron_rod | workbench | 1 iron_ingot | 2 iron_rod | 120 / 2 |
| form_iron_gear | workbench | 2 iron_plate + 1 iron_rod | 1 iron_gear | 120 / 2 |
| form_iron_bolt | workbench | 1 iron_rod | 2 iron_bolt | 120 / 2 |
| form_copper_plate | workbench | 1 copper_ingot | 1 copper_plate | 120 / 2 |
| form_copper_rod | workbench | 1 copper_ingot | 2 copper_rod | 120 / 2 |
| draw_copper_wire | workbench | 1 copper_rod | 2 copper_wire | 120 / 2 |
| saw_planks | workbench | 1 wood | 4 plank | 120 / 2 |
| cut_sticks | workbench | 1 plank | 2 stick | 120 / 2 |
| make_charcoal | charcoal_kiln | 2 wood | 2 charcoal | 360 / 6 |
| extract_selected_solid | mechanical_miner | 1 reserved deposit unit | 1 matching raw solid | 180 / 3 |

The raw route yields one ingot per two ores; the crushed route yields one ingot per ore at the cost of manual work. No reverse recipes or free conversions. The miner's recipe is an extraction operation, not a normal inventory ingredient: reserve an actual deposit unit and decrement it exactly once at completion. Extraction output matches the source registry. Do not use the test rig as a machine.

### Manual work

The workbench and crusher advance at most one work tick per world tick while the player actively works at the selected machine, is on the same planet and within eight tiles of any footprint tile. Releasing work, closing the panel, leaving range, changing selected machine or losing client focus pauses manual work without losing progress. No queued backlog of work commands, no simultaneous work on two machines, no frame-rate-dependent production. The player can leave fuel machines running. An explicit enabled/paused flag controls fuel machines; they repeat the selected recipe while able. Changing recipes while a batch is active requires completion or safe cancellation. Default newly placed machine is paused until configured and enabled; manual machines need active work regardless.

## 6. Fuel and machine state

Fuel values are abstract productive heat-tick credits, not electrical watts or voltage classes. Coal supplies 1,200 credits (20 seconds at one credit/tick); charcoal supplies 900 (15 seconds). Wood is feedstock, not directly burnable in this proposal. No other fuels. Furnace, kiln and miner each burn one credit per productive tick. The kiln can start with coal and later use charcoal. It never feeds itself automatically; its output must be manually moved to its fuel buffer or another machine.

When a valid batch can progress and remaining heat is zero, consume one fuel item atomically and add its heat value. Select coal before charcoal if both are present (stable policy; later selectable). Never consume fuel merely because the machine is enabled, idle, out of input, output-blocked or paused. A batch can start only when work is possible (fuel or heat available for fuel machines; active work for manual machines). If fuel runs out mid-batch, retain progress and in-process inputs. Unused heat remains in that machine, cannot be transferred, and does not decay in this prototype. Removal requires empty buffers and no active batch; if heat remains, show a separate explicit confirmation to vent it (energy sink, no refund). No fuel is returned from already burned items. Unburned fuel is recoverable through the normal transfer UI.

| Operation | Coal per full fuel item | Charcoal per full fuel item |
|---|---:|---:|
| Smelt (240 credits) | 5 batches | 3 batches + 180 credits |
| Kiln (360 credits) | 3 batches + 120 credits | 2 batches + 180 credits |
| Miner (180 credits) | 6 units + 120 credits | 5 units |

Heat carries across batches; these are not per-batch rounding costs. A coal-fired kiln can make six charcoal from six wood in three batches, with 120 heat left. The charcoal contains 5,400 abstract credits; wood is a consumed energy-bearing feedstock, so this is not a coal-only energy multiplication loop. No recipe produces wood or coal from fuel. Electrical energy accounting is a separate future system.

### Canonical state and transactions

Store selected recipe, enabled flag, local input/output/fuel inventories, active batch (recipe ID, consumed inputs, reserved output quantities, progress, required work, optional reserved deposit), remaining heat and blocked reason per entity. Blocked reason may be derived. State machine: Idle → Ready → Running ↔ Paused → Complete → Idle. BlockedInput, BlockedOutput, NoFuel, NeedsWork, Depleted and Disabled are observable reasons, not independent inventories.

At start, preflight recipe, input quantities, output reservation, provider availability and deposit if relevant. Move inputs into the in-process record and reserve output space. Reserve enough input capacity to roll back the batch; input transfers cannot occupy that reserved space. For the miner, reserve one eligible tile unit without decrementing it yet. Each tick, only valid work advances progress; a completion commits outputs once and consumes the batch record (or atomically decrements the deposit and credits output). A completed output becomes visible at the tick boundary. Never advance two batches in a single tick. Stable entity-ID order and row-major (Y then X) tile order resolve contention. A miner footprint cannot overlap another entity; manual mining/return remains blocked on occupied tiles. Recheck reserved deposit at completion; an invalid reservation fails safely, never credits a resource. When a batch finishes, release reservations; next batch may start on the next tick.

Cancel returns in-process solid inputs to the reserved input space, releases output/deposit reservations, resets work and does not refund spent heat. Disabling only pauses; no implicit cancel. Removal rejects nonempty buffers, active batches, insufficient pack space or unconfirmed heat venting, with no state changes. A crate must be empty to remove. A removed miner leaves depletion unchanged. Recover the exact building item on successful removal.

Transfers are explicit commands (source, destination, resource ID, positive amount); same planet and range, valid source/destination, capacity and reservation checks; atomic all-or-nothing for requested amount. UI can offer a calculated maximum transfer. Input buffers accept only ingredients for the selected recipe, fuel buffers only fuels, output buffers withdraw-only, crates accept any solid item. On recipe switch, require incompatible input to be withdrawn; output can remain and occupies capacity. Check overflow with checked 64-bit quantities; no negative inventory, silent clipping or duplication.

## 7. Starter world and balanced bootstrap

The current 16 units per deposit type are insufficient for this proposed complete slice (iron, stone and wood in particular). Keep the four-unit reserve per tile, mining reach and existing starter patches. For new worlds only, propose a versioned terrain generator with these additional guaranteed tiles inside the existing starter clearing; all are previously grass and do not replace water or existing deposits.

| Deposit | Additional coordinates (inclusive) | Total tiles | Total units |
|---|---|---:|---:|
| Iron | X −8..−7, Y −5..−2 | 12 | 48 |
| Stone | X 3..4, Y 5..6 | 8 | 32 |
| Wood | X 0..1, Y 4..5 | 8 | 32 |
| Copper | unchanged | 4 | 16 |
| Coal | unchanged | 4 | 16 |

New iron tiles use rock ground, new stone/wood grass. Preserve water, original coordinates and open spawn. Validate walkable access and clear machine sites. A miner anchored at (−8,−5) covers the added iron patch and part of the original patch; leave at least one full four-unit deposit within that footprint for the demonstration. These coordinates are a proposed deterministic new-world bootstrap, not a claim about current game content. Do not silently regenerate legacy terrain: old saves retain terrain generation v1 and existing reserves/occupancy; new worlds use v2. Legacy players can explore for more ore/wood/stone, or start a new world for the guaranteed route. Do not change global source amounts in existing saves.

### Exact worked route (zero starting inventory)

This route builds all six new buildings, demonstrates extraction, and leaves 4 iron plates, 1 iron gear and 4 copper wire as a starter component stockpile for 0.0.4. The stockpile is not a finalized generator recipe. No test rig, debug grants, future materials or electricity are required.

| Step | Actions and accounting |
|---|---|
| A — Setup | Gather 14 stone, 8 wood, 16 iron ore, 2 coal (40 units, below pack cap). Craft/place furnace (8 stone), bench (2 stone + 4 wood), crate (4 wood); reserve 4 stone for crusher. |
| B — First metal | Smelt 16 raw iron ore into 8 ingots in eight batches, spending 1,920 heat from 2 coal; furnace retains 480 heat. Form 6 plates and 4 rods from 8 ingots. Form 1 gear from 2 plates + 1 rod. Craft crusher with remaining 4 plates, 2 rods, gear and 4 stone; retain 1 rod. |
| C — Efficient route | Mine 2 iron ore and 6 stone. Crush 2 ore, smelt 2 crushed ore to 2 ingots using the remaining 480 furnace heat. Form 2 plates, craft/place kiln with 6 stone + 2 plates. |
| D — Renewable feedstock | Gather 6 wood + 1 coal. Run three kiln batches: 6 wood → 6 charcoal, consuming 1,080 heat; kiln retains 120. Move charcoal to furnace as needed. |
| E — Components | Mine 18 more iron ore and 3 copper ore (keep one full iron tile for miner). Crush all 21 ores, smelt to 18 iron ingots + 3 copper ingots. Consume 5,040 furnace heat from 6 charcoal, leaving 360. Use 16 iron ingots for plates and 2 for 4 rods. With the retained rod, total 5 rods. Form 3 iron gears from 6 plates + 3 rods, leaving 10 plates, 2 rods and 3 gears. Form 2 copper plates from 2 ingots; form 2 copper rods from 1 ingot and draw 4 wire in two batches. |
| F — Mechanize | Gather 4 wood + 1 coal. Craft miner with 6 iron plates, 2 iron gears, 2 iron rods, 2 copper plates and 4 wood. Place on reserved iron deposit; load coal, select iron, enable. Four batches yield 4 iron ore and consume 720 heat, leaving 480. Disable before further extraction. Keep the 4 plates, 1 gear and 4 wire from E. |

For step E, transfer inputs in batches no larger than the 16-unit buffers (e.g. 16 then 2 iron, then 3 copper); drain outputs before switching recipes. Use the crate and pack as staging. No operation requires more than the pack's 64 units; A is the largest initial gathering trip, and E gathers only 21 raw units. Move only the selected machine's ingredients, collect outputs before the next stage, and never rely on automatic transfer.

### Audit

| Resource | Manually gathered | Extracted by miner | Guaranteed new-world reserve | Remaining in ground |
|---|---:|---:|---:|---:|
| Iron ore | 36 | 4 | 48 | 8 |
| Copper ore | 3 | 0 | 16 | 13 |
| Coal | 4 | 0 | 16 | 12 |
| Stone | 20 | 0 | 32 | 12 |
| Wood | 18 | 0 | 32 | 14 |

Manual total = 81 units across staged trips. Iron: 16 raw ore → 8 ingots; 20 crushed ore → 20 ingots; 28 ingots total. Copper: 3 crushed ore → 3 ingots. Furnace total 31 batches × 240 = 7,440 heat; 2 coal + 6 charcoal supply 7,800, leaving 360. Kiln: 1 coal supplies 1,200; uses 1,080, leaves 120. Miner: 1 coal supplies 1,200; uses 720, leaves 480. Final six placed buildings, 4 iron plates, 1 iron gear, 4 copper wire, 4 extracted iron ore; no unaccounted intermediate solids. Fuel heat is retained in machines as above. The raw route is inefficient but viable before the crusher. The crusher repays its construction through subsequent ore savings; exact economics are subject to playtesting, not a claim of immediate payback. Active processing time is minutes, not an imposed 30-minute grind; aim for an enjoyable 10–20 minute first session including exploration and UI learning, measure actual completion time before tuning.

## 8. Interface and art

Preserve WASD, wheel zoom, M mine, B build, R rotate, I inventory, and manual save/load. Replace the single test-rig crafting action with a recipe list; C may open crafting or craft selected recipe, with visible help. Proposed interaction: left-click a building in an Inspect mode (E opens nearest/selected machine), right-click removal retains existing semantics but shows rejection/confirmation when unsafe. Avoid conflicts between Mine/Build/Inspect; a click in UI must not place or mine behind it.

Machine panel: title and footprint, selected recipe dropdown, input/output/fuel sections with amount and capacity, batch ingredient/output preview, progress bar with ticks/seconds, heat remaining and fuel values, enable/pause, cancel and manual Work hold control. Show exact blocked reason (Need iron ore, Output full, No fuel, Needs manual work, Out of reach, Deposit depleted, Disabled, Drain before removal). Show disabled action explanations; no color-only states. Crate panel: simple two-way pack transfer and used/128. Miner panel: eligible deposit types, selected filter, remaining accessible units, extraction rate and depleted state. Transfer controls: click one, shift-click maximum, or explicit quantity; never transfer an unconfirmed quantity from stale UI. Show player pack usage at all times in panels. Desktop and browser use identical Core commands and state, not independent calculations. Browser hold must release on blur/pointer cancel/tab hiding; desktop on focus loss. Mobile control scheme remains out of scope.

Original placeholder art: furnace stone body/orange glow only while working; workbench wooden top with anvil; crusher exposed rollers/hand crank; crate wood/metal bands; kiln brick dome; miner dark frame with drill head and visible active indicator. Distinct silhouettes, 32-pixel tile grid, rotation consistent with footprint, selection outline and readable blocked icon. No copied sprites or external game UI. Animate from simulation snapshots, not as the production clock.

## 9. Engineering handoff (design only)

Keep all machine state and operations in Gregtorio.Core. Extend Gregtorio.Content's existing versioned JSON loader; use stable namespaced recipe IDs, separate hand and machine recipes, input/output arrays with positive amounts, durationTicks, machine family, work provider, fuel definitions, footprints, buffers and allowed deposit types. Example shape (illustrative, match existing PascalCase schema conventions when implementing):

    {
      "Id": "base:smelt_crushed_iron",
      "MachineFamily": "stone_furnace",
      "Inputs": [{"Id":"base:crushed_iron_ore","Amount":1}],
      "Outputs": [{"Id":"base:iron_ingot","Amount":1}],
      "DurationTicks": 240,
      "WorkProvider": "FuelHeat"
    }

Content validator rejects duplicate IDs, missing resources/materials/buildings/families, zero/negative amounts, invalid capacities or durations, incompatible providers, output batches larger than buffers, duplicate ingredient IDs and unreachable required recipes. Check bootstrap reachability from mined resources; manual recipe output count is no longer assumed to be one. Keep deterministic generated forms and explicit overrides. No Godot dependencies in Core. Both Game and Web clients submit typed commands and render snapshots. Extend Step after ordered player commands to process enabled machines in stable order at fixed 60 Hz. A manual work provider grants at most one work tick per world tick. A test-controlled electrical provider may be used in headless tests to demonstrate extension points, but no production electric machines with free test power in player content.

Proposed commands: SetMachineRecipe, SetMachineEnabled, TransferInventory, WorkMachine (tick-scoped), CancelBatch, SetMinerFilter, RemoveMachine with explicit vent confirmation. Validate IDs, range, planet, amount and state at commit. Use current placement/occupancy/depletion APIs; avoid duplicating deposit inventory. Use active sets if useful; no per-item nodes or full-world scan per tick.

### Persistence

Propose schema 3 with terrain generator version, content fingerprint/version, machine state, crate inventory, active batches/reservations, heat, selected recipe, enabled flag, and miner reserved tile. Preserve tick, next ID, player, stable resource IDs, all entities and depletions. Snapshot only at committed tick boundaries. Manual work intent is transient and resets on load; progress persists. Fuel machines resume if enabled, only after the next actual simulation tick. No generation during load. Rebuild derived indexes and occupancy, validate reservations, reject invalid/unknown content, preserve backup.

Existing schema-2 restore compares the entire saved building definition array with current catalog; simply adding buildings would reject old saves. Implement explicit migration that validates legacy definitions against their known v2 versions, preserves existing test rigs, adds empty machine state only for applicable entities (none in a genuine v2 save), retains terrain generator v1 and then validates against the expanded catalog. Support existing v1→v2 migration path where present; test chained migration. Do not relax validation indiscriminately or change old deposit amounts. Earlier clients cannot load schema 3; document this. Preserve existing desktop/browser save keys and backup/recovery behavior. No overwrite of a valid session on failed load.

## 10. Acceptance tests and implementation gates

Run the existing dependency-free console suite and add deterministic cases. Use the actual pinned toolchain from README/global.json; update README and roadmap only when evidence exists. No test has been executed by this design task.

| Test | Expected result |
|---|---|
| Content validation | All new IDs unique; every reference resolves; invalid amounts, durations, buffers and fuel rejected; all required recipes reachable without future technology. |
| Hand craft and placement | Exact inputs consumed once, one building item created, placement consumes it, overlap/water/player rejection atomic; rotation and cross-chunk footprints work. |
| Multi-output capacity | Rod/wire/plank batches yield correct quantities; no overfill; blocked output consumes no input/fuel. |
| Raw vs crushed | 2 raw ore → 1 ingot; 1 crushed ore → 1 ingot; crushing conserves one unit of ore intermediate. |
| Fuel accounting | One coal runs exactly five 240-tick smelts; one charcoal runs three plus 180 credits; idle/paused/blocked ticks spend zero. |
| Fuel starvation | Batch stops at exact progress, reload fuel, completes once; no lost or duplicated inputs. |
| Manual work | 120 valid work ticks complete one batch; no progress when released/out of range/blurred; duplicate work commands in one tick cannot accelerate. |
| Output reservation | Full output blocks start; concurrent transfers cannot steal reserved space; completed batch credits once. |
| Cancel and switch | Return inputs, release reservations, retain spent fuel loss; incompatible recipe switch rejects safely; no output created by cancellation. |
| Crate and transfers | 128-unit cap, positive amounts only, full pack rejects, max transfer correct, no remote access or implicit network. |
| Miner placement/extraction | Reject no eligible deposit; stable row-major selection; one unit per 180 ticks, exact depletion, no mining through occupied tile, no fuel on depletion/output block. |
| Miner cancellation/removal | Reserved deposit remains unchanged on cancel; removing drained miner preserves depleted tiles; no phantom ore. |
| Safe removal | Reject nonempty/active/pack-full; require explicit heat vent; return exactly one item after drain. |
| Determinism | Same seed, commands and ticks produce identical canonical snapshots, regardless of render frame rate or UI client. |
| Save round trip | Mid-batch, partially burned fuel, crate contents, blocked output, miner reservation and depletion preserved; load itself produces nothing. |
| Legacy migration | Known v1/v2 fixtures load, old terrain/rigs/inventory/depletion unchanged; invalid content and malformed saves reject without replacing session. |
| New-world bootstrap | Fresh seed guarantees stated reserves and reachable sites; execute §7 from empty pack, no cheats, verify final ledger and heat totals. |
| Client parity | Desktop and browser can craft/place/configure, work, transfer, pause, save/load and display same blocked reasons; focus loss releases manual work. |
| Regression | Existing movement, camera, mining, return-resource, rig placement/removal, save/load and browser smoke checks still pass. |

Suggested verification commands from current README (run only where tools are available):

    dotnet build tests/Gregtorio.Core.Tests -m:1
    dotnet run --no-build --project tests/Gregtorio.Core.Tests
    dotnet build -m:1
    godot --headless --path src/Gregtorio.Game --quit-after 120 -- --smoke
    dotnet publish src/Gregtorio.Web -c Release -o artifacts/web
    python -m http.server 3000 --directory artifacts/web/wwwroot
    python tests/browser_smoke.py http://localhost:3000/

Serve and smoke test in separate processes. Extend the smoke scenarios for the new features; the old smoke success message alone is insufficient. Report actual build/test outputs, manual playtest time, and any unavailable Godot/browser/Windows checks. No unmeasured performance promises.

### Delivery sequence

1. Data model and generic recipe/buffer transaction tests; preserve v0.0.2 behavior.
2. Furnace, workbench, manual crusher and crate, fuel/work providers, UI in both clients.
3. Kiln and miner, new-world terrain version and bootstrap fixture.
4. Save schema/migrations and round-trip tests (develop incrementally, not solely at end).
5. Full fresh-world playtest, balance pass, documentation and regression checks.

Exit gate: all six buildings craftable from starter resources, full worked route reproducible, machine progress and inventory conservation verified, safe save/load and both clients usable. No electricity, logistics or later systems needed. Keep all confirmed design decisions intact. The next milestone introduces watts-based power and electric variants; exact generator, pole, battery and first network recipes remain open for designer approval.

## 11. Decisions for review

Approve or revise the proposed primitive crusher/manual work, fuel-credit values, inefficient raw smelting ratio, building footprints/costs, starter deposit expansion, miner behavior and timing targets before treating them as locked. The test rig remains a compatibility object. The first electrical stockpile is only a target for this slice, not a promise of future recipe costs. No code, data files, deployment, license or authoritative GDD changes are authorized by this specification alone.
