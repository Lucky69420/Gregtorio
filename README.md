# Gregtorio

A 2D top-down industrial automation game inspired by GTNH and Factorio, built with Godot 4 .NET and C#.

## Design documentation

- [Game design](GDD.md)
- [Technical architecture](ARCHITECTURE.md)
- [Development roadmap](ROADMAP.md)
- [Coding agent instructions](AGENTS.md)

## v0.0.3 Primitive Industry

See [Primitive Industry](PRIMITIVE_INDUSTRY.md) §7 for the exact bootstrap and ledger. Start a fresh world for the expanded deposits. The [public site](https://lucky69420.github.io/Gregtorio/) runs the last published build.

1. Mine (M) 8 stone southeast of spawn, two iron ore northwest and a coal southwest. Open the pack (I), select Stone furnace, craft (C), build (B) on clear land and rotate with R.
2. Press E and click a machine. Choose a recipe, transfer items with one click or Shift-click the displayed maximum. Select raw iron smelting, load ore into input and coal into fuel, then enable. Collect the ingot after 240 ticks. Fuel machines keep working after you close the panel with Esc.
3. Craft a workbench with 4 wood and 2 stone. Select a forming recipe and hold Work in range. Build a manual crusher to double ingot recovery, a crate for staging, a kiln for charcoal and a miner over an ore patch. Select the miner's filter before enabling. The legacy test rig remains inert.
4. Cancel returns ingredients to input and pauses the machine. Drain all buffers before right-clicking to remove. Confirm venting to discard residual heat. Save manually using Save/Load in the browser or F5/F9 on desktop.

Move with WASD and zoom with the wheel. The default pack holds 64 solid items. Each deposit tile starts with four units. Mining reaches eight tiles along each axis. In Mine mode, Shift-click a matching partially mined or exhausted tile to return one item. A depleted tile retains a visible mark. Water is a liquid source and cannot enter the solid pack.

## Desktop setup

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (8.0.419, later patches in the 8.0.4xx band allowed) and [Godot 4.4.1 .NET](https://godotengine.org/download/archive/4.4.1-stable/). Use the .NET editor executable as `godot` below. The full solution needs NuGet.org for WebAssembly. Godot packages also ship in the editor's bundled `GodotSharp/Tools/nupkgs` directory registered as a local NuGet source.

From the repository root, run the dependency-free console checks independently of Godot. A failed assertion exits nonzero.

```sh
dotnet build tests/Gregtorio.Core.Tests -m:1
dotnet run --no-build --project tests/Gregtorio.Core.Tests
```

Build all six projects and run the scripted scene check. Look for `Industry smoke PASS`. The last command starts the game.

```sh
dotnet build -m:1
godot --headless --path src/Gregtorio.Game --quit-after 120 -- --smoke
godot --path src/Gregtorio.Game
```

### Save compatibility

Load replaces the current session. Schema 3 stores the generator version, content fingerprint, machine buffers, selected processes, heat, active batches and deposit reservations. Manual intent resets on load. Schema 1 and 2 saves retain generator 1, original reserves, depletion and placed rigs. New worlds use generator 2. Saving upgrades older formats. Older clients cannot read the upgraded file. There is no autosave.

Desktop saves use `user://foundation.json`. To recover, close the game, move a damaged save aside and copy `foundation.json.bak` to the original name. Browser saves keep the original storage key for compatibility and retain one previous valid save with a .bak suffix.

### Technical scope

- Core steps once per 60 Hz physics callback, processing commands in submission order. Player coordinates use 256 units per tile. The prototype uses point collision, 32 px tiles, 32 × 32 chunks and two footprint orientations. Water and rigs block walking. Build reach is unrestricted in view.
- Terra (planet 0) uses seed 69420. Terrain is stateless and the starter clearing has water, iron, copper, stone, coal and wood. Deposits are separate from occupancy. Only Terra is playable. Core separates occupancy by planet.
- Resource definitions in `content/base/resources.json` map materials to solid items, deposit types to per-tile quantities, and hand recipes to one building per craft. Forms are explicit allowlists. Processes define input and output quantities per batch, machine families and durations in ticks. Fuel values are productive ticks per unit. Machine capacities count individual items. Water uses mL. Rebuild after edits.
- Content embeds `content/base/buildings.json` at build time. Version 1 accepts unique lowercase namespace:name IDs and integer Width/Height from 1 to 32 tiles. Rebuild after edits. Persistence rebuilds occupancy from ordered entity records. Game draws original procedural placeholder art and caches terrain textures per chunk.
- Linux headless checks cover Core, content, saves and scripted scene behavior. Foundation desktop playtesting covered movement, camera follow, zoom, rotation, cross-chunk placement, overlap rejection, removal and save/load. Windows and performance remain unverified. Electricity and logistics are later milestones.

License not yet selected.

## Browser support

The WebAssembly client runs the same C# simulation locally. Use a current desktop browser with WebAssembly and JavaScript enabled. Use WASD, wheel, R, left and right clicks as on desktop. Use the Save and Load buttons instead of browser function keys. Saves are manual and local to this browser profile and site. Clearing site data removes them. Background tabs pause. There is no account sync or mobile control scheme.

Build and serve the release from the repository root with .NET 8 and Python 3.

```sh
dotnet publish src/Gregtorio.Web -c Release -o artifacts/web
python -m http.server 3000 --directory artifacts/web/wwwroot
```

Open http://localhost:3000/ in a browser. For the optional UI regression test install Python Playwright and its Chromium browser, then run `python tests/browser_smoke.py http://localhost:3000/`. Set CHROMIUM to use an installed Chromium executable.

For GitHub Pages, publish only the contents of wwwroot at the root of the gh-pages branch with an empty .nojekyll file to preserve _framework. Precompressed .gz and .br copies are optional. Select that branch and /(root) in Settings → Pages → Deploy from a branch. The account plan must support Pages for the repository visibility. Site visitors can access the compiled client. Deployments are manual.
