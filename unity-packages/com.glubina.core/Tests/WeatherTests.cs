using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class WeatherTests
    {
        const float Tick = 0.05f;

        World world;
        Run run;
        Siege siege;
        Body body;
        Cell hearth;

        [SetUp]
        public void SetUp()
        {
            world = Generator.Create(4, 96);
            run = new Run(world);
            siege = new Siege(run);
            hearth = world.Hearth;
            body = new Body(world, Generator.TopCell(world, hearth.X + 25, hearth.Z));
        }

        Dictionary<SiegeEvent, int> Pass(float seconds, Func<bool> until = null)
        {
            var seen = Enum.GetValues(typeof(SiegeEvent)).Cast<SiegeEvent>().ToDictionary(e => e, e => 0);
            for (float t = 0f; t < seconds && run.State == RunState.Playing && (until == null || !until()); t += Tick)
            {
                siege.Tick(Tick, body);
                foreach (var e in siege.Events) seen[e.what]++;
            }
            return seen;
        }

        /// <summary>Goes to a part of a day. Days are counted from 1.</summary>
        void GoTo(int day, float part) => siege.Skip((day - 1 + part) * Siege.DayLength);

        int DayOf(Weather weather) => Enumerable.Range(1, 200).First(day => day % Siege.DaysPerWave != 0 && day > 1 && siege.WeatherOn(day) == weather);

        /// <summary>A camp whose sieges before this one are done, at the start of a siege in such weather.</summary>
        void SiegeIn(Weather weather)
        {
            int wave = Enumerable.Range(1, 100).First(n => siege.WeatherOn(n * Siege.DaysPerWave) == weather);
            siege.Skip(0f, wave - 1);
            siege.Begin();
            Assert.That(siege.Weather, Is.EqualTo(weather));
            Assert.That(siege.SiegeWeather, Is.EqualTo(weather));
        }

        [Test]
        public void EveryDayHasItsWeatherAndTheStartIsClear()
        {
            var seen = new Dictionary<Weather, int> { { Weather.Clear, 0 }, { Weather.Rain, 0 }, { Weather.Fog, 0 } };
            for (int seed = 1; seed <= 6; seed++)
            {
                var one = new Siege(new Run(Generator.Create(seed, 96)));
                Assert.That((one.WeatherOn(1), one.WeatherOn(4)), Is.EqualTo((Weather.Clear, Weather.Clear)));
                for (int day = 1; day <= 40; day++)
                {
                    seen[one.WeatherOn(day)]++;
                    Assert.That(one.WeatherOn(day), Is.EqualTo(one.WeatherOn(day)));
                }
            }
            Assert.That(seen.Values, Is.All.InRange(40, 150));
        }

        [Test]
        public void NightFallsAndEnds()
        {
            GoTo(2, 0.3f);
            Assert.That((siege.Night, siege.Sun), Is.EqualTo((false, 1f)));
            GoTo(2, 0.8f);
            Assert.That(siege.Night, Is.True);
            GoTo(3, 0.01f);
            Assert.That(siege.Night, Is.False);
            int dark = Enumerable.Range(0, 240).Count(i => { GoTo(2, i / 240f); return siege.Night; });
            Assert.That(dark, Is.InRange(55, 90), "seconds of darkness");
        }

        [Test]
        public void RainPutsOutTorchesUnderTheOpenSkyAndReturnsThem()
        {
            Cell open = Generator.TopCell(world, hearth.X + 6, hearth.Z), covered = Generator.TopCell(world, hearth.X - 6, hearth.Z);
            world.Set(open, Block.Torch);
            world.Set(covered, Block.Torch);
            world.Set(covered.Up.Up, Block.Stone);
            body = new Body(world, Generator.SpawnCell(world));
            GoTo(DayOf(Weather.Clear), 0.1f);
            Pass(10f);
            Assert.That(world.Get(open), Is.EqualTo(Block.Torch));
            int had = run.Count(Block.Torch);
            GoTo(DayOf(Weather.Rain), 0.1f);
            var seen = Pass(10f);
            Assert.That(seen[SiegeEvent.TorchDrowns], Is.EqualTo(1));
            Assert.That((world.Get(open), world.Get(covered)), Is.EqualTo((Block.Air, Block.Torch)));
            Assert.That(run.Count(Block.Torch), Is.EqualTo(had + 1));
        }

        float FuseIn(Weather weather)
        {
            SetUp();
            body = new Body(world, Generator.SpawnCell(world));
            SiegeIn(weather);
            EnemyInfo info = EnemyInfo.Of(EnemyKind.Blaster);
            var blaster = new Enemy(EnemyKind.Blaster, new Body(world, Generator.TopCell(world, hearth.X + 3, hearth.Z), info.HalfWidth, info.Height));
            siege.Put(blaster);
            Pass(20f, () => blaster.Fuse != null);
            float time = 0f;
            for (; blaster.Health > 0f && time < 10f; time += Tick) siege.Tick(Tick, body);
            return time;
        }

        [Test]
        public void WetFusesBurnTwiceAsLong() =>
            Assert.That(FuseIn(Weather.Rain), Is.EqualTo(FuseIn(Weather.Clear) * 2f).Within(0.15f));

        [Test]
        public void FogShortensTheSightOfBothSides()
        {
            int Shots(Weather weather)
            {
                SetUp();
                body = new Body(world, hearth + new Cell(0, 0, -2));
                SiegeIn(weather);
                world.Set(hearth + new Cell(2, 0, 0), Block.Turret);
                EnemyInfo info = EnemyInfo.Of(EnemyKind.Brute);
                var brute = new Enemy(EnemyKind.Brute, new Body(world, hearth + new Cell(14, 0, 0), info.HalfWidth, info.Height));
                siege.Put(brute);
                int shots = 0;
                for (int i = 0; i < 100; i++)
                {
                    brute.Body.MoveTo(hearth + new Cell(14, 1, 0));
                    siege.Tick(Tick, body);
                    shots += siege.Events.Count(e => e.what == SiegeEvent.HelperShoots);
                }
                return shots;
            }
            Assert.That((Shots(Weather.Clear) > 0, Shots(Weather.Fog)), Is.EqualTo((true, 0)));
        }

        [Test]
        public void ShadesHuntWhoeverIsOutsideInTheDark()
        {
            GoTo(2, 0.72f);
            var seen = Pass(45f, () => run.Health < run.HealthLimit);
            Assert.That(seen[SiegeEvent.ShadeRises], Is.GreaterThan(0));
            Assert.That(run.Health, Is.LessThan(run.HealthLimit));
            Assert.That(siege.Enemies.Count, Is.InRange(1, Siege.MostShades));
            Assert.That(siege.Left, Is.Zero, "they are not a siege");
            GoTo(3, 0.05f);
            int coal = run.Count(Block.Coal);
            seen = Pass(3f);
            Assert.That(siege.Enemies, Is.Empty, "the day burns them");
            Assert.That(seen[SiegeEvent.ShadeDies], Is.GreaterThan(0));
            Assert.That(run.Count(Block.Coal), Is.EqualTo(coal), "nothing is earned by waiting");
        }

        [TestCase(1, 25, 0)]
        [TestCase(2, 5, 0)]
        [TestCase(2, 25, 10)]
        public void NoShadesOnTheFirstNightByTheHearthOrUnderGround(int day, int away, int down)
        {
            Cell at = Generator.TopCell(world, hearth.X + away, hearth.Z);
            if (down > 0)
            {
                at += new Cell(0, -down, 0);
                world.Set(at, Block.Air);
                world.Set(at.Up, Block.Air);
            }
            body = new Body(world, at);
            GoTo(day, 0.72f);
            Assert.That(Pass(40f)[SiegeEvent.ShadeRises], Is.Zero);
        }

        [Test]
        public void ATorchBurnsAShadeAndAKillGivesCoal()
        {
            Enemy Shade()
            {
                EnemyInfo info = EnemyInfo.Of(EnemyKind.Shade);
                var shade = new Enemy(EnemyKind.Shade, new Body(world, Generator.TopCell(world, hearth.X + 29, hearth.Z), info.HalfWidth, info.Height)) { Guard = true };
                siege.Put(shade);
                return shade;
            }
            GoTo(2, 0.72f);
            int coal = run.Count(Block.Coal);
            Shade().Health = 0f;
            Pass(0.1f);
            Assert.That(run.Count(Block.Coal), Is.EqualTo(coal + 1));
            world.Set(body.Feet, Block.Torch);
            Enemy lit = Shade();
            Pass(6f, () => lit.Health <= 0f);
            Assert.That(lit.Burnt, Is.True);
            Assert.That(run.Count(Block.Coal), Is.EqualTo(coal + 1));
        }

        [Test]
        public void ShadesAreNotSaved()
        {
            GoTo(2, 0.72f);
            Pass(20f, () => siege.Enemies.Count > 0);
            Assert.That(siege.Enemies, Is.Not.Empty);
            Siege again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes()).Siege;
            Assert.That(again.Enemies, Is.Empty);
            Assert.That((again.Weather, again.SiegeWeather), Is.EqualTo((siege.Weather, siege.SiegeWeather)));
        }
    }
}
