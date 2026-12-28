using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class LandTests
    {
        const float Step = 0.05f;

        static World Make(int seed, int reach = 5)
        {
            var world = new World(new Land(seed));
            world.Ensure(world.Hearth, reach);
            return world;
        }

        static IEnumerable<Cell> Cells(World world, int reach, Cell middle)
        {
            for (int y = 0; y < world.SizeY; y++)
            for (int z = middle.Z - reach; z <= middle.Z + reach; z++)
            for (int x = middle.X - reach; x <= middle.X + reach; x++) yield return new Cell(x, y, z);
        }

        static string Look(World world, int x, int z)
        {
            Column column = world.ColumnAt(x, z);
            var all = new byte[256 * 256 * 2];
            for (int i = 0; i < 65536; i++)
            {
                all[i] = (byte)column.Get(i & 15, i >> 8, i >> 4 & 15);
                all[65536 + i] = (byte)column.DampAt(i & 15, i >> 8, i >> 4 & 15);
            }
            using var hash = System.Security.Cryptography.SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(all));
        }

        [Test]
        public void ThePlaceAndTheSeedDecideEverything()
        {
            World one = Make(5, 3), other = new World(new Land(5)), third = Make(6, 3);
            // From the other end, so in another order.
            other.Ensure(one.Hearth + new Cell(70, 0, 70), 2);
            other.Ensure(one.Hearth, 3);
            int cx = one.Hearth.X >> 4, cz = one.Hearth.Z >> 4, same = 0;
            for (int z = -3; z <= 3; z++)
            for (int x = -3; x <= 3; x++)
            {
                Assert.That(Look(one, cx + x, cz + z), Is.EqualTo(Look(other, cx + x, cz + z)));
                if (Look(one, cx + x, cz + z) == Look(third, (third.Hearth.X >> 4) + x, (third.Hearth.Z >> 4) + z)) same++;
            }
            Assert.That(same, Is.Zero, "another seed gives another world");
        }

        [Test]
        public void TheWaterStandsStill([Values(1, 2, 3, 4)] int seed)
        {
            World world = Make(seed, 7);
            int wet = 0, cold = 0;
            var leaks = new List<Cell>();
            foreach (Cell c in Cells(world, 95, world.Hearth))
            {
                int damp = world.DampAt(c);
                if (damp == 0) continue;
                bool water = (damp & 15) > 0;
                if (water) wet++;
                else cold++;
                Assert.That(world.Get(c), Is.EqualTo(Block.Air));
                foreach (Cell side in Cell.Neighbours)
                {
                    if (water && side.Y > 0) continue;
                    Cell n = c + side;
                    if (!world.IsSolid(n) && (water ? world.Water(n) : world.Gas(n)) == 0) leaks.Add(n);
                }
            }
            Assert.That(leaks, Is.Empty, $"{wet} wet, first leaks at {string.Join(" ", leaks.Take(5))}");
            Assert.That(wet, Is.GreaterThan(3000));
            Assert.That(cold, Is.GreaterThan(100));
        }

        [Test]
        public void TheCampIsAGoodPlace([Range(1, 12)] int seed)
        {
            World world = Make(seed, 2);
            Assert.That(world.HasHearth);
            Cell spawn = Generator.SpawnCell(world);
            Assert.That(world.IsSolid(spawn.Down) && !world.IsSolid(spawn) && !world.IsSolid(spawn.Up));
            for (int z = -8; z <= 8; z++)
            for (int x = -8; x <= 8; x++)
            {
                Assert.That(world.Land.TopAt(world.Hearth.X + x, world.Hearth.Z + z), Is.EqualTo(world.Hearth.Y));
                Assert.That(world.Water(world.Hearth + new Cell(x, 0, z)), Is.Zero);
            }
            Assert.That(world.Land.BiomeAt(world.Hearth.X, world.Hearth.Z), Is.LessThan(Biome.Peaks));
        }

        [Test]
        public void TheHallOfTheHeartIsWhole([Values(1, 2, 3)] int seed)
        {
            var world = new World(new Land(seed));
            world.Ensure(world.Heart, 1);
            Assert.That(world.Get(world.Heart), Is.EqualTo(Block.Heart));
            for (int y = -1; y <= Generator.HallHeight; y++)
            for (int z = -13; z <= 13; z++)
            for (int x = -13; x <= 13; x++)
                if (Generator.HallAt(x, y, z) is Block block) Assert.That(world.Get(world.Heart + new Cell(x, y, z)), Is.EqualTo(block));
        }

        [Test]
        public void EveryKindOfLandIsSomewhere()
        {
            var land = new Land(1);
            var above = new Dictionary<Biome, int>();
            int high = 0, water = 0;
            for (int z = -3000; z < 3000; z += 40)
            for (int x = -3000; x < 3000; x += 40)
            {
                Biome biome = land.BiomeAt(x, z);
                above[biome] = above.TryGetValue(biome, out int n) ? n + 1 : 1;
                int top = land.TopAt(x, z);
                high = Math.Max(high, top);
                if (top < Land.Sea) water++;
                Assert.That(top, Is.InRange(Land.Sea - 9, Land.Highest));
            }
            Assert.That(above.Keys, Is.EquivalentTo(Enumerable.Range(0, 10).Select(i => (Biome)i)));
            Assert.That(above.Values.Min(), Is.GreaterThan(22500 / 50), string.Join(" ", above));
            Assert.That(high, Is.GreaterThan(215), "there are real mountains");
            Assert.That(water, Is.InRange(1000, 7000));
        }

        [Test]
        public void EveryStoreyBelowLivesInItsOwnWay()
        {
            var land = new Land(2);
            var found = new Dictionary<Biome, int>();
            foreach (int y in new[] { 142, 104, 60, 19 })
                for (int z = -900; z < 900; z += 15)
                for (int x = -900; x < 900; x += 15)
                {
                    Biome biome = land.DeepAt(new Cell(x, y, z));
                    if (biome == Biome.Rock) continue;
                    Assert.That((int)biome - (int)Biome.RootGarden, Is.InRange(y > 130 ? 0 : y > 90 ? 2 : y > 40 ? 4 : 6, y > 130 ? 1 : y > 90 ? 3 : y > 40 ? 5 : 7));
                    found[biome] = found.TryGetValue(biome, out int n) ? n + 1 : 1;
                }
            Assert.That(found.Count, Is.EqualTo(8));
            // One in fourteen places at the least, for each of the two that share a storey.
            Assert.That(found.Values.Min(), Is.GreaterThan(14400 / 14), string.Join(" ", found));
        }

        [Test]
        public void TheGreatCavernsAreHugeAndFullOfLife()
        {
            World world = Make(7, 9);
            int most = 0;
            var grown = new HashSet<Block>();
            for (int z = -140; z <= 140; z += 4)
            for (int x = -140; x <= 140; x += 4)
            for (int y = 8; y < 150; y++)
            {
                Cell c = world.Hearth + new Cell(x, 0, z);
                c = new Cell(c.X, y, c.Z);
                grown.Add(world.Get(c));
                int free = 0;
                while (free < 60 && !world.IsSolid(c + new Cell(0, free, 0))) free++;
                if (world.Land.DeepAt(c) != Biome.Rock) most = Math.Max(most, free);
            }
            Assert.That(most, Is.GreaterThan(20));
            foreach (Block block in new[] { Block.Moss, Block.Lightfruit, Block.Stalk, Block.Mycelium, Block.Amethyst, Block.Frost, Block.Magma, Block.Ash }) Assert.That(grown, Does.Contain(block));
        }

        [Test]
        public void TheFirstMeetingsAreNearTheCamp([Values(1, 2, 3, 4, 5)] int seed)
        {
            World world = Make(seed, 4);
            var early = world.AllSites.Where(s => Math.Abs(s.Cell.X - world.Hearth.X) <= 36 && Math.Abs(s.Cell.Z - world.Hearth.Z) <= 36 && s.Cell.Y > 90).ToList();
            Assert.That(early.Select(s => s.Kind).Distinct().Count(), Is.EqualTo(3));
            foreach (Site site in world.AllSites) Assert.That(world.Get(site.Cell), Is.EqualTo(Block.Site));
            Assert.That(world.AllSites.Select(s => s.Cell).Distinct().Count(), Is.EqualTo(world.AllSites.Count));
        }

        // Light is right when every cell has exactly what its brightest neighbour can give it.
        static void LightIsRight(World world, LightMap light, Cell middle, int reach)
        {
            foreach (Cell c in Cells(world, reach, middle))
            {
                bool opaque = Blocks.IsOpaque(world.Get(c));
                int sky = 0, lamp = Blocks.Info(world.Get(c)).Light;
                if (!opaque)
                    foreach (Cell side in Cell.Neighbours)
                    {
                        Cell n = c + side;
                        if (n.Y < world.SizeY && Blocks.IsOpaque(world.Get(n)) && light.Lamp(n) == 0) continue;
                        int s = light.Sky(n);
                        sky = Math.Max(sky, side.Y == 1 && s == LightMap.Max ? s : s - 1);
                        lamp = Math.Max(lamp, light.Lamp(n) - 1);
                    }
                if (light.Sky(c) != sky || light.Lamp(c) != lamp) Assert.Fail($"{c} {world.Get(c)}: sky {light.Sky(c)} not {sky}, lamp {light.Lamp(c)} not {lamp}");
            }
        }

        [Test]
        public void LightGoesOverFromOnePartOfTheLandToTheNext()
        {
            World world = Make(3, 2);
            var light = new LightMap(world);
            LightIsRight(world, light, world.Hearth, 32);
            // More land comes while the light is at work.
            world.Ensure(world.Hearth + new Cell(48, 0, 0), 2);
            LightIsRight(world, light, world.Hearth + new Cell(24, 0, 0), 40);
        }

        static (Run run, Siege siege, Body body) Start(int seed, int reach = 6)
        {
            World world = Make(seed, reach);
            var run = new Run(world);
            return (run, new Siege(run), new Body(world, Generator.SpawnCell(world)));
        }

        static void Settle(World world, Cell at, int reach)
        {
            for (int i = 0; i < 4000; i++)
            {
                world.Streaming.Tick(at, reach, 1000f);
                if (world.Streaming.Whole && i > 200) return;
                System.Threading.Thread.Sleep(1);
            }
            Assert.Fail("The land does not come.");
        }

        [Test]
        public void TheLandComesAndGoesWithThePlayerAndWhatWasDoneStays()
        {
            var (run, siege, body) = Start(4, 4);
            World world = run.World;
            Cell far = world.Hearth + new Cell(-900, 0, -700);
            Settle(world, far, 5);
            int crowd = world.ColumnCount;
            Cell mark = Generator.TopCell(world, far.X, far.Z), untouched = mark + new Cell(32, 0, 0);
            Assert.That(world.Set(mark, Block.Planks));
            Assert.That(world.HasHearth, "the home is always there");

            Cell further = far + new Cell(-600, 0, 300);
            Settle(world, further, 5);
            Assert.That(world.Contains(mark), Is.False);
            Assert.That(world.Contains(untouched), Is.False);
            Assert.That(world.ColumnCount, Is.LessThan(crowd + 60), "the old land has gone");
            Assert.That(world.Away.Count, Is.InRange(1, 60), "only what has changed is kept");

            Settle(world, far, 5);
            Assert.That(world.Get(mark), Is.EqualTo(Block.Planks));
        }

        [Test]
        public void MachinesKeepTheirLand()
        {
            var (run, siege, body) = Start(4, 4);
            World world = run.World;
            Cell far = world.Hearth + new Cell(500, 0, 0);
            Settle(world, far, 4);
            Cell trap = Generator.TopCell(world, far.X, far.Z);
            world.Set(trap, Block.Turret);
            Settle(world, far + new Cell(500, 0, 0), 4);
            Assert.That(world.Get(trap), Is.EqualTo(Block.Turret));
            Assert.That(siege.Traps.Any(t => t.Cell.Equals(trap)));
        }

        [Test]
        public void ASaveKeepsOnlyWhatHasChanged()
        {
            var (run, siege, body) = Start(9, 5);
            World world = run.World;
            int land = world.ColumnCount;
            Cell mark = world.Hearth + new Cell(5, 3, 5);
            world.Set(mark, Block.Planks);
            Cell far = world.Hearth + new Cell(800, 0, 0);
            Settle(world, far, 4);
            Cell second = Generator.TopCell(world, far.X, far.Z);
            world.Set(second, Block.Torch);
            Settle(world, world.Hearth, 5);
            Site met = world.Sites[0];
            met.Heard = true;

            byte[] file = new Save { Run = run, Siege = siege, Body = body }.ToBytes();
            Assert.That(file.Length, Is.LessThan(200000), "small, however far one has walked");
            Save loaded = Save.FromBytes(file);
            World again = loaded.Run.World;
            Assert.That(again.Endless);
            Assert.That(again.Land.Seed, Is.EqualTo(9));
            Assert.That(again.Get(mark), Is.EqualTo(Block.Planks));
            Assert.That(again.Sites.Single(s => s.Cell.Equals(met.Cell)).Heard);
            Settle(again, far, 4);
            Assert.That(again.Get(second), Is.EqualTo(Block.Torch));
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                Assert.That(Look(again, (world.Hearth.X >> 4) + x, (world.Hearth.Z >> 4) + z), Is.EqualTo(Look(world, (world.Hearth.X >> 4) + x, (world.Hearth.Z >> 4) + z)));
            Assert.That(land, Is.EqualTo(121));
        }

        [Test]
        public void AHordeFindsThePlayerFarFromHome()
        {
            var (run, siege, body) = Start(12, 4);
            World world = run.World;
            Cell far = world.Hearth;
            for (int i = 1; i < 200; i++)
            {
                far = world.Hearth + new Cell(-60 * i, 0, 25 * i);
                if (i * 60 > 600 && world.Land.TopAt(far.X, far.Z) > Land.Sea + 1) break;
            }
            Settle(world, far, 5);
            body.MoveTo(Generator.TopCell(world, far.X, far.Z));
            siege.Begin();
            float nearest = float.MaxValue;
            for (int i = 0; i < 2400; i++)
            {
                run.Rest(99f, 99f);
                run.Tick(Step, body.Feet);
                siege.Tick(Step, body);
                foreach (Enemy enemy in siege.Enemies) nearest = Math.Min(nearest, Generator.Between(enemy.Body.Feet, body.Feet));
            }
            Assert.That(nearest, Is.LessThan(3f));
        }

        [Test]
        public void TheRoofOfAGreatCavernHolds()
        {
            World world = Make(7, 8);
            var run = new Run(world);
            // Somewhere high above the floor of the mushroom woods.
            Cell at = Cells(world, 110, world.Hearth).First(c => c.Y > 110 && world.Land.DeepAt(c) != Biome.Rock && world.IsSolid(c) && Enumerable.Range(1, 14).All(d => world.Get(c + new Cell(0, -d, 0)) == Block.Air)
                && Enumerable.Range(-6, 13).All(d => world.Get(c + new Cell(d, -4, 0)) == Block.Air && world.Get(c + new Cell(0, -4, d)) == Block.Air));
            for (int up = 0; up < 3; up++) world.Set(at + new Cell(0, up, 0), Block.Air);
            int fell = 0;
            for (int i = 0; i < 400; i++)
            {
                run.Tick(Step, world.Hearth);
                fell += run.Falls.Count;
            }
            Assert.That(fell, Is.LessThan(40), "no avalanche across the whole cavern");
        }

        [Test]
        public void TheDeepLeavesTheGreatCavernsAlone()
        {
            var (run, siege, body) = Start(7, 7);
            World world = run.World;
            Cell inside = Cells(world, 90, world.Hearth).First(c => c.Y > 95 && c.Y < 110 && world.Land.DeepAt(c) != Biome.Rock && !world.IsSolid(c));
            Cell outside = Cells(world, 90, world.Hearth).First(c => c.Y > 95 && c.Y < 110 && !world.Land.Lasts(c) && world.IsSolid(c));
            Assert.That(world.Land.Lasts(inside));
            Assert.That(world.Land.Lasts(outside), Is.False);
        }

        static (Run run, Siege siege, Body body, Cell flat) Pasture()
        {
            var (run, siege, body) = Start(12, 5);
            World world = run.World;
            // A lawn of planks high in the air: nothing in the way.
            Cell flat = world.Hearth + new Cell(0, 30, 0);
            for (int z = -26; z <= 26; z++)
            for (int x = -26; x <= 26; x++)
            for (int y = 0; y < 8; y++) world.Set(flat + new Cell(x, y, z), y == 0 ? Block.Planks : Block.Air);
            body.MoveTo(flat.Up);
            return (run, siege, body, flat.Up);
        }

        [Test]
        public void AnimalsComeLiveAndNeverGetStuck([Values(7, 12)] int seed)
        {
            var (run, siege, body) = Start(seed, 6);
            var kinds = new HashSet<AnimalKind>();
            var from = new Dictionary<Animal, (float x, float z)>();
            float most = 0f;
            for (int i = 0; i < 2400; i++)
            {
                run.Rest(99f, 99f);
                siege.Tick(Step, body);
                foreach (Animal animal in siege.Animals)
                {
                    kinds.Add(animal.Kind);
                    if (!from.ContainsKey(animal)) from[animal] = (animal.Body.X, animal.Body.Z);
                    most = Math.Max(most, Math.Abs(animal.Body.X - from[animal].x) + Math.Abs(animal.Body.Z - from[animal].z));
                    Assert.That(run.World.IsSolid(new Cell((int)Math.Floor(animal.Body.X), (int)Math.Floor(animal.MiddleY), (int)Math.Floor(animal.Body.Z))), Is.False, animal.Kind + " in a wall");
                }
            }
            Assert.That(from.Count, Is.InRange(4, 60));
            Assert.That(siege.Animals.Count, Is.LessThanOrEqualTo(18));
            Assert.That(kinds, Is.Not.Empty);
            Assert.That(most, Is.GreaterThan(4f), "they walk about");
        }

        [Test]
        public void EveryCavernHasItsAnimals()
        {
            foreach (Biome biome in Enum.GetValues(typeof(Biome)))
                Assert.That(Siege.LivesIn(biome).Length, biome == Biome.Rock ? Is.Zero : Is.Positive, biome.ToString());
            Assert.That(Siege.LivesIn(Biome.Geode), Is.Not.EqualTo(Siege.LivesIn(Biome.EmberFields)));
        }

        [Test]
        public void AnimalsRunFromThePlayer([Values(AnimalKind.Hare, AnimalKind.Deer, AnimalKind.Frog, AnimalKind.Salamander)] AnimalKind kind)
        {
            var (_, siege, body, flat) = Pasture();
            Animal animal = siege.Add(kind, flat + new Cell(3, 0, 0));
            Assert.That(animal, Is.Not.Null);
            for (int i = 0; i < 50; i++) siege.Tick(Step, body);
            float x = animal.Body.X - body.X, z = animal.Body.Z - body.Z;
            Assert.That(Math.Sqrt(x * x + z * z), Is.GreaterThan(6f));
        }

        [Test]
        public void AHuntGivesMeat()
        {
            var (run, siege, body, flat) = Pasture();
            Animal hare = siege.Add(AnimalKind.Hare, flat + new Cell(0, 0, 1));
            float health = hare.Health;
            for (int i = 0; i < 200 && hare.Health > 0f; i++)
            {
                body.MoveTo(hare.Body.Feet);
                float x = hare.Body.X - body.X, y = hare.MiddleY - body.Y - Body.EyeHeight, z = hare.Body.Z - body.Z, length = (float)Math.Sqrt(x * x + y * y + z * z);
                siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, x / length, y / length, z / length);
                siege.Tick(Step, body);
            }
            Assert.That(hare.Health, Is.LessThan(health));
            siege.Tick(Step, body);
            Assert.That(siege.Animals, Does.Not.Contain(hare));
            Assert.That(run.Count(Block.Meat), Is.EqualTo(1));
            for (int i = 0; i < 3000 && run.Food > 50f; i++) run.Tick(Step, body.Feet);
            float food = run.Food;
            if (food < Run.MaxFood - 1f)
            {
                Assert.That(run.Eat(Block.Meat));
                Assert.That(run.Food, Is.GreaterThan(food));
            }
        }

        [Test]
        public void ItNeverRainsInTheDesert()
        {
            var (run, siege, body) = Start(7, 3);
            World world = run.World;
            Biome[] wanted = { Biome.Desert, Biome.Snow, Biome.Meadow };
            Weather[] falls = { Weather.Clear, Weather.Snow, Weather.Rain };
            int rainy = Enumerable.Range(2, 60).First(d => d % Siege.DaysPerWave != 0 && siege.WeatherOn(d) == Weather.Rain);
            typeof(Siege).GetProperty("Clock").SetValue(siege, (rainy - 1) * Siege.DayLength + 1f);
            for (int k = 0; k < 3; k++)
            {
                Cell at = world.Hearth;
                for (int i = 0; world.Land.BiomeAt(at.X, at.Z) != wanted[k]; i++) at = new Cell(world.Hearth.X + i % 200 * 32 - 3200, world.Hearth.Y, world.Hearth.Z + i / 200 * 32 - 3200);
                Settle(world, at, 1);
                body.MoveTo(Generator.TopCell(world, at.X, at.Z));
                siege.Tick(0.001f, body);
                Assert.That(siege.Weather, Is.EqualTo(falls[k]), wanted[k].ToString());
            }
        }
    }
}
