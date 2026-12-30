using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>
    /// Pieces of armour, and hides, by themselves: small pictures for the bag and things for the hand.
    /// All of them come from the same boxes that are worn.
    /// </summary>
    sealed class Pieces : IDisposable
    {
        readonly Portrait portrait = new Portrait();
        readonly Samples samples;
        readonly Shader shader;
        /// <summary>What has been made for the hand: hidden, and copied when it is wanted.</summary>
        readonly Dictionary<Block, GameObject> made = new Dictionary<Block, GameObject>();
        readonly List<UnityEngine.Object> own = new List<UnityEngine.Object>();
        readonly HashSet<Material> looks = new HashSet<Material>();

        public static Pieces Now { get; private set; }

        public static bool Has(Block item) => item == Block.Hide || Blocks.IsArmour(item);

        public Pieces(Shader shader)
        {
            this.shader = shader;
            samples = new Samples(portrait, null);
            for (Block item = Block.Hide; Has(item); item++) samples.Want(Cell(item), item, From(item));
            Now = this;
        }

        public void Dispose()
        {
            if (Now == this) Now = null;
            samples.Dispose();
            portrait.Dispose();
            foreach (GameObject each in made.Values) UnityEngine.Object.Destroy(each);
            foreach (UnityEngine.Object each in own) UnityEngine.Object.Destroy(each);
        }

        static int Cell(Block item) => item - Block.Hide;

        static Sitting From(Block item)
        {
            var from = new Sitting { Yaw = 28f, Pitch = 14f };
            if (item == Block.Hide) (from.Middle, from.Span) = (0.8f, 0.62f);
            else
                switch (Armours.SlotOf(item))
                {
                    case Slot.Helm: (from.Middle, from.Span) = (1.62f, 1.06f); break;
                    case Slot.Chest: (from.Middle, from.Span) = (1.06f, 1.16f); break;
                    case Slot.Legs: (from.Middle, from.Span) = (0.42f, 0.9f); break;
                    default: (from.Middle, from.Span) = (0.17f, 0.78f); break;
                }
            return from;
        }

        public Texture Sheet => samples.Sheet;
        public Rect Area(Block item) => Samples.Area(Cell(item));
        public bool Busy => samples.Busy;
        public void Tick() => samples.Tick();
        /// <summary>Whether something is painted like a piece of armour and must keep its paint.</summary>
        public bool Painted(Material look) => looks.Contains(look);

        /// <summary>The thing itself.</summary>
        public GameObject Model(Block item)
        {
            if (made.TryGetValue(item, out GameObject known)) return known;
            Suit suit = Tailor.Piece(item);
            var root = new GameObject("Piece " + (int)item);
            root.SetActive(false);
            Texture2D skin = Figure.Picture(suit);
            var look = new Material(shader) { name = "Piece" };
            look.SetTexture("_Skin", skin);
            looks.Add(look);
            own.Add(skin);
            own.Add(look);
            foreach (SuitPart part in suit.Meshes)
            {
                if (part == null) continue;
                Mesh mesh = Figure.Shape(part);
                own.Add(mesh);
                var one = new GameObject(part.Part.ToString());
                one.transform.SetParent(root.transform, false);
                one.transform.localPosition = new Vector3(part.X, part.Y, part.Z);
                one.AddComponent<MeshFilter>().sharedMesh = mesh;
                one.AddComponent<MeshRenderer>().sharedMaterial = look;
            }
            return made[item] = root;
        }
    }
}
