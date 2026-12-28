using System;

namespace Glubina.Core
{
    /// <summary>What a new player is taught, in this order. The number of lessons learned is kept between worlds.</summary>
    public enum Lesson : byte { Walk, Dig, Food, Torch, Descend, Support, Iron, Pick, Horn, Wall, Siege, Farewell }

    /// <summary>
    /// Watches a run and moves on when the player has really done what a lesson asks. Whatever was done
    /// before its turn counts too, and a horde interrupts everything else.
    /// </summary>
    public sealed class Lessons
    {
        public const int Count = 12;
        public const int WalkMetres = 5, DigBlocks = 3, Depth = 8, IronNeeded = 3, WallBlocks = 8, BerriesNeeded = 2;
        const float DoneTime = 1.6f, FarewellTime = 14f, Arm = 6f;
        const int WallAway = 8;

        readonly Run run;
        readonly Siege siege;
        readonly World world;
        int learned, dug, wall, berries;
        float walked, praise, farewell;
        float? lastX, lastZ;
        bool torch, support, horn;
        Body player;

        /// <param name="learned">How many lessons are known from before.</param>
        public Lessons(Run run, Siege siege, int learned)
        {
            this.run = run;
            this.siege = siege;
            this.learned = Math.Max(0, Math.Min(Count, learned));
            world = run.World;
            world.Changed += OnChanged;
        }

        /// <summary>Stops watching.</summary>
        public void Close() => world.Changed -= OnChanged;

        public int Learned => learned;
        /// <summary>What to show now, or null when all is learned.</summary>
        public Lesson? Now => learned >= Count ? (Lesson?)null : siege.Attacked && learned < (int)Lesson.Siege ? Lesson.Siege : (Lesson)learned;
        /// <summary>The lesson shown has just been done and is about to give way to the next.</summary>
        public bool Praised => praise > 0f;

        /// <summary>How far the lesson has come and how much it takes, or a goal of 0 when there is nothing to count.</summary>
        public (int done, int goal) Progress(Lesson lesson)
        {
            switch (lesson)
            {
                case Lesson.Dig: return (Math.Min(dug, DigBlocks), DigBlocks);
                case Lesson.Food: return (Math.Min(Math.Max(berries, run.Count(Block.Berries)), BerriesNeeded), BerriesNeeded);
                case Lesson.Descend: return (Math.Max(0, Math.Min(Depth, player == null ? 0 : Generator.Ground(world) - player.Feet.Y)), Depth);
                case Lesson.Iron: return (Math.Min(run.Count(Block.Iron), IronNeeded), IronNeeded);
                case Lesson.Wall: return (Math.Min(wall, WallBlocks), WallBlocks);
                default: return (0, 0);
            }
        }

        void OnChanged(Cell c, Block old, Block now)
        {
            if (player == null) return;
            float x = c.X + 0.5f - player.X, y = c.Y - player.Y, z = c.Z + 0.5f - player.Z;
            // What falls or breaks elsewhere is not the player's work.
            if (x * x + y * y + z * z > Arm * Arm) return;
            if (old == Block.BerryBush) berries += BerriesNeeded;
            if (now == Block.Air && old != Block.Torch) dug++;
            if (old != Block.Air) return;
            torch |= now == Block.Torch;
            support |= now == Block.Support;
            if (Blocks.IsSolid(now) && Math.Max(Math.Abs(c.X - world.Hearth.X), Math.Abs(c.Z - world.Hearth.Z)) <= WallAway
                && Math.Abs(c.Y - world.Hearth.Y) <= 4) wall++;
        }

        bool Done(Lesson lesson)
        {
            switch (lesson)
            {
                case Lesson.Walk: return walked >= WalkMetres;
                case Lesson.Torch: return torch;
                case Lesson.Support: return support;
                case Lesson.Iron: return run.PickTier > 0 || (run.Count(Block.Iron) >= IronNeeded && run.Count(Block.Timber) > 0);
                case Lesson.Pick: return run.PickTier > 0;
                case Lesson.Horn: return horn;
                case Lesson.Siege: return siege.Beaten > 0;
                case Lesson.Farewell: return farewell >= FarewellTime;
                default:
                    var (done, goal) = Progress(lesson);
                    return done >= goal;
            }
        }

        /// <summary>Call every frame after the siege has moved on. True when a lesson has been learned.</summary>
        public bool Tick(float seconds, Body body)
        {
            player = body;
            if (learned >= Count) return false;
            float step = lastX.HasValue ? Math.Abs(body.X - lastX.Value) + Math.Abs(body.Z - lastZ.Value) : 0f;
            // The horn is not a walk.
            if (step < 2f) walked += step;
            lastX = body.X;
            lastZ = body.Z;
            foreach (var (what, _, _, _) in siege.Events) horn |= what == SiegeEvent.Recalled;

            if (praise > 0f)
            {
                praise -= seconds;
                if (praise <= 0f) Next();
                return false;
            }
            Lesson now = Now.Value;
            if (now == Lesson.Farewell) farewell += seconds;
            // A beaten siege is the exam: whoever passed it needs no more of the lessons before.
            if (siege.Beaten > 0 && learned < (int)Lesson.Siege) learned = (int)Lesson.Siege;
            if (!Done(Now.Value)) return false;
            if (now == Lesson.Farewell)
            {
                learned = Count;
                return true;
            }
            praise = DoneTime;
            return true;
        }

        // Anything already done is passed over without a word.
        void Next()
        {
            praise = 0f;
            learned++;
            while (learned < (int)Lesson.Farewell && Done((Lesson)learned)) learned++;
        }
    }
}
