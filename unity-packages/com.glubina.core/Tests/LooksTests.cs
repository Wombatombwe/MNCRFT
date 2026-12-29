using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class LooksTests
    {
        static IEnumerable<Trait> All => Enumerable.Range(0, Traits.Count).Select(i => (Trait)i);

        /// <summary>Someone who has a little of everything, so that every colour is seen.</summary>
        static Persona Dressed()
        {
            var person = new Persona();
            foreach (Trait trait in All)
            {
                if (Traits.Info(trait).Kind == TraitKind.Choice) person[trait] = 1;
                else if (Traits.Info(trait).Kind == TraitKind.Colour) person[trait] = trait.ToString().EndsWith("Second") ? 25 : 10;
            }
            person[Trait.Hat] = 1;
            person[Trait.Glasses] = 1;
            person[Trait.Gloves] = 3;
            person[Trait.Hair] = 6;
            person[Trait.HairSecond] = 20;
            return person;
        }

        static string Print(Suit suit)
        {
            using var hash = System.Security.Cryptography.SHA1.Create();
            var all = new MemoryStream();
            var to = new BinaryWriter(all);
            to.Write(suit.Pixels);
            to.Write(suit.Size);
            foreach (SuitPart part in suit.Meshes)
            {
                to.Write(part != null);
                if (part == null) continue;
                to.Write(part.X);
                to.Write(part.Y);
                to.Write(part.Z);
                foreach (float corner in part.Corners) to.Write(corner);
            }
            return Convert.ToBase64String(hash.ComputeHash(all.ToArray()));
        }

        /// <summary>What only the game itself shows, by the way a person moves or sounds.</summary>
        static bool Unseen(Trait trait) => trait == Trait.Trail || trait == Trait.Voice || trait == Trait.Gait || trait == Trait.Stance || trait == Trait.Flame || trait == Trait.Backdrop || trait == Trait.Gesture;

        [Test]
        public void EveryChoiceLooksDifferent()
        {
            foreach (Trait trait in All.Where(t => !Unseen(t) && Traits.Info(t).Kind != TraitKind.Colour && Traits.Info(t).Kind != TraitKind.MaybeColour))
            {
                var seen = new Dictionary<string, int>();
                for (int value = 0; value < Traits.Info(trait).Limit; value++)
                {
                    Persona person = Dressed();
                    // A helmet would hide it.
                    if (Traits.Info(trait).Page == TraitPage.Hair || trait == Trait.Ears || trait == Trait.Horns) person[Trait.Hat] = 0;
                    if (trait == Trait.Eyes || trait == Trait.EyeGlow) person[Trait.Glasses] = 0;
                    person[trait] = value;
                    string print = Print(Tailor.Sew(person));
                    Assert.IsFalse(seen.ContainsKey(print), $"{trait} {value} looks like {(seen.TryGetValue(print, out int other) ? other : 0)}");
                    seen[print] = value;
                }
            }
        }

        [Test]
        public void EveryColourIsSeen()
        {
            foreach (Trait trait in All.Where(t => Traits.Info(t).Kind == TraitKind.Colour || Traits.Info(t).Kind == TraitKind.MaybeColour))
            {
                Persona person = Dressed();
                if (trait == Trait.HatSecond) person[Trait.Hat] = 1;
                person[Trait.HairMix] = 1;
                person[Trait.Hair] = 6;
                person[trait] = 3;
                string one = Print(Tailor.Sew(person));
                person[trait] = 17;
                Assert.IsTrue(Traits.Matters(trait, person), trait.ToString());
                Assert.AreNotEqual(one, Print(Tailor.Sew(person)), trait.ToString());
            }
        }

        [Test]
        public void WhatDoesNotMatterChangesNothing()
        {
            var bare = new Persona();
            string before = Print(Tailor.Sew(bare));
            int without = 0;
            foreach (Trait trait in All.Where(t => !Unseen(t) && !Traits.Matters(t, bare)))
            {
                Persona person = bare.Copy();
                person[trait] = Traits.Info(trait).Limit / 2;
                Assert.AreEqual(before, Print(Tailor.Sew(person)), trait.ToString());
                without++;
            }
            Assert.Greater(without, 15);
        }

        [Test]
        public void MeshesAreWhole()
        {
            var random = new Random(4);
            for (int i = 0; i < 60; i++)
            {
                var person = new Persona();
                person.Shuffle(random);
                Suit suit = Tailor.Sew(person);
                Assert.AreEqual(suit.Width * suit.High * 4, suit.Pixels.Length);
                Assert.IsTrue(suit.High % 4 == 0 && suit.Width % 4 == 0 && suit.High <= 2048, "smaller copies stay clean");
                foreach (Part must in new[] { Part.Body, Part.Head, Part.ArmR, Part.ForeR, Part.HandR, Part.ArmL, Part.ForeL, Part.HandL, Part.LegR, Part.ShinR, Part.LegL, Part.ShinL })
                    Assert.IsNotNull(suit[must], must.ToString());
                foreach (SuitPart part in suit.Meshes.Where(p => p != null))
                {
                    int corners = part.Corners.Length / 3;
                    Assert.AreEqual(part.Corners.Length, part.Normals.Length);
                    Assert.AreEqual(corners * 2, part.Places.Length);
                    Assert.IsTrue(corners < 65000 && part.Triangles.Length % 3 == 0 && part.Triangles.All(t => t >= 0 && t < corners));
                    Assert.IsTrue(part.Places.All(p => p > 0f && p < 1f), $"{part.Part} has its place in the picture");
                    Assert.IsTrue(part.Corners.All(c => Math.Abs(c) < 3f), part.Part.ToString());
                }
                Assert.IsTrue(suit.Size > 0.8f && suit.Size < 1.2f);
            }
        }

        [Test]
        public void SewingIsQuickAndAlwaysTheSame()
        {
            var random = new Random(8);
            var people = Enumerable.Range(0, 20).Select(_ => { var p = new Persona(); p.Shuffle(random); return p; }).ToArray();
            string first = Print(Tailor.Sew(people[0]));
            var watch = Stopwatch.StartNew();
            foreach (Persona person in people) Tailor.Sew(person);
            Assert.Less(watch.ElapsedMilliseconds, 20 * 250);
            Assert.AreEqual(first, Print(Tailor.Sew(people[0])));
        }

        [Test]
        public void ACodeGivesTheSamePerson()
        {
            var random = new Random(2);
            for (int i = 0; i < 40; i++)
            {
                var person = new Persona();
                person.Shuffle(random);
                string code = person.Code();
                Assert.IsTrue(person.SameLooks(Persona.FromCode(code)));
                Assert.IsTrue(person.SameLooks(Persona.FromCode(" " + code.ToLowerInvariant().Insert(20, "-").Insert(50, "\n"))));
                // One wrong letter is noticed.
                int at = random.Next(2, code.Length);
                char other = code[at] == '7' ? '8' : '7';
                Persona slipped = Persona.FromCode(code.Remove(at, 1).Insert(at, other.ToString()));
                Assert.IsTrue(slipped == null, "a slip");
            }
            foreach (string nothing in new[] { null, "", "hello", "привет", new string('0', 400), "01" }) Assert.IsNull(Persona.FromCode(nothing));
        }

        [Test]
        public void ValuesStayInsideTheirLimits()
        {
            var person = new Persona();
            foreach (Trait trait in All)
            {
                person[trait] = 1000;
                Assert.AreEqual(Traits.Info(trait).Limit - 1, person[trait]);
                person[trait] = -5;
                Assert.AreEqual(0, person[trait]);
            }
            person.Name = "  Гимли\n<b>Рудокоп</b> с очень длинным именем";
            Assert.LessOrEqual(person.Name.Length, Persona.LongestName);
            Assert.IsFalse(person.Name.Contains("<") || person.Name.Contains("\n"));
        }

        [Test]
        public void ChanceOnOnePageLeavesTheRest()
        {
            foreach (TraitPage page in Enum.GetValues(typeof(TraitPage)))
            {
                Persona before = ReadyLooks.Of(6), after = before.Copy();
                after.Shuffle(new Random(5), page);
                Assert.IsFalse(before.SameLooks(after));
                foreach (Trait trait in All.Where(t => Traits.Info(t).Page != page)) Assert.AreEqual(before[trait], after[trait], $"{page} {trait}");
            }
        }

        [Test]
        public void ReadyPeopleAreAllDifferent()
        {
            Assert.GreaterOrEqual(ReadyLooks.Count, 24);
            var seen = new HashSet<string>();
            for (int i = 0; i < ReadyLooks.Count; i++) Assert.IsTrue(seen.Add(ReadyLooks.Of(i).Code()), i.ToString());
            foreach (Hero hero in Enum.GetValues(typeof(Hero))) Assert.IsTrue(ReadyLooks.Of(hero).SameLooks(ReadyLooks.Of((int)hero)));
        }

        [Test]
        public void LooksAreSavedWithTheRun()
        {
            var world = new World(8, 8, 8);
            var run = new Run(world);
            Assert.IsTrue(run.Looks.SameLooks(ReadyLooks.Of(run.Hero)));
            var person = new Persona();
            person.Shuffle(new Random(77));
            person.Name = "Торин";
            run.Looks = person;
            var stream = new MemoryStream();
            run.Write(new BinaryWriter(stream));
            byte[] bytes = stream.ToArray();
            Run back = Run.Read(new BinaryReader(new MemoryStream(bytes)), world, 18);
            Assert.IsTrue(person.SameLooks(back.Looks));
            Assert.AreEqual("Торин", back.Looks.Name);
            // Saves from before have none: everyone looks like their class.
            Assert.IsTrue(Run.Read(new BinaryReader(new MemoryStream(bytes)), world, 17).Looks.SameLooks(ReadyLooks.Of(Hero.Warrior)));
        }

        [Test]
        public void TheWardrobeKeepsWhatIsHungThere()
        {
            string folder = Path.Combine(Path.GetTempPath(), "wardrobe" + Guid.NewGuid().ToString("N"));
            try
            {
                var slot = new WardrobeSlot(folder);
                Assert.IsNull(slot.Read(out string problem));
                Assert.IsNull(problem);
                var wardrobe = new Wardrobe { Last = ReadyLooks.Of(3) };
                wardrobe[4] = ReadyLooks.Of(9);
                wardrobe[4].Name = "Кузнец";
                slot.Write(wardrobe);
                Wardrobe back = slot.Read(out _);
                Assert.IsTrue(back.Last.SameLooks(ReadyLooks.Of(3)));
                Assert.IsNull(back[0]);
                Assert.IsTrue(back[4].SameLooks(ReadyLooks.Of(9)));
                Assert.AreEqual("Кузнец", back[4].Name);
                byte[] file = wardrobe.ToBytes();
                file[file.Length / 2] ^= 5;
                Assert.Throws<InvalidDataException>(() => Wardrobe.FromBytes(file));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
