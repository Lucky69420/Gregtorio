using Gregtorio.Core;
using Gregtorio.Content;
using Gregtorio.Persistence;
using System.Text.Json;
using System.Text.Json.Nodes;

var catalog = Catalog.LoadBase();
const string id = "base:test_rig";
var rig = catalog[id];
var anchor = new Tile(0, -1, 1);
var place = new Place(anchor, id);
var resources = Catalog.LoadResources();
var sim = new Simulation(42, catalog, resources);
int passed = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine($"PASS {name}");
    passed++;
}
void Reject<T>(Action action, string name) where T : Exception
{
    try { action(); }
    catch (T) { Check(true, name); return; }
    throw new Exception(name);
}

const string def = """{"Id":"base:x","Width":1,"Height":1}""";
void Parse(string data) => Catalog.Parse("{\"Version\":1,\"Buildings\":[" + data + "]}");
Reject<JsonException>(() => Parse("{"), "malformed JSON");
Reject<InvalidDataException>(() => Parse(def + "," + def), "duplicate ID");
Reject<InvalidDataException>(() => Parse(def.Replace("1", "0")), "zero extent");
Reject<InvalidDataException>(() => Parse(def.Replace("base:x", "bad")), "bad ID");

using var fixture = new StreamReader(typeof(Catalog).Assembly.GetManifestResourceStream("resources.json")!);
var raw = fixture.ReadToEnd();
void BadData(Action<JsonNode> edit, string name)
{
    var definition = JsonNode.Parse(raw)!;
    edit(definition);
    Reject<InvalidDataException>(() => Catalog.ParseResources(definition.ToJsonString()), name);
}
BadData(d => d["Version"] = 2, "unsupported resource version");
BadData(d => d["Water"]!["Unit"] = "items", "reject solid water units");
BadData(d => d["Water"]!["Id"] = "base:stone", "water and solid IDs cannot overlap");
Check(sim.Step(new Mine(new(0, 6, 3)))[0] != null && sim.Used == 0, "water cannot enter the solid pack");
BadData(d => d["Capacity"] = 0, "zero capacity");
BadData(d => d["Items"]![0]!["Id"] = "base:copper_ore", "duplicate item");
BadData(d => d["Materials"]![0]!["Id"] = "base:copper", "duplicate material");
BadData(d => d["Items"]![0]!["Material"] = "base:missing", "unknown material");
BadData(d => d["Sources"]![0]!["Amount"] = -1, "negative deposit");
BadData(d => d["Sources"]!.AsArray().RemoveAt(0), "missing deposit source");
BadData(d => d["Recipes"]![0]!["Inputs"]![0]!["Amount"] = 0, "zero recipe quantity");
BadData(d => d["Recipes"]![0]!["Inputs"]![0]!["Amount"] = long.MaxValue, "oversized recipe");
BadData(d => d["Recipes"]![0]!["Inputs"]![0]!["Id"] = "base:missing", "unknown ingredient");
BadData(d => d["Recipes"]![0]!["Inputs"]![0]!["Id"] = id, "unreachable starter recipe");

Check(new Tile(0, -33, -32).Chunk == new Chunk(0, -2, -1) && new Tile(0, -1, -1).Index == 1023, "floor division");
var tiles = Enumerable.Range(-256, 512).Select(x => new Tile(0, x, 11)).ToArray();
var baseline = tiles.Select(t => Terrain.Sample(42, t)).ToArray();
Check(baseline.SequenceEqual(tiles.Reverse().Select(t => Terrain.Sample(42, t)).Reverse()), "generation order");
Check(!baseline.SequenceEqual(tiles.Select(t => Terrain.Sample(43, t))), "different seed");
var distant = tiles.First(t => Math.Abs(t.X) > 8 && Terrain.Sample(42, t).Deposit != Deposit.None);
Check(sim.Step(new Mine(distant))[0] != null && sim.Used == 0, "out-of-reach deposit");
var starter = (from x in Enumerable.Range(-8, 17)
               from y in Enumerable.Range(-8, 17)
               select new Tile(0, x, y)).ToArray();
var start = starter.Select(t => Terrain.Sample(99, t)).ToArray();
Check(start.Any(s => s.Ground == Ground.Water) &&
      Enum.GetValues<Deposit>().All(d => start.Any(s => s.Deposit == d)), "water and every starter deposit");

var stone = new Mine(new(0, 3, 3));
var iron = new Mine(new(0, -5, -3));
var wood = new Mine(new(0, 0, 6));
var craft = new Craft(id);
Command[] bootstrap = [stone, stone, iron, iron, wood, craft];
Check(sim.Step(new Place(anchor, "missing"), new Craft("missing"), place).All(r => r != null) &&
      sim.At(anchor) == null && sim.Used == 0, "reject unknown content and free placement");
Check(sim.Step(new Mine(new(0, 6, 3)), new Mine(new(1, 3, 3)), new Mine(new(0, int.MinValue, 0)))
      .All(r => r != null) && sim.Used == 0, "water, wrong planet and extreme coordinates");
Check(sim.Step(stone, iron).All(r => r == null) && sim.Count("base:stone") == 1 &&
      sim.Count("base:iron_ore") == 1 && sim.Remaining(stone.Target) == 3, "mine one unit at a time");
Check(sim.CanCraft(id) != null && sim.Step(craft)[0] != null && sim.Used == 2 &&
      sim.Count("base:stone") == 1 && sim.Count("base:iron_ore") == 1, "failed craft preserves inputs");
Check(sim.Step(stone, iron, wood).All(r => r == null) && sim.CanCraft(id) == null &&
      sim.Step(craft)[0] == null && sim.Used == 1 && sim.Count(id) == 1, "craft exactly one rig");
Check(sim.Step(bootstrap).All(r => r == null) && sim.Count(id) == 2 && sim.Used == 2,
      "ordered mining and crafting in one tick");
Check(sim.Remaining(stone.Target) == 0 && sim.SurfaceAt(stone.Target).Deposit == Deposit.None &&
      sim.Step(stone)[0] != null && sim.Used == 2 && Terrain.Sample(sim.Seed, stone.Target).Deposit == Deposit.Stone,
      "depletion blocks further extraction without changing baseline terrain");
Check(sim.Step(new ReturnResource(stone.Target))[0] != null && sim.Used == 2 &&
      sim.Remaining(stone.Target) == 0, "return cannot create missing stone");

long before = sim.Tick;
Check(sim.Step(place, place).SequenceEqual(new string?[] { null, "Occupied" }) &&
      sim.Tick == before + 1 && sim.Count(id) == 1, "ordered commit spends only one rig");
Check(rig.Cells(anchor, false).All(t => sim.At(t)?.Id == 1), "cross-chunk occupancy");
var overlap = new Tile(0, -2, 3);
Check(sim.Step(new Place(overlap, id))[0] != null && sim.At(overlap) == null && sim.Count(id) == 1,
      "overlap rejection preserves rig");
Check(sim.Step(new Place(new(0, 5, 1), id))[0] == "Water" && sim.At(new(0, 5, 1)) == null, "water rejection");
Check(sim.Step(new Place(new(0, 0, 0), id))[0] != null && sim.Count(id) == 1, "spawn collision");
for (int i = 0; i < 60; i++) sim.Step(new Move(0, 1));
Check(sim.Player.Y == 248, "movement stops at rig");

var other = anchor with { Planet = 1 };
var seed = Enumerable.Range(0, 1000).First(n => rig.Cells(other, true).All(t => Terrain.Sample(n, t).Ground != Ground.Water));
var planets = new Simulation(seed, catalog, resources);
Check(planets.Step([.. bootstrap, .. bootstrap, place, new Place(other, id, true)]).All(r => r == null) &&
      planets.At(new(1, 1, 1))?.Id == 2, "rotation and planet isolation");
Check(planets.Step(new Remove(new(0, 0, 3)))[0] == null && planets.At(other) != null &&
      rig.Cells(anchor, false).All(t => planets.At(t) == null) && planets.Count(id) == 1,
      "remove from far corner and refund once");
Check(planets.Step(new Remove(anchor))[0] != null && planets.Count(id) == 1, "empty removal cannot duplicate rig");
Check(planets.Step(new Place(wood.Target, id), wood).SequenceEqual(new string?[] { null, "Occupied" }) &&
      planets.Remaining(wood.Target) == 2, "building blocks mining without destroying reserves");

var full = new Simulation(42, catalog, resources);
Check(full.Step([.. bootstrap, place]).All(r => r == null), "bootstrap rig without developer commands");
var gather = starter.SelectMany(t => Enumerable.Repeat(new Mine(t), (int)full.Remaining(t))).ToArray();
int capacity = checked((int)resources.Capacity);
Check(full.Step(gather[..capacity]).All(r => r == null) && full.Used == capacity, "fill inventory to exact bound");
var extra = gather[capacity];
var available = full.Remaining(extra.Target);
Check(available > 0 && full.Step(extra, new Remove(anchor)).All(r => r != null) &&
      full.Remaining(extra.Target) == available && full.Used == capacity && full.At(anchor) != null,
      "full inventory prevents both depletion and building loss");
var exhausted = gather[0].Target;
var original = Terrain.Sample(full.Seed, exhausted);
var resource = resources.Sources[original.Deposit];
var held = full.Count(resource.Id);
var giveBack = new ReturnResource(exhausted);
Check(full.Remaining(exhausted) == 0 && full.Step(giveBack)[0] == null &&
      full.Used == capacity - 1 && full.Count(resource.Id) == held - 1 &&
      full.Remaining(exhausted) == 1 && full.SurfaceAt(exhausted) == original,
      "restore an exhausted deposit from a full inventory");
Check(full.Step(new ReturnResource(distant), new ReturnResource(anchor), new ReturnResource(new(0, 0, 0)))
      .All(r => r != null) && full.Used == capacity - 1, "reject remote, occupied or empty return target");
Check(full.Step(Enumerable.Repeat<Command>(giveBack, (int)resource.Amount - 1).ToArray()).All(r => r == null) &&
      full.Remaining(exhausted) == resource.Amount && full.Count(resource.Id) == held - resource.Amount &&
      full.Step(giveBack)[0] != null && full.Used == capacity - resource.Amount,
      "return restores the baseline without overfilling");
Check(full.Step(Enumerable.Repeat<Command>(gather[0], (int)resource.Amount).ToArray()).All(r => r == null) &&
      full.Remaining(exhausted) == 0 && full.Count(resource.Id) == held && full.Used == capacity,
      "mine and return conserve resources");

var snapshot = sim.Capture();
void BadSnapshot(Snapshot invalid, string name) =>
    Reject<InvalidDataException>(() => Simulation.Restore(invalid, catalog, resources), name);
BadSnapshot(snapshot with { Version = 4 }, "unsupported version");
BadSnapshot(snapshot with { Definitions = [] }, "content mismatch");
BadSnapshot(snapshot with { Entities = [new(1, place), new(2, place)], NextId = 3 }, "corrupt overlap");
BadSnapshot(snapshot with { Inventory = [new("base:unknown", 1)] }, "missing saved item");
BadSnapshot(snapshot with { Inventory = [new(id, -1)] }, "negative saved amount");
BadSnapshot(snapshot with { Inventory = [new(id, 1), new(id, 1)] }, "duplicate saved item");
BadSnapshot(snapshot with { Inventory = [new(id, capacity), new("base:stone", 1)] }, "excess saved inventory");
BadSnapshot(snapshot with { Inventory = [new(id, 1), new("base:stone", long.MaxValue)] }, "inventory overflow");
BadSnapshot(snapshot with { Depletions = [new(stone.Target, "base:wood", 1)] }, "mismatched deposit material");
BadSnapshot(snapshot with { Depletions = [new(stone.Target, "base:stone", -1)] }, "negative reserves");
BadSnapshot(snapshot with { Depletions = [new(stone.Target, "base:stone", 5)] }, "overfilled deposit");
BadSnapshot(snapshot with { Depletions = [snapshot.Depletions[0], snapshot.Depletions[0]] }, "duplicate deposit");

const string legacy = """
    {
      "Version":1,"Seed":42,"Tick":50,"NextId":2,"Player":{"X":128,"Y":128},
      "Definitions":[{"Id":"base:test_rig","Width":2,"Height":3}],
      "Entities":[{"Id":1,"Placement":{"Anchor":{"Planet":0,"X":-1,"Y":1},
                  "Definition":"base:test_rig","Rotated":false}}]
    }
    """;
var dir = Directory.CreateTempSubdirectory();
try
{
    string path = Path.Combine(dir.FullName, "test.json");
    var file = new WorldFile(path, catalog, resources);
    var upgraded = file.Decode(legacy);
    Check(upgraded.Step(new Remove(anchor), place).All(r => r == null) &&
          file.Decode(file.Encode(upgraded)).At(anchor)?.Id == 2 && upgraded.Used == 0,
          "browser v1 migration allows reclaiming and rebuilding an existing rig");
    Reject<InvalidDataException>(() => file.Decode(legacy.Replace("\"Version\":1", "\"Version\":1,\"Version\":1")),
                                 "reject ambiguous v1 save");
    var v2 = JsonNode.Parse(legacy)!;
    v2["Version"] = 2;
    v2["Inventory"] = JsonNode.Parse("""[{"Id":"base:wood","Amount":2}]""");
    v2["Depletions"] = JsonNode.Parse("""[{"Tile":{"Planet":0,"X":0,"Y":6},"Id":"base:wood","Remaining":2}]""");
    var old = file.Decode(v2.ToJsonString());
    Check(old.TerrainVersion == 1 && old.Remaining(new(0,-8,-5)) == 0 && old.Count("base:wood") == 2 &&
          old.Remaining(new(0,0,6)) == 2 && old.At(anchor) != null, "schema 2 preserves terrain, depletion, rig and inventory");
    v2["Definitions"]![0]!["Width"] = 3;
    Reject<InvalidDataException>(() => file.Decode(v2.ToJsonString()), "reject unknown legacy footprint");
    var mixed = JsonNode.Parse(legacy)!;
    mixed["Inventory"] = new JsonArray();
    Reject<InvalidDataException>(() => file.Decode(mixed.ToJsonString()), "reject mixed v1 and v2 state");
    File.WriteAllText(path, legacy);
    var migrated = file.Load();
    Check(migrated.Capture().Version == 3 && migrated.At(anchor)?.Id == 1 && migrated.Tick == 50 &&
          migrated.Used == 0 && migrated.Remaining(stone.Target) == 4, "v1 migration retains rigs and initializes resources");
    file.Save(migrated);
    Check(File.ReadAllText(path + ".bak") == legacy && file.Load().At(anchor)?.Id == 1, "retain original v1 backup");
    file.Save(sim);
    var copy = file.Load();
    Check(copy.Tick == sim.Tick && copy.Player == sim.Player && copy.Seed == sim.Seed &&
          copy.At(anchor) == sim.At(anchor), "durable round trip");
    Check(copy.Count(id) == 1 && copy.Used == 1 && copy.Remaining(stone.Target) == 0 &&
          copy.Remaining(wood.Target) == 2 && copy.Step(stone)[0] != null, "inventory and depletion survive reload");
    Check(file.Encode(file.Decode(file.Encode(full))) == file.Encode(full), "stable browser save round trip");
    copy.Step(new Remove(anchor), place);
    file.Save(copy);
    Check(file.Load().At(anchor)?.Id == 2 && new WorldFile(path + ".bak", catalog, resources).Load().At(anchor)?.Id == 1,
          "ID continuity and backup");
    File.WriteAllText(path, "{");
    Reject<JsonException>(() => file.Save(sim), "refuse corrupt overwrite");
    Check(File.ReadAllText(path) == "{", "original preserved");
}
finally { dir.Delete(true); }
BadData(d => d["Processes"]![0]!["DurationTicks"] = 0, "zero duration");
BadData(d => d["Processes"]![0]!["Outputs"]![0]!["Amount"] = 17, "batch exceeds buffer");
BadData(d => d["Processes"]![0]!["Provider"] = "Manual", "wrong work provider");
BadData(d => d["Fuels"]![0]!["Amount"] = -1, "invalid fuel");
BadData(d => d["Machines"]![0]!["Input"] = -1, "negative capacity");
BadData(d => d["Processes"]![1]!["Id"] = "base:smelt_raw_iron", "duplicate process");
IndustryTests.Run(Check);
Console.WriteLine($"{passed} checks passed");
