using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class SitesTests
    {
        const float Tick = 0.05f;

        World world;
        Run run;
        Siege siege;
        Body body;

        [SetUp]
        public void SetUp()
        {
            world = Generator.Create(11, 160);
            run = new Run(world);
            siege = new Siege(run);
            body = new Body(world, Generator.SpawnCell(world));
        }

        Site Find(SiteKind kind, Layer layer = Layer.Surface) =>
            world.AllSites.First(s => s.Kind == kind && (layer == Layer.Surface || Generator.LayerAt(world, s.Cell.Y) == layer));

        void Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Tick)
            {
                run.Tick(Tick, body.Feet);
                siege.Tick(Tick, body);
            }
        }

        Save Reloaded() => Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());

        [Test]
        public void EveryMineHasAllKindsNearTheCampAndSpreadOut()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                World mine = Generator.Create(seed);
                IReadOnlyList<Site> sites = mine.AllSites;
                Assert.That(sites.Count, Is.EqualTo(Generator.MostSites), $"seed {seed}");
                Assert.That(sites.Take(3).Select(s => s.Kind).Distinct().Count(), Is.EqualTo(3));
                foreach (Site site in sites)
                {
                    Assert.That(mine.Get(site.Cell), Is.EqualTo(Block.Site));
                    Assert.That(Generator.Between(site.Cell, mine.Heart), Is.GreaterThan(Siege.LeaveReach));
                    Assert.That(sites.All(o => o == site || Generator.Between(o.Cell, site.Cell) >= 16f));
                    float x = site.Cell.X - mine.Hearth.X, z = site.Cell.Z - mine.Hearth.Z;
                    Assert.That(Math.Sqrt(x * x + z * z), Is.LessThan(61));
                }
                Assert.That(Generator.Create(seed).AllSites.Select(s => (s.Kind, s.Cell)), Is.EqualTo(sites.Select(s => (s.Kind, s.Cell))));
            }
        }

        [Test]
        public void RoomsStandWhenSomeoneDigsIn()
        {
            foreach (int seed in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
            {
                World mine = Generator.Create(seed, 128);
                var cave = new CaveIn(mine);
                foreach (Site site in mine.AllSites.Where(s => s.Kind != SiteKind.Gnome))
                {
                    int reach = site.Kind == SiteKind.Trader ? 2 : 3, height = reach + 1;
                    var falls = new List<Fall>();
                    // A way in through each wall, two blocks high.
                    foreach (Cell side in Cell.Sideways)
                    for (int away = reach + 1; away < reach + 3; away++)
                    {
                        Cell c = site.Cell + new Cell(side.X * away, 0, side.Z * away);
                        mine.Set(c.Up, Block.Air);
                        mine.Set(c, Block.Air);
                    }
                    for (float t = 0f; t < 6f; t += Tick) cave.Tick(Tick, falls);
                    for (int z = -reach; z <= reach; z++)
                    for (int x = -reach; x <= reach; x++)
                        Assert.That(mine.Get(site.Cell + new Cell(x, height, z)), Is.EqualTo(Block.Timber), $"seed {seed}, roof of {site.Kind} at {site.Cell}");
                }
            }
        }

        [Test]
        public void ASiteIsHeardOnceAndOnlyUnderground()
        {
            Wait(0.2f);
            Assert.That(siege.Nearby(body), Is.Null);
            Site site = Find(SiteKind.Trader);
            body.MoveTo(site.Cell + new Cell(1, 0, 1));
            siege.Tick(Tick, body);
            Assert.That(siege.Events.Count(e => e.what == SiegeEvent.SiteHeard), Is.EqualTo(1));
            Assert.That(siege.Nearby(body), Is.SameAs(site));
            Assert.That(siege.SiteAt(site.Cell), Is.SameAs(site));
            siege.Tick(Tick, body);
            Assert.That(siege.Events, Is.Empty);
            Assert.That(run.CanMine(Block.Site), Is.False);
            Assert.That(run.Blast(site.Cell), Is.False);
        }

        [Test]
        public void ATraderSellsEachThingOnceAndLeaves()
        {
            Site site = Find(SiteKind.Trader);
            List<Deal> deals = siege.Deals(site);
            Assert.That(deals.Count, Is.EqualTo(3));
            Assert.That(deals[0], Is.EqualTo(Deal.Secret));
            Assert.That(siege.Buy(site, Deal.Secret), Is.False, "nothing to pay with");
            var (what, count) = siege.Price(site, Deal.Secret);
            run.Give(what, count);
            int owed = siege.Owed;
            Assert.That(siege.Buy(site, Deal.Secret), Is.True);
            Assert.That(run.Count(what), Is.Zero);
            Assert.That(siege.Owed, Is.EqualTo(owed + 1));
            run.Give(what, count);
            Assert.That(siege.Buy(site, Deal.Secret), Is.False, "only once");
            run.Give(what, -count);

            Save saved = Reloaded();
            Assert.That(saved.Siege.Owed, Is.EqualTo(owed + 1));
            Site same = saved.Run.World.AllSites.First(s => s.Cell.Equals(site.Cell));
            Assert.That(saved.Siege.Deals(same), Is.EqualTo(siege.Deals(site)));

            run.Damage(50f);
            foreach (Deal deal in siege.Deals(site))
            {
                (what, count) = siege.Price(site, deal);
                run.Give(what, count);
                Assert.That(siege.Buy(site, deal), Is.True, deal.ToString());
            }
            Assert.That(site.State, Is.EqualTo(SiteState.Done));
            Assert.That(world.Get(site.Cell), Is.EqualTo(Block.Air));
        }

        [Test]
        public void EveryDealGivesWhatItSays()
        {
            foreach (World mine in Enumerable.Range(1, 5).Select(s => Generator.Create(s, 160)))
            {
                var r = new Run(mine);
                var s = new Siege(r);
                foreach (Site site in mine.AllSites.Where(t => t.Kind == SiteKind.Trader))
                foreach (Deal deal in s.Deals(site))
                {
                    r.Damage(20f);
                    var (what, count) = s.Price(site, deal);
                    r.Give(what, count);
                    int iron = r.Count(Block.Iron), crystals = r.Count(Block.Crystal), torches = r.Count(Block.Torch);
                    Assert.That(s.Buy(site, deal), Is.True);
                    if (deal == Deal.Iron) Assert.That(r.Count(Block.Iron), Is.EqualTo(iron + 4));
                    if (deal == Deal.Crystals) Assert.That(r.Count(Block.Crystal), Is.EqualTo(crystals + 3));
                    if (deal == Deal.Supplies) Assert.That(r.Count(Block.Torch), Is.EqualTo(torches + 8));
                    if (deal == Deal.Healing) Assert.That(r.Health, Is.EqualTo(r.HealthLimit));
                    r.Rest(100f, 0f);
                }
            }
        }

        [Test]
        public void ARescuedGnomeShootsDuringASiege()
        {
            Site site = Find(SiteKind.Gnome);
            Assert.That(siege.Rescue(site), Is.True);
            Assert.That(siege.Rescue(site), Is.False);
            Assert.That(world.Get(site.Cell), Is.EqualTo(Block.Air));
            siege = Reloaded().Siege;
            Assert.That(siege.Helpers.Count, Is.EqualTo(1));

            // The player hides in a hole and does nothing: every hurt comes from the gnome.
            Save saved = Reloaded();
            (run, siege, world) = (saved.Run, saved.Siege, saved.Run.World);
            siege.Rescue(world.AllSites.Last(s => s.Kind == SiteKind.Gnome && s.State != SiteState.Done));
            Assert.That(siege.Helpers.Count, Is.EqualTo(2));
            var hole = new Cell(20, 40, 20);
            world.Set(hole, Block.Air);
            world.Set(hole.Up, Block.Air);
            body = new Body(world, hole);
            siege.Begin();
            int shots = 0, hurts = 0, dead = 0;
            for (float t = 0f; t < 70f && siege.Attacked; t += Tick)
            {
                siege.Tick(Tick, body);
                shots += siege.Events.Count(e => e.what == SiegeEvent.HelperShoots);
                hurts += siege.Events.Count(e => e.what == SiegeEvent.EnemyHurt);
                dead += siege.Events.Count(e => e.what == SiegeEvent.EnemyDies);
            }
            Assert.That(shots, Is.GreaterThan(10));
            Assert.That(hurts, Is.GreaterThan(shots * 0.6f), "most arrows hit");
            Assert.That(dead, Is.GreaterThan(1));
        }

        [Test]
        public void AChestOpensForBlood()
        {
            Site site = Find(SiteKind.Chest);
            run.Damage(60f);
            Assert.That(siege.Bleed(site), Is.False, "it would kill");
            run.Rest(100f, 0f);
            Assert.That(siege.Bleed(site), Is.True);
            Assert.That(run.Health, Is.EqualTo(55f));
            Assert.That(run.Count(Block.Iron), Is.EqualTo(siege.Loot(site).iron));
            Assert.That(run.Found, Is.Zero);
            Assert.That(siege.Bleed(site), Is.False);
        }

        [TestCase(Layer.Roots)]
        [TestCase(Layer.Stone)]
        [TestCase(Layer.Crystal)]
        public void AChestOpensAfterAFight(Layer layer)
        {
            Site site = null;
            for (int seed = 1; site == null; seed++)
            {
                world = Generator.Create(seed, 160);
                site = world.AllSites.FirstOrDefault(s => s.Kind == SiteKind.Chest && Generator.LayerAt(world, s.Cell.Y) == layer);
            }
            run = new Run(world);
            siege = new Siege(run);
            body = new Body(world, site.Cell + new Cell(0, 0, -3));
            // Someone this deep has already made a better sword.
            int tier = layer == Layer.Roots ? 0 : 1;
            if (tier > 0)
            {
                run.Give(Block.Iron, 4);
                run.Give(Block.Timber, 1);
                Assert.That(run.Craft(Recipe.IronWeapon), Is.True);
            }
            Assert.That(siege.Challenge(site, body), Is.True);
            Assert.That(siege.Enemies.Count, Is.EqualTo(Siege.Guests(layer).Count));
            Assert.That(siege.Left, Is.Zero, "they are not a part of a siege");
            Assert.That(siege.Bleed(site), Is.False);
            Assert.That(Reloaded().Siege.Enemies, Is.Empty);
            Assert.That(Reloaded().Siege.SiteAt(site.Cell).State, Is.EqualTo(SiteState.Waiting));
            float time = 0f;
            for (; time < 90f && site.State == SiteState.Fighting && run.State == RunState.Playing; time += Tick)
            {
                Enemy near = siege.Enemies.OrderBy(e => Math.Abs(e.Body.X - body.X) + Math.Abs(e.Body.Z - body.Z)).First();
                float x = near.Body.X - body.X, y = near.MiddleY - body.Y - Body.EyeHeight, z = near.Body.Z - body.Z;
                float length = (float)Math.Sqrt(x * x + y * y + z * z);
                siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, x / length, y / length, z / length);
                if (length < 3f) siege.Special(body, 0f, 0f, 1f);
                if (length > 2.5f) body.Step(x / length * 4f, z / length * 4f, time % 1f < 0.1f, Tick);
                siege.Tick(Tick, body);
            }
            TestContext.Progress.WriteLine($"{layer}: {time:0} s, health left {run.Health:0}");
            Assert.That(site.State, Is.EqualTo(SiteState.Done), $"health {run.Health}, enemies {siege.Enemies.Count}");
            Assert.That(run.Found, Is.EqualTo(siege.Loot(site).shards));
            Assert.That(Reloaded().Run.Found, Is.EqualTo(run.Found));
        }

        [Test]
        public void LeavingAFightClosesTheChestAgain()
        {
            Site site = Find(SiteKind.Chest);
            body.MoveTo(site.Cell + new Cell(0, 0, -3));
            siege.Challenge(site, body);
            Wait(1f);
            Assert.That(siege.Enemies, Is.Not.Empty);
            body.MoveTo(Generator.SpawnCell(world));
            body.MoveTo(new Cell(8, 60, 8));
            siege.Tick(Tick, body);
            Assert.That(siege.Enemies, Is.Empty);
            Assert.That(siege.Ambush, Is.Null);
            Assert.That(site.State, Is.EqualTo(SiteState.Waiting));
            Assert.That(run.Found, Is.Zero);
        }
    }
}
