# Gregtorio — Game Design Document

**Specification revision:** 0.4 consolidated  
**Status:** Approved direction; implementation not started in this specification  
**Working title:** Gregtorio  
**Audience:** Designer, developers, content authors and playtesters

## 1. Authority and status

This document consolidates the design discussion through revisions 0.1–0.4. The latest explicit user decisions override older proposals. **CONFIRMED** denotes a user-approved direction; **PROPOSED** is a recommended default that may change; **OPEN** needs a design decision before implementation. This document is authoritative for design intent, not evidence that a feature exists. See [ARCHITECTURE.md](ARCHITECTURE.md) for engineering contracts and [ROADMAP.md](ROADMAP.md) for implementation gates.

### Confirmed decisions

| ID | Decision |
|---|---|
| D01 | Godot 4 .NET with C#; 2D top-down game. |
| D02 | Original industrial pixel art. |
| D03 | Manufacturing complexity comparable in depth to GTNH: metallurgy, chemistry, components and long progression. |
| D04 | Electricity is expressed in watts, with generation and consumption; no voltage tiers or voltage-based progression. |
| D05 | Electrical distribution uses separate power poles and overhead wiring, independent of logistics. |
| D06 | Shared-inventory, ME-inspired logistics with storage, importers, exporters, interfaces and physical cable connectivity. |
| D07 | A primitive version of the network unlocks early in the game. |
| D08 | Network supports fluids from its first usable version; items, liquids and gases use the same logistics cables. |
| D09 | Logistics cables occupy dedicated physical tiles rather than an invisible layer underneath machines. |
| D10 | No conveyor belts. No inserters for the current design. |
| D11 | Storage behaves like an inventory; players expand or upgrade it with crafted/produced items. |
| D12 | Combat is optional. |
| D13 | Multiple explorable planets. |

Superseded: the original conveyor/inserter roadmap, physical fluid pipe transport graph, voltage tiers, transformers, amperage limits and voltage-based overclocking. Do not silently restore these mechanics. Technology can still unlock better machines, power generators and infrastructure.

## 2. Vision and design pillars

Gregtorio is a standalone industrial engineering sandbox. The player develops an interconnected factory from simple resource extraction to complex chemical production and interplanetary industry.

- **Depth in manufacturing:** difficult problems concern recipes, resource composition, by-products, industrial machines, production rates, power and research.
- **Low-friction logistics:** build a physical network, configure production and expand storage; do not make transporting each item its own recurring chore.
- **Physical, readable factories:** the world remains spatial. Machines, cables and power poles need space and must be placed deliberately.
- **Automation as leverage:** early automation enables later complexity. Manual crafting should not dominate the game once basic infrastructure exists.
- **Meaningful expansion:** planets introduce different resources and operating environments.
- **Optional danger:** a peaceful industrial experience is a first-class mode; enemies must not gate essential progression in that mode.
- **Original identity:** use original visuals, content, terminology, recipes, maps and interface designs; existing games are references for general mechanics and depth, not assets or exact designs to replicate.

## 3. Player experience and loop

Explore → extract → process → manufacture → automate → research → expand → explore again.

The player moves through a top-down tile world, surveys deposits, gathers starter resources, crafts structures, places machines and configures recipes. Power poles energize infrastructure; cables attach machine adapters and storage to a logistics controller. The terminal becomes the main view of the factory inventory. When output slows, the player should be able to diagnose the actual limiting factor.

### Early-game path (proposed pacing, not a requirement)

| Stage | Player action | Target |
|---|---|---|
| Primitive | Gather stone, wood, coal and ores; craft basic tools and basic furnace | First 15 min |
| Bootstrap | Smelt metals, manufacture wire and simple electrical components, build generator and pole | 15–30 min |
| Primitive logistics | Build controller, cable, terminal, item cell, fluid cell and adapters using resources accessible without a network | 30–60 min |
| Industrial automation | Automate mining, crushing, smelting, pumping water and component manufacturing | 1–3 hours |

Recipes and research must be audited for bootstrap deadlocks: the first controller, storage and adapters cannot depend on themselves, inaccessible fluid processing or advanced electronics. A manually fueled generator or equivalent must let an empty network recover from power failure.

Long-term play is about increasing production complexity and capacity, not repetitive transport. The early-game times are playtest goals only.

## 4. World and building

**Confirmed:** top-down 2D, dedicated logistics cable tiles, multiple planets.

**Proposed:** seeded procedural terrain, 32-pixel base tiles, integer grid positions, 32×32 tile chunks; physical occupancy independent of terrain and resource deposits. Machines occupy rectangular footprints or validated multiblock footprints. The player can walk over cables but not place another physical structure on them. Poles occupy ground tiles; overhead power wires may cross infrastructure. Cable connections are orthogonal; diagonal contact is not connectivity.

| Structure | Suggested footprint |
|---|---|
| Cable, adapter, terminal, storage drive, small pole | 1×1 |
| Controller, basic machine | 2×2 |
| Advanced machine | 3×3 |
| Multiblock | Defined by structure |

Placement preview must show footprint, invalid tiles, adapter ports, cable connections and power coverage. Removal returns eligible crafted structures and must never silently discard contents. Rotation is useful for ports; actual controls and reach remain open.

### Planets (provisional concepts)

| Planet | Environment | Industrial purpose |
|---|---|---|
| Terra | Temperate starting world | Biomass, water, metals, coal and oil |
| Selene | Barren moon | Vacuum processing, mineral specialization |
| Pyros | Volcanic | Sulfur, geothermal energy, refractory materials |
| Cryon | Frozen | Volatiles, cryogenic processing |
| Aether | Gas giant platforms | Atmospheric harvesting and fusion feedstocks |

Names, unlock order and exact resources are not locked. Gravity, atmosphere, temperature, solar conditions and hazards should matter to relevant machines. Each planet maintains its own power and logistics topology. Factories continue while not visually loaded. Interplanetary transfer requires explicit transport infrastructure and travel time, not one universal network.

## 5. Manufacturing and resources

### Material registry

Define materials by stable identifiers, display name, color, relevant properties and supported item forms. Generate compatible forms and standard recipes from material templates (e.g. copper ingot, dust, plate, rod, wire, foil), with explicit overrides. Do not generate nonsensical or unreachable forms. Distinguish material definitions from resource/item definitions and their quantities.

Suggested starter materials: iron, copper, tin, bronze, steel, lead, zinc, nickel, carbon, silicon, rubber, wood, stone, clay, sulfur. Add industrial gases and water at bootstrap.

### Extraction and processing

Geological deposits should contain mineral compositions rather than only pure metals. Extraction yields ores; progressively better processing recovers more useful material and by-products. The primitive path must remain viable for bootstrap.

Example original progression: copper-bearing ore → crushed concentrate → washed concentrate → refined metal + recovered by-products. Higher recovery should justify complexity rather than make the elementary path pointless.

### Recipes and machines

Recipes define multiple solid/fluid/gas inputs and outputs, duration, power demand, compatible machine family and unlock requirement. Future extensions include catalysts, probabilities, heat, pressure, atmosphere and specialized machine components. Quantities must remain unambiguous. Machines retain local input and output buffers; processing waits if inputs are absent, power is unavailable or outputs cannot be retained.

Machine families proposed: extractor, water pump, furnace, crusher, alloy furnace, boiler, generator, press, wire drawing machine, lathe, assembler, chemical reactor, electrolyzer, separator, centrifuge and distillation tower.

Advanced multiblocks may require casings, heating coils, structural modules, energy connections and I/O ports. Validate a completed structure as one working facility. Changing its structure must safely halt it and preserve input/output contents.

### Chemistry

Liquids and gases enter the same logistics network from the first network version. Advanced processes should depend on producing and consuming reagents, controlling by-products and supplying electricity. Examples include water electrolysis, copper refining, petrochemical separation and polymer synthesis. Game recipes are abstractions; real-world process fidelity and temperature/pressure simulation are open design questions.

## 6. Electrical infrastructure

**Confirmed:** one universal power system using watts; independent power poles.

Generators supply power, consumers request it and batteries store energy. An electrical island has its own generation, demand and stored energy; distant islands do not share energy automatically. No voltage tiers, transformers or current/cable capacity rules.

**Proposed:** automatically connect poles within compatible reach; machines are connected when their footprint overlaps an energized supply area. A machine attached to multiple overlapping areas is assigned exactly one electrical island (deterministically). Its presence does not bridge islands. Power wires occupy no additional tiles. Battery charge/discharge rates are limited by their definitions. Machines slow proportionally in brownouts; logistics requires a minimum operating power, with proposed priority over manufacturing. Generators may use manual fuel as a black-start path. No explosion or damage from electrical incompatibility.

| Pole | Coverage | Wire reach | Size |
|---|---:|---:|---|
| Wooden | 5×5 | 7 tiles | 1×1 |
| Steel | 9×9 | 12 | 1×1 |
| Transmission tower | 3×3 | 30 | 2×2 |
| Substation | 18×18 | 18 | 2×2 |

All values provisional. These are geometric upgrades, not voltage tiers. Generator types can progress from combustion to steam, solar, geothermal and speculative advanced power.

## 7. Logistics infrastructure

**Confirmed:** physical cables, shared inventory, early primitive network, fluids from the start, no belts or inserters.

Use an original network identity and interface, rather than copying the exact look or assets of any existing mod. “Logistics network” is the neutral working name.

| Device | Role | Target |
|---|---|---|
| Cable | Physical connection for every resource kind | First network |
| Controller | Enables a connected network when powered | First network (proposed requirement) |
| Storage drive and cells | Retain resources and supply capacity | First network |
| Terminal | Search, inspect, deposit and withdraw | First network |
| Importer | Moves machine outputs to storage | First automation |
| Exporter | Supplies configured machine inputs | First automation |
| Interface | Bidirectional integration; configured recipe/stock mode | First automation |
| Storage bus | Exposes external inventories (optional distinct device) | Later |
| Autocrafter / pattern provider | Schedules requested manufacturing | Later |
| Monitor / level sensor | Stock and flow data; conditional control | Later |

**Proposed network rules:** orthogonal cable connectivity and explicit ports; no distance penalty or arbitrary channel limits. Devices consume power; no resource transfer through disconnected networks. Cable throughput is not globally limited initially; adapter speeds and machine buffers control transfer rates. Apply backpressure when storage or machine capacity is full. A split is never a reset: disconnected drives retain contents. One or more powered controllers in a connected graph enable the network, subject to power rules; no competing-controller penalty initially. These controller and speed policies are defaults to test.

### Inventory and upgrades

The terminal is a searchable inventory displaying each stored resource once, amount, available quantity and capacity. A storage cell holds actual resources; aggregate capacity and counts come from connected cells. Storage uses total units, not an arbitrary number of distinct item types or byte complexity. Specialized cells store solids, liquids or gases separately; same cables serve all.

| Proposed generation | Items per cell | Liquid L | Gas standard L |
|---|---:|---:|---:|
| Primitive | 256 | 1,000 | 1,000 |
| Basic | 1,024 | 4,000 | 4,000 |
| Improved | 4,096 | 16,000 | 16,000 |
| Industrial | 16,384 | 64,000 | 64,000 |
| Advanced | 65,536 | 256,000 | 256,000 |
| High-density | 262,144 | 1,024,000 | 1,024,000 |
| Quantum | 1,048,576 | 4,096,000 | 4,096,000 |

Eight cells per drive is a proposed initial design. Add drives or produce higher-capacity cells. Cell recipes should evolve with electronics and material capabilities. A full drive/cell can be safely moved with contents or emptied before removal; MVP chooses the latter to simplify preservation. Withdraw fluid via suitable container or compatible device, not a fictitious solid inventory count. UI shows units, reserved quantities and offline storage separately.

### Automatic production

Start with fixed recipes and continuous production or target-stock modes. An exporter maintains configured amounts; an importer returns outputs; an interface can perform both. A target-stock machine should stop scheduling new batches when the target is met, accounting for reservations and in-flight production. A completed batch can slightly exceed a target; no exact rounding is promised.

Later, on-demand requests use recipe planning, resource reservations and scheduling. Missing prerequisites are reported rather than silently consuming unrelated stock. Players must own and power appropriate machines. Recipe alternatives, probabilistic by-products, cycles and priorities require explicit policies. Autocrafting does not generate free resources or replace machine processing.

## 8. Progression and research

Progress via industrial capability, not electrical labels. Suggested eras: primitive, electromechanical/steam, industrial metallurgy, chemical industry, advanced electronics, orbital/lunar industry, interplanetary industry, fusion/exotic matter and megastructures. These are descriptive milestones, not power classes.

A quest book teaches processes; research unlocks content. Proposed research uses manufactured prototypes, experiments and manufactured components rather than exclusively abstract science packs. Exact research economy, victory condition and pacing are open.

### Optional enemies

Peaceful mode has a complete industrial and planetary path. Hostile mode and defenses are later scope; no enemy mechanics are required for first alpha. Environmental conditions may remain relevant in peaceful mode, with no enemy-dependent materials.

## 9. Interface and art direction

Original industrial pixel art: distinguish materials, machine functions, active/idle states, ports, cables and poles. Design for clarity at different zoom levels. Use visible grid/placement feedback, restrained industrial colors and clear status icons; do not rely on color alone. Initial 32-pixel grid and asset scale are provisional.

Key screens:
- World view: hotbar, selection/placement, mining/building, camera zoom.
- Personal inventory and manual crafting.
- Machine panel: recipe, buffers, progress, power and blocked reason.
- Terminal: search, item/liquid/gas filters, quantities and capacity, transfer and craft requests.
- Power view: supply coverage, islands, production/demand, energy stored and satisfaction.
- Logistics view: connected islands, offline devices, storage fill, adapter filters and transfer status.
- Research/quest and later planetary map.

Suggested controls: WASD, mouse select/build, scroll zoom, rotate and remove keys. Input bindings and accessibility options remain open. No UI mockup is an implementation claim.

## 10. Scope and open decisions

First alpha: single-player, one starting planet, playable bootstrap to powered network and automated metal/component production; item/liquid/gas logistics, save/load, stock maintenance and research introduction. Multi-planet support is an architecture requirement, not an alpha content requirement. Windows first is a proposed development target.

Open: final game title, game length, research details, final planet names, resource sizes, recipe balance, combat rules, power priority tuning, battery values, network throughput and controls, performance scale, multiplayer, distribution and monetization. Do not commit dates or final numerical balance without playtesting.
