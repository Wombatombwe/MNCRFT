using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class ConductorTests
    {
        const float Tick = 0.05f;
        Conductor conductor;

        [SetUp]
        public void SetUp() => conductor = new Conductor(1);

        void Pass(float seconds, Tune wanted, float heat = 0f)
        {
            for (float t = 0f; t < seconds; t += Tick) conductor.Tick(Tick, wanted, heat, false);
        }

        /// <summary>Seconds until the music becomes this, or 999.</summary>
        float Until(Tune now, Tune wanted)
        {
            for (float t = 0f; t < 200f; t += Tick)
            {
                if (conductor.Now == now) return t;
                conductor.Tick(Tick, wanted, 0f, false);
            }
            return 999f;
        }

        [Test]
        public void CalmMusicEndsRestsAndTakesTurns()
        {
            Assert.That(Until(Tune.Stone, Tune.Stone), Is.LessThan(2f));
            var takes = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                takes.Add(conductor.Take);
                Pass(80f, Tune.Stone);
                Assert.That(conductor.Now, Is.EqualTo(Tune.Stone));
                conductor.Tick(Tick, Tune.Stone, 0f, true);
                Assert.That(conductor.Now, Is.EqualTo(Tune.None));
                Assert.That(Until(Tune.Stone, Tune.Stone), Is.InRange(Conductor.LeastRest - 1f, Conductor.MostRest + 1f));
            }
            Assert.That(takes[0], Is.Not.EqualTo(takes[1]));
            Assert.That(takes[2], Is.EqualTo(takes[0]));
            Assert.That(takes, Is.All.InRange(1, Conductor.Takes));
        }

        [Test]
        public void ABorderCrossedForAMomentChangesNothing()
        {
            Pass(10f, Tune.Roots);
            for (int i = 0; i < 5; i++)
            {
                Pass(4f, Tune.Stone);
                Assert.That(conductor.Now, Is.EqualTo(Tune.Roots));
                Pass(1f, Tune.Roots);
            }
            Assert.That(Until(Tune.Stone, Tune.Stone), Is.InRange(6f, 10f));
        }

        [Test]
        public void ANewLayerDoesNotWaitForTheWholeSilence()
        {
            Pass(10f, Tune.Roots);
            conductor.Tick(Tick, Tune.Roots, 0f, true);
            Assert.That(Until(Tune.Stone, Tune.Stone), Is.InRange(6f, 10f));
        }

        [Test]
        public void AFightStartsAtOnceAndEndsInSilence()
        {
            Pass(10f, Tune.Surface);
            conductor.Tick(Tick, Tune.Siege, 0f, false);
            Assert.That(conductor.Now, Is.EqualTo(Tune.Siege));
            // A step into the cellar and back.
            Pass(2f, Tune.Roots);
            Pass(1f, Tune.Siege);
            Assert.That(conductor.Now, Is.EqualTo(Tune.Siege));
            Pass(3.2f, Tune.Surface);
            Assert.That(conductor.Now, Is.EqualTo(Tune.None));
            Assert.That(Until(Tune.Surface, Tune.Surface), Is.InRange(7f, 10f));
            conductor.Tick(Tick, Tune.None, 0f, false);
            Assert.That(conductor.Now, Is.EqualTo(Tune.None), "the run is over");
        }

        [Test]
        public void HeatRisesFasterThanItFalls()
        {
            Pass(1f, Tune.Siege);
            Pass(1f, Tune.Siege, 1f);
            Assert.That(conductor.Heat, Is.EqualTo(0.4f).Within(0.03f));
            Pass(2f, Tune.Siege, 1f);
            Assert.That(conductor.Heat, Is.EqualTo(1f));
            Pass(2f, Tune.Siege);
            Assert.That(conductor.Heat, Is.InRange(0.7f, 0.8f));
        }

        [Test]
        public void TheMusicSuitsTheMoment()
        {
            World world = Generator.Create(4, 96);
            var run = new Run(world);
            var siege = new Siege(run);
            var body = new Body(world, Generator.SpawnCell(world));
            Tune Wanted(bool started = true) => Conductor.Wanted(run, siege, body, started);

            Assert.That(Wanted(false), Is.EqualTo(Tune.Menu));
            var heard = new HashSet<Tune>();
            Cell spawn = body.Feet;
            for (int y = spawn.Y; y > 1; y--)
            {
                body.MoveTo(new Cell(spawn.X, y, spawn.Z));
                Tune tune = Wanted();
                Assert.That(tune.ToString(), Is.EqualTo(Generator.LayerAt(world, y).ToString()));
                heard.Add(tune);
            }
            Assert.That(heard.Count, Is.EqualTo(5));

            siege.Begin();
            Assert.That(Wanted(), Is.EqualTo(Tune.Ember), "the siege is far above");
            body.MoveTo(spawn);
            Assert.That(Wanted(), Is.EqualTo(Tune.Siege));
            Assert.That(Conductor.HeatOf(siege, body, world.Hearth), Is.Zero);
            float hottest = 0f;
            for (float t = 0f; t < 60f && siege.Attacked && run.State == RunState.Playing; t += Tick)
            {
                siege.Tick(Tick, body);
                run.Rest(100f, 0f);
                hottest = System.Math.Max(hottest, Conductor.HeatOf(siege, body, world.Hearth));
            }
            Assert.That(hottest, Is.EqualTo(1f));
            if (run.State != RunState.Playing) Assert.That(Wanted(), Is.EqualTo(Tune.None));
        }

        [Test]
        public void AnAmbushAndTheKeeperHaveFightMusicBelow()
        {
            World world = Generator.Create(4, 96);
            var run = new Run(world);
            var siege = new Siege(run);
            Site chest = world.AllSites.First(s => s.Kind == SiteKind.Chest);
            Cell beside = Cell.Sideways.Select(s => chest.Cell + s).First(c => !world.IsSolid(c) && !world.IsSolid(c.Up));
            var body = new Body(world, beside);
            siege.Challenge(chest, body);
            Assert.That(Conductor.Wanted(run, siege, body, true), Is.EqualTo(Tune.Siege));

            siege = new Siege(run);
            body.MoveTo(world.Heart + new Cell(0, 0, -5));
            siege.Tick(Tick, body);
            Assert.That(siege.Keeper, Is.Not.Null);
            Assert.That(Conductor.Wanted(run, siege, body, true), Is.EqualTo(Tune.Keeper));
            Assert.That(Conductor.HeatOf(siege, body, world.Hearth), Is.Zero);
            siege.Keeper.Health = siege.Keeper.Info.Health * 0.2f;
            Assert.That(Conductor.HeatOf(siege, body, world.Hearth), Is.EqualTo(1f));
        }
    }
}
