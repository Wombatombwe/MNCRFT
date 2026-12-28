using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>Animals: the same jointed figures as attackers, moved in a quieter way.</summary>
    public sealed partial class SiegeView
    {
        sealed class Beast
        {
            public Figure Figure;
            public bool Alive;
        }

        readonly Dictionary<Animal, Beast> beasts = new Dictionary<Animal, Beast>();
        readonly List<Animal> strayed = new List<Animal>();
        internal int Beasts => beasts.Count;

        void DrawAnimals(float seconds)
        {
            foreach (Beast beast in beasts.Values) beast.Alive = false;
            foreach (Animal animal in siege.Animals)
            {
                if (!beasts.TryGetValue(animal, out Beast beast))
                {
                    beasts[animal] = beast = new Beast { Figure = Make(animal.Kind.ToString()) };
                    beast.Figure.Phase = Random.value * 9f;
                    beast.Figure.Turn = animal.Yaw * Mathf.Rad2Deg;
                    beast.Figure.Last = new Vector3(animal.Body.X, animal.Body.Y, animal.Body.Z);
                }
                beast.Alive = true;
                Pose(animal, beast.Figure, seconds);
            }
            strayed.Clear();
            foreach (var pair in beasts)
                if (!pair.Value.Alive) strayed.Add(pair.Key);
            foreach (Animal animal in strayed)
            {
                Destroy(beasts[animal].Figure.Root);
                beasts.Remove(animal);
            }
        }

        void Pose(Animal animal, Figure figure, float seconds)
        {
            AnimalKind kind = animal.Kind;
            bool moth = kind == AnimalKind.Moth, fish = kind == AnimalKind.Fish, low = kind == AnimalKind.Lizard || kind == AnimalKind.Salamander, crab = kind == AnimalKind.Crab;
            bool hops = kind == AnimalKind.Hare || kind == AnimalKind.Frog;
            var at = new Vector3(animal.Body.X, animal.Body.Y, animal.Body.Z);
            Vector3 moved = at - figure.Last;
            figure.Last = at;
            moved.y = 0f;
            float went = Mathf.Min(1f, moved.magnitude);
            figure.Walked += went;
            figure.Clock += seconds;
            if (seconds > 0f) figure.Pace = Mathf.MoveTowards(figure.Pace, Mathf.Clamp01(went / seconds / animal.Info.Speed), seconds * 5f);
            figure.Turn = Mathf.LerpAngle(figure.Turn, animal.Yaw * Mathf.Rad2Deg, 1f - Mathf.Exp(-seconds * 7f));
            float t = figure.Clock + figure.Phase, pace = figure.Pace, stride = figure.Walked * (hops ? 4.5f : crab || low ? 9f : kind == AnimalKind.Deer ? 4.2f : 6f), step = Mathf.Sin(stride);
            float leap = hops ? Mathf.Abs(step) * pace : 0f;
            // Whoever stands still for a while lowers the head to feed.
            float feed = animal.Still && (kind == AnimalKind.Deer || kind == AnimalKind.Goat || kind == AnimalKind.Hare) ? 1f : 0f;
            figure.Stride = Mathf.MoveTowards(figure.Stride, feed, seconds * 1.1f);
            feed = Mathf.SmoothStep(0f, 1f, figure.Stride);
            float hurt = Mathf.Clamp01(animal.Hurt / 0.18f), breath = Mathf.Sin(t * 2.1f);
            Quaternion turn = Quaternion.Euler(0f, figure.Turn, 0f);
            Transform root = figure.Root.transform;
            root.SetPositionAndRotation(at + Vector3.up * (leap * (kind == AnimalKind.Hare ? 0.26f : 0.2f)), turn);
            foreach (Joint joint in figure.Joints)
            {
                float side = joint.Side, outer = Mathf.Sign(joint.Place.x);
                switch (joint.Role)
                {
                    case Role.Body:
                        joint.Part.position = root.position + turn * (joint.Place + Vector3.up * (moth ? 0.03f * Mathf.Sin(t * 6f) : breath * 0.005f));
                        Bend(figure, joint, hops ? -16f * Mathf.Cos(stride) * Mathf.Sign(step) * pace : 0f, low ? step * 7f * pace : fish ? 7f * Mathf.Sin(t * 7f) : 0f, 0f);
                        break;
                    case Role.Head:
                        Bend(figure, joint, (kind == AnimalKind.Deer ? 62f : 34f) * feed + (feed > 0.9f ? 4f * Mathf.Sin(t * 7f) : 0f) - hurt * 14f + breath * 1.5f,
                            low ? -step * 9f * pace : (1f - feed) * (1f - pace) * 22f * Mathf.Sin(t * 0.6f) * Mathf.Clamp01(Mathf.Sin(t * 0.37f) * 3f));
                        break;
                    case Role.Tail:
                        // The shell of a snail follows it with a sway of its own.
                        if (kind == AnimalKind.Snail) Bend(figure, joint, 2f * Mathf.Sin(t * 1.4f), 0f, 3f * Mathf.Sin(t * 1.1f));
                        else Bend(figure, joint, 0f, (fish ? 26f : 14f) * Mathf.Sin(fish ? t * 9f : t * 3f) - (low ? step * 16f * pace : 0f));
                        break;
                    case Role.Leg:
                        if (crab) Bend(figure, joint, 0f, step * side * 15f * pace * outer, Mathf.Max(0f, -Mathf.Cos(stride) * side) * 18f * pace * outer);
                        else if (hops) Bend(figure, joint, leap * 62f);
                        else if (low) Bend(figure, joint, 0f, step * side * 26f * pace * outer);
                        else Bend(figure, joint, step * side * 30f * pace);
                        break;
                    case Role.Arm:
                        if (moth) Bend(figure, joint, 0f, 0f, (12f + 46f * Mathf.Sin(t * 17f)) * -outer);
                        else if (crab) Bend(figure, joint, -8f - 14f * Mathf.Max(0f, Mathf.Sin(t * 1.3f + side)), 10f * Mathf.Sin(t * 0.8f + side) * outer);
                        else if (hops) Bend(figure, joint, -leap * 48f);
                        else if (low) Bend(figure, joint, 0f, step * side * 26f * pace * outer);
                        else Bend(figure, joint, step * side * 30f * pace);
                        break;
                }
            }
            root.localScale = new Vector3(1f + hurt * 0.07f, 1f - hurt * 0.09f, 1f + hurt * 0.07f);
            Light(figure, new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(animal.MiddleY), Mathf.FloorToInt(at.z)), animal.Hurt > 0f ? 0.8f : 0f, 1.5f, 0f);
        }
    }
}
