using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// What water and gas do to those who dig: breath runs out under water, a lit lamp sets gas on fire after a few
    /// seconds of warning, a pump hums loud enough to be heard below. Both can be heard through the rock.
    /// </summary>
    public sealed partial class Siege
    {
        public const float BreathTime = 14f, DrownDamage = 14f, FumeTime = 3.5f;
        /// <summary>Gas around the lamp that makes its flame turn blue.</summary>
        public const int LampRich = 2;
        public const float GasDamage = 58f, GasToEnemies = 80f, GasReach = 4.5f;
        /// <summary>So much gas burns with full force.</summary>
        const float FullForce = 220f, PumpNoise = 0.006f, ListenEvery = 3f, BreaksRock = 0.22f;
        const int ListenReach = 4, MostBroken = 70;

        /// <summary>1 with full lungs, 0 when drowning.</summary>
        public float Breath { get; private set; } = 1f;
        /// <summary>0 in clean air, 1 when the lamp sets the gas on fire.</summary>
        public float Fumes { get; private set; }
        /// <summary>Where gas burnt during the last tick.</summary>
        public IReadOnlyList<Cell> Flames => flames;
        /// <summary>Why the torch of the last <see cref="SiegeEvent.TorchDrowns"/> went out.</summary>
        public bool Flooded { get; private set; }

        readonly List<Cell> flames = new List<Cell>();
        readonly List<(List<(Cell cell, int gas)> cells, int sum)> blasts = new List<(List<(Cell, int)>, int)>();
        readonly List<Cell> drowned = new List<Cell>();
        float listenIn;

        void WatchFluids()
        {
            run.Fluids.Burnt += (cells, sum) => blasts.Add((cells, sum));
            run.Fluids.Drowned += drowned.Add;
        }

        void PassFluids(Body player, float seconds)
        {
            flames.Clear();
            foreach (Cell torch in drowned)
            {
                run.Give(Block.Torch, 1);
                Flooded = true;
                Note(SiegeEvent.TorchDrowns, torch);
            }
            drowned.Clear();

            if (player.Submerged)
            {
                Breath = Math.Max(0f, Breath - seconds / BreathTime);
                if (Breath <= 0f) run.Damage(DrownDamage * seconds);
            }
            else Breath = Math.Min(1f, Breath + seconds / 2.5f);

            Cell head = player.Feet.Up;
            if (run.LampOn && !player.Submerged && Richest(player.Feet) >= LampRich)
            {
                if (Fumes <= 0f) Note(SiegeEvent.LampTurnsBlue, head);
                Fumes += seconds / FumeTime;
                if (Fumes >= 1f)
                {
                    Fumes = 0f;
                    run.Fluids.Ignite(player.X, player.Y + Body.EyeHeight, player.Z, 2f);
                }
            }
            else Fumes = Math.Max(0f, Fumes - seconds);

            foreach (Fluids.Pump pump in run.Fluids.Pumps)
                if (pump.Working && Generator.Between(pump.Cell, player.Feet) < SeekReach) MakeNoise(PumpNoise * seconds);

            // Fire that blows up more gas goes on at the next tick.
            if (blasts.Count > 0)
            {
                var now = new List<(List<(Cell cell, int gas)> cells, int sum)>(blasts);
                blasts.Clear();
                foreach (var (cells, sum) in now) GasBlows(cells, sum, player);
            }
            Listen(player, seconds);
        }

        /// <summary>The thickest gas a lamp at this place touches.</summary>
        int Richest(Cell feet)
        {
            int most = Math.Max(world.Gas(feet), world.Gas(feet.Up));
            foreach (Cell side in Cell.Sideways)
                if (!world.Dams(feet.Up + side)) most = Math.Max(most, world.Gas(feet.Up + side));
            return most;
        }

        void GasBlows(List<(Cell cell, int gas)> cells, int sum, Body player)
        {
            float force = 0.3f + 0.7f * Math.Min(1f, sum / FullForce);
            float sx = 0f, sy = 0f, sz = 0f;
            foreach (var (cell, _) in cells)
            {
                flames.Add(cell);
                sx += cell.X + 0.5f;
                sy += cell.Y + 0.5f;
                sz += cell.Z + 0.5f;
            }
            Note(SiegeEvent.GasBlows, sx / cells.Count, sy / cells.Count, sz / cells.Count);
            MakeNoise(0.12f);

            float Harm(float x, float y, float z)
            {
                float least = GasReach;
                Cell nearest = default;
                foreach (var (cell, _) in cells)
                {
                    float dx = cell.X + 0.5f - x, dy = cell.Y + 0.5f - y, dz = cell.Z + 0.5f - z;
                    float away = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (away >= least) continue;
                    least = away;
                    nearest = cell;
                }
                if (least >= GasReach || !Free(nearest.X + 0.5f, nearest.Y + 0.5f, nearest.Z + 0.5f, x, y, z)) return 0f;
                return force * (1f - 0.75f * Math.Max(0f, least - 1f) / (GasReach - 1f));
            }

            foreach (Enemy enemy in enemies)
            {
                if (enemy.Health <= 0f) continue;
                float harm = Harm(enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
                if (harm > 0f) Hurt(enemy, GasToEnemies * harm, sx / cells.Count, sz / cells.Count, 8f, Way.Powder);
            }
            // Water over the head keeps the fire out.
            if (!player.Submerged) run.Damage(GasDamage * Harm(player.X, player.Y + 0.9f, player.Z) * run.Exposed * Blunted);

            foreach (var (cell, _) in cells)
            {
                if (world.Get(cell) != Block.Torch) continue;
                world.Set(cell, Block.Air);
                run.Give(Block.Torch, 1);
            }
            foreach (Trap trap in traps)
                if (trap.Kind == Block.Keg && cells.Exists(c => Generator.Between(c.cell, trap.Cell) < 2.5f)) Light(trap, 0.15f);
            // The horde must not be given a way in.
            if (Attacked) return;
            int broken = 0;
            foreach (var (cell, gas) in cells)
                foreach (Cell side in Cell.Neighbours)
                {
                    Cell c = cell + side;
                    Block block = world.Get(c);
                    if (gas < 4 || broken >= MostBroken || !Blocks.IsSolid(block) || block >= Block.Heart || random.NextDouble() > BreaksRock * force) continue;
                    if (world.HasHearth && Generator.Between(c, world.Hearth) < HearthHolds) continue;
                    if (run.Blast(c, cell)) broken++;
                }
        }

        // Through the rock one hears what waits behind it.
        void Listen(Body player, float seconds)
        {
            if ((listenIn -= seconds) > 0f) return;
            listenIn = 0.5f;
            Cell head = player.Feet.Up, nearest = default;
            float least = ListenReach + 0.5f;
            for (int y = -ListenReach; y <= ListenReach; y++)
            for (int z = -ListenReach; z <= ListenReach; z++)
            for (int x = -ListenReach; x <= ListenReach; x++)
            {
                Cell c = head + new Cell(x, y, z);
                if (world.Water(c) < 4 && world.Gas(c) < 4) continue;
                float away = Generator.Between(c, head);
                if (away >= least) continue;
                least = away;
                nearest = c;
            }
            if (least > ListenReach || Free(player.X, player.Y + Body.EyeHeight, player.Z, nearest.X + 0.5f, nearest.Y + 0.5f, nearest.Z + 0.5f)) return;
            listenIn = ListenEvery;
            Note(world.Gas(nearest) > 0 ? SiegeEvent.GasBehind : SiegeEvent.WaterBehind, nearest);
        }

        /// <summary>Whether a torch would neither drown here nor set anything on fire.</summary>
        bool Lightable(Cell c)
        {
            if (world.Water(c) > 1 || world.Gas(c) > 0) return false;
            foreach (Cell side in Cell.Neighbours)
                if (world.Water(c + side) > 2 || world.Gas(c + side) > 0) return false;
            return true;
        }

        /// <summary>Whether a place can be dug without letting anything in.</summary>
        bool Dry(Cell c)
        {
            if (world.Water(c) > 0 || world.Gas(c) > 0) return false;
            foreach (Cell side in Cell.Neighbours)
                if (world.Water(c + side) > 0 || world.Gas(c + side) > 0) return false;
            return true;
        }
    }
}
