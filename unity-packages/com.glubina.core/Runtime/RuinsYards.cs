using System;

namespace Glubina.Core
{
    /// <summary>What makes a building a place where somebody has lived: windows, furniture, lights, and the yard around it.</summary>
    public sealed partial class Land
    {
        static void Furnish(Stamp s)
        {
            switch (s.Ruin.Kind)
            {
                case RuinKind.Cottage: CottageYard(s); break;
                case RuinKind.Mill: MillYard(s); break;
                case RuinKind.Tower: TowerYard(s); break;
                case RuinKind.Stones: StonesYard(s); break;
                case RuinKind.Cabin: CabinYard(s); break;
                case RuinKind.Pagoda: PagodaYard(s); break;
                case RuinKind.Temple: TempleYard(s); break;
                case RuinKind.Pyramid: PyramidRooms(s); break;
                case RuinKind.CliffTown: CliffTownYard(s); break;
                case RuinKind.WitchHut: WitchHutRooms(s); break;
                case RuinKind.RootShrine: RootShrineYard(s); break;
                case RuinKind.Pier: PierRooms(s); break;
                case RuinKind.MushroomHouses: MushroomYard(s); break;
                case RuinKind.MossTemple: MossTempleRooms(s); break;
                case RuinKind.Observatory: ObservatoryRooms(s); break;
                case RuinKind.FrozenHall: FrozenHallRooms(s); break;
                case RuinKind.Forge: ForgeRooms(s); break;
                case RuinKind.BurntFort: BurntFortYard(s); break;
            }
        }

        static void CottageYard(Stamp s)
        {
            Stuff wood = s.Chance(6) < 0.4f ? Stuff.Birch : s.Chance(6) < 0.7f ? Stuff.Oak : Stuff.Cherry;
            s.Door(0, 0, -3, wood);
            foreach (int x in new[] { -3, -2, 2, 3 }) s.Row(x, 1, -3, x, 2, -3, Block.Window, wood, 2);
            s.Row(-4, 1, 0, -4, 2, 1, Block.Window, wood);
            s.Row(4, 1, -1, 4, 2, 0, Block.Window, wood);
            // A beam under the roof with a light on it, a bed, a table for two.
            s.Row(-3, 4, 0, 3, 4, 0, Block.Beam, Stuff.Oak, 1);
            s.Hang(0, 3, 0, Stuff.Copper);
            s.Put(-3, 0, 0, Block.Air);
            s.Bed(-2, 0, 0, wood, 1);
            s.Set(3, 0, -1, Block.Table, wood);
            s.Set(3, 1, -1, Block.Vase, Stuff.Clay);
            s.Set(2, 0, -1, Block.Chair, wood, 1);
            s.Row(-1, 0, -1, 0, 0, 0, Block.Carpet, Stuff.Red);
            s.Set(-3, 2, 1, Block.Rack, wood, 1);
            // The garden: a fence, a stone way from the gate, flowers below the windows, a bench in the sun.
            s.Around(-7, -8, 7, 5, Block.Fence, Stuff.Oak, Stuff.Oak, 0.12f);
            s.Path(0, -8, 0, -4, Stuff.Stone);
            s.Light(-2, -8, Block.Fence, Stuff.Oak, Stuff.Iron, 1);
            s.Light(2, -8, Block.Fence, Stuff.Oak, Stuff.Iron, 1);
            s.Set(2, 0, -4, Block.Planter, Stuff.Clay);
            s.Set(3, 0, -4, Block.Planter, Stuff.Clay);
            s.Set(-6, 0, -2, Block.Bench, wood, 0);
            s.Set(-6, 0, -1, Block.Bench, wood, 0);
            s.Set(5, 0, 1, Block.Barrel, Stuff.Oak);
            s.Set(5, 0, 2, Block.Barrel, Stuff.Oak);
            // Beds of a kitchen garden, kept together by planks.
            for (int x = 4; x <= 6; x++)
                for (int z = -7; z <= -5; z++)
                    if (z == -6) s.Put(x, 0, z, Block.Air);
                    else s.Set(x, 0, z, Block.Planter, Stuff.Oak);
        }

        static void MillYard(Stamp s)
        {
            s.Door(0, 0, -4, Stuff.Oak);
            foreach (int y in new[] { 4, 10 })
            {
                foreach (int x in new[] { -4, 4 }) s.Row(x, y, 0, x, y + 1, 0, Block.Window, Stuff.Oak);
                s.Row(0, y, 4, 0, y + 1, 4, Block.Window, Stuff.Oak, 2);
            }
            s.Set(0, -1, -5, Block.Cube, Stuff.Stone);
            s.Set(2, 9, -1, Block.Table, Stuff.Oak);
            s.Set(2, 10, -1, Block.Lantern, Stuff.Iron);
            s.Row(-1, 0, -1, -1, 0, -1, Block.Barrel, Stuff.Oak);
            // Straw in bales, a cart track of a path, a fence that has seen better days.
            s.Around(-7, -8, 7, 7, Block.Fence, Stuff.Spruce, Stuff.Spruce, 0.2f);
            s.Path(0, -8, 0, -5, Stuff.Stone);
            s.Light(-2, -8, Block.Fence, Stuff.Spruce, Stuff.Iron, 1);
            s.Light(2, -8, Block.Fence, Stuff.Spruce, Stuff.Iron, 1);
            s.Box(5, 0, 3, 6, 0, 5, Block.Thatch);
            s.Box(5, 1, 4, 6, 1, 5, Block.Thatch);
            s.Set(5, 1, 3, Block.Slab, Stuff.Thatch);
            s.Set(-6, 0, 3, Block.Barrel, Stuff.Oak);
            s.Set(-6, 0, 4, Block.Barrel, Stuff.Oak);
            s.Set(-6, 1, 4, Block.Barrel, Stuff.Oak);
            s.Set(-6, 0, -4, Block.Bench, Stuff.Spruce, 0);
            for (int x = 3; x <= 6; x++) s.Set(x, 0, -6, Block.Planter, Stuff.Spruce);
        }

        static void TowerYard(Stamp s)
        {
            const int high = 12;
            s.Door(0, 0, -3, Stuff.Iron);
            foreach (int y in new[] { 4, 8 })
            {
                s.Row(0, y, -3, 0, y + 1, -3, Block.Bars, Stuff.Iron, 2);
                s.Row(-3, y, 0, -3, y + 1, 0, Block.Bars, Stuff.Iron);
            }
            foreach (int x in new[] { -2, 2 }) s.Set(x, 4, -4, Block.Banner, Stuff.Blue, 2);
            s.Set(-1, high + 1, -1, Block.Brazier, Stuff.Iron);
            s.Set(1, 0, -1, Block.Table, Stuff.Spruce);
            s.Set(1, 1, -1, Block.Lantern, Stuff.Iron);
            // What is left of an outer wall, and a place to rest at the fire.
            s.Around(-6, -6, 6, 6, Block.Wall, Stuff.MossBricks, Stuff.None, 0.35f);
            s.Path(0, -6, 0, -4, Stuff.MossBricks);
            foreach (int x in new[] { -2, 2 }) s.Light(x, -6, Block.Wall, Stuff.Bricks, Stuff.Iron, 1);
            s.Set(5, 0, -4, Block.Barrel, Stuff.Oak);
            s.Set(-5, 0, 2, Block.Bench, Stuff.Spruce, 1);
            s.Set(-5, 0, 4, Block.Planter, Stuff.Stone);
        }

        static void StonesYard(Stamp s)
        {
            foreach (int x in new[] { -4, 4 })
            foreach (int z in new[] { -4, 4 })
                if (s.Luck(33, x, 0, z) < 0.7f) s.Set(x, 0, z, Block.Brazier, Stuff.Stone);
                else s.Set(x, 0, z, Block.Planter, Stuff.Stone);
            // A ring of worn slabs, and seats for those who came to look at the stars.
            for (int z = -5; z <= 5; z++)
            for (int x = -5; x <= 5; x++)
            {
                int away = x * x + z * z;
                if (away > 18 && away < 28 && s.Luck(34, x, 0, z) < 0.6f) s.Set(x, -1, z, Block.Cube, s.Luck(35, x, 0, z) < 0.5f ? Stuff.MossBricks : Stuff.Stone);
            }
            s.Set(0, 0, 5, Block.Bench, Stuff.Stone, 2);
            s.Set(5, 0, 0, Block.Bench, Stuff.Stone, 0);
            s.Set(-5, 0, 0, Block.Bench, Stuff.Stone, 1);
        }

        static void CabinYard(Stamp s)
        {
            s.Door(1, 0, -3, Stuff.Spruce);
            s.Row(-2, 1, -3, -1, 1, -3, Block.Window, Stuff.Spruce, 2);
            s.Set(4, 1, 0, Block.Window, Stuff.Spruce);
            s.Bed(2, 0, 2, Stuff.Spruce, 0);
            s.Set(-1, 0, -1, Block.Table, Stuff.Spruce);
            s.Set(-1, 1, -1, Block.Lantern, Stuff.Iron);
            s.Set(-2, 0, -1, Block.Chair, Stuff.Spruce, 1);
            s.Row(0, 0, 0, 1, 0, 1, Block.Carpet, Stuff.Green);
            s.Set(3, 1, 1, Block.Rack, Stuff.Spruce, 0);
            // A porch on posts.
            for (int x = -3; x <= 3; x++) s.Set(x, -1, -4, Block.Cube, Stuff.Spruce);
            foreach (int x in new[] { -3, 3 }) s.Row(x, 0, -4, x, 2, -4, Block.Beam, Stuff.Spruce);
            s.Row(-2, 0, -4, -1, 0, -4, Block.Bench, Stuff.Spruce, 2);
            s.Path(1, -8, 1, -5, Stuff.Slate);
            s.Around(-7, -8, 7, 6, Block.Fence, Stuff.Spruce, Stuff.None, 0.18f);
            foreach (int x in new[] { -2, 2 }) s.Light(x, -8, Block.Fence, Stuff.Spruce, Stuff.Iron, 1);
            s.Set(-6, 0, 2, Block.Barrel, Stuff.Spruce);
            s.Set(-6, 0, 3, Block.Barrel, Stuff.Spruce);
            // A fire outside with two logs to sit on.
            s.Set(5, 0, -6, Block.Brazier, Stuff.Stone);
            s.Set(3, 0, -6, Block.Slab, Stuff.Spruce);
            s.Set(5, 0, -4, Block.Slab, Stuff.Spruce);
        }

        static void PagodaYard(Stamp s)
        {
            for (int storey = 1; storey < 3; storey++)
            {
                int h = 6 - storey, y = storey * 5;
                foreach (int side in new[] { -h, h })
                    for (int k = -2; k <= 2; k++)
                    {
                        if (k == 0) continue;
                        s.Row(k, y + 1, side, k, y + 2, side, Block.Window, Stuff.Cherry, 2);
                        s.Row(side, y + 1, k, side, y + 2, k, Block.Window, Stuff.Cherry);
                    }
            }
            // Red cloth leads to the altar, and to the door from outside a way between lanterns.
            s.Row(0, 10, -2, 0, 10, -1, Block.Carpet, Stuff.Red);
            s.Set(-1, 10, 3, Block.Banner, Stuff.Red, 2);
            s.Set(1, 10, 3, Block.Banner, Stuff.Red, 2);
            foreach (int x in new[] { -2, 2 }) s.Set(x, 10, 1, Block.Vase, Stuff.Gold);
            s.Row(-1, 0, -5, 1, 0, 1, Block.Carpet, Stuff.Red);
            s.Set(3, 0, -1, Block.Table, Stuff.Cherry);
            s.Set(3, 0, 0, Block.Table, Stuff.Cherry);
            s.Set(3, 1, 0, Block.Vase, Stuff.Clay);
            s.Set(4, 0, 0, Block.Chair, Stuff.Cherry, 0);
            s.Set(4, 0, -1, Block.Chair, Stuff.Cherry, 0);
            s.Bed(3, 5, -1, Stuff.Cherry, 2);
            s.Row(-1, 5, 0, 1, 5, 1, Block.Carpet, Stuff.White);
            s.Path(-1, -11, 1, -9, Stuff.Stone);
            foreach (int x in new[] { -3, 3 })
            {
                // The gate of two pillars with a double beam.
                s.Row(x, 0, -11, x, 4, -11, Block.Pillar, Stuff.Cherry);
                s.Light(x * 2, -10, Block.Wall, Stuff.Stone, Stuff.Stone, 1);
                s.Set(x * 3, 0, -9, Block.Planter, Stuff.Cherry);
            }
            s.Row(-4, 5, -11, 4, 5, -11, Block.Beam, Stuff.Cherry, 1);
            s.Row(-2, 3, -11, 2, 3, -11, Block.Beam, Stuff.Cherry, 1);
            s.Row(-5, 6, -11, 5, 6, -11, Block.Slab, Stuff.Slate);
            s.Hang(0, 4, -11, Stuff.Gold);
            foreach (int x in new[] { -8, 8 }) s.Row(x, 0, -8, x, 0, 8, Block.Fence, Stuff.Cherry);
            s.Row(-8, 0, 8, 8, 0, 8, Block.Fence, Stuff.Cherry);
        }

        static void TempleYard(Stamp s)
        {
            s.Row(-5, 0, -8, 5, 0, -8, Block.Stairs, Stuff.Stone, 2);
            s.Row(-5, 1, -6, 5, 1, -6, Block.Stairs, Stuff.Stone, 2);
            foreach (int x in new[] { -4, 4 })
            {
                s.Row(x, 1, -6, x, 2, -6, Block.Pillar, Stuff.Stone);
                s.Set(x, 3, -6, Block.Brazier, Stuff.Gold);
            }
            s.Row(-1, 2, -4, 1, 2, 3, Block.Carpet, Stuff.Blue, 0, 0.06f);
            foreach (int x in new[] { -3, 3 })
            {
                for (int z = -3; z <= 2; z += 2) s.Set(x, 2, z, Block.Bench, Stuff.Stone, 2);
                s.Set(x, 5, 8, Block.Banner, Stuff.White, 2);
                s.Set(x, 2, 5, Block.Vase, Stuff.Gold);
            }
            // Cut hedges along the way, with stone bowls of flowers.
            s.Path(-1, -12, 1, -9, Stuff.Stone);
            foreach (int x in new[] { -1, 1 })
            {
                s.Row(Math.Min(x * 3, x * 7), 0, -11, Math.Max(x * 3, x * 7), 0, -11, Block.Wall, Stuff.Hedge);
                s.Row(x * 7, 0, -10, x * 7, 0, -9, Block.Wall, Stuff.Hedge);
                s.Set(x * 3, 0, -10, Block.Planter, Stuff.Stone);
                s.Set(x * 5, 0, -10, Block.Planter, Stuff.Stone);
                s.Light(x * 2, -12, Block.Pillar, Stuff.Stone, Stuff.Gold);
            }
        }

        static void PyramidRooms(Stamp s)
        {
            foreach (int x in new[] { -3, 3 })
            foreach (int z in new[] { -3, 3 })
            {
                s.Row(x, 0, z, x, 5, z, Block.Pillar, Stuff.SandBricks);
                s.Set(x - Math.Sign(x), 2, z, Block.Lantern, Stuff.Gold, 4 + (x > 0 ? 0 : 1));
            }
            // The gold of a king: bowls of fire, vases, a red cloth up to the altar.
            foreach (int x in new[] { -1, 1 })
            {
                s.Set(x * 2, 0, 3, Block.Vase, Stuff.Gold);
                s.Set(x * 4, 0, -4, Block.Brazier, Stuff.Gold);
                s.Set(x * 4, 2, 5, Block.Banner, Stuff.Blue, 2);
                s.Row(Math.Min(x * 3, x * 4), 0, 5, Math.Max(x * 3, x * 4), 0, 5, Block.Rack, Stuff.Gold, 2);
                s.Set(x * 2, 3, -13, Block.Lantern, Stuff.Gold);
            }
            s.Row(0, 0, -5, 0, 0, -1, Block.Carpet, Stuff.Red);
        }

        static void CliffTownYard(Stamp s)
        {
            s.Door(-4, 0, -3, Stuff.Oak);
            foreach (int x in new[] { -6, -2 }) s.Set(x, 2, -3, Block.Bars, Stuff.Oak, 2);
            foreach (int x in new[] { 2, 6 }) s.Set(x, 1, -2, Block.Bars, Stuff.Oak, 2);
            s.Set(7, 1, 2, Block.Window, Stuff.Oak);
            s.Set(-5, 6, 0, Block.Window, Stuff.Oak, 2);
            // Beds and tables, clay on every shelf.
            s.Bed(2, 0, 4, Stuff.Oak, 0);
            s.Set(-4, 0, 1, Block.Table, Stuff.Oak);
            s.Set(-4, 1, 1, Block.Vase, Stuff.Clay);
            s.Set(-3, 0, 1, Block.Chair, Stuff.Oak, 0);
            s.Row(-5, 0, -1, -4, 0, -1, Block.Carpet, Stuff.Red);
            s.Row(3, 0, 0, 4, 0, 1, Block.Carpet, Stuff.Blue);
            s.Set(-4, 2, 3, Block.Rack, Stuff.Oak, 2);
            s.Set(6, 0, 0, Block.Vase, Stuff.SandBricks);
            s.Bed(-3, 5, 3, Stuff.Oak, 1);
            // A stall under a roof of cloth, and jars that wait for water.
            foreach (int x in new[] { 3, 7 }) s.Row(x, 0, -6, x, 1, -6, Block.Fence, Stuff.Oak);
            for (int x = 3; x <= 7; x++)
                for (int z = -6; z <= -4; z++) s.Set(x, 2, z, Block.Carpet, x % 2 == 0 ? Stuff.White : Stuff.Red);
            s.Row(4, 0, -5, 6, 0, -5, Block.Table, Stuff.Oak);
            s.Set(4, 1, -5, Block.Vase, Stuff.Clay);
            s.Set(6, 1, -5, Block.Vase, Stuff.SandBricks);
            s.Row(-7, 0, -5, -6, 0, -5, Block.Planter, Stuff.Clay);
            s.Path(-4, -8, -4, -4, Stuff.SandBricks, Block.Sandstone);
            s.Path(-3, -8, 2, -7, Stuff.SandBricks, Block.Sandstone);
            s.Set(-2, 0, -5, Block.Brazier, Stuff.Clay);
            foreach (int x in new[] { -9, 9 }) s.Row(x, 0, -7, x, 0, 4, Block.Wall, Stuff.SandBricks, 0, 0.3f);
            s.Hang(-4, 2, -4, Stuff.Copper);
        }

        static void WitchHutRooms(Stamp s)
        {
            s.Door(0, 0, -2, Stuff.Spruce);
            s.Row(-3, 1, 1, -3, 2, 2, Block.Window, Stuff.Spruce);
            s.Set(3, 1, 0, Block.Window, Stuff.Spruce);
            // A rail around the platform, open at the steps.
            for (int k = -4; k <= 4; k++)
            {
                if (Math.Abs(k) > 0 && Math.Abs(k) < 4) s.Set(k, 0, -4, Block.Fence, Stuff.Spruce);
                if (k > -4 && k < 3 && s.Luck(36, k, 0, 1) > 0.15f) s.Set(4, 0, k, Block.Fence, Stuff.Spruce);
                if (k > -4 && k < 3 && s.Luck(36, k, 0, 2) > 0.15f) s.Set(-4, 0, k, Block.Fence, Stuff.Spruce);
            }
            s.Set(-2, 0, -3, Block.Planter, Stuff.Spruce);
            s.Set(2, 0, -3, Block.Vase, Stuff.Clay);
            s.Set(-2, 0, 1, Block.Brazier, Stuff.Iron);
            s.Set(2, 2, 3, Block.Rack, Stuff.Spruce, 2);
            s.Hang(0, 3, 0, Stuff.Amethyst);
            s.Row(-1, 0, 0, 1, 0, 1, Block.Carpet, Stuff.Green);
            s.Hang(-3, -2, -4, Stuff.Iron, 1);
            s.Hang(3, -2, -4, Stuff.Iron);
        }

        static void RootShrineYard(Stamp s)
        {
            foreach (int x in new[] { -1, 1 })
            {
                s.Set(x * 2, 0, -5, Block.Brazier, Stuff.MossBricks);
                s.Set(x * 2, 0, -1, Block.Planter, Stuff.MossBricks);
                s.Set(x * 6, 0, 0, Block.Bench, Stuff.MossBricks, x > 0 ? 0 : 1);
                s.Set(x, 0, 0, Block.Slab, Stuff.MossBricks);
            }
            s.Set(0, 0, 0, Block.Stairs, Stuff.MossBricks, 2);
            s.Hang(0, 4, 0, Stuff.Copper, 1);
            s.Path(-1, -7, 1, -5, Stuff.MossBricks, Block.Moss);
            s.Around(-7, -7, 7, 7, Block.Wall, Stuff.MossBricks, Stuff.None, 0.5f);
        }

        static void PierRooms(Stamp s)
        {
            s.Door(0, 0, 3, Stuff.Spruce);
            foreach (int x in new[] { -3, 3 }) s.Set(x, 1, 5, Block.Window, Stuff.Spruce);
            s.Bed(-2, 0, 4, Stuff.Spruce, 2);
            s.Set(-1, 0, 6, Block.Table, Stuff.Spruce);
            s.Set(-1, 1, 6, Block.Lantern, Stuff.Copper);
            s.Hang(1, 2, 2, Stuff.Copper);
            // Rails on the landing, barrels of fish, a ladder down to the water.
            foreach (int x in new[] { -4, 4 }) s.Row(x, 0, 2, x, 0, 6, Block.Fence, Stuff.Spruce);
            s.Row(-3, 0, 2, -2, 0, 2, Block.Fence, Stuff.Spruce);
            s.Row(2, 0, 2, 3, 0, 2, Block.Fence, Stuff.Spruce);
            s.Row(-1, 0, -7, -1, 0, -4, Block.Fence, Stuff.Spruce, 0, 0.25f);
            s.Set(-4, 0, 8, Block.Barrel, Stuff.Spruce);
            s.Set(-3, 0, 8, Block.Barrel, Stuff.Spruce);
            s.Set(4, 0, 8, Block.Barrel, Stuff.Oak);
            // The boat gets a bow, a stern and a seat.
            s.Row(3, 0, -7, 4, 0, -7, Block.Stairs, Stuff.Oak, 3);
            s.Row(3, 0, -2, 4, 0, -2, Block.Stairs, Stuff.Oak, 2);
            s.Row(3, 0, -4, 4, 0, -4, Block.Slab, Stuff.Oak);
        }

        static void MushroomYard(Stamp s)
        {
            foreach (var (cx, cz, r) in new[] { (0, 4, 4), (-7, -4, 3), (7, -3, 3) })
            {
                s.Door(cx, 0, cz - r, Stuff.Stalk);
                s.Set(cx - r, 1, cz, Block.Window, Stuff.Stalk);
                s.Set(cx + r, 1, cz, Block.Window, Stuff.Stalk);
                s.Set(cx + 1, 0, cz, Block.Table, Stuff.Stalk);
                s.Set(cx + 1, 1, cz, Block.Lantern, Stuff.Crystal);
                s.Row(cx - 1, 0, cz - 1, cx, 0, cz, Block.Carpet, cx == 0 ? Stuff.Green : cx < 0 ? Stuff.Blue : Stuff.Red);
                s.Set(cx + 1, 0, cz - r - 1, Block.Planter, Stuff.Stalk);
                s.Set(cx - 1, 0, cz - r - 1, Block.Planter, Stuff.Stalk);
            }
            s.Put(1, 0, 3, Block.Air);
            s.Bed(1, 0, 2, Stuff.Stalk, 0);
            // The village green: lamps along the way, a bench, a low fence.
            foreach (int x in new[] { -4, 4 }) s.Light(x, -8, Block.Fence, Stuff.Stalk, Stuff.Crystal);
            s.Row(1, 0, -5, 1, 2, -5, Block.Fence, Stuff.Stalk);
            s.Set(1, 3, -5, Block.Lantern, Stuff.Crystal);
            s.Set(3, 0, -5, Block.Bench, Stuff.Stalk, 2);
            for (int k = 2; k <= 10; k++)
                foreach (int x in new[] { -k, k })
                    if (Math.Abs(x) != 4 && s.Luck(37, x, 0, -9) > 0.2f) s.Set(x, 0, -9, Block.Fence, Stuff.Stalk);
            s.Row(-1, 0, -9, 1, 0, -9, Block.OpenGate, Stuff.Stalk, 2);
        }

        static void MossTempleRooms(Stamp s)
        {
            s.Door(0, 0, 8, Stuff.MossBricks);
            foreach (int x in new[] { -1, 1 })
            {
                s.Set(x * 3, 1, -9, Block.Brazier, Stuff.MossBricks);
                s.Set(x * 3, 6, 1, Block.Brazier, Stuff.Gold);
                s.Set(x * 2, 6, 3, Block.Vase, Stuff.Gold);
                s.Set(x * 5, 6, -5, Block.Planter, Stuff.MossBricks);
                s.Set(x * 5, 6, 5, Block.Planter, Stuff.MossBricks);
                s.Set(x * 2, 0, 5, Block.Bench, Stuff.MossBricks, 2);
                s.Row(x * 5, 6, -3, x * 5, 6, 3, Block.Wall, Stuff.MossBricks, 0, 0.3f);
            }
            s.Hang(0, 9, 1, Stuff.Gold);
            s.Row(0, 6, -3, 0, 6, -1, Block.Carpet, Stuff.Green);
            s.Set(0, 0, 1, Block.Table, Stuff.Stone);
            s.Set(0, 1, 1, Block.Lantern, Stuff.Copper);
            s.Row(-1, 0, 3, 1, 0, 4, Block.Carpet, Stuff.Green);
        }

        static void ObservatoryRooms(Stamp s)
        {
            foreach (int way in new[] { -7, 7 }) s.Row(way, 1, -1, way, 2, 1, Block.Window, Stuff.Amethyst);
            foreach (int x in new[] { -1, 1 })
            {
                s.Set(x * 3, 3, -8, Block.Lantern, Stuff.Amethyst, 4 + 2);
                s.Set(x * 2, 0, -7 + 1, Block.Vase, Stuff.Amethyst);
            }
            // A ring of blue around the altar, desks with books, a chair before the long glass.
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                if (Math.Abs(x) + Math.Abs(z) == 2 || Math.Abs(x) + Math.Abs(z) == 3) s.Set(x, 0, z, Block.Carpet, Stuff.Blue);
            s.Set(-4, 0, 2, Block.Table, Stuff.Amethyst);
            s.Set(-4, 1, 2, Block.Lantern, Stuff.Gold);
            s.Set(-3, 0, 3, Block.Chair, Stuff.Amethyst, 2);
            s.Set(-5, 0, -2, Block.Rack, Stuff.Amethyst, 1);
            s.Set(-5, 1, -2, Block.Rack, Stuff.Amethyst, 1);
            s.Set(5, 0, 2, Block.Bench, Stuff.Amethyst, 0);
            // The ribs hold clear crystal here and there.
            for (int k = 0; k < 24; k++)
            {
                double turn = k * Math.PI / 12;
                if (k % 3 != 0 && s.Luck(38, k, 0, 0) < 0.7f) s.Set((int)Math.Round(Math.Cos(turn) * 7), 5, (int)Math.Round(Math.Sin(turn) * 7), Block.Clear, Stuff.Amethyst);
            }
        }

        static void FrozenHallRooms(Stamp s)
        {
            for (int z = -7; z <= 8; z++)
                foreach (int x in new[] { -6, 6 })
                    if (z % 3 != 0 && z > 4) s.Row(x, 3, z, x, 5, z, Block.Clear, Stuff.Ice);
            foreach (int x in new[] { -1, 1 })
            {
                s.Set(x * 2, 3, 9, Block.Banner, Stuff.Blue, 2);
                s.Set(x * 4, 3, 9, Block.Banner, Stuff.White, 2);
                s.Set(x * 5, 0, -8, Block.Brazier, Stuff.Crystal);
                s.Set(x * 5, 0, 1, Block.Brazier, Stuff.Crystal);
                s.Set(x * 2, 0, 5, Block.Vase, Stuff.Ice);
                s.Set(x * 2, 0, 8, Block.Stairs, Stuff.Ice, 2);
                // Long tables where the guests of the king have sat.
                for (int z = -4; z <= 1; z++)
                    if (z != -2)
                    {
                        s.Set(x * 4, 0, z, Block.Table, Stuff.Ice);
                        s.Set(x * 5, 0, z, z == 1 ? Block.Brazier : Block.Bench, z == 1 ? Stuff.Crystal : Stuff.Ice, x > 0 ? 0 : 1);
                    }
                s.Put(x * 4, 7, 2, Block.Bricks);
                s.Hang(x * 4, 6, 2, Stuff.Crystal, 1);
            }
            s.Row(-2, 0, 7, 2, 0, 7, Block.Stairs, Stuff.Ice, 2);
            s.Row(0, 0, -8, 0, 0, 3, Block.Carpet, Stuff.Blue, 0, 0.08f);
        }

        static void ForgeRooms(Stamp s)
        {
            // One crosses the fire on two bridges, everywhere else a railing keeps hands off it.
            foreach (int x in new[] { -4, 4 })
            {
                foreach (int z in new[] { -2, 2 }) s.Set(x, -1, z, Block.Cube, Stuff.DarkBricks);
                for (int z = -5; z <= 4; z++)
                    if (Math.Abs(z) != 2) s.Set(x - Math.Sign(x), 0, z, Block.Fence, Stuff.Iron);
            }
            for (int z = -6; z <= 6; z++)
                foreach (int x in new[] { -7, 7 })
                    if (z % 4 != 0 && Math.Abs(z) % 4 != 1) s.Row(x, 2, z, x, 3, z, Block.Bars, Stuff.Iron);
            foreach (int x in new[] { -1, 1 })
            {
                s.Hang(x * 3, 3, -8, Stuff.Copper);
                s.Set(x * 3, 4, -8, Block.Slab, Stuff.DarkBricks, 1);
                s.Set(x * 6, 0, -6, Block.Brazier, Stuff.Iron);
                s.Set(x * 3, 2, 4, Block.Banner, Stuff.Red, 2);
            }
            // Benches with tools, racks for what is ready.
            s.Set(-6, 0, 2, Block.Table, Stuff.Iron);
            s.Set(-6, 1, 2, Block.Lantern, Stuff.Copper);
            s.Set(6, 0, 3, Block.Table, Stuff.Iron);
            s.Set(6, 2, 0, Block.Rack, Stuff.Iron, 0);
            s.Set(6, 2, 1, Block.Rack, Stuff.Iron, 0);
            s.Set(-6, 2, 0, Block.Rack, Stuff.Copper, 1);
            s.Set(-6, 0, -3, Block.Barrel, Stuff.Charwood);
            s.Set(-6, 0, -4, Block.Barrel, Stuff.Charwood);
            s.Row(-3, 6, 4, 3, 6, 4, Block.Stairs, Stuff.DarkBricks, 2);
        }

        static void BurntFortYard(Stamp s)
        {
            // The grating of the gate hangs half open.
            s.Row(-1, 3, -9, 1, 3, -9, Block.Bars, Stuff.Iron, 2);
            s.Set(1, 2, -9, Block.Bars, Stuff.Iron, 2);
            foreach (int x in new[] { -2, 2 })
            {
                s.Set(x, 3, -10, Block.Banner, Stuff.Red, 2);
                s.Set(x, 0, -10, Block.Brazier, Stuff.Iron);
            }
            // Teeth on the towers that stand.
            foreach (int cx in new[] { -8, 8 })
            foreach (int cz in new[] { -8, 8 })
            {
                if (cx > 0 && cz < 0) continue;
                for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                    if (x != 0 || z != 0) s.Set(cx + x, 7, cz + z, Block.Wall, Stuff.DarkBricks);
            }
            s.Path(-1, -8, 1, -1, Stuff.Basalt, Block.Ash);
            // Beds of the garrison, a table, straw to train on.
            s.Bed(-3, 0, 3, Stuff.Charwood, 1);
            s.Set(1, 0, 3, Block.Table, Stuff.Charwood);
            s.Set(2, 0, 3, Block.Chair, Stuff.Charwood, 0);
            s.Set(1, 1, 3, Block.Lantern, Stuff.Iron);
            foreach (int z in new[] { -5, -2 })
            {
                s.Set(6, 0, z, Block.Fence, Stuff.Charwood);
                s.Put(6, 1, z, Block.Thatch);
            }
            s.Set(-6, 0, -2, Block.Rack, Stuff.Charwood, 1);
            s.Set(-6, 0, 1, Block.Barrel, Stuff.Charwood);
            s.Set(-6, 0, 0, Block.Barrel, Stuff.Charwood);
            for (int k = -5; k <= 5; k++)
                if (Math.Abs(k) > 1 && s.Luck(39, k, 0, -5) > 0.35f) s.Set(k, 0, -5, Block.Fence, Stuff.Charwood);
        }
    }
}
