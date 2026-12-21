# Gregtorio

A 2D top-down industrial automation game inspired by GTNH and Factorio, built with Godot 4 .NET and C#.

## Design documentation

- [Game design](GDD.md)
- [Technical architecture](ARCHITECTURE.md)
- [Development roadmap](ROADMAP.md)
- [Coding agent instructions](AGENTS.md)

## v0.0.1 Foundation

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (8.0.419, later patches in the 8.0.4xx band allowed) and [Godot 4.4.1 .NET](https://godotengine.org/download/archive/4.4.1-stable/). Use the .NET editor executable as `godot` below. First restore needs NuGet.org or the editor's bundled `GodotSharp/Tools/nupkgs` directory registered as a local NuGet source.

From the repository root, run the dependency-free console checks independently of Godot. A failed assertion exits nonzero.

```sh
dotnet build tests/Gregtorio.Core.Tests -m:1
dotnet run --no-build --project tests/Gregtorio.Core.Tests
```

Build all six projects and run the scripted scene check. Look for `Foundation smoke PASS`. The last command starts the game.

```sh
dotnet build -m:1
godot --headless --path src/Gregtorio.Game --quit-after 120 -- --smoke
godot --path src/Gregtorio.Game
```

### Playtest

Move with WASD, zoom with the wheel, and aim the top-left corner of the rig with the mouse. R swaps width and height. Left click places a free test rig. Right click removes the whole rig from any occupied cell. Crosses mark blocked tiles. Try building across x = 0 away from the player, then walking into the rig.

F5 saves the last committed tick to `user://foundation.json`. F9 replaces the current session with that save. A successful replacement retains the previous file as `foundation.json.bak`. For manual recovery, close the game, move the damaged file aside and copy the backup to the original name. Schema 1 requires matching building definitions and terrain rules. Reject incompatible saves until an explicit migration is available. There is no autosave.

### Technical scope

- Core steps once per 60 Hz physics callback, processing commands in submission order. Player coordinates use 256 units per tile. The prototype uses point collision, 32 px tiles, 32 × 32 chunks and two footprint orientations. Water and rigs block walking. Build reach is unrestricted in view.
- Terra (planet 0) uses seed 69420. Terrain is stateless and the starter clearing has water, iron, copper, coal and wood markers. Deposits are separate from occupancy and cannot be mined yet. Only Terra is playable. Core separates occupancy by planet.
- Content embeds `content/base/buildings.json` at build time. Version 1 accepts unique lowercase namespace:name IDs and integer Width/Height from 1 to 32 tiles. Rebuild after edits. Persistence rebuilds occupancy from ordered entity records. Game draws original procedural placeholder art and caches terrain textures per chunk.
- Linux headless checks cover Core, content, saves and scripted scene behavior. Linux desktop playtesting covered movement, camera follow, zoom, rotation, cross-chunk placement, overlap rejection, removal and save/load. Windows and performance remain unverified. Inventory, production, power and logistics are later milestones.

License not yet selected.

## v0.0.1.1 Browser support

The WebAssembly client runs the same C# simulation locally. Use a current desktop browser with WebAssembly and JavaScript enabled. Use WASD, wheel, R, left and right clicks as on desktop. Use the Save and Load buttons instead of browser function keys. Saves are manual and local to this browser profile and site. Clearing site data removes them. Background tabs pause. There is no account sync or mobile control scheme.

Build and serve the release from the repository root with .NET 8 and Python 3.

```sh
dotnet publish src/Gregtorio.Web -c Release -o artifacts/web
python -m http.server 3000 --directory artifacts/web/wwwroot
```

Open http://localhost:3000/ in a browser. For the optional UI regression test install Python Playwright and its Chromium browser, then run `python tests/browser_smoke.py http://localhost:3000/`. Set CHROMIUM to use an installed Chromium executable.

For GitHub Pages, publish only the contents of wwwroot at the root of the gh-pages branch with an empty .nojekyll file to preserve _framework. Precompressed .gz and .br copies are optional. Select that branch and /(root) in Settings → Pages → Deploy from a branch. The account plan must support Pages for the repository visibility. Site visitors can access the compiled client. Deployments are manual.
