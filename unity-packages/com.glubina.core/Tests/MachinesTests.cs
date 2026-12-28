using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class MachinesTests
    {
        const float Tick = 0.05f;

        World world;
        Run run;
        Siege siege;
        Body body;
        Cell middle;

        /// <summary>A flat stone field high above the land, 41 blocks wide and three deep.</summary>
        [SetUp]
        public void SetUp()
        {
            world = Generator.Create(4, 96);
            run = new Run(world);
            siege = new Siege(run);
            middle = new Cell(48, world.SizeY - 20, 48);
            for (int y = -3; y < 0; y++)
            for (int z = -20; z <= 20; z++)
            for (int x = -20; x <= 20; x++) world.Set(middle + new Cell(x, y, z), y == -3 ? Block.Bedrock : Block.Stone);
            body = new Body(world, middle + new Cell(0, 0, -15));
            siege.Skip(Siege.DayLength * 1.2f);
            foreach (Block block in new[] { Block.Door, Block.Hatch, Block.Lever, Block.Plate, Block.Cord, Block.Rail, Block.Cart, Block.Keg, Block.Spikes, Block.Turret, Block.Pump }) run.Give(block, 99);
        }

        Cell At(int x, int z, int y = 0) => middle + new Cell(x, y, z);
        void Lay(Block block, params Cell[] cells)
        {
            foreach (Cell c in cells) Assert.That(run.Place(c, block, body.Feet), Is.True, $"{block} at {c}");
        }
        Cell[] Row(int from, int to, int z) => Enumerable.Range(from, to - from + 1).Select(x => At(x, z)).ToArray();

        Enemy Put(EnemyKind kind, Cell at)
        {
            EnemyInfo info = EnemyInfo.Of(kind);
            var enemy = new Enemy(kind, new Body(world, at, info.HalfWidth, info.Height));
            siege.Put(enemy);
            return enemy;
        }

        Dictionary<SiegeEvent, int> Pass(float seconds, Func<bool> until = null, Action each = null)
        {
            var seen = new Dictionary<SiegeEvent, int>();
            foreach (SiegeEvent what in Enum.GetValues(typeof(SiegeEvent))) seen[what] = 0;
            for (float t = 0f; t < seconds && (until == null || !until()); t += Tick)
            {
                run.Rest(100f, 0f);
                each?.Invoke();
                run.Tick(Tick, body.Feet);
                siege.Tick(Tick, body);
                foreach (var e in siege.Events) seen[e.what]++;
            }
            return seen;
        }

        void Reload()
        {
            Save save = Save.FromBytes(new Save { Run = run, Body = body, Siege = siege }.ToBytes());
            (run, body, siege, world) = (save.Run, save.Body, save.Siege, save.Run.World);
        }

        [Test]
        public void ADoorIsTwoHighAndTurnsByHand()
        {
            Lay(Block.Door, At(0, 0));
            Assert.That((world.Get(At(0, 0)), world.Get(At(0, 0, 1))), Is.EqualTo((Block.Door, Block.DoorTop)));
            Assert.That(world.IsSolid(At(0, 0)) && world.IsSolid(At(0, 0, 1)), Is.True);
            Assert.That(siege.Turn(At(0, 0, 1)), Is.True);
            Assert.That((world.Get(At(0, 0)), world.Get(At(0, 0, 1))), Is.EqualTo((Block.OpenDoor, Block.OpenDoorTop)));
            Assert.That(siege.Turn(At(0, 0)), Is.True);
            Pass(0.2f);
            Assert.That(world.Get(At(0, 0, 1)), Is.EqualTo(Block.DoorTop));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(-1)]
        public void ATakenDoorComesBackWhole(int height)
        {
            Lay(Block.Door, At(0, 0));
            int doors = run.Count(Block.Door);
            Cell c = At(0, 0, height);
            for (int i = 0; i < 100 && !run.Mine(c, 0.1f); i++) { }
            Assert.That(world.Get(At(0, 0)), Is.EqualTo(Block.Air));
            Assert.That(world.Get(At(0, 0, 1)), Is.EqualTo(Block.Air));
            Assert.That(run.Count(Block.Door), Is.EqualTo(doors + 1));
        }

        [Test]
        public void ADoorNeedsRoomAndGround()
        {
            world.Set(At(0, 0, 1), Block.Stone);
            Assert.That(run.Place(At(0, 0), Block.Door, body.Feet), Is.False);
            // Aimed at the upper half of a wall it still stands on the ground.
            world.Set(At(1, 1, 1), Block.Stone);
            Lay(Block.Door, At(1, 0, 1));
            Assert.That(world.Get(At(1, 0)), Is.EqualTo(Block.Door));
            Lay(Block.Hatch, At(5, 5));
            Assert.That(run.Place(At(5, 5, 1), Block.Cord, body.Feet), Is.False);
        }

        [Test]
        public void ADoorWaitsUntilTheWayIsFree()
        {
            Lay(Block.Door, At(0, 0));
            siege.Turn(At(0, 0));
            body.MoveTo(At(0, 0));
            siege.Turn(At(0, 0));
            Pass(1f);
            Assert.That(world.Get(At(0, 0)), Is.EqualTo(Block.OpenDoor));
            body.MoveTo(At(0, -3));
            Pass(0.2f);
            Assert.That(world.Get(At(0, 0)), Is.EqualTo(Block.Door));
        }

        [Test]
        public void ALeverOpensAWholeGateAlongTheCord()
        {
            Lay(Block.Lever, At(0, 0));
            // The cord climbs a step on its way.
            world.Set(At(3, 0), Block.Stone);
            Lay(Block.Cord, At(1, 0), At(2, 0), At(3, 0, 1), At(4, 0));
            Lay(Block.Door, At(5, 0), At(5, 1), At(5, 2));
            Lay(Block.Door, At(9, 0));
            Pass(0.1f);
            Assert.That(siege.IsLinked(At(5, 2, 1)), Is.True);
            Assert.That(siege.IsLinked(At(9, 0)), Is.False);
            siege.Turn(At(0, 0));
            Assert.That(Pass(0.1f)[SiegeEvent.DoorOpens], Is.EqualTo(3));
            Assert.That(siege.IsLive(At(4, 0)), Is.True);
            Assert.That(world.Get(At(9, 0)), Is.EqualTo(Block.Door));
            siege.Turn(At(0, 0));
            Assert.That(Pass(0.2f)[SiegeEvent.DoorCloses], Is.EqualTo(3));
        }

        [Test]
        public void AGateOnAnyOfTwoLeversStaysOpenUntilBothAreOff()
        {
            Lay(Block.Lever, At(-1, 0), At(1, 0));
            Lay(Block.Door, At(0, 0));
            siege.Turn(At(-1, 0));
            siege.Turn(At(1, 0));
            Pass(0.1f);
            siege.Turn(At(1, 0));
            Pass(0.3f);
            Assert.That(world.Get(At(0, 0)), Is.EqualTo(Block.OpenDoor));
            siege.Turn(At(-1, 0));
            Pass(0.3f);
            Assert.That(world.Get(At(0, 0)), Is.EqualTo(Block.Door));
        }

        [Test]
        public void APlateFeelsThePlayerUntilItIsSetToEnemies()
        {
            Lay(Block.Plate, At(0, 0));
            Lay(Block.Door, At(1, 0));
            body.MoveTo(At(0, 0));
            Assert.That(Pass(0.5f)[SiegeEvent.PlateDown], Is.EqualTo(1));
            Assert.That(world.Get(At(1, 0)), Is.EqualTo(Block.OpenDoor));
            siege.Turn(At(0, 0));
            Pass(1f);
            Assert.That(world.Get(At(1, 0)), Is.EqualTo(Block.Door));
            body.MoveTo(At(0, -15));
            Put(EnemyKind.Crawler, At(0, 0));
            Pass(0.1f);
            Assert.That(world.Get(At(1, 0)), Is.EqualTo(Block.OpenDoor));
        }

        [Test]
        public void AHatchDropsWhoeverStandsOnIt()
        {
            for (int y = -3; y < 0; y++)
            for (int x = 1; x <= 3; x++)
            for (int z = -1; z <= 1; z++) world.Set(At(x, z, y), y == -3 ? Block.Bedrock : Block.Air);
            for (int x = 1; x <= 3; x++)
            for (int z = -1; z <= 1; z++) Lay(Block.Hatch, At(x, z, -1));
            Lay(Block.Lever, At(0, 0));
            Enemy brute = Put(EnemyKind.Brute, At(2, 0));
            Pass(0.1f);
            Assert.That(brute.Body.Feet.Y, Is.EqualTo(middle.Y));
            siege.Turn(At(0, 0));
            Assert.That(Pass(1f)[SiegeEvent.HatchOpens], Is.EqualTo(9));
            Assert.That(brute.Body.Feet.Y, Is.EqualTo(middle.Y - 2));
        }

        [Test]
        public void SpikesOnACordHideAndRiseWithForce()
        {
            Lay(Block.Lever, At(0, 0));
            Lay(Block.Cord, At(1, 0));
            Lay(Block.Spikes, At(2, 0), At(3, 0));
            Pass(0.1f);
            Assert.That(siege.Hidden(At(3, 0)), Is.True);
            Enemy brute = Put(EnemyKind.Brute, At(2, 0));
            float full = brute.Health;
            siege.Tick(Tick, body);
            Assert.That(brute.Health, Is.EqualTo(full));
            brute.Body.MoveTo(At(2, 0));
            siege.Turn(At(0, 0));
            siege.Tick(Tick, body);
            Assert.That(brute.Health, Is.EqualTo(full - 2f * Siege.SpikeDamage));
            Assert.That(siege.Hidden(At(2, 0)), Is.False);
        }

        [Test]
        public void TheHordeDoesNotGoRoundWhatItCannotSee()
        {
            // A corridor of spikes with a longer way round it.
            for (int x = -6; x <= 6; x++)
                if (x != 0 && x != 5) for (int y = 0; y < 3; y++) world.Set(At(x, 0, y), Block.Bedrock);
            foreach (int x in new[] { -7, 7 }) for (int z = -8; z <= 8; z++) for (int y = 0; y < 3; y++) world.Set(At(x, z, y), Block.Bedrock);
            Lay(Block.Spikes, At(0, 0));
            body.MoveTo(At(0, -5));
            siege.Teach(Way.Spikes, 3);
            siege.Prepare(new List<EnemyKind>());
            bool Pricked()
            {
                Enemy crawler = Put(EnemyKind.Crawler, At(0, 7));
                bool through = false;
                Pass(0.05f);
                crawler.Body.MoveTo(At(0, 7));
                Pass(4f, () => crawler.Health <= 0f, () => through |= crawler.Body.Feet.Equals(At(0, 0)));
                crawler.Health = 0f;
                Pass(0.1f);
                return through;
            }
            Pricked();
            Assert.That(Pricked(), Is.False);
            Lay(Block.Lever, At(0, 1));
            Pricked();
            Assert.That(Pricked(), Is.True);
        }

        [Test]
        public void AKegOnACordWaitsForTheSignal()
        {
            Lay(Block.Keg, At(3, 0));
            Lay(Block.Cord, At(2, 0));
            Lay(Block.Lever, At(1, 0));
            Pass(0.1f);
            Enemy brute = Put(EnemyKind.Brute, At(4, 0));
            Assert.That(Pass(0.3f, null, () => brute.Body.MoveTo(At(4, 1)))[SiegeEvent.KegHisses], Is.Zero);
            siege.Turn(At(1, 0));
            Assert.That(Pass(1f, null, () => brute.Body.MoveTo(At(4, 1)))[SiegeEvent.KegBlows], Is.EqualTo(1));
            Assert.That(brute.Health, Is.LessThan(60f));
        }

        [Test]
        public void ATurretAndAPumpOnACordObey()
        {
            Lay(Block.Turret, At(3, 0));
            Lay(Block.Pump, At(1, 0));
            Lay(Block.Lever, At(2, 0));
            for (int z = 1; z <= 3; z++) world.SetWater(At(1, z), 8);
            Enemy brute = Put(EnemyKind.Brute, At(8, 0));
            Assert.That(Pass(3f, null, () => brute.Body.MoveTo(At(8, 0)))[SiegeEvent.HelperShoots], Is.Zero);
            Assert.That(run.Fluids.Pumps[0].Working, Is.False);
            world.SetWater(At(1, 1), 8);
            siege.Turn(At(2, 0));
            bool worked = false;
            Assert.That(Pass(3f, null, () =>
            {
                brute.Body.MoveTo(At(8, 0));
                worked |= run.Fluids.Pumps[0].Working;
            })[SiegeEvent.HelperShoots], Is.GreaterThan(0));
            Assert.That(worked, Is.True);
        }

        [Test]
        public void ASluiceLetsWaterThrough()
        {
            for (int x = 0; x <= 6; x++)
            for (int z = -1; z <= 1; z++)
            for (int y = 0; y < 2; y++)
                if (x == 0 || x == 6 || z != 0) world.Set(At(x, z, y), Block.Stone);
            Lay(Block.Door, At(3, 0));
            foreach (int x in new[] { 1, 2 }) for (int y = 0; y < 2; y++) world.SetWater(At(x, 0, y), 8);
            Pass(2f);
            Assert.That(world.Water(At(4, 0)), Is.Zero);
            siege.Turn(At(3, 0));
            Pass(2f);
            Assert.That(world.Water(At(5, 0)), Is.GreaterThan(2));
        }

        [Test]
        public void WhatStoodOnLostGroundIsGone()
        {
            Lay(Block.Cord, At(0, 0));
            Lay(Block.Door, At(1, 0));
            world.Set(At(0, 0, -1), Block.Air);
            world.Set(At(1, 0, -1), Block.Air);
            Pass(0.1f);
            Assert.That(world.Get(At(0, 0)), Is.EqualTo(Block.Air));
            Assert.That(world.Get(At(1, 0)), Is.EqualTo(Block.Air));
            Assert.That(world.Get(At(1, 0, 1)), Is.EqualTo(Block.Air));
            // Half a door blown away takes the other half along.
            Lay(Block.Door, At(5, 0));
            world.Set(At(5, 0), Block.Air);
            Pass(0.1f);
            Assert.That(world.Get(At(5, 0, 1)), Is.EqualTo(Block.Air));
        }

        [Test]
        public void NothingRestsOnAGate()
        {
            Lay(Block.Door, At(0, 0));
            world.Set(At(0, 0, 2), Block.Stone);
            Assert.That(run.CaveIn.IsHeld(At(0, 0, 2)), Is.False);
            world.Set(At(1, 0, 2), Block.Stone);
            for (int y = 0; y < 2; y++) world.Set(At(1, 0, y), Block.Stone);
            Assert.That(run.CaveIn.IsHeld(At(0, 0, 2)), Is.True);
        }

        // Carts.

        Cart Track(int length, int z = 0)
        {
            Lay(Block.Rail, Row(0, length - 1, z));
            Assert.That(siege.PutCart(At(0, z), 1f, 0f), Is.True);
            return siege.Carts[siege.Carts.Count - 1];
        }

        [Test]
        public void TheRiderDrivesBrakesAndGetsOff()
        {
            Cart cart = Track(20);
            Assert.That(siege.Board(cart, body), Is.True);
            Pass(1.5f, null, () => siege.Drive(1f, 0f));
            Assert.That(cart.Speed, Is.GreaterThan(6.2f));
            Assert.That(body.X, Is.EqualTo(cart.X));
            float there = cart.X;
            Pass(1.5f, null, () => siege.Drive(-1f, 0f));
            Assert.That(cart.X, Is.LessThan(there + 3f));
            Assert.That(cart.FaceX, Is.EqualTo(-1f));
            Pass(3f, null, () => siege.Drive(1f, 0f));
            Pass(6f, () => cart.Speed == 0f);
            Assert.That(cart.Cell, Is.EqualTo(At(19, 0)));
            siege.Leave(body);
            Assert.That(siege.Riding, Is.Null);
            Assert.That(world.IsSolid(body.Feet), Is.False);
            Assert.That(body.Feet, Is.Not.EqualTo(cart.Cell));
        }

        [Test]
        public void RailsTurnClimbAndFork()
        {
            // Along X, up a step, then a corner; at the fork the rider chooses.
            for (int x = 4; x <= 8; x++) for (int z = -4; z <= 4; z++) world.Set(At(x, z), Block.Stone);
            Lay(Block.Rail, Row(0, 3, 0));
            Lay(Block.Rail, At(4, 0, 1), At(5, 0, 1), At(6, 0, 1), At(6, 1, 1), At(6, 2, 1), At(6, -1, 1), At(6, -2, 1));
            siege.PutCart(At(0, 0), 1f, 0f);
            Cart cart = siege.Carts[0];
            siege.Board(cart, body);
            Pass(8f, () => cart.Cell.Equals(At(6, -2, 1)), () => siege.Drive(cart.X < At(5, 0).X + 0.9f ? 1f : 0f, cart.X < At(5, 0).X + 0.9f ? 0f : -1f));
            Assert.That(cart.Cell, Is.EqualTo(At(6, -2, 1)));
            Assert.That(cart.Y, Is.EqualTo(middle.Y + 1f));
        }

        [Test]
        public void ARailWithASignalDrivesAndOneWithoutStops()
        {
            Cart cart = Track(16);
            Lay(Block.Lever, At(0, 1), At(9, 1));
            Pass(1f);
            Assert.That(cart.Speed, Is.Zero);
            siege.Turn(At(0, 1));
            Pass(6f, () => cart.Speed == 0f && cart.Cell.X > middle.X);
            Assert.That(cart.Cell, Is.EqualTo(At(9, 0)));
            siege.Turn(At(9, 1));
            Pass(6f, () => cart.Speed == 0f && cart.Cell.X > middle.X + 9);
            Assert.That(cart.Cell, Is.EqualTo(At(15, 0)));
        }

        [Test]
        public void AFastCartRunsEnemiesOver()
        {
            Cart cart = Track(20);
            Enemy spitter = Put(EnemyKind.Spitter, At(12, 0));
            Lay(Block.Lever, At(0, 1));
            siege.Turn(At(0, 1));
            var seen = Pass(3f, () => spitter.Health <= 0f, () => spitter.Body.MoveTo(At(12, 0)));
            Assert.That(seen[SiegeEvent.CartRams], Is.GreaterThan(0));
            Assert.That(spitter.Health, Is.LessThan(5f));
        }

        [Test]
        public void AKegOnWheelsGoesOffAtTheFirstEnemy()
        {
            Cart cart = Track(20);
            int kegs = run.Count(Block.Keg);
            Assert.That(siege.Load(cart), Is.True);
            Assert.That(run.Count(Block.Keg), Is.EqualTo(kegs - 1));
            Assert.That(siege.Board(cart, body), Is.False);
            Enemy brute = Put(EnemyKind.Brute, At(12, 0));
            siege.Shove(cart, 1f, 0f);
            var seen = Pass(5f, () => siege.Carts.Count == 0, () => brute.Body.MoveTo(At(12, 0)));
            Assert.That(seen[SiegeEvent.KegBlows], Is.EqualTo(1));
            Assert.That(brute.Health, Is.LessThan(65f));
        }

        [Test]
        public void ACartPassesAnOpenDoorOnly()
        {
            Lay(Block.Rail, Row(0, 5, 0));
            Lay(Block.Door, At(6, 0));
            Lay(Block.Rail, Row(7, 12, 0));
            siege.PutCart(At(0, 0), 1f, 0f);
            Cart cart = siege.Carts[0];
            siege.Shove(cart, 1f, 0f);
            Pass(4f, () => cart.Speed == 0f);
            Assert.That(cart.Cell, Is.EqualTo(At(5, 0)));
            siege.Turn(At(6, 0));
            siege.Shove(cart, 1f, 0f);
            Pass(6f, () => cart.Speed == 0f);
            Assert.That(cart.Cell.X, Is.GreaterThan(middle.X + 7));
        }

        [Test]
        public void ACartPushesTheOneBeforeIt()
        {
            Cart first = Track(20);
            Pass(0.1f);
            siege.Shove(first, 1f, 0f);
            Pass(1.5f);
            Assert.That(siege.PutCart(At(0, 0), 1f, 0f), Is.True);
            Pass(20f, () => first.Speed == 0f);
            Cell at = first.Cell;
            Cart second = siege.Carts[1];
            siege.Shove(second, 1f, 0f);
            Pass(6f);
            Assert.That(first.X, Is.GreaterThan(second.X + 0.9f));
            Assert.That(first.X, Is.LessThan(At(20, 0).X));
        }

        [Test]
        public void TakingTheRailTakesTheCart()
        {
            Track(3);
            int carts = run.Count(Block.Cart);
            siege.Load(siege.Carts[0]);
            int kegs = run.Count(Block.Keg);
            for (int i = 0; i < 20 && !run.Mine(At(0, 0), 0.1f); i++) { }
            Pass(0.1f);
            Assert.That(siege.Carts, Is.Empty);
            Assert.That((run.Count(Block.Cart), run.Count(Block.Keg)), Is.EqualTo((carts + 1, kegs + 1)));
        }

        [Test]
        public void MachinesOutliveASave()
        {
            Cart cart = Track(20);
            Lay(Block.Lever, At(0, 4));
            Lay(Block.Keg, At(1, 4));
            Lay(Block.Door, At(0, 5));
            siege.Turn(At(0, 4));
            Pass(0.1f);
            // It has blown up by then; a new one is not lit by a signal that was there before.
            Pass(1f);
            siege.Board(cart, body);
            Pass(1f, null, () => siege.Drive(1f, 0f));
            float x = cart.X, speed = cart.Speed;
            siege.Turn(At(0, 5));
            siege.Turn(At(0, 5));
            Reload();
            cart = siege.Carts[0];
            Assert.That((cart.X, cart.Speed, siege.Riding == cart), Is.EqualTo((x, speed, true)));
            var seen = Pass(2f);
            Assert.That(cart.X, Is.GreaterThan(x + 3f));
            Assert.That(seen[SiegeEvent.KegHisses], Is.Zero);
            Assert.That(world.Get(At(0, 5)), Is.EqualTo(Block.Door), "It was about to close");
        }

        [Test]
        public void ASettlerOpensTheDoorAndShutsIt()
        {
            Cell hearth = world.Hearth;
            siege.Skip(Siege.DayLength * 0.2f);
            Site gnome = world.Sites.Find(s => s.Kind == SiteKind.Gnome);
            Assert.That(siege.Rescue(gnome), Is.True);
            Helper helper = siege.Helpers[0];
            Pass(0.2f);
            // Walled in at his post, with a door as the only way out.
            Cell post = helper.At;
            Cell door = post + new Cell(0, 0, 1);
            foreach (Cell side in Cell.Sideways)
                for (int y = 0; y < 3; y++) world.Set(post + side + new Cell(0, y, 0), Block.Planks);
            world.Set(door.Up.Up, Block.Air);
            world.Set(door, Block.Door);
            world.Set(door.Up, Block.DoorTop);
            for (int y = 0; y < 3; y++) world.Set(door + new Cell(0, y, 1), Block.Air);
            world.Set(door.Down, Block.Stone);
            world.Set(door + new Cell(0, -1, 1), Block.Stone);
            siege.Assign(helper, Job.Miner);
            bool opened = false;
            Pass(60f, () => opened && Generator.Between(helper.At, post) > 3f, () => opened |= world.Get(door) == Block.OpenDoor);
            Assert.That(opened, Is.True);
            Pass(3f, () => world.Get(door) == Block.Door);
            Assert.That(world.Get(door), Is.EqualTo(Block.Door));
        }

        [TestCase(Recipe.Door, Block.Door, 1)]
        [TestCase(Recipe.Hatches, Block.Hatch, 2)]
        [TestCase(Recipe.Lever, Block.Lever, 1)]
        [TestCase(Recipe.Plates, Block.Plate, 2)]
        [TestCase(Recipe.Cord, Block.Cord, 12)]
        [TestCase(Recipe.Rails, Block.Rail, 16)]
        [TestCase(Recipe.Cart, Block.Cart, 1)]
        public void MachinesAreMade(Recipe recipe, Block block, int count)
        {
            Assert.That(run.Craft(recipe), Is.False);
            foreach (Block item in new[] { Block.Iron, Block.Timber, Block.Stone }) run.Give(item, 4);
            int before = run.Count(block);
            Assert.That(run.Craft(recipe), Is.True);
            Assert.That(run.Count(block), Is.EqualTo(before + count));
            Assert.That(new[] { Block.Iron, Block.Timber, Block.Stone, Block.Air }.All(i => run.Count(i) >= 0), Is.True);
        }

        [Test]
        public void OldMinesHaveRailsAndACartAtTheEnd()
        {
            World land = Generator.Create(7);
            var chests = Enumerable.Range(0, land.CellCount).Where(i => land.Get(land.CellAt(i)) == Block.Chest).Select(land.CellAt)
                .Where(c => Cell.Sideways.Any(s => land.Get(c + s) == Block.Rail)).ToList();
            Assert.That(chests, Is.Not.Empty);
            var life = new Run(land);
            for (int i = 0; i < 100 && !life.Mine(chests[0], 0.1f); i++) { }
            Assert.That(life.Count(Block.Cart), Is.EqualTo(1));
        }
    }
}
