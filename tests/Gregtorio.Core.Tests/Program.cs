using Gregtorio.Core;
using Gregtorio.Content;
using Gregtorio.Persistence;
using System.Text.Json;

var catalog = Catalog.LoadBase();
const string id = "base:test_rig";
var rig = catalog[id];
var anchor = new Tile(0, -1, 1);
var place = new Place(anchor, id);
var sim = new Simulation(42, catalog);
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
Check(new Tile(0, -33, -32).Chunk == new Chunk(0, -2, -1) && new Tile(0, -1, -1).Index == 1023, "floor division");
var tiles = Enumerable.Range(-256, 512).Select(x => new Tile(0, x, 11)).ToArray();
var baseline = tiles.Select(t => Terrain.Sample(42, t)).ToArray();
Check(baseline.SequenceEqual(tiles.Reverse().Select(t => Terrain.Sample(42, t)).Reverse()), "generation order");
Check(!baseline.SequenceEqual(tiles.Select(t => Terrain.Sample(43, t))), "different seed");
var start = (from x in Enumerable.Range(-8, 17)
             from y in Enumerable.Range(-8, 17)
             select Terrain.Sample(99, new(0, x, y))).ToArray();
Check(start.Any(s => s.Ground == Ground.Water) && start.Select(s => s.Deposit).Distinct().Count() == 5, "starter deposits");
Check(sim.Step(new Place(anchor, "missing"))[0] != null, "unknown reference");
Check(sim.Step(place, place).SequenceEqual(new string?[] { null, "Occupied" }) && sim.Tick == 2, "ordered commit");
Check(rig.Cells(anchor, false).All(t => sim.At(t)?.Id == 1), "cross-chunk occupancy");
var overlap = new Tile(0, -2, 3);
Check(sim.Step(new Place(overlap, id))[0] != null && sim.At(overlap) == null, "atomic rejection");
Check(sim.Step(new Place(new(0, 5, 1), id))[0] == "Water" && sim.At(new(0, 5, 1)) == null, "water rejection");
Check(sim.Step(new Place(new(0, 0, 0), id))[0] != null, "spawn collision");
for (int i = 0; i < 60; i++) sim.Step(new Move(0, 1));
Check(sim.Player.Y == 248, "movement stops at rig");
var other = anchor with { Planet = 1 };
var seed = Enumerable.Range(0, 1000).First(n => rig.Cells(other, true).All(t => Terrain.Sample(n, t).Ground != Ground.Water));
var planets = new Simulation(seed, catalog);
Check(planets.Step(place, new Place(other, id, true)).All(r => r == null) &&
      planets.At(new(1, 1, 1))?.Id == 2, "rotation and planet isolation");
Check(planets.Step(new Remove(new(0, 0, 3)))[0] == null && planets.At(other) != null &&
      rig.Cells(anchor, false).All(t => planets.At(t) == null), "remove from far corner");
Check(planets.Step(new Remove(anchor))[0] != null, "empty removal");
var snapshot = sim.Capture();
Reject<InvalidDataException>(() => Simulation.Restore(snapshot with { Version = 2 }, catalog), "unsupported version");
Reject<InvalidDataException>(() => Simulation.Restore(snapshot with { Definitions = [] }, catalog), "content mismatch");
Reject<InvalidDataException>(() => Simulation.Restore(snapshot with { Entities = [new(1, place), new(2, place)], NextId = 3 }, catalog), "corrupt overlap");

var dir = Directory.CreateTempSubdirectory();
try
{
    string path = Path.Combine(dir.FullName, "test.json");
    var file = new WorldFile(path, catalog);
    file.Save(sim);
    var copy = file.Load();
    Check(copy.Tick == sim.Tick && copy.Player == sim.Player && copy.Seed == sim.Seed &&
          copy.At(anchor) == sim.At(anchor), "durable round trip");
    copy.Step(new Remove(anchor), place);
    file.Save(copy);
    Check(file.Load().At(anchor)?.Id == 2 && new WorldFile(path + ".bak", catalog).Load().At(anchor)?.Id == 1, "ID continuity and backup");
    File.WriteAllText(path, "{");
    Reject<JsonException>(() => file.Save(sim), "refuse corrupt overwrite");
    Check(File.ReadAllText(path) == "{", "original preserved");
}
finally { dir.Delete(true); }
Console.WriteLine($"{passed} checks passed");
