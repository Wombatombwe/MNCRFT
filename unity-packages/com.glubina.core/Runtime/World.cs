using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// A column of land from bottom to top, <see cref="World.ChunkSize"/> wide. It is kept in cubes: one that is missing
    /// holds only air, no water, no lamp light, or the same sky light everywhere.
    /// </summary>
    internal sealed class Column
    {
        public const int Size = World.ChunkSize, Whole = Size * Size * Size;

        /// <summary>In chunks.</summary>
        public readonly int X, Z;
        public readonly byte[][] Blocks, Damp, Looks, Sky, Lamp;
        /// <summary>The sky light of a cube that has no light of its own.</summary>
        public readonly byte[] Open;
        /// <summary>Something here is not as it was made, so it has to be kept.</summary>
        public bool Changed;
        /// <summary>The day it was made, or came back from being packed.</summary>
        public float Dated;
        /// <summary>The column as it is packed for a save, until something changes.</summary>
        public byte[] Packed;
        /// <summary>What happens here, when the land was made with it.</summary>
        public List<Site> Sites;
        /// <summary>The light inside is worked out; only what comes from the neighbours may be missing.</summary>
        public bool Lit;
        /// <summary>Everything small that stood here when the column came: plants, torches, traps, rails.</summary>
        public List<(Cell cell, Block block)> Marks;

        public Column(int x, int z, int height)
        {
            X = x;
            Z = z;
            int cubes = (height + Size - 1) / Size;
            Blocks = new byte[cubes][];
            Damp = new byte[cubes][];
            Looks = new byte[cubes][];
            Sky = new byte[cubes][];
            Lamp = new byte[cubes][];
            Open = new byte[cubes];
        }

        /// <summary>Place in a cube. Works for coordinates of the world and of the column alike.</summary>
        public static int At(int x, int y, int z) => (x & 15) | (z & 15) << 4 | (y & 15) << 8;

        public Block Get(int x, int y, int z)
        {
            byte[] cube = Blocks[y >> 4];
            return cube == null ? Block.Air : Core.Blocks.Plain[cube[At(x, y, z)]];
        }

        /// <summary>Puts a block; of a shape also the stuff and the pose, see <see cref="Shapes"/>.</summary>
        public void Put(int x, int y, int z, Block block, ushort look = 0)
        {
            Write(Blocks, x, y, z, look > 255 ? Core.Blocks.Raise(block) : (byte)block);
            if (look != 0 || Looks[y >> 4] != null) Write(Looks, x, y, z, (byte)look);
        }

        public ushort LookAt(int x, int y, int z)
        {
            byte[] cube = Looks[y >> 4];
            byte[] blocks = Blocks[y >> 4];
            int at = At(x, y, z);
            return (ushort)((cube == null ? 0 : cube[at]) | (blocks != null && Core.Blocks.IsRaised(blocks[at]) ? 256 : 0));
        }
        public int DampAt(int x, int y, int z) => Damp[y >> 4] == null ? 0 : Damp[y >> 4][At(x, y, z)];

        public static void Write(byte[][] cubes, int x, int y, int z, byte value)
        {
            byte[] cube = cubes[y >> 4];
            if (cube == null)
            {
                if (value == 0) return;
                cubes[y >> 4] = cube = new byte[Whole];
            }
            cube[At(x, y, z)] = value;
        }

        public int SkyAt(int x, int y, int z) => Sky[y >> 4] == null ? Open[y >> 4] : Sky[y >> 4][At(x, y, z)];
        public int LampAt(int x, int y, int z) => Lamp[y >> 4] == null ? 0 : Lamp[y >> 4][At(x, y, z)];

        public void SetSky(int x, int y, int z, int value)
        {
            byte[] cube = Sky[y >> 4];
            if (cube == null)
            {
                byte open = Open[y >> 4];
                if (open == value) return;
                Sky[y >> 4] = cube = new byte[Whole];
                if (open != 0)
                    for (int i = 0; i < Whole; i++) cube[i] = open;
            }
            cube[At(x, y, z)] = (byte)value;
        }

        public void SetLamp(int x, int y, int z, int value) => Write(Lamp, x, y, z, (byte)value);

        /// <summary>First row above everything that stops light or feet, looked up quickly.</summary>
        public int Top(int x, int z)
        {
            for (int cube = Blocks.Length - 1; cube >= 0; cube--)
            {
                byte[] all = Blocks[cube];
                if (all == null) continue;
                for (int y = Size - 1; y >= 0; y--)
                    if (Core.Blocks.IsSolid(Core.Blocks.Plain[all[At(x, y, z)]])) return cube * Size + y + 1;
            }
            return 0;
        }

        /// <summary>Every block here that is one of the wanted.</summary>
        public void Find(bool[] wanted, Action<Cell, Block> found)
        {
            for (int cube = 0; cube < Blocks.Length; cube++)
            {
                byte[] all = Blocks[cube];
                if (all == null) continue;
                for (int i = 0; i < Whole; i++)
                    if (wanted[all[i]]) found(new Cell(X * Size + (i & 15), cube * Size + (i >> 8), Z * Size + (i >> 4 & 15)), Core.Blocks.Plain[all[i]]);
            }
        }
    }

    /// <summary>
    /// The land. A small one has edges; an endless one is made anew around the player wherever he goes, by a
    /// <see cref="Land"/>. Outside of what is there now it is open sky above and bedrock everywhere else.
    /// </summary>
    public sealed class World
    {
        public const int ChunkSize = 16;
        /// <summary>Height of an endless world, and the first row above flat ground in it.</summary>
        public const int EndlessHeight = 256, EndlessGround = 160;
        const int Table = 64;

        /// <summary>Width and depth are 0 when the world has no end.</summary>
        public readonly int SizeX, SizeY, SizeZ;
        public bool Endless => Land != null;
        /// <summary>What makes an endless world, or null.</summary>
        public readonly Land Land;
        /// <summary>Brings the land of an endless world and takes it away again, or null.</summary>
        public readonly Streaming Streaming;

        readonly Dictionary<long, Column> columns = new Dictionary<long, Column>();
        /// <summary>Changed land that nobody is near to, packed.</summary>
        internal readonly Dictionary<long, byte[]> Away = new Dictionary<long, byte[]>();
        // Finds nearly every column at once: those in use lie close together.
        readonly Column[] table = new Column[Table * Table];

        /// <summary>Water in the low half of each byte of damp, gas in the high one, both 0 to this.</summary>
        public const int Full = 8;

        /// <summary>The fire that makes a home. It can be taken along; then this is where it stood last.</summary>
        public Cell Hearth { get; internal set; }
        public bool HasHearth => Get(Hearth) == Block.Hearth;
        /// <summary>What the player came for, at the bottom.</summary>
        public Cell Heart { get; internal set; }

        /// <summary>Places in the mine where something happens.</summary>
        internal readonly List<Site> Sites = new List<Site>();
        public IReadOnlyList<Site> AllSites => Sites;

        /// <summary>Raised after a block changes: cell, old block, new block.</summary>
        public event Action<Cell, Block, Block> Changed;
        /// <summary>Raised when a tree has lost its hold and falls; the cells have changed by then.</summary>
        public event Action<Fall> TreeFell;
        internal void Felled(Fall fall) => TreeFell?.Invoke(fall);
        /// <summary>Raised after the water or the gas in a cell changes.</summary>
        public event Action<Cell> Flowed;
        /// <summary>Raised when a part of the land has come or is about to go, in chunks.</summary>
        public event Action<int, int> Came, Goes;

        public World(int sizeX, int sizeY, int sizeZ)
        {
            if (sizeX <= 0 || sizeY <= 0 || sizeZ <= 0)
                throw new ArgumentException("World size must be positive.");
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            for (int z = 0; z * ChunkSize < sizeZ; z++)
            for (int x = 0; x * ChunkSize < sizeX; x++)
                Add(new Column(x, z, sizeY));
        }

        /// <summary>The peoples of an endless world and their towns; null in a small one.</summary>
        public readonly Towns Towns;

        /// <summary>An endless world. Nothing of it is there yet.</summary>
        public World(Land land)
        {
            Land = land;
            SizeY = EndlessHeight;
            Streaming = new Streaming(this);
            Hearth = land.Camp;
            Heart = land.Heart;
            Towns = new Towns(this);
        }

        static long Key(int x, int z) => (long)x << 32 | (uint)z;
        internal static (int x, int z) Place(long key) => ((int)(key >> 32), (int)key);

        internal IEnumerable<Column> Columns => columns.Values;
        internal int ColumnCount => columns.Count;

        internal Column ColumnAt(int x, int z)
        {
            Column column = table[(x & Table - 1) + Table * (z & Table - 1)];
            if (column != null && column.X == x && column.Z == z) return column;
            if (columns.TryGetValue(Key(x, z), out column)) table[(x & Table - 1) + Table * (z & Table - 1)] = column;
            return column;
        }

        /// <summary>Whether a part of the land is there, in chunks.</summary>
        public bool Has(int x, int z) => ColumnAt(x, z) != null;

        /// <summary>Whether a part of the land is there with all that touches it, in chunks. Past the edge of a small world there is nothing to wait for.</summary>
        public bool HasAround(int x, int z)
        {
            if (!Endless) return Has(x, z);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (ColumnAt(x + dx, z + dz) == null) return false;
            return true;
        }

        /// <summary>Everything that is there now, in chunks.</summary>
        public IEnumerable<(int x, int z)> Loaded
        {
            get
            {
                foreach (Column column in columns.Values) yield return (column.X, column.Z);
            }
        }

        /// <summary>Whether a chunk is nothing but air. It may still hold water or gas.</summary>
        public bool IsEmpty(Cell chunk) => ColumnAt(chunk.X, chunk.Z)?.Blocks[chunk.Y] == null;

        void Add(Column column) => columns[Key(column.X, column.Z)] = column;

        /// <summary>Puts a part of the land in its place.</summary>
        internal void Attach(Column column)
        {
            if (Has(column.X, column.Z)) return;
            Away.Remove(Key(column.X, column.Z));
            Add(column);
            if (column.Marks == null) Mark(column);
            if (column.Sites != null)
                foreach (Site site in column.Sites)
                    if (!Sites.Exists(s => s.Cell.Equals(site.Cell))) Sites.Add(site);
            Came?.Invoke(column.X, column.Z);
            column.Marks = null;
        }

        /// <summary>Takes a part of the land away. What has changed there is kept packed.</summary>
        internal void Detach(Column column)
        {
            Goes?.Invoke(column.X, column.Z);
            // Places nobody has noticed are made again together with the land.
            if (!column.Changed) Sites.RemoveAll(s => s.State == SiteState.Waiting && !s.Heard && s.Sold == 0 && s.Kind != SiteKind.Pack && s.Cell.X >> 4 == column.X && s.Cell.Z >> 4 == column.Z);
            if (column.Changed) Away[Key(column.X, column.Z)] = ColumnPacker.Pack(column);
            columns.Remove(Key(column.X, column.Z));
            int slot = (column.X & Table - 1) + Table * (column.Z & Table - 1);
            if (table[slot] == column) table[slot] = null;
        }

        /// <summary>Whether nothing covers a cell for a good way up.</summary>
        internal bool Open(Cell c)
        {
            for (int up = 1; up < 9; up++)
                if (IsSolid(c + new Cell(0, up, 0))) return false;
            return true;
        }

        internal bool IsChanged(int x, int z) => ColumnAt(x, z)?.Changed == true;
        internal float DateOf(int x, int z) => ColumnAt(x, z)?.Dated ?? 0f;

        /// <summary>What has changed here can be made again by the land itself.</summary>
        internal void Forget(int x, int z)
        {
            Column column = ColumnAt(x, z);
            if (column != null) column.Changed = false;
        }

        /// <summary>Whether nobody has changed anything in a place for a town, and nobody sees it now.</summary>
        internal bool IsUntouched(TownSite site)
        {
            const int reach = TownSite.Reach + 8;
            for (int z = site.Cell.Z - reach >> 4; z <= site.Cell.Z + reach >> 4; z++)
            for (int x = site.Cell.X - reach >> 4; x <= site.Cell.X + reach >> 4; x++)
                if (Has(x, z) || Away.ContainsKey(Key(x, z))) return false;
            return true;
        }

        /// <summary>Has everything within so many chunks around a place ready at once.</summary>
        internal void Ensure(Cell c, int reach = 2) => Streaming?.Need(c, reach);

        /// <summary>Tells of places whose land has to stay even when nobody is near.</summary>
        internal Func<IEnumerable<Cell>> Anchors;

        static readonly bool[] Working = Wanted(block => Blocks.IsTrap(block) || block == Block.Pump || (Blocks.IsMachine(block) && block != Block.Rail));

        /// <summary>Whether something that goes on by itself has been built here.</summary>
        internal bool MustStay(Column column)
        {
            if (Anchors != null)
                foreach (Cell c in Anchors())
                    if (c.X >> 4 == column.X && c.Z >> 4 == column.Z) return true;
            if (!column.Changed) return false;
            bool any = false;
            column.Find(Working, (c, block) => any = true);
            return any;
        }

        /// <summary>Changed land from a save, until someone comes near to it.</summary>
        internal void Keep(int x, int z, byte[] packed) => Away[Key(x, z)] = packed;

        /// <summary>Everything in a world with edges, from a save.</summary>
        internal void Replace(List<Column> all)
        {
            foreach (Column column in all)
            {
                if (ColumnAt(column.X, column.Z) == null) throw new System.IO.InvalidDataException("Land beyond the edge.");
                Add(column);
            }
            Array.Clear(table, 0, table.Length);
        }

        internal bool TryKept(int x, int z, out byte[] packed) => Away.TryGetValue(Key(x, z), out packed);

        Column Holding(Cell c)
        {
            if ((uint)c.Y >= (uint)SizeY) return null;
            if (Land == null && ((uint)c.X >= (uint)SizeX || (uint)c.Z >= (uint)SizeZ)) return null;
            return ColumnAt(c.X >> 4, c.Z >> 4);
        }

        /// <summary>How many cells a world with edges has.</summary>
        public int CellCount => SizeX * SizeY * SizeZ;

        /// <summary>Whether a cell is in the part of the land that is there now.</summary>
        public bool Contains(Cell c) => Holding(c) != null;

        /// <summary>Whether a cell is at least so far from the edge.</summary>
        internal bool Inside(Cell c, int margin)
        {
            if (Land == null) return c.X >= margin && c.Z >= margin && c.X < SizeX - margin && c.Z < SizeZ - margin;
            return ColumnAt(c.X - margin >> 4, c.Z - margin >> 4) != null && ColumnAt(c.X + margin >> 4, c.Z - margin >> 4) != null
                && ColumnAt(c.X - margin >> 4, c.Z + margin >> 4) != null && ColumnAt(c.X + margin >> 4, c.Z + margin >> 4) != null;
        }

        /// <summary>Fills a world with edges from one long row of cells, in the order of <see cref="Index"/>.</summary>
        internal void Load(byte[] all, bool damp)
        {
            foreach (Column column in columns.Values)
            {
                byte[][] cubes = damp ? column.Damp : column.Blocks;
                for (int y = 0; y < SizeY; y++)
                for (int z = column.Z * ChunkSize; z < Math.Min(SizeZ, (column.Z + 1) * ChunkSize); z++)
                for (int x = column.X * ChunkSize; x < Math.Min(SizeX, (column.X + 1) * ChunkSize); x++)
                    Column.Write(cubes, x, y, z, all[x + SizeX * (z + SizeZ * y)]);
            }
        }

        /// <summary>The number of a cell in a world with edges, bottom rows first.</summary>
        public int Index(Cell c) => c.X + SizeX * (c.Z + SizeZ * c.Y);

        public Cell CellAt(int index)
        {
            int layer = SizeX * SizeZ;
            int inLayer = index % layer;
            return new Cell(inLayer % SizeX, index / layer, inLayer / SizeX);
        }

        public Block Get(Cell c)
        {
            Column column = Holding(c);
            if (column != null)
            {
                byte[] cube = column.Blocks[c.Y >> 4];
                return cube == null ? Block.Air : Blocks.Plain[cube[Column.At(c.X, c.Y, c.Z)]];
            }
            return c.Y >= SizeY ? Block.Air : Block.Bedrock;
        }

        public Block Get(int x, int y, int z) => Get(new Cell(x, y, z));

        /// <summary>The stuff and the pose of a shape, see <see cref="Shapes"/>. Plain blocks have 0.</summary>
        public ushort Look(Cell c)
        {
            Column column = Holding(c);
            return column == null ? (ushort)0 : column.LookAt(c.X, c.Y, c.Z);
        }

        /// <summary>Whether bamboo grows here.</summary>
        public bool IsCane(Cell c) => Get(c) == Block.Beam && Look(c) == Shapes.Cane;

        /// <summary>What a cell holds, as it is carried.</summary>
        public Block Thing(Cell c)
        {
            Block block = Get(c), item = Blocks.Item(block);
            if (IsCane(c)) return Block.Bamboo;
            if (block == Block.Sapling) return Trees.Seed(Trees.KindOf(Look(c)));
            if (block == Block.Crop) return Crops.Seed(Crops.KindOf(Look(c)));
            if (block == Block.Glazing) return Glazing.Item(Glazing.PartOf(Look(c)));
            if (Blocks.IsTree(block)) return Blocks.Item(Trees.Info(Trees.KindAt(this, c)).Wood);
            return Blocks.HasStuff(block) ? Blocks.Of(item, Shapes.StuffOf(Look(c))) : item;
        }

        /// <summary>Whether nobody can walk into a cell. A step or a carpet is no hindrance.</summary>
        public bool IsSolid(Cell c)
        {
            Block block = Get(c);
            return Blocks.IsSolid(block) && !(Blocks.IsShape(block) && Shapes.IsLow(block, Look(c))) && !(block == Block.Glazing && Glazing.IsOpenDoor(Look(c)));
        }

        /// <summary>Whether there is something low in a cell to stand on: half a block, a stair, a bench.</summary>
        public bool IsLow(Cell c)
        {
            Block block = Get(c);
            return Blocks.IsShape(block) && Shapes.IsLow(block, Look(c));
        }

        /// <summary>Whether someone with his feet in this cell has something below them.</summary>
        public bool Bears(Cell feet) => IsSolid(feet.Down) || IsLow(feet) || Get(feet.Down) == Block.Stairs;

        /// <summary>Whether a cell keeps the rain off what is below it.</summary>
        public bool Covers(Cell c) => Blocks.IsSolid(Get(c)) && !(Get(c) == Block.Glazing && Glazing.IsOpenVent(Look(c)));

        /// <summary>Whether water and gas cannot get into a cell.</summary>
        internal bool Dams(Cell c)
        {
            Block block = Get(c);
            return Blocks.IsSolid(block) && !Shapes.IsLoose(block) && !(block == Block.Glazing && Glazing.IsOpenDoor(Look(c)));
        }

        /// <summary>How long what stands in a cell holds.</summary>
        internal float Hardness(Cell c)
        {
            Block block = Get(c);
            if (Blocks.IsTree(block))
            {
                float tough = Trees.InfoAt(this, c).Tough;
                return Get(Trees.Foot(this, c)) == Block.Stump ? tough * 0.5f : tough;
            }
            float hardness = Blocks.Info(block).Hardness;
            Stuff stuff = Blocks.HasStuff(block) ? Shapes.StuffOf(Look(c)) : Stuff.None;
            return stuff == Stuff.None ? hardness : hardness * Stuffs.Info(stuff).Hard;
        }

        /// <summary>First row above everything solid at a place, 0 where there is no land.</summary>
        internal int Top(int x, int z)
        {
            Column column = Holding(new Cell(x, 0, z));
            return column == null ? 0 : column.Top(x, z);
        }

        /// <summary>Every block of the wanted kinds in the land that is there now.</summary>
        internal void Find(Func<Block, bool> kinds, Action<Cell, Block> found)
        {
            bool[] wanted = Wanted(kinds);
            foreach (Column column in columns.Values) column.Find(wanted, found);
        }

        internal static bool[] Wanted(Func<Block, bool> kinds)
        {
            var wanted = new bool[256];
            for (int i = 1; i < wanted.Length; i++) wanted[i] = Blocks.IsKnown((byte)i) && kinds(Blocks.Plain[i]);
            return wanted;
        }

        static readonly bool[] Small = Wanted(block => !Blocks.IsOpaque(block));

        internal static void Mark(Column column)
        {
            column.Marks = new List<(Cell, Block)>();
            column.Find(Small, (c, block) => column.Marks.Add((c, block)));
        }

        /// <summary>
        /// Finds every block of the wanted kinds, now and in all land that comes later; only things that do not fill their
        /// cell can be followed. When land goes, the second function gets a test for the cells in it.
        /// </summary>
        public void Follow(Func<Block, bool> kinds, Action<Cell, Block> comes, Action<Predicate<Cell>> goes)
        {
            bool[] wanted = Wanted(kinds);
            foreach (Column column in columns.Values) column.Find(wanted, comes);
            if (!Endless) return;
            Came += (x, z) =>
            {
                foreach (var (cell, block) in ColumnAt(x, z).Marks)
                    if (wanted[(int)block]) comes(cell, block);
            };
            Goes += (x, z) => goes(c => c.X >> 4 == x && c.Z >> 4 == z);
        }

        /// <summary>Water and gas of a cell in one number.</summary>
        internal int DampAt(Cell c)
        {
            Column column = Holding(c);
            return column == null ? 0 : column.DampAt(c.X, c.Y, c.Z);
        }

        public int Water(Cell c) => DampAt(c) & 15;
        public int Gas(Cell c) => DampAt(c) >> 4;

        /// <summary>A cell has become wet or dry.</summary>
        public event Action<Cell> Soaked;

        internal void SetWater(Cell c, int level)
        {
            // Water drives the gas out.
            SetDamp(c, level, level >= Full / 2 ? 0 : Gas(c));
        }

        internal void SetGas(Cell c, int level) => SetDamp(c, Water(c), level);

        void SetDamp(Cell c, int water, int gas)
        {
            Column column = Holding(c);
            if (column == null) return;
            var now = (byte)(water | gas << 4);
            int before = column.DampAt(c.X, c.Y, c.Z);
            if (before == now) return;
            Column.Write(column.Damp, c.X, c.Y, c.Z, now);
            column.Changed = true;
            column.Packed = null;
            Flowed?.Invoke(c);
            if ((before & 15) == 0 != (water == 0)) Soaked?.Invoke(c);
        }

        internal int Sky(Cell c)
        {
            Column column = Holding(c);
            return column != null ? column.SkyAt(c.X, c.Y, c.Z) : c.Y >= SizeY ? LightMap.Max : 0;
        }

        internal int Lamp(Cell c)
        {
            Column column = Holding(c);
            return column == null ? 0 : column.LampAt(c.X, c.Y, c.Z);
        }

        internal void SetLight(Cell c, bool sky, int level)
        {
            Column column = Holding(c);
            if (sky) column.SetSky(c.X, c.Y, c.Z, level);
            else column.SetLamp(c.X, c.Y, c.Z, level);
        }

        /// <summary>Height of the water above a point of a cell, 0 when it is dry. Looks no higher than a few cells.</summary>
        public float WaterOver(float x, float y, float z)
        {
            var c = new Cell((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            float top = c.Y;
            for (int up = 0; up < 4; up++, c = c.Up)
            {
                int level = Water(c);
                if (level == 0) break;
                top = c.Y + (Water(c.Up) > 0 ? 1f : level * Surface / Full);
            }
            return Math.Max(0f, top - y);
        }

        /// <summary>How high the water stands in a full cell under open air.</summary>
        public const float Surface = 0.9f;

        /// <summary>Puts down a thing as it is carried, in some pose.</summary>
        internal bool SetThing(Cell c, Block item, int pose = 0) => Glazing.IsItem(item) ? Set(c, Block.Glazing, pose == 0 ? Glazing.Look(Glazing.PartOf(item), 0) : (ushort)pose) : Set(c, Blocks.Base(item), Blocks.IsSapling(item) ? Trees.Look(Trees.KindOf(item), TreeAge.Sapling) : Crops.Sown(item) != CropKind.None ? Crops.Look(Crops.Sown(item), CropStage.Planted) : Blocks.IsThing(item) ? Shapes.Look(Blocks.StuffOf(item), pose) : (ushort)0);

        public bool Set(Cell c, Block block, ushort look = 0)
        {
            Column column = Holding(c);
            if (column == null) return false;
            Block old = column.Get(c.X, c.Y, c.Z);
            ushort before = column.LookAt(c.X, c.Y, c.Z);
            if (old == block && before == look) return false;
            column.Put(c.X, c.Y, c.Z, block, look);
            column.Changed = true;
            column.Packed = null;
            if (column.DampAt(c.X, c.Y, c.Z) != 0 && Dams(c))
            {
                Column.Write(column.Damp, c.X, c.Y, c.Z, 0);
                Flowed?.Invoke(c);
            }
            Changed?.Invoke(c, old, block);
            // A tree does not stand without its foot. One that grows keeps its trunk and puts more on it.
            if (block != Block.Tree && old == Block.Tree || old == Block.Stump) Trees.Clear(this, c, before, block == Block.Stump);
            // Whoever gnaws or digs through it brings it down, with the stump when that was the foot.
            if (old == Block.Tree && block == Block.Air) Felled(Trees.Falls(c, before, 0f, 0f, true));
            else if (block == Block.Air && Blocks.IsBole(old)) Trees.Fell(this, Trees.FootOf(c, before), 0f, 0f);
            return true;
        }
    }
}
