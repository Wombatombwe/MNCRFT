using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>
    /// Pieces of armour, hides, tools and weapons by themselves: small pictures for the bag and things for the hand.
    /// All of them are made of boxes by the game itself.
    /// </summary>
    sealed class Pieces : IDisposable
    {
        readonly Portrait portrait = new Portrait();
        readonly Samples samples, arms;
        /// <summary>Of which tools and weapons a picture has been asked for. There are too many to draw them all at once.</summary>
        readonly HashSet<Block> wanted = new HashSet<Block>();
        readonly Shader shader;
        /// <summary>What has been made for the hand: hidden, and copied when it is wanted.</summary>
        readonly Dictionary<Block, GameObject> made = new Dictionary<Block, GameObject>();
        readonly Dictionary<(MissileKind, Ore), GameObject> flying = new Dictionary<(MissileKind, Ore), GameObject>();
        readonly List<UnityEngine.Object> own = new List<UnityEngine.Object>();
        readonly HashSet<Material> looks = new HashSet<Material>();

        public static Pieces Now { get; private set; }

        public static bool Has(Block item) => item == Block.Hide || Blocks.IsArmour(item) || Blocks.IsArm(item);

        public Pieces(Shader shader)
        {
            this.shader = shader;
            samples = new Samples(portrait, null);
            arms = new Samples(portrait, null, 16, (Arms.Kinds * Arms.Ores + 15) / 16, 128);
            for (Block item = Block.Hide; item == Block.Hide || Blocks.IsArmour(item); item++) samples.Want(Cell(item), item, From(item));
            Now = this;
        }

        public void Dispose()
        {
            if (Now == this) Now = null;
            samples.Dispose();
            arms.Dispose();
            portrait.Dispose();
            foreach (GameObject each in made.Values) UnityEngine.Object.Destroy(each);
            foreach (GameObject each in flying.Values) UnityEngine.Object.Destroy(each);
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

        public Texture Sheet(Block item) => (Blocks.IsArm(item) ? arms : samples).Sheet;

        public Rect Area(Block item)
        {
            if (!Blocks.IsArm(item)) return samples.Area(Cell(item));
            ArmKind kind = Arms.KindOf(item);
            int cell = (int)kind * Arms.Ores + (int)Arms.OreOf(item);
            if (wanted.Add(item)) arms.Want(cell, item, Look(kind));
            return arms.Area(cell);
        }

        /// <summary>Handles lie across the picture from below on the left; what has a barrel points to the right.</summary>
        static Sitting Look(ArmKind kind)
        {
            bool points = kind == ArmKind.Drill || kind == ArmKind.Claws || kind == ArmKind.Crossbow || kind == ArmKind.Repeater || (kind >= ArmKind.Pistol && kind <= ArmKind.Flamer);
            if (points) return new Sitting { Yaw = -62f, Pitch = 16f, Roll = 24f };
            if (kind == ArmKind.Bomb) return new Sitting { Yaw = -35f, Pitch = 18f, Roll = -12f };
            return new Sitting { Yaw = kind == ArmKind.Spade ? -20f : -68f, Pitch = 10f, Roll = -45f };
        }

        public bool Busy => samples.Busy || arms.Busy;

        public void Tick()
        {
            samples.Tick();
            arms.Tick();
        }
        /// <summary>Whether something is painted like a piece of armour and must keep its paint.</summary>
        public bool Painted(Material look) => looks.Contains(look);

        /// <summary>The thing itself.</summary>
        public GameObject Model(Block item)
        {
            if (made.TryGetValue(item, out GameObject known)) return known;
            return made[item] = Build(Blocks.IsArm(item) ? Smith.Make(Arms.KindOf(item), Arms.OreOf(item)) : Tailor.Piece(item), "Piece " + (int)item);
        }

        /// <summary>What flies through the air, looking along Z.</summary>
        public GameObject Missile(MissileKind kind, Ore ore)
        {
            if (flying.TryGetValue((kind, ore), out GameObject known)) return known;
            return flying[(kind, ore)] = Build(Smith.Make(kind, ore), "Missile");
        }

        GameObject Build(Suit suit, string name)
        {
            var root = new GameObject(name);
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
            return root;
        }
    }
}
