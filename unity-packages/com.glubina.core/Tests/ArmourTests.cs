using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class ArmourTests
    {
        static readonly Mail[] Mails = (Mail[])Enum.GetValues(typeof(Mail));
        static readonly Slot[] Slots = (Slot[])Enum.GetValues(typeof(Slot));
        static IEnumerable<Block> All => from mail in Mails from slot in Slots select Armours.Of(mail, slot);

        static Run Start() => new Run(Generator.Create(3, 64));

        static void Suit(Run run, Mail mail)
        {
            foreach (Slot slot in Slots)
            {
                run.Give(Armours.Of(mail, slot), 1);
                Assert.That(run.Wear(Armours.Of(mail, slot)), Is.True);
            }
        }

        static void Bare(Run run)
        {
            foreach (Slot slot in Slots) run.TakeOff(slot);
        }

        [Test]
        public void EveryPieceIsAThingOfTheBagAndNoBlock()
        {
            Assert.That((Mails.Length, Slots.Length), Is.EqualTo((Armours.Mails, Armours.Slots)));
            Assert.That(All.Distinct().Count(), Is.EqualTo(Armours.Count));
            Run run = Start();
            foreach (Block piece in All)
            {
                Assert.That((Blocks.IsArmour(piece), Blocks.IsItem(piece), Blocks.IsThing(piece), Blocks.IsSolid(piece), Blocks.IsShape(piece)), Is.EqualTo((true, true, false, false, false)));
                Assert.That(Armours.Of(Armours.MailOf(piece), Armours.SlotOf(piece)), Is.EqualTo(piece));
                Assert.That(Enum.IsDefined(typeof(Block), piece), Is.False);
                run.Give(piece, 1);
                Assert.That(run.Bag.Find(piece), Is.GreaterThanOrEqualTo(Bag.Quick));
                Assert.That(run.Place(new Cell(30, 40, 30), piece, new Cell(0, 0, 0)), Is.False);
            }
            Assert.That((Blocks.IsArmour(Block.Hide), Blocks.IsItem(Block.Hide)), Is.EqualTo((false, true)));
        }

        [Test]
        public void ItIsMadeOfWhatItTakes()
        {
            foreach (Block piece in All)
            {
                Run run = Start();
                Assert.That(run.Forge(piece), Is.False);
                foreach (var (item, count) in Armours.Cost(piece)) run.Give(item, count);
                Assert.That(run.Forge(piece), Is.True);
                Assert.That(run.Count(piece), Is.EqualTo(1));
                foreach (var (item, _) in Armours.Cost(piece)) Assert.That(run.Count(item), Is.Zero);
            }
            Assert.That(Start().Forge(Block.Stone), Is.False);
        }

        [Test]
        public void WhatIsWornKeepsBlowsOff()
        {
            Run run = Start();
            float bare = run.Exposed;
            int before = 0;
            foreach (Mail mail in new[] { Mail.Hide, Mail.Copper, Mail.Iron, Mail.Crystal, Mail.Basalt })
            {
                Suit(run, mail);
                Assert.That(run.Guard, Is.GreaterThan(before));
                before = run.Guard;
                Assert.That(run.Exposed, Is.EqualTo(bare * (1f - run.Guard / 100f)).Within(1e-4f));
            }
            Assert.That(before, Is.EqualTo(40), "the best of it still lets most of a blow through");
            // What was worn before has gone back into the bag, each piece once.
            Assert.That(All.Sum(run.Count), Is.EqualTo(4 * 4));
            Bare(run);
            Assert.That((run.Guard, run.Exposed, All.Sum(run.Count)), Is.EqualTo((0, bare, 5 * 4)));
            Assert.That(run.TakeOff(Slot.Helm), Is.False);
            Assert.That(run.Wear(Armours.Of(Mail.Gold, Slot.Helm)), Is.False, "there is none in the bag");
            Assert.That(run.Wear(Block.Pick), Is.False);
        }

        [Test]
        public void OnlyAWholeSuitCounts()
        {
            Run run = Start();
            Suit(run, Mail.Iron);
            Assert.That(Mails.Where(run.Suited), Is.EqualTo(new[] { Mail.Iron }));
            int changes = run.Changes;
            run.Give(Armours.Of(Mail.Hide, Slot.Boots), 1);
            run.Wear(Armours.Of(Mail.Hide, Slot.Boots));
            Assert.That((Mails.Any(run.Suited), run.Changes), Is.EqualTo((false, changes + 1)));
        }

        [Test]
        public void GoldFindsMoreOre()
        {
            int Dig(bool gold)
            {
                World world = Generator.Create(3, 64);
                var run = new Run(world);
                if (gold) Suit(run, Mail.Gold);
                run.Bag.Chosen = run.Bag.Find(Block.Pick);
                for (int x = 10; x < 50; x++)
                {
                    var c = new Cell(x, 20, 20);
                    world.Set(c, Block.Coal);
                    for (int i = 0; i < 400 && world.Get(c) == Block.Coal; i++) run.Mine(c, 0.1f);
                }
                return run.Count(Block.Coal);
            }
            Assert.That(Dig(false), Is.EqualTo(40));
            Assert.That(Dig(true), Is.InRange(43, 57));
        }

        [Test]
        public void ItStaysOnAfterDeathAndInASave()
        {
            World world = Generator.Create(3, 64);
            var run = new Run(world);
            var siege = new Siege(run);
            Suit(run, Mail.Copper);
            run.Give(Armours.Of(Mail.Crystal, Slot.Helm), 1);
            run.Drop(new Cell(30, 40, 30));
            Assert.That((run.Suited(Mail.Copper), run.Count(Armours.Of(Mail.Crystal, Slot.Helm))), Is.EqualTo((true, 0)));
            run.PickUp();
            var body = new Body(world, Generator.SpawnCell(world));
            Save again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Assert.That(again.Run.Suited(Mail.Copper), Is.True);
            Assert.That(again.Run.Count(Armours.Of(Mail.Crystal, Slot.Helm)), Is.EqualTo(1));
            Assert.That(again.Run.Exposed, Is.EqualTo(run.Exposed));
        }

        [Test]
        public void ChestsSometimesHideAPiece()
        {
            int found = 0;
            var kinds = new HashSet<Block>();
            for (int seed = 1; seed <= 3; seed++)
            {
                World world = Generator.Create(seed, 64);
                var run = new Run(world);
                run.Bag.Chosen = run.Bag.Find(Block.Pick);
                for (int i = 0; i < 100; i++)
                {
                    var c = new Cell(5 + i % 10 * 5, 5 + i / 10 * 5, 30);
                    world.Set(c, Block.Chest);
                    for (int k = 0; k < 400 && world.Get(c) == Block.Chest; k++) run.Mine(c, 0.1f);
                }
                foreach (Block piece in All.Where(p => run.Count(p) > 0))
                {
                    found += run.Count(piece);
                    kinds.Add(piece);
                }
            }
            TestContext.WriteLine($"{found} of 300, {kinds.Count} kinds");
            Assert.That(found, Is.InRange(25, 65));
            Assert.That(kinds.Count, Is.GreaterThan(8));
        }

        [Test]
        public void ItIsSeenOnEveryBody()
        {
            foreach (Mail mail in Mails)
            {
                Block[] worn = Slots.Select(s => Armours.Of(mail, s)).ToArray();
                for (int i = 0; i < ReadyLooks.Count; i++)
                {
                    Persona looks = ReadyLooks.Of(i);
                    Suit bare = Tailor.Sew(looks), clad = Tailor.Sew(looks, worn);
                    Assert.That(clad.Pixels, Is.Not.EqualTo(bare.Pixels));
                    Assert.That(clad.Width * clad.High, Is.LessThanOrEqualTo(512 * 1024));
                    foreach (Part part in new[] { Part.Body, Part.Head, Part.ArmR, Part.ForeL, Part.LegR, Part.ShinL }) Assert.That(clad[part], Is.Not.Null);
                }
            }
            foreach (Block piece in All.Append(Block.Hide)) Assert.That(Tailor.Piece(piece).Meshes.Count(m => m != null), Is.GreaterThan(0), piece.ToString());
        }
    }
}
