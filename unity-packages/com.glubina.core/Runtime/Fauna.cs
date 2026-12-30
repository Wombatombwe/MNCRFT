using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    public enum AnimalKind : byte { Hare, Deer, Goat, Frog, Lizard, Snail, Moth, Crab, Salamander, Fish }

    /// <summary>What does not change about a kind of animal.</summary>
    public readonly struct AnimalInfo
    {
        public readonly float Health, Speed, Runs, Shy, HalfWidth, Height;
        /// <summary>What it leaves to whoever hunts it down, and how much.</summary>
        public readonly Block Gives;
        public readonly int Much;

        AnimalInfo(float health, float speed, float runs, float shy, float halfWidth, float height, Block gives, int much)
        {
            Health = health;
            Speed = speed;
            Runs = runs;
            Shy = shy;
            HalfWidth = halfWidth;
            Height = height;
            Gives = gives;
            Much = much;
        }

        static readonly AnimalInfo[] All =
        {
            new AnimalInfo(6f, 1.6f, 6.2f, 7f, 0.22f, 0.5f, Block.Meat, 1),
            new AnimalInfo(22f, 1.5f, 6.6f, 10f, 0.4f, 1.5f, Block.Meat, 3),
            new AnimalInfo(24f, 1.4f, 5.2f, 5f, 0.36f, 1.1f, Block.Meat, 2),
            new AnimalInfo(4f, 1.8f, 4.6f, 4f, 0.2f, 0.35f, Block.Meat, 1),
            new AnimalInfo(6f, 1.7f, 6f, 5f, 0.24f, 0.3f, Block.Meat, 1),
            new AnimalInfo(16f, 0.4f, 0.6f, 0f, 0.38f, 0.75f, Block.Mushroom, 2),
            new AnimalInfo(3f, 1.1f, 2.6f, 3f, 0.25f, 0.4f, Block.Air, 0),
            new AnimalInfo(26f, 1.1f, 2.8f, 3f, 0.42f, 0.6f, Block.Crystal, 1),
            new AnimalInfo(16f, 1.4f, 4.4f, 4f, 0.32f, 0.4f, Block.Coal, 2),
            new AnimalInfo(3f, 1.2f, 3.6f, 4f, 0.2f, 0.3f, Block.Meat, 1),
        };

        public static AnimalInfo Of(AnimalKind kind) => All[(int)kind];
    }

    /// <summary>One animal. It harms nobody.</summary>
    public sealed class Animal
    {
        public readonly AnimalKind Kind;
        public readonly Body Body;
        public float Health { get; internal set; }
        public float Yaw { get; internal set; }
        /// <summary>Counts down after a blow; useful for a flash.</summary>
        public float Hurt { get; internal set; }
        /// <summary>Seconds it still runs away.</summary>
        public float Fear { get; internal set; }
        /// <summary>Stands and feeds.</summary>
        public bool Still { get; internal set; }
        internal float Mind, PushX, PushZ;
        public AnimalInfo Info => AnimalInfo.Of(Kind);
        public float MiddleY => Body.Y + Info.Height * 0.5f;

        internal Animal(AnimalKind kind, Body body, float yaw)
        {
            Kind = kind;
            Body = body;
            body.Climbs = false;
            Yaw = yaw;
            Health = Info.Health;
        }
    }

    /// <summary>
    /// Every land of an endless world has animals of its own, above and in the great caverns. They come and go around
    /// the player, feed, wander, and run from whoever gets too close. They are not kept in a save: others come.
    /// </summary>
    public sealed partial class Siege
    {
        const int AnimalsAtMost = 16;
        const float AnimalsEvery = 0.9f, AnimalsFrom = 24f, AnimalsTo = 52f, AnimalsLeave = 74f, MothOil = 8f;

        readonly List<Animal> animals = new List<Animal>();
        float nextAnimal = 1f;
        public IReadOnlyList<Animal> Animals => animals;

        /// <summary>Who lives in a land. Rare ones stand once, common ones more often.</summary>
        internal static AnimalKind[] LivesIn(Biome biome)
        {
            switch (biome)
            {
                case Biome.Meadow: return new[] { AnimalKind.Hare, AnimalKind.Hare, AnimalKind.Deer };
                case Biome.Forest: return new[] { AnimalKind.Deer, AnimalKind.Hare };
                case Biome.Gold: return new[] { AnimalKind.Deer, AnimalKind.Deer, AnimalKind.Hare };
                case Biome.Blossom: return new[] { AnimalKind.Deer, AnimalKind.Hare, AnimalKind.Hare };
                case Biome.Taiga: return new[] { AnimalKind.Deer, AnimalKind.Hare };
                case Biome.Snow: return new[] { AnimalKind.Hare, AnimalKind.Goat };
                case Biome.Peaks: return new[] { AnimalKind.Goat };
                case Biome.Desert: return new[] { AnimalKind.Lizard };
                case Biome.Canyon: return new[] { AnimalKind.Goat, AnimalKind.Lizard };
                case Biome.Swamp: return new[] { AnimalKind.Frog };
                case Biome.RootGarden: return new[] { AnimalKind.Snail, AnimalKind.Moth };
                case Biome.Grotto: return new[] { AnimalKind.Frog, AnimalKind.Moth };
                case Biome.MushroomWood: return new[] { AnimalKind.Snail, AnimalKind.Snail, AnimalKind.Moth };
                case Biome.MossHalls: return new[] { AnimalKind.Moth, AnimalKind.Moth, AnimalKind.Frog, AnimalKind.Snail };
                case Biome.Geode: return new[] { AnimalKind.Crab };
                case Biome.IceCaves: return new[] { AnimalKind.Crab, AnimalKind.Moth };
                case Biome.EmberFields:
                case Biome.AshWood: return new[] { AnimalKind.Salamander };
                default: return Array.Empty<AnimalKind>();
            }
        }

        void LiveAround(Body player, float seconds)
        {
            if (!world.Endless) return;
            nextAnimal -= seconds;
            if (nextAnimal <= 0f)
            {
                nextAnimal = AnimalsEvery;
                if (animals.Count < AnimalsAtMost) Settle(player);
            }
            for (int i = animals.Count - 1; i >= 0; i--)
            {
                Animal animal = animals[i];
                float x = animal.Body.X - player.X, y = animal.Body.Y - player.Y, z = animal.Body.Z - player.Z, away = (float)Math.Sqrt(x * x + y * y + z * z);
                if (animal.Health <= 0f)
                {
                    if (animal.Kind == AnimalKind.Moth) run.Rest(0f, MothOil);
                    else run.Give(animal.Info.Gives, animal.Info.Much);
                    if (animal.Kind <= AnimalKind.Goat) run.Give(Block.Hide, animal.Kind == AnimalKind.Hare ? 1 : 2);
                    Note(SiegeEvent.AnimalDies, animal.Body.X, animal.MiddleY, animal.Body.Z);
                    animals.RemoveAt(i);
                }
                else if (away > AnimalsLeave || !world.Contains(animal.Body.Feet)) animals.RemoveAt(i);
                else Wander(animal, x, z, away, seconds);
            }
        }

        /// <summary>One or a few of a kind come to live somewhere around the player.</summary>
        void Settle(Body player)
        {
            double angle = random.NextDouble() * Math.PI * 2;
            float away = AnimalsFrom + (AnimalsTo - AnimalsFrom) * (float)random.NextDouble();
            var c = new Cell(player.Feet.X + (int)Math.Round(Math.Cos(angle) * away), player.Feet.Y, player.Feet.Z + (int)Math.Round(Math.Sin(angle) * away));
            if (!world.Contains(c)) return;
            bool deep = world.Land.DeepAt(player.Feet) != Biome.Rock;
            Biome biome;
            if (deep)
            {
                biome = world.Land.DeepAt(c);
                if (biome == Biome.Rock) return;
                for (int down = 0; down < 40 && !world.Bears(c); down++) c = c.Down;
            }
            else
            {
                if (!Above(player)) return;
                biome = world.Land.BiomeAt(c.X, c.Z);
                c = new Cell(c.X, world.Land.TopAt(c.X, c.Z), c.Z);
            }
            if (world.IsSolid(c)) return;
            bool wet = world.Water(c) > 0 || (!deep && c.Y < Core.Land.Sea);
            AnimalKind[] some = LivesIn(biome);
            if (some.Length == 0 && !wet) return;
            AnimalKind kind = wet ? AnimalKind.Fish : some[random.Next(some.Length)];
            if (wet && !deep) c = new Cell(c.X, c.Y + Math.Max(0, (Core.Land.Sea - c.Y) / 2 - 1), c.Z);
            if (kind == AnimalKind.Moth) c = new Cell(c.X, c.Y + 2 + random.Next(3), c.Z);
            int many = kind == AnimalKind.Deer || kind == AnimalKind.Goat || kind == AnimalKind.Fish ? 1 + random.Next(3) : 1 + random.Next(2);
            for (int i = 0; i < many; i++) Add(kind, c + new Cell(random.Next(-2, 3) * Math.Min(1, i), 0, random.Next(-2, 3) * Math.Min(1, i)));
        }

        /// <summary>Puts an animal somewhere if there is room for it.</summary>
        internal Animal Add(AnimalKind kind, Cell c)
        {
            AnimalInfo info = AnimalInfo.Of(kind);
            for (int up = 0; up < 3 && world.IsSolid(c); up++) c = c.Up;
            if (world.IsSolid(c) || (info.Height > 1f && world.IsSolid(c.Up)) || (kind == AnimalKind.Fish) != world.Water(c) > 0) return null;
            var animal = new Animal(kind, new Body(world, c, info.HalfWidth, info.Height), (float)(random.NextDouble() * Math.PI * 2)) { Still = true, Mind = (float)random.NextDouble() * 3f };
            if (animal.Body.Stuck) return null;
            animals.Add(animal);
            return animal;
        }

        void Wander(Animal animal, float fromX, float fromZ, float away, float seconds)
        {
            AnimalInfo info = animal.Info;
            Body body = animal.Body;
            animal.Hurt = Math.Max(0f, animal.Hurt - seconds);
            animal.Fear = Math.Max(0f, animal.Fear - seconds);
            float fade = (float)Math.Exp(-seconds * 5f);
            animal.PushX *= fade;
            animal.PushZ *= fade;
            if (away < info.Shy && animal.Fear <= 0f)
            {
                animal.Fear = 2.5f + (float)random.NextDouble() * 1.5f;
                animal.Yaw = (float)(Math.Atan2(fromX, fromZ) + (random.NextDouble() - 0.5) * 0.9);
                animal.Still = false;
            }
            animal.Mind -= seconds;
            if (animal.Mind <= 0f)
            {
                animal.Still = animal.Fear <= 0f && !animal.Still && random.NextDouble() < 0.75;
                animal.Mind = animal.Still ? 1.5f + (float)random.NextDouble() * 5f : 1f + (float)random.NextDouble() * 2.5f;
                if (!animal.Still && animal.Fear <= 0f) animal.Yaw += (float)(random.NextDouble() - 0.5) * 2.6f;
            }
            bool scared = animal.Fear > 0f, floats = animal.Kind == AnimalKind.Moth || animal.Kind == AnimalKind.Fish;
            float speed = scared ? info.Runs : animal.Still && !floats ? 0f : animal.Still ? info.Speed * 0.35f : info.Speed;
            float goX = (float)Math.Sin(animal.Yaw), goZ = (float)Math.Cos(animal.Yaw);
            if (floats)
            {
                Hover(animal, goX, goZ, speed, seconds);
                return;
            }
            bool jump = false;
            if (speed > 0f)
            {
                float reach = info.HalfWidth + 0.45f;
                Cell ahead = CellAt(body.X + goX * reach, body.Y + 0.1f, body.Z + goZ * reach);
                bool wall = world.IsSolid(ahead);
                bool high = wall && (world.IsSolid(ahead.Up) || (info.Height > 1f && world.IsSolid(ahead.Up.Up)) || info.Speed < 1f);
                int drop = 0;
                while (!wall && drop < 4 && !world.Bears(ahead + new Cell(0, -drop, 0))) drop++;
                bool deepWater = animal.Kind != AnimalKind.Frog && !wall && world.Water(ahead + new Cell(0, -drop, 0)) > 0 && body.Depth <= 0f;
                if (high || drop > (animal.Kind == AnimalKind.Goat ? 3 : scared ? 2 : 1) || deepWater)
                {
                    // Turns aside instead of walking into it.
                    animal.Yaw += (float)(1.2 + random.NextDouble() * 1.6) * (animal.Mind * 10f % 2f < 1f ? 1f : -1f);
                    speed = 0f;
                }
                else jump = wall || (animal.Kind == AnimalKind.Hare || animal.Kind == AnimalKind.Frog) && body.Grounded;
            }
            // Hares and frogs move in small leaps; the jump of a body is too high for them on level ground.
            if (jump && speed > 0f && !Blocks.IsSolid(world.Get(CellAt(body.X + goX * (info.HalfWidth + 0.45f), body.Y + 0.1f, body.Z + goZ * (info.HalfWidth + 0.45f))))) jump = false;
            body.Step(goX * speed + animal.PushX, goZ * speed + animal.PushZ, jump || body.Swimming, seconds);
        }

        /// <summary>Moths drift through the air and fish through the water, without ever leaving it.</summary>
        void Hover(Animal animal, float goX, float goZ, float speed, float seconds)
        {
            Body body = animal.Body;
            bool fish = animal.Kind == AnimalKind.Fish;
            float wave = (float)Math.Sin(body.X * 0.7f + body.Z * 0.5f + animal.Mind * 2f) * (fish ? 0.25f : 0.7f);
            float x = body.X + goX * 0.7f, y = body.Y + 0.15f, z = body.Z + goZ * 0.7f;
            if (!Good(x, y, z))
            {
                animal.Yaw += 1.3f + (float)random.NextDouble();
                speed = 0f;
            }
            if (!Good(body.X, y + Math.Sign(wave) * 0.5f, body.Z)) wave = -wave * 0.5f;
            if (!fish)
            {
                // Not far from the ground and not on it.
                int under = 0;
                Cell c = body.Feet;
                while (under < 6 && !world.IsSolid(c + new Cell(0, -1 - under, 0))) under++;
                if (under < 1) wave = 0.8f;
                else if (under > 4) wave = -0.6f;
            }
            if (!Good(body.X, y + Math.Sign(wave) * 0.4f, body.Z)) wave = 0f;
            body.Float(goX * speed + animal.PushX, wave, goZ * speed + animal.PushZ, seconds);

            bool Good(float px, float py, float pz)
            {
                Cell c = CellAt(px, py, pz);
                return !world.IsSolid(c) && world.Contains(c) && (world.Water(c) > 0) == fish;
            }
        }

        /// <summary>A blow or a shot of the player that has met an animal.</summary>
        void Strike(Animal animal, float damage, float fromX, float fromZ)
        {
            if (animal.Health <= 0f) return;
            animal.Health -= damage;
            animal.Hurt = 0.18f;
            float x = animal.Body.X - fromX, z = animal.Body.Z - fromZ, length = Math.Max(0.1f, (float)Math.Sqrt(x * x + z * z));
            animal.PushX += x / length * 4f;
            animal.PushZ += z / length * 4f;
            animal.Yaw = (float)Math.Atan2(x, z);
            animal.Fear = 5f;
            animal.Still = false;
            Note(SiegeEvent.AnimalHurt, animal.Body.X, animal.MiddleY, animal.Body.Z);
        }

        /// <summary>Whatever stands around the place where something has burst.</summary>
        void StrikeAround(float x, float y, float z, float reach, float damage)
        {
            foreach (Animal animal in animals)
            {
                float dx = animal.Body.X - x, dy = animal.MiddleY - y, dz = animal.Body.Z - z;
                if (dx * dx + dy * dy + dz * dz < reach * reach) Strike(animal, damage, x, z);
            }
        }

        /// <summary>The animal that a missile has met here, or null.</summary>
        Animal Meets(float x, float y, float z)
        {
            const float ease = 0.22f;
            foreach (Animal animal in animals)
            {
                Body body = animal.Body;
                float width = animal.Info.HalfWidth + ease;
                if (animal.Health > 0f && Math.Abs(x - body.X) <= width && Math.Abs(z - body.Z) <= width && y >= body.Y - ease && y <= body.Y + animal.Info.Height + ease) return animal;
            }
            return null;
        }
    }
}
