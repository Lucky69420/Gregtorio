namespace Gregtorio.Core;

public readonly record struct Chunk(int Planet, int X, int Y)
{
    public const int Size = 32;
}

public readonly record struct Tile(int Planet, int X, int Y)
{
    // Arithmetic shift rounds toward negative infinity, including at int.MinValue.
    public Chunk Chunk => new(Planet, X >> 5, Y >> 5);
    public int Index => (Y & 31) * Chunk.Size + (X & 31);
}

public enum Ground { Grass, Soil, Rock, Water }
public enum Deposit { None, Iron, Copper, Coal, Wood, Stone }
public readonly record struct Surface(Ground Ground, Deposit Deposit = Deposit.None);

public static class Terrain
{
    // Stateless integer mixing keeps generation independent of chunk visitation order.
    static uint Mix(uint n)
    {
        unchecked
        {
            n = (n ^ (n >> 16)) * 0x7feb352d;
            n = (n ^ (n >> 15)) * 0x846ca68b;
            return n ^ (n >> 16);
        }
    }

    public static Surface Sample(int seed, Tile t, int version = 2)
    {
        if (t.Planet == 0 && t.X is >= -8 and <= 8 && t.Y is >= -8 and <= 8)
        {
            if (version == 2)
            {
                if (t.X is -8 or -7 && t.Y is >= -5 and <= -2) return new(Ground.Rock, Deposit.Iron);
                if (t.X is 3 or 4 && t.Y is 5 or 6) return new(Ground.Grass, Deposit.Stone);
                if (t.X is 0 or 1 && t.Y is 4 or 5) return new(Ground.Grass, Deposit.Wood);
            }
            return (t.X, t.Y) switch
            {
                (6 or 7, 3 or 4) => new(Ground.Water),
                (-6 or -5, -4 or -3) => new(Ground.Rock, Deposit.Iron),
                (5 or 6, -5 or -4) => new(Ground.Rock, Deposit.Copper),
                (-6 or -5, 4 or 5) => new(Ground.Soil, Deposit.Coal),
                (0 or 1, 6 or 7) => new(Ground.Grass, Deposit.Wood),
                (3 or 4, 3 or 4) => new(Ground.Grass, Deposit.Stone),
                _ => new(Ground.Grass)
            };
        }

        unchecked
        {
            uint salt = Mix((uint)seed) ^ Mix((uint)t.Planet + 71);
            uint Noise(int x, int y) => Mix(salt ^ Mix((uint)x) ^ Mix((uint)y + 1337)) % 100;
            var value = (3 * Noise(t.X >> 3, t.Y >> 3) + 2 * Noise(t.X >> 1, t.Y >> 1)
                         + Noise(t.X, t.Y)) / 6;
            var ground = value switch
            {
                < 27 => Ground.Water,
                < 46 => Ground.Soil,
                < 71 => Ground.Grass,
                _ => Ground.Rock
            };

            // Sample an independent 2×2 patch layer without changing the original terrain.
            if (ground == Ground.Water || t.Planet != 0) return new(ground);
            uint patch = Noise((t.X >> 1) + 531, (t.Y >> 1) - 1097);
            return new(ground, patch switch
            {
                0 => Deposit.Iron,
                1 => Deposit.Copper,
                2 => Deposit.Coal,
                3 => Deposit.Wood,
                4 => Deposit.Stone,
                _ => Deposit.None
            });
        }
    }
}

public sealed record Building(string Id, int Width, int Height)
{
    public IEnumerable<Tile> Cells(Tile anchor, bool rotated)
    {
        for (int y = 0; y < (rotated ? Width : Height); y++)
            for (int x = 0; x < (rotated ? Height : Width); x++)
                yield return new(anchor.Planet, checked(anchor.X + x), checked(anchor.Y + y));
    }
}
