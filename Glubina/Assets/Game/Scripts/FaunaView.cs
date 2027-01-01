using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>Animals: where they stand and how they are lit. Their movements are in <see cref="Critter"/>.</summary>
    public sealed partial class SiegeView
    {
        sealed class Beast
        {
            public Figure Figure;
            public Critter Critter;
            public bool Alive;
            /// <summary>Only for one that has been hunted down.</summary>
            public Fallen Fallen;
        }

        readonly Dictionary<Animal, Beast> beasts = new Dictionary<Animal, Beast>();
        readonly List<Animal> strayed = new List<Animal>();
        readonly List<Beast> hunted = new List<Beast>();
        internal int Beasts => beasts.Count;

        void DrawAnimals(float seconds)
        {
            foreach (Beast beast in beasts.Values) beast.Alive = false;
            foreach (Animal animal in siege.Animals)
            {
                if (!beasts.TryGetValue(animal, out Beast beast))
                {
                    beasts[animal] = beast = MakeBeast(animal.Kind);
                    beast.Figure.Turn = animal.Yaw * Mathf.Rad2Deg;
                    beast.Figure.Last = Place(animal);
                }
                beast.Alive = true;
                Pose(animal, beast, seconds);
            }
            strayed.Clear();
            foreach (var pair in beasts)
                if (!pair.Value.Alive) strayed.Add(pair.Key);
            foreach (Animal animal in strayed)
            {
                Beast beast = beasts[animal];
                beasts.Remove(animal);
                if (animal.Health > 0f || hunted.Count >= MostFallen)
                {
                    Destroy(beast.Figure.Root);
                    continue;
                }
                beast.Fallen = new Fallen { Figure = beast.Figure, At = Place(animal), Landed = animal.Kind == AnimalKind.Fish };
                hunted.Add(beast);
            }
            for (int i = hunted.Count - 1; i >= 0; i--)
            {
                if (Fall(hunted[i], seconds)) continue;
                Destroy(hunted[i].Figure.Root);
                hunted.RemoveAt(i);
            }
        }

        static Vector3 Place(Animal animal) => new Vector3(animal.Body.X, animal.Body.Y, animal.Body.Z);

        Beast MakeBeast(AnimalKind kind)
        {
            var root = new GameObject(kind.ToString());
            root.transform.SetParent(transform, false);
            var beast = new Beast { Figure = new Figure { Root = root }, Critter = Critter.Make(root, kind) };
            beast.Figure.Parts = root.GetComponentsInChildren<Renderer>();
            return beast;
        }

        void Pose(Animal animal, Beast beast, float seconds)
        {
            Figure figure = beast.Figure;
            Vector3 at = Place(animal), moved = at - figure.Last;
            figure.Last = at;
            moved.y = 0f;
            figure.Turn = Mathf.LerpAngle(figure.Turn, animal.Yaw * Mathf.Rad2Deg, 1f - Mathf.Exp(-seconds * 7f));
            figure.Root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, figure.Turn, 0f));
            if (seconds > 0f) beast.Critter.Pose(animal, Mathf.Min(1f, moved.magnitude) / seconds, seconds);
            float hurt = Mathf.Clamp01(animal.Hurt / 0.18f);
            figure.Root.transform.localScale = new Vector3(1f + hurt * 0.07f, 1f - hurt * 0.09f, 1f + hurt * 0.07f);
            Light(figure, new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(animal.MiddleY), Mathf.FloorToInt(at.z)), animal.Hurt > 0f ? 0.8f : 0f, 1.5f, 0f);
        }

        /// <summary>It falls, lies for a moment and is gone. A fish stays in the water.</summary>
        bool Fall(Beast beast, float seconds)
        {
            const float lies = 1.8f, goes = 0.6f;
            Fallen one = beast.Fallen;
            one.Age += seconds;
            if (!one.Landed) Drop(one, seconds);
            float sink = Mathf.SmoothStep(0f, 1f, (one.Age - lies) / goes);
            Transform root = one.Figure.Root.transform;
            root.position = one.At + Vector3.down * (0.45f * sink);
            root.localScale = Vector3.one * (1f - 0.5f * sink);
            beast.Critter.Fall(one.Age, seconds);
            Light(one.Figure, new Cell(Mathf.FloorToInt(one.At.x), Mathf.FloorToInt(one.At.y + 0.2f), Mathf.FloorToInt(one.At.z)), 0f, 1.3f * Mathf.Clamp01(1f - one.Age), 0f);
            return one.Age < lies + goes;
        }
    }
}
