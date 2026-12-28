using System;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class LessonsTests
    {
        const float Tick = 0.05f;

        World world;
        Run run;
        Siege siege;
        Body body;
        Lessons lessons;

        [SetUp]
        public void SetUp()
        {
            world = Generator.Create(4, 96);
            run = new Run(world);
            siege = new Siege(run);
            body = new Body(world, Generator.SpawnCell(world));
            lessons = new Lessons(run, siege, 0);
        }

        void Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Tick)
            {
                siege.Tick(Tick, body);
                lessons.Tick(Tick, body);
            }
        }

        void Give(Block block, int count)
        {
            // Far from the player, so that it does not count as digging.
            var c = new Cell(2, 60, 2);
            for (int i = 0; i < count; i++)
            {
                world.Set(c, block);
                run.Mine(c, 100f);
            }
        }

        void Expect(Lesson lesson)
        {
            Wait(2f);
            Assert.That(lessons.Now, Is.EqualTo(lesson));
        }

        [Test]
        public void EveryLessonIsLearnedByDoing()
        {
            Assert.That(Enum.GetValues(typeof(Lesson)).Length, Is.EqualTo(Lessons.Count));
            Expect(Lesson.Walk);
            for (int i = 0; i < 40; i++)
            {
                body.Step(i < 20 ? 4f : -4f, 0f, false, Tick);
                Wait(Tick);
            }
            Expect(Lesson.Dig);
            Cell ground = body.Feet.Down;
            for (int i = 1; i <= Lessons.DigBlocks; i++) Assert.That(run.Mine(ground + new Cell(i, 0, 0), 100f), Is.True);
            Expect(Lesson.Food);
            world.Set(ground + new Cell(-1, 1, 0), Block.BerryBush);
            Assert.That(run.Mine(ground + new Cell(-1, 1, 0), 100f), Is.True);
            Expect(Lesson.Torch);
            Assert.That(run.Place(ground + new Cell(1, 0, 0), Block.Torch, body.Feet), Is.True);
            Expect(Lesson.Descend);

            var cave = new Cell(20, Generator.Ground(world) - 12, 20);
            for (int y = -1; y < 3; y++)
            for (int x = -1; x <= 1; x++) world.Set(cave + new Cell(x, y, 0), y < 0 ? Block.Stone : Block.Air);
            body.MoveTo(cave);
            Expect(Lesson.Support);
            Assert.That(run.Place(cave + new Cell(1, 0, 0), Block.Support, body.Feet), Is.True);
            Expect(Lesson.Iron);
            Give(Block.Iron, 2);
            Expect(Lesson.Iron);
            Assert.That(lessons.Progress(Lesson.Iron), Is.EqualTo((2, 3)));
            Give(Block.Iron, 1);
            Expect(Lesson.Iron);
            Give(Block.Timber, 1);
            Expect(Lesson.Pick);
            run.Craft(Recipe.IronPick);
            Expect(Lesson.Horn);
            for (float t = 0f; t < Siege.RecallTime + 0.2f && siege.Recalling >= 0f; t += Tick)
            {
                siege.Tick(Tick, body);
                bool home = siege.Recall(body, true, Tick);
                lessons.Tick(Tick, body);
                if (home) break;
            }
            Expect(Lesson.Wall);

            Give(Block.Stone, Lessons.WallBlocks);
            body.MoveTo(world.Hearth + new Cell(3, 0, 0));
            for (int i = 0; i < Lessons.WallBlocks; i++)
                Assert.That(run.Place(world.Hearth + new Cell(5, i % 2, i / 2 - 2), Block.Stone, body.Feet), Is.True);
            Expect(Lesson.Siege);
            siege.Begin();
            Defence.Fight(run, siege, body, 240f);
            Assert.That(siege.Beaten, Is.EqualTo(1));
            Expect(Lesson.Farewell);
            Wait(20f);
            Assert.That(lessons.Now, Is.Null);
            Assert.That(lessons.Learned, Is.EqualTo(Lessons.Count));
        }

        [Test]
        public void ASiegeInterruptsAndABeatenOneEndsTheBasics()
        {
            Expect(Lesson.Walk);
            siege.Begin();
            Wait(Tick);
            Assert.That(lessons.Now, Is.EqualTo(Lesson.Siege));
            Assert.That(lessons.Learned, Is.Zero, "nothing is learned yet");
            Defence.Fight(run, siege, body, 240f);
            Expect(Lesson.Farewell);
        }

        [Test]
        public void WhatIsKnownIsNotTaughtAgain()
        {
            Assert.That(run.Begin(Hero.Warrior, false, Defence.Rich(Unlock.IronPick)), Is.True);
            lessons = new Lessons(run, siege, (int)Lesson.Support);
            body.MoveTo(body.Feet);
            Wait(Tick);
            run.Place(body.Feet + new Cell(1, 0, 0), Block.Support, body.Feet);
            Expect(Lesson.Horn);
            Assert.That(new Lessons(run, siege, 99).Now, Is.Null);
        }

        [Test]
        public void CollapsesElsewhereAreNotThePlayersWork()
        {
            Wait(Tick);
            var far = new Cell(5, 50, 5);
            for (int i = 0; i < 10; i++) world.Set(far + new Cell(i, 0, 0), Block.Air);
            Assert.That(lessons.Progress(Lesson.Dig).done, Is.Zero);
        }
    }
}
