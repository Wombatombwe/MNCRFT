namespace Glubina.Core
{
    /// <summary>The parts of a person that turn about their own point. Each hangs on another, see <see cref="Suit.On"/>.</summary>
    public enum Part : byte
    {
        Body, Head, Lid, Jaw, ArmR, ForeR, HandR, ArmL, ForeL, HandL, LegR, ShinR, LegL, ShinL,
        Cloak, CloakLow, Mane, Tail0, Tail1, Tail2, WingR, WingL, Pet, Above, Spinner
    }

    /// <summary>One part as a mesh in metres around its own point. X goes to the person's right, Y up, Z forward.</summary>
    public sealed class SuitPart
    {
        public Part Part { get; internal set; }
        /// <summary>Where its point is on a person who stands straight, from the middle between the feet.</summary>
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public float Z { get; internal set; }
        /// <summary>Three numbers a corner; two for places in the picture.</summary>
        public float[] Corners { get; internal set; }
        public float[] Normals { get; internal set; }
        public float[] Places { get; internal set; }
        public int[] Triangles { get; internal set; }
    }

    /// <summary>A person ready to be shown: meshes and the picture on them.</summary>
    public sealed class Suit
    {
        public const int Parts = 25;
        /// <summary>By <see cref="Part"/>; null where there is nothing.</summary>
        public readonly SuitPart[] Meshes = new SuitPart[Parts];
        /// <summary>Red, green, blue and what it is made of, the lowest row first.</summary>
        public byte[] Pixels { get; internal set; }
        public int Width { get; internal set; }
        public int High { get; internal set; }
        /// <summary>The whole person is so many times as large.</summary>
        public float Size { get; internal set; }

        public SuitPart this[Part part] => Meshes[(int)part];

        public static Part? On(Part part)
        {
            switch (part)
            {
                case Part.Body: return null;
                case Part.Lid:
                case Part.Jaw:
                case Part.Mane:
                case Part.Spinner:
                case Part.Above: return Part.Head;
                case Part.ForeR:
                case Part.HandR:
                case Part.ForeL:
                case Part.HandL:
                case Part.ShinR:
                case Part.ShinL:
                case Part.CloakLow:
                case Part.Tail1:
                case Part.Tail2: return part - 1;
                case Part.LegR:
                case Part.LegL: return null;
                default: return Part.Body;
            }
        }
    }
}
