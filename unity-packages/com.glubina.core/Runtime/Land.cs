using System;

namespace Glubina.Core
{
    /// <summary>What a stretch of land is like. Up to <see cref="Swamp"/> under the sky, the rest far below.</summary>
    public enum Biome : byte
    {
        Meadow, Forest, Gold, Blossom, Taiga, Snow, Peaks, Desert, Canyon, Swamp,
        /// <summary>Plain rock with winding tunnels.</summary>
        Rock,
        RootGarden, Grotto, MushroomWood, MossHalls, Geode, IceCaves, EmberFields, AshWood
    }

    /// <summary>
    /// The shape of an endless world. Everything follows from the seed and the place alone, so any column can be made at
    /// any time, in any order and on any thread, and always comes out the same. This part knows the climate, the heights
    /// and the great caverns, four storeys of them below each other.
    /// </summary>
    public sealed partial class Land
    {
        /// <summary>Changes when the same seed no longer gives the same land.</summary>
        public const int Making = 1;
        /// <summary>First dry row above open water, and the highest the land reaches.</summary>
        public const int Sea = 155, Highest = 238;
        /// <summary>Storeys of caverns, from the top.</summary>
        public const int Storeys = 4;
        const int Height = World.EndlessHeight, Ground = World.EndlessGround;
        const float CampFlat = 11f, CampRim = 30f;

        // The middle of each storey, and how far its caverns reach up and down.
        static readonly int[] Middles = { 142, 104, 60, 19 }, Ups = { 9, 19, 17, 14 }, Downs = { 7, 12, 12, 10 };
        /// <summary>First row above the water of each storey; in the lowest it is fire.</summary>
        internal static readonly int[] Lakes = { 138, 96, 52, 12 };

        public readonly int Seed;
        /// <summary>Where the fire of the camp stands.</summary>
        public readonly Cell Camp;
        public readonly Cell Heart;

        public Land(int seed)
        {
            Seed = seed;
            Camp = FindCamp();
            double angle = Generator.Hash(seed, 1, 2, 3) * Math.PI * 2, away = 90 + 60 * Generator.Hash(seed, 4, 5, 6);
            Heart = new Cell(Camp.X + (int)(Math.Cos(angle) * away), 3, Camp.Z + (int)(Math.Sin(angle) * away));
            Early = FirstPlaces();
        }

        // ---- Noise

        /// <summary>Gradient noise around 0, seldom beyond 0.7 either way.</summary>
        static float Grain(int seed, float x, float z)
        {
            float bx = (float)Math.Floor(x), bz = (float)Math.Floor(z);
            int ix = (int)bx, iz = (int)bz;
            float fx = x - bx, fz = z - bz;
            float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), v = fz * fz * fz * (fz * (fz * 6f - 15f) + 10f);
            float near = Generator.Mix(Lean(seed, ix, iz, fx, fz), Lean(seed, ix + 1, iz, fx - 1f, fz), u);
            float far = Generator.Mix(Lean(seed, ix, iz + 1, fx, fz - 1f), Lean(seed, ix + 1, iz + 1, fx - 1f, fz - 1f), u);
            return Generator.Mix(near, far, v);
        }

        static readonly float[] LeanX = new float[64], LeanZ = new float[64];

        static Land()
        {
            for (int i = 0; i < LeanX.Length; i++)
            {
                LeanX[i] = (float)Math.Cos(i * Math.PI * 2 / LeanX.Length) * 1.4f;
                LeanZ[i] = (float)Math.Sin(i * Math.PI * 2 / LeanX.Length) * 1.4f;
            }
        }

        static float Lean(int seed, int x, int z, float fx, float fz)
        {
            int way = Bits(seed, x, z) >> 7 & 63;
            return LeanX[way] * fx + LeanZ[way] * fz;
        }

        static int Bits(int seed, int x, int z)
        {
            unchecked
            {
                uint h = (uint)seed * 374761393u + (uint)x * 668265263u + (uint)z * 1274126177u;
                h = (h ^ h >> 13) * 1274126177u;
                h = (h ^ h >> 16) * 2246822519u;
                return (int)((h ^ h >> 13) & 0x7fffffff);
            }
        }

        /// <summary>Several grains over each other, each half as large and half as strong.</summary>
        float Cloud(int number, int x, int z, float scale, int octaves)
        {
            float sum = 0f, strength = 1f;
            for (int i = 0; i < octaves; i++, scale *= 0.5f, strength *= 0.5f) sum += strength * Grain(Seed + number * 131 + i * 17, x / scale, z / scale);
            return sum;
        }

        /// <summary>0 below one value, 1 above another, smooth between.</summary>
        static float Rise(float value, float from, float to) => Generator.Smooth(Generator.Clamp((value - from) / (to - from)));

        float Luck(int number, int x, int y, int z) => Generator.Hash(Seed + number * 7919, x, y, z);

        // ---- Under the sky

        internal struct Place
        {
            /// <summary>First row above the land.</summary>
            public int Top;
            public Biome Biome;
            /// <summary>Water freezes here.</summary>
            public bool Cold;
        }

        const float Lofty = 200f;

        Place Wild(int x, int z)
        {
            float fray = Cloud(9, x, z, 14f, 2) * 0.035f;
            float warm = Cloud(1, x, z, 560f, 3) * 1.25f + fray, wet = Cloud(2, x, z, 430f, 3) * 1.25f + fray, odd = Cloud(4, x, z, 390f, 2) * 1.3f - fray;
            float hot = Rise(warm, 0.25f, 0.35f), cold = Rise(-warm, 0.24f, 0.32f);
            float canyon = hot * Rise(odd, -0.04f, 0.06f), desert = hot - canyon;
            float swamp = (1f - hot) * (1f - cold) * Rise(wet, 0.27f, 0.35f);
            float mountain = Rise(Cloud(3, x, z, 520f, 2) * 1.3f, 0.08f, 0.42f) * (1f - 0.9f * hot) * (1f - swamp);

            float roll = Cloud(5, x, z, 150f, 3), fine = Cloud(6, x, z, 34f, 2);
            float high = Ground + 3f + roll * 17f + fine * 4f;
            if (swamp > 0f) high = Generator.Mix(high, Sea - 0.2f + Cloud(12, x, z, 17f, 2) * 4.2f, swamp);
            if (desert > 0f) high = Generator.Mix(high, Ground + 2f + roll * 8f + (1f - Math.Abs(Grain(Seed + 777, x / 46f, z / 30f)) * 2.4f) * 5f, desert);
            if (canyon > 0f) high = Generator.Mix(high, Mesa(x, z), canyon);
            if (mountain > 0f)
            {
                float ridge = 0f, strength = 0.55f, scale = 170f, carry = 1f;
                for (int i = 0; i < 5; i++, scale *= 0.5f, strength *= 0.5f)
                {
                    float sharp = 1f - Math.Min(1f, Math.Abs(Grain(Seed + 3331 + i * 19, x / scale, z / scale)) * 2.1f);
                    sharp *= sharp * carry;
                    carry = 0.35f + 0.65f * sharp;
                    ridge += sharp * strength;
                }
                high += mountain * (8f + ridge * 92f);
            }
            // Rivers cut through low land and die away in the heights.
            float river = 1f - Rise(Math.Abs(Cloud(7, x, z, 330f, 3)), 0.018f, 0.062f);
            if (river > 0f && high > Sea - 4f) high = Generator.Mix(high, Sea - 4f, river * (1f - Rise(high, Sea + 14f, Sea + 34f)) * (1f - swamp));

            // Peaks never end in a flat lid.
            if (high > Lofty) high = Lofty + (Highest - Lofty) * (1f - (float)Math.Exp((Lofty - high) / (Highest - Lofty)));
            var place = new Place { Top = (int)Math.Round(Math.Max(Sea - 9f, Math.Min(Highest, high))), Cold = cold > 0.5f };
            place.Biome = canyon > 0.5f ? Biome.Canyon : desert > 0.5f ? Biome.Desert : swamp > 0.5f ? Biome.Swamp
                : mountain > 0.4f && high > Sea + 32f ? Biome.Peaks
                : cold > 0.5f ? (wet > -0.05f ? Biome.Taiga : Biome.Snow)
                : odd > 0.23f ? Biome.Blossom : odd < -0.24f ? Biome.Gold
                : warm < -0.15f ? Biome.Taiga : wet > 0.03f ? Biome.Forest : Biome.Meadow;
            return place;
        }

        /// <summary>Flat table mountains with steep steps, and dry valleys between them.</summary>
        float Mesa(int x, int z)
        {
            float high = Generator.Clamp(Cloud(13, x, z, 120f, 4) * 1.15f + 0.42f) * 6f, step = (float)Math.Floor(high);
            return Sea + 2f + (step + Rise(high - step, 0.62f, 1f)) * 9f + Grain(Seed + 991, x / 21f, z / 21f) * 1.5f;
        }

        Place Top(int x, int z)
        {
            Place place = Wild(x, z);
            float dx = x - Camp.X, dz = z - Camp.Z, away = dx * dx + dz * dz;
            if (away >= CampRim * CampRim) return place;
            float part = Rise((float)Math.Sqrt(away), CampFlat, CampRim);
            place.Top = (int)Math.Round(Generator.Mix(Camp.Y, place.Top, part));
            return place;
        }

        /// <summary>What the land is like under the open sky.</summary>
        public Biome BiomeAt(int x, int z) => Wild(x, z).Biome;

        /// <summary>First row above the bare land: no trees, and maybe under water.</summary>
        public int TopAt(int x, int z) => Top(x, z).Top;

        // A dry and level place in friendly land, as near to the middle of the world as there is one.
        Cell FindCamp()
        {
            for (int ring = 0; ring < 200; ring++)
            for (int side = 0; side < Math.Max(1, ring * 6); side++)
            {
                double angle = side * Math.PI * 2 / Math.Max(1, ring * 6) + Generator.Hash(Seed, ring, 0, 0) * 6;
                int x = (int)(Math.Cos(angle) * ring * 26) + 8, z = (int)(Math.Sin(angle) * ring * 26) + 8;
                Place here = Wild(x, z);
                if (here.Biome == Biome.Peaks || here.Biome >= Biome.Desert || here.Biome == Biome.Snow || here.Cold || here.Top < Sea + 3 || here.Top > Sea + 16) continue;
                int low = here.Top, high = here.Top;
                bool good = true;
                for (int i = 0; i < 16 && good; i++)
                {
                    Place around = Wild(x + (int)(Math.Cos(i * Math.PI / 8) * (i % 2 == 0 ? 14 : 26)), z + (int)(Math.Sin(i * Math.PI / 8) * (i % 2 == 0 ? 14 : 26)));
                    low = Math.Min(low, around.Top);
                    high = Math.Max(high, around.Top);
                    good = around.Top > Sea;
                }
                if (good && high - low <= 9) return new Cell(x, here.Top, z);
            }
            Place any = Wild(8, 8);
            return new Cell(8, Math.Max(Sea + 2, any.Top), 8);
        }

        // ---- The great caverns

        internal struct Cave
        {
            public bool There;
            /// <summary>First free row above the floor, first row of the roof with everything that hangs from it, and the bare roof.</summary>
            public int Floor, Ceiling, Roof;
            /// <summary>Above 0 further inside. A little below 0 the rock around a cavern still belongs to it.</summary>
            public float Wide;
            public Biome Biome;
            float pillar;
            int middle;

            public Cave(float wide, float pillar, int middle) : this()
            {
                Wide = wide;
                this.pillar = pillar;
                this.middle = middle;
            }

            /// <summary>Pillars are thin in the middle and grow wide at both ends.</summary>
            public bool Pillar(int y)
            {
                float end = (y - middle) / (y > middle ? Math.Max(1f, Roof - middle) : Math.Max(1f, middle - Floor));
                return pillar > 0.5f - 0.16f * end * end;
            }

            public bool Open(int y) => There && y >= Floor && y < Ceiling && !Pillar(y);
        }

        const float Edge = 0.03f, Rind = 0.12f;

        /// <summary>The cavern of a storey at a place. The caller knows how high the land is there.</summary>
        Cave CaveAt(int storey, int x, int z, int top)
        {
            float wide = Cloud(20 + storey, x, z, storey == 0 ? 90f : 125f, 3) - Edge;
            if (wide < -Rind) return new Cave(wide, 0f, 0);
            int middle = Middles[storey];
            // Two kinds of life share a storey; their border is frayed.
            float kind = Cloud(30 + storey, x, z, 210f, 2) + Grain(Seed + 41 + storey, x / 9f, z / 9f) * 0.05f;
            var cave = new Cave(wide, Grain(Seed + 61 + storey, x / 15f, z / 15f), middle) { Biome = (Biome)((int)Biome.RootGarden + storey * 2 + (kind > 0f ? 0 : 1)) };
            if (wide <= 0f) return cave;
            float open = Rise(wide, 0f, 0.24f);
            if (storey == 0)
            {
                // Nothing hollow right below the camp.
                float dx = x - Camp.X, dz = z - Camp.Z;
                open *= Rise(dx * dx + dz * dz, 14f * 14f, 30f * 30f);
            }
            float lift = Generator.Mix(-2f, 2.2f, Rise(kind, -0.12f, 0.12f));
            float floor = middle - open * (Downs[storey] - lift) + open * (Cloud(40 + storey, x, z, 30f, 3) * 7f);
            float roof = middle + open * Ups[storey] + open * Cloud(50 + storey, x, z, 26f, 3) * (storey == 0 ? 4f : 9f);
            floor = Math.Max(floor, middle - Downs[storey] - 3);
            roof = Math.Min(roof, Math.Min(middle + Ups[storey] + 4, top - 8));
            if (roof - floor < 2f) return cave;
            cave.There = true;
            cave.Roof = (int)roof;
            Spikes(storey, cave.Biome, x, z, open, out float up, out float down);
            cave.Floor = (int)Math.Max(floor, floor + up);
            cave.Ceiling = Math.Max(cave.Floor + 1, (int)(roof - down));
            // Water needs a level floor to stand on: nothing grows out of the lakes but pillars.
            return cave;
        }

        /// <summary>What stands on the floor and hangs from the roof: stone cones, icicles, steps of basalt.</summary>
        void Spikes(int storey, Biome biome, int x, int z, float open, out float up, out float down)
        {
            up = down = 0f;
            if (biome == Biome.EmberFields)
            {
                // Columns of basalt, each as high as chance would have it.
                int cx = Floor(x + (Floor(z, 3) & 1), 2), cz = Floor(z, 3);
                float tall = Grain(Seed + 71, x / 19f, z / 19f);
                if (tall > 0.18f) up = open * (tall - 0.18f) * 22f * (0.5f + Luck(71, cx, 0, cz));
                down = Luck(72, cx, 1, cz) * 2.4f * open;
                return;
            }
            float much = biome == Biome.IceCaves ? 0.75f : biome == Biome.Grotto ? 0.5f : biome == Biome.Geode ? 0.35f : biome == Biome.MossHalls ? 0.3f : 0.12f;
            const int step = 6;
            int gx = Floor(x, step), gz = Floor(z, step);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int ix = gx + dx, iz = gz + dz;
                float luck = Luck(73 + storey, ix, 0, iz);
                if (luck > much) continue;
                float px = (ix + 0.2f + 0.6f * Luck(74, ix, storey, iz)) * step, pz = (iz + 0.2f + 0.6f * Luck(75, ix, storey, iz)) * step;
                float reach = 1.3f + 2.2f * Luck(76, ix, storey, iz), high = (4f + 9f * Luck(77, ix, storey, iz)) * open;
                float away = (float)Math.Sqrt((x + 0.5f - px) * (x + 0.5f - px) + (z + 0.5f - pz) * (z + 0.5f - pz));
                if (away >= reach) continue;
                float rise = high * (1f - away / reach) * (1f - away / reach * 0.4f);
                down = Math.Max(down, rise);
                // Below about half of them another one has grown to meet it.
                if (luck < much * 0.5f) up = Math.Max(up, rise * 0.6f);
            }
        }

        static int Floor(int a, int step) => a >= 0 ? a / step : -((step - 1 - a) / step);

        /// <summary>The storey whose rows a height belongs to.</summary>
        static int StoreyOf(int y) => y >= 129 ? 0 : y >= 82 ? 1 : y >= 38 ? 2 : 3;

        /// <summary>The life of the great cavern a cell lies in, or plain rock.</summary>
        public Biome DeepAt(Cell c)
        {
            int top = Top(c.X, c.Z).Top;
            if (c.Y >= top) return Biome.Rock;
            Cave cave = CaveAt(StoreyOf(c.Y), c.X, c.Z, top);
            return cave.There && c.Y >= cave.Floor - 2 && c.Y <= cave.Roof + 2 ? cave.Biome : Biome.Rock;
        }

        /// <summary>The great caverns stay as they are: the deep does not turn them over.</summary>
        internal bool Lasts(Cell c)
        {
            Cave cave = CaveAt(StoreyOf(c.Y), c.X, c.Z, Top(c.X, c.Z).Top);
            return cave.Wide > -0.04f && (!cave.There || (c.Y > cave.Floor - 6 && c.Y < cave.Roof + 6));
        }

        /// <summary>The first rows above a great cavern hold by themselves, however wide it is.</summary>
        internal bool Vaulted(Cell c)
        {
            Cave cave = CaveAt(StoreyOf(c.Y), c.X, c.Z, Top(c.X, c.Z).Top);
            return cave.There && c.Y >= cave.Ceiling - 1 && c.Y <= cave.Roof + 4;
        }

        // ---- Tunnels

        /// <summary>Smooth noise in space, 0 to 1, with its random lattice for one column worked out in advance.</summary>
        sealed class Weave
        {
            readonly float[] lattice;
            readonly int nx, ny, nz, x0, z0, acrossSize, downSize;

            public Weave(int seed, int cx, int cz, int across, int down)
            {
                acrossSize = across;
                downSize = down;
                x0 = Floor(cx * 16, across);
                z0 = Floor(cz * 16, across);
                nx = Floor(cx * 16 + 15, across) - x0 + 2;
                nz = Floor(cz * 16 + 15, across) - z0 + 2;
                ny = Height / down + 2;
                lattice = new float[nx * ny * nz];
                for (int z = 0; z < nz; z++)
                for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                    lattice[x + nx * (y + ny * z)] = Generator.Hash(seed, x + x0, y, z + z0);
            }

            public float At(int px, int py, int pz)
            {
                int ix = Floor(px, acrossSize), iy = py / downSize, iz = Floor(pz, acrossSize);
                float fx = Generator.Smooth((px - ix * acrossSize) / (float)acrossSize), fy = Generator.Smooth((py - iy * downSize) / (float)downSize), fz = Generator.Smooth((pz - iz * acrossSize) / (float)acrossSize);
                int i = ix - x0 + nx * (iy + ny * (iz - z0)), up = nx, far = nx * ny;
                float near = Generator.Mix(Generator.Mix(lattice[i], lattice[i + 1], fx), Generator.Mix(lattice[i + up], lattice[i + up + 1], fx), fy);
                i += far;
                float back = Generator.Mix(Generator.Mix(lattice[i], lattice[i + 1], fx), Generator.Mix(lattice[i + up], lattice[i + up + 1], fx), fy);
                return Generator.Mix(near, back, fz);
            }
        }

        const int BendAcross = 13, BendDown = 8;

        static bool Winds(float a, float b)
        {
            a -= 0.5f;
            b -= 0.5f;
            return a * a + b * b < 0.0032f;
        }

        /// <summary>The same as in a <see cref="Weave"/>, for a single place.</summary>
        static float Point(int seed, int x, int y, int z, int across, int down)
        {
            int ix = Floor(x, across), iy = y / down, iz = Floor(z, across);
            float fx = Generator.Smooth((x - ix * across) / (float)across), fy = Generator.Smooth((y - iy * down) / (float)down), fz = Generator.Smooth((z - iz * across) / (float)across);
            float Row(int dy, int dz) => Generator.Mix(Generator.Hash(seed, ix, iy + dy, iz + dz), Generator.Hash(seed, ix + 1, iy + dy, iz + dz), fx);
            return Generator.Mix(Generator.Mix(Row(0, 0), Row(1, 0), fy), Generator.Mix(Row(0, 1), Row(1, 1), fy), fz);
        }

        bool TunnelAt(int x, int y, int z) => Winds(Point(Seed + 11, x, y, z, BendAcross, BendDown), Point(Seed + 23, x, y, z, BendAcross, BendDown));

        /// <summary>Whether tunnels may open here. They keep away from everything that holds water, and from the ground below the camp.</summary>
        bool MayOpen(int x, int y, int z, int top, int lowest, in Cave cave, int storey)
        {
            if (y <= 4) return false;
            if (y < Sea + 1 && lowest < Sea + 1 && y > lowest - 7) return false;
            if (y > Ground - 14)
            {
                float dx = x - Camp.X, dz = z - Camp.Z;
                if (y > Camp.Y - 10 && dx * dx + dz * dz < 34f * 34f) return false;
            }
            return cave.Wide < -Rind || y > Lakes[storey] || y < Middles[storey] - Downs[storey] - 8;
        }
    }
}
