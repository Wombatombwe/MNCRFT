using System.Linq;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glubina
{
    /// <summary>Turns input into movement and digging, and animates the camera and the hands.</summary>
    public sealed class Player : MonoBehaviour
    {
        const float WalkSpeed = 4.3f, RunSpeed = 6.2f, Reach = 4.6f, MouseSpeed = 0.09f;

        Run run;
        Siege siege;
        WorldView view;
        Sounds sounds;
        Hud hud;
        Body body;
        Camera eye;
        Transform hand, lamp;
        GameObject tool;
        PersonView person;
        Sight3 sight;
        /// <summary>The end of the handle where the hand is, in the model itself.</summary>
        Transform gripped;
        Vector3 grip;
        /// <summary>Where the eyes are and what they look at. The camera may stand elsewhere.</summary>
        Vector3 eyes, along;
        float far, gesturing, toMouth, strike;
        Moves moves;
        Animation swing;
        string shownTool;
        Vector3 toolAt;
        /// <summary>From 1 to 0: a shot kicks back, a blow with the hand goes forward, a new thing comes up from below.</summary>
        float recoil, thrust, rise;
        bool toldPick;
        float yaw, pitch, walked, stepAt, digSoundIn, smoothY, sitting;
        Vector2 velocity;

        public Cell Feet => body.Feet;
        public Body Body => body;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Cell? Target { get; private set; }

        public void Begin(Run newRun, Siege newSiege, WorldView newView, Sounds newSounds, Hud newHud, Camera camera, Body newBody, float newYaw, float newPitch)
        {
            run = newRun;
            siege = newSiege;
            view = newView;
            sounds = newSounds;
            hud = newHud;
            eye = camera;
            body = newBody;
            yaw = newYaw;
            pitch = newPitch;
            smoothY = body.Y;
            hand = new GameObject("Hand").transform;
            hand.SetParent(eye.transform, false);
            lamp = Instantiate(Art.Load<GameObject>("Models/Lamp"), hand).transform;
            lamp.localPosition = new Vector3(-0.47f, -0.42f, 0.78f);
            lamp.localScale *= 0.34f;
            person = new PersonView(view, hand);
            Dress();
            Place();
        }

        void OnDestroy() => person?.Destroy();

        internal PersonView Person => person;
        internal Sight3 Sight => sight;

        /// <summary>Puts on the looks that are chosen in the run.</summary>
        public void Dress()
        {
            dressed = (run.Changes, Settings.Now.armour);
            person.Wear(run.Looks, dressed.seen ? new[] { run.Worn(Slot.Helm), run.Worn(Slot.Chest), run.Worn(Slot.Legs), run.Worn(Slot.Boots) } : null);
        }

        /// <summary>What was worn when the person was dressed last.</summary>
        (int changes, bool seen) dressed;

        /// <summary>From the eyes, from behind, from the front.</summary>
        public void ChangeSight() => See((Sight3)(((int)sight + 1) % 3));

        internal void See(Sight3 from)
        {
            sight = from;
            far = 0f;
            person.See(sight, Settings.Now.body);
            ShowHands(shown);
        }

        /// <summary>After the settings have changed.</summary>
        public void Adjust() => person.See(sight, Settings.Now.body);

        /// <summary>Shows the gesture that belongs to the person, for all around to see.</summary>
        public void Gesture()
        {
            if (sight == Sight3.Eyes) See(Sight3.Front);
            gesturing = Figure.GestureSeconds;
            Speak("hi");
        }

        /// <summary>In the voice of the person. Some never say a word.</summary>
        public void Speak(string what, float volume = 0.8f)
        {
            int voice = run.Looks[Trait.Voice];
            if (voice != Voices.Silent) sounds.Play($"voice_{voice}_{what}", null, volume);
        }

        bool shown = true;

        public void ShowHands(bool on)
        {
            shown = on;
            hand.gameObject.SetActive(on && sight == Sight3.Eyes);
        }

        /// <summary>For tests: stand in a cell and look in a direction.</summary>
        internal void Stand(Cell feet, float newYaw, float newPitch)
        {
            body = new Body(run.World, feet);
            smoothY = body.Y;
            yaw = newYaw;
            pitch = newPitch;
            velocity = Vector2.zero;
            Place();
        }

        /// <summary>After being moved by the rules.</summary>
        public void Stop()
        {
            velocity = Vector2.zero;
            smoothY = body.Y;
            Place();
        }

        internal void Look(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = newPitch;
        }

        /// <summary>Whatever is chosen in the bag is in the hand: a tool, a model or a small block.</summary>
        void ShowTool()
        {
            Block held = run.Bag.Held;
            string model = Pieces.Has(held) ? "Piece" + (int)held : Pictures.Model(held, run), wanted = held == Block.Air ? "" : model ?? view.Style + held;
            if (shownTool == wanted) return;
            shownTool = wanted;
            if (tool) Destroy(tool);
            tool = null;
            swing = null;
            gripped = null;
            rise = 1f;
            if (held == Block.Air)
            {
                person.Give(null, false, Vector3.zero, 1f);
                return;
            }
            tool = new GameObject("Tool");
            tool.transform.SetParent(hand, false);
            if (model == null)
            {
                Hold(new Vector3(0.5f, -0.42f, 0.82f), new Vector3(6f, 38f, 0f), 0.2f);
                view.Carve(held, tool.transform);
                person.Give(tool, true, Vector3.zero, 0.36f);
                return;
            }
            GameObject made = Instantiate(Pieces.Has(held) ? Pieces.Now.Model(held) : Art.Load<GameObject>("Models/" + model), tool.transform);
            made.SetActive(true);
            swing = made.GetComponentInChildren<Animation>();
            if (held == Block.Pick) Hold(new Vector3(0.4f, -0.46f, 0.72f), new Vector3(8f, 68f, 0f), 0.48f);
            else if (held != Block.Weapon) HoldThing(held, made);
            else if (run.Hero == Hero.Sapper) Hold(new Vector3(0.36f, -0.32f, 0.7f), new Vector3(0f, 0f, -12f), 0.3f);
            else if (run.Hero == Hero.Archer && run.Second) Hold(new Vector3(0.3f, -0.34f, 0.66f), new Vector3(-4f, -4f, 0f), 0.62f);
            else if (run.Hero == Hero.Archer) Hold(new Vector3(0.3f, -0.42f, 0.7f), new Vector3(0f, -4f, -14f), 0.62f);
            else if (run.Hero == Hero.Mage && run.Second) Hold(new Vector3(0.36f, -0.36f, 0.66f), new Vector3(28f, 0f, 8f), 0.62f);
            else if (run.Hero == Hero.Mage) Hold(new Vector3(0.4f, -0.5f, 0.75f), new Vector3(16f, 0f, 6f), 0.62f);
            else Hold(new Vector3(0.38f, -0.42f, 0.66f), new Vector3(18f, 62f, 8f), 0.55f);
            if (Grip(held) is Vector3 at)
            {
                gripped = made.GetComponentInChildren<MeshFilter>().transform;
                grip = at;
                person.Give(made, false, grip, held == Block.Pick ? 0.95f : 1f);
            }
            else person.Give(tool, true, Vector3.zero, tool.transform.localScale.x * 1.25f);
        }

        /// <summary>Where a thing is held, or null when it only lies on the hand.</summary>
        Vector3? Grip(Block held)
        {
            Vector3 At(float along, float back = 0f) => new Vector3(0f, back, along) / 16f;
            if (held == Block.Pick) return At(2.4f);
            if (held == Block.Torch) return At(3f);
            if (held != Block.Weapon) return null;
            switch (run.Hero)
            {
                case Hero.Warrior: return At(run.Second ? 2.6f : 1.9f);
                case Hero.Archer: return run.Second ? At(-1.3f, 3.8f) : At(8f);
                case Hero.Mage: return At(run.Second ? 2.6f : 3f);
                default: return null;
            }
        }

        /// <summary>Things of any size are held at the same one, by their middle.</summary>
        void HoldThing(Block held, GameObject made)
        {
            Transform root = tool.transform;
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.localScale = Vector3.one / hand.lossyScale.x;
            Bounds all = default;
            foreach (Renderer part in made.GetComponentsInChildren<Renderer>())
                if (all.size == Vector3.zero) all = part.bounds;
                else all.Encapsulate(part.bounds);
            made.transform.position -= all.center;
            bool tall = held == Block.Torch || held == Block.Door;
            float size = (tall ? 0.42f : 0.27f) / Mathf.Max(all.size.x, all.size.y, all.size.z);
            Hold(new Vector3(0.48f, tall ? -0.36f : -0.4f, 0.8f), new Vector3(tall ? 6f : 4f, 32f, tall ? -8f : 0f), size);
        }

        void Hold(Vector3 at, Vector3 turn, float size)
        {
            toolAt = at;
            tool.transform.localPosition = at;
            tool.transform.localRotation = Quaternion.Euler(turn);
            tool.transform.localScale = Vector3.one * size;
        }

        /// <summary>Reads input and moves. Called only while the run is being played. Whoever is busy with the bag stands still.</summary>
        public void Play(float seconds, bool busy)
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys == null || mouse == null) return;

            Vector2 look = busy ? Vector2.zero : mouse.delta.ReadValue() * (MouseSpeed * Settings.Now.mouse / 100f);
            yaw += look.x;
            pitch = Mathf.Clamp(pitch + (Settings.Now.invert ? look.y : -look.y), -89f, 89f);

            Vector2 wish = busy ? Vector2.zero : new Vector2(Axis(keys.dKey, keys.aKey), Axis(keys.wKey, keys.sKey));
            float speed = (keys.leftShiftKey.isPressed ? RunSpeed : WalkSpeed) * (run.Hero == Hero.Archer ? 1.1f : 1f) * siege.Pace;
            float angle = yaw * Mathf.Deg2Rad;
            wish = Vector2.ClampMagnitude(wish, 1f) * speed;
            wish = new Vector2(wish.x * Mathf.Cos(angle) + wish.y * Mathf.Sin(angle), wish.y * Mathf.Cos(angle) - wish.x * Mathf.Sin(angle));
            if (siege.Riding != null)
            {
                Vector2 way = wish / speed;
                siege.Drive(way.x, way.y);
                wish = velocity = Vector2.zero;
            }
            velocity = Vector2.Lerp(velocity, wish, 1f - Mathf.Exp(-seconds * (body.Grounded ? 14f : 4f)));

            float x = body.X, z = body.Z;
            if (siege.Riding == null) body.Step(velocity.x, velocity.y, !busy && keys.spaceKey.isPressed, seconds);
            if (body.LandingDamage > 0f) run.Land(body.LandingDamage);
            if (body.Grounded && siege.Riding == null) walked += new Vector2(body.X - x, body.Z - z).magnitude;
            if (walked >= stepAt)
            {
                stepAt = walked + 1.9f;
                if (walked > 0.1f)
                {
                    string ground = Sounds.Material(run.World.Thing(run.World.IsLow(body.Feet) ? body.Feet : body.Feet.Down));
                    if (body.Depth > 0.15f) sounds.Play("wade", null, 0.5f);
                    else sounds.Play(ground == "soft" ? "step_soft" : "step_stone", null, 0.8f);
                }
            }

            Move(seconds, wish.magnitude > 0.1f);
            Place();
            if (!busy)
            {
                Aim();
                if (!Fight(mouse)) Dig(mouse, seconds);
                if (mouse.rightButton.wasPressedThisFrame) Put();
            }
            else run.StopMining();
            if (busy) return;
            if (keys.qKey.wasPressedThisFrame) Special();
            Blow(keys.hKey.isPressed, seconds);
            if (keys.gKey.wasPressedThisFrame) Eat();
            if (keys.vKey.wasPressedThisFrame) ChangeSight();
            if (keys.bKey.wasPressedThisFrame) Gesture();
            if (keys.fKey.wasPressedThisFrame)
            {
                run.ToggleLamp();
                sounds.Play("place", null, 0.4f);
            }
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl plus, UnityEngine.InputSystem.Controls.KeyControl minus) =>
            (plus.isPressed ? 1f : 0f) - (minus.isPressed ? 1f : 0f);

        /// <summary>What lies before the eyes, and the free cell in front of it.</summary>
        void Aim()
        {
            found = Glubina.Core.Sight.Find(run.World, eyes.x, eyes.y, eyes.z, along.x, along.y, along.z, Reach, out aim);
            (hit, before) = (aim.Hit, aim.Before);
            Target = found ? hit : (Cell?)null;
        }

        bool found;
        Cell hit, before;
        Aim aim;

        /// <summary>The weapon strikes whenever it is in the hand. Anything else hits only who stands in the way.</summary>
        bool Fight(Mouse mouse)
        {
            if (!mouse.leftButton.isPressed) return false;
            Vector3 from = eyes;
            bool weapon = run.Bag.Held == Block.Weapon, struck;
            if (weapon)
            {
                struck = siege.Strike(from.x, from.y, from.z, along.x, along.y, along.z);
                if (found && !toldPick && siege.Enemies.All(e => e.Asleep) && mouse.leftButton.wasPressedThisFrame && run.World.IsSolid(hit))
                {
                    toldPick = true;
                    hud.Say("Оружием породу не взять: возьми в руку кирку", 4f);
                }
            }
            else if (!siege.Punch(from.x, from.y, from.z, along.x, along.y, along.z, out struck)) return false;
            run.StopMining();
            if (!struck) return true;
            Swing();
            if (weapon) recoil = 1f;
            sounds.Play(!weapon ? "swing" : run.Hero == Hero.Archer ? "bow" : run.Hero == Hero.Mage ? "cast" : "swing", null, !weapon ? 0.5f : run.Hero == Hero.Mage && run.Second ? 0.45f : 0.8f);
            return true;
        }

        void Swing()
        {
            strike = 1f;
            gesturing = 0f;
            if (swing)
            {
                swing.Stop();
                swing.Play();
            }
            else if (run.Bag.Held != Block.Weapon) thrust = 1f;
        }

        void Special()
        {
            if (!siege.Special(body, along.x, along.y, along.z))
            {
                if (siege.SpecialRest > 0f) hud.Say($"{Hud.SpecialName(run.Hero)}: будет через {Mathf.CeilToInt(siege.SpecialRest)} с");
                return;
            }
            recoil = 1f;
            if (run.Hero == Hero.Archer || run.Hero == Hero.Sapper)
            {
                sounds.Play(run.Hero == Hero.Archer ? "bow" : "swing");
                return;
            }
            bool frost = run.Hero == Hero.Mage;
            sounds.Play(frost ? "frost" : "slam");
            Block dust = frost ? Block.Crystal : run.World.Get(body.Feet.Down);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f, away = frost ? 4.5f : 3f;
                view.Burst(body.Feet + new Cell(Mathf.RoundToInt(Mathf.Cos(angle) * away), 0, Mathf.RoundToInt(Mathf.Sin(angle) * away)), dust, 6);
            }
        }

        /// <summary>Eats this, or what suits the moment.</summary>
        void Eat(Block? wanted = null)
        {
            Block? meal = wanted is Block one ? run.Eat(one) ? one : (Block?)null : run.Eat();
            sounds.Play(meal.HasValue ? "place" : "deny", null, 0.7f);
            if (meal.HasValue)
            {
                toMouth = 1f;
                if (wanted.HasValue) thrust = 1f;
                hud.Say(meal == Block.Stew ? "Горячая похлёбка: сытно, и раны затягиваются" : meal == Block.Berries ? "Ягоды" : meal == Block.Meat ? "Мясо с охоты: сытно" : "Сырой гриб. Из грибов и ягод у Горна выйдет похлёбка");
            }
            else hud.Say(run.Count(Block.Berries) + run.Count(Block.Mushroom) + run.Count(Block.Meat) + run.Count(Block.Stew) > 0 ? "Ты сыт" : "Нечего есть: ягоды растут на лугах, грибы в пещерах, а мясо даёт охота", 3f);
        }

        void Blow(bool blowing, float seconds)
        {
            float before = siege.Recalling;
            bool home = siege.Recall(body, blowing, seconds);
            if (home)
            {
                velocity = Vector2.zero;
                sounds.Play("recall");
            }
            else if (siege.Recalling > 0f)
            {
                if (before == 0f) sounds.Play("horn", null, 0.8f);
                hud.Say($"Рог зовёт…  {Mathf.RoundToInt(siege.Recalling * 100f)}%");
            }
        }

        void Dig(Mouse mouse, float seconds)
        {
            if (!mouse.leftButton.isPressed || !found)
            {
                run.StopMining();
                digSoundIn = 0f;
                return;
            }
            Block block = run.World.Get(hit), thing = run.World.Thing(hit);
            bool free = block != Block.Heart || run.HeartFree, can = run.CanBreak(block) && free;
            if (swing ? !swing.isPlaying : thrust <= 0f) Swing();
            digSoundIn -= seconds;
            if (digSoundIn <= 0f)
            {
                digSoundIn = 0.4f;
                sounds.Play(can ? "dig_" + Sounds.Material(thing) : "deny", WorldView.Centre(hit), 0.8f);
                if (can) view.Burst(before, thing, 4);
                else hud.Say(!free ? "Сердце не отдать, пока жив Хранитель" : block == Block.Site ? "Нажми E" : block == Block.Bedrock ? "Это не пробить" : run.CanMine(block) ? "Возьми в руку кирку" : "Нужна кирка получше");
            }
            if (!run.Mine(hit, seconds)) return;
            sounds.Play("break", WorldView.Centre(hit));
            view.Burst(hit, thing, 18);
            if (block == Block.Chest) hud.Say("В сундуке припасы: руда, факелы и опоры");
            else if (block == Block.Hearth) hud.Say("Горн в сумке. Поставь его там, где будет дом", 5f);
            else if (block == Block.BerryBush) hud.Say("Ягоды можно съесть: G", 3f);
        }

        /// <summary>The right button: puts down or eats what is in the hand.</summary>
        void Put()
        {
            Block held = run.Bag.Held;
            if (held == Block.Air || held == Block.Pick || held == Block.Weapon) return;
            bool food = Run.Meal(held).food > 0f;
            if (held == Block.Cart)
            {
                if (!found || siege.PutCart(hit, along.x, along.z)) return;
                sounds.Play("deny", null, 0.5f);
                hud.Say(run.World.Get(hit) == Block.Rail ? "Здесь уже стоит вагонетка" : "Вагонетку ставят на рельсы");
            }
            else if (found && run.Build(aim, held, body.Feet, along.x, along.z))
            {
                thrust = 1f;
                sounds.Play("place", WorldView.Centre(before));
                if (held == Block.Hearth) hud.Say("Теперь твой дом здесь: сюда вернёт рог, здесь очнёшься после смерти", 6f);
            }
            else if (food) Eat(held);
            else if (Blocks.IsArmour(held)) Wear(held);
            else if (found)
            {
                sounds.Play("deny", null, 0.5f);
                if (held == Block.Torch && run.World.Water(before) > 1) hud.Say("Под водой факел не горит");
                else if (Blocks.IsItem(held)) hud.Say(Hud.Describe(held, run).title + ": " + Hud.Describe(held, run).text.ToLowerInvariant(), 3f);
            }
        }

        /// <summary>Puts on the armour in the hand.</summary>
        void Wear(Block piece)
        {
            if (!run.Wear(piece))
            {
                sounds.Play("deny", null, 0.5f);
                hud.Say("Это уже надето");
                return;
            }
            thrust = 1f;
            sounds.Play(Hud.WearSound(piece), null, 0.8f);
            Mail mail = Armours.MailOf(piece);
            hud.Say(run.Suited(mail) ? $"Полный набор! {Hud.Boon(mail)}" : $"{Hud.Describe(piece, run).title}. Защита {run.Guard}%", run.Suited(mail) ? 5f : 3f);
        }

        /// <summary>The cart has moved on, and the eyes with it.</summary>
        public void Ride() => Place();

        /// <summary>Puts the camera and hands where the body is.</summary>
        void Place()
        {
            ShowTool();
            if (dressed != (run.Changes, Settings.Now.armour)) Dress();
            // Steps are smoothed, falls are not.
            sitting = Mathf.MoveTowards(sitting, siege.Riding != null ? 0.5f : 0f, Time.deltaTime * 2.5f);
            smoothY = siege.Riding == null && (body.Y > smoothY && body.Y < smoothY + 1.6f || body.Grounded && body.Y < smoothY && body.Y > smoothY - 0.7f) ? Mathf.Lerp(smoothY, body.Y, 1f - Mathf.Exp(-Time.deltaTime * 18f)) : body.Y;
            // The camera itself never sways or shakes, only the hands do.
            float bob = Mathf.Sin(walked * 3.3f) * 0.035f * Mathf.Clamp01(velocity.magnitude / WalkSpeed);
            eyes = new Vector3(body.X, smoothY + Body.EyeHeight - sitting, body.Z);
            Quaternion gaze = Quaternion.Euler(pitch, yaw, 0f);
            along = gaze * Vector3.forward;
            if (sight == Sight3.Eyes) eye.transform.SetPositionAndRotation(eyes, gaze);
            else StepAway(gaze);
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 5f);
            thrust = Mathf.MoveTowards(thrust, 0f, Time.deltaTime * 4.5f);
            rise = Mathf.MoveTowards(rise, 0f, Time.deltaTime * 6f);
            if (tool) tool.transform.localPosition = toolAt + new Vector3(0f, -0.4f * rise * rise, (swing ? 0f : -0.12f * recoil * recoil) + 0.2f * Mathf.Sin(thrust * Mathf.PI));
            hand.localPosition = new Vector3(Mathf.Sin(walked * 1.65f) * 0.012f, -Mathf.Abs(bob) * 0.6f, 0f);

            Cell head = body.Feet.Up;
            float sky = run.Light.Sky(head) / 15f, light = run.Light.Lamp(head) / 15f;
            if (tool) view.Paint(tool, sky, light, run.Bag.Held == Block.Torch ? 1.2f : 0f);
            view.Paint(lamp.gameObject, sky, light, run.LampOn ? 1.3f : 0f, view.Blue * 0.85f);
            moves.Down = pitch;
            moves.Holding = run.Bag.Held != Block.Air;
            moves.Lamp = true;
            moves.Strike = strike = Mathf.MoveTowards(strike, 0f, Time.deltaTime * 3.4f);
            moves.ToMouth = Mathf.Max(Mathf.Sin(toMouth * Mathf.PI), siege.Recalling > 0f ? 1f : 0f);
            toMouth = Mathf.MoveTowards(toMouth, 0f, Time.deltaTime * 1.6f);
            moves.Gesture = run.Looks[Trait.Gesture];
            moves.Gesturing = gesturing = Mathf.MoveTowards(gesturing, 0f, Time.deltaTime);
            moves.Riding = siege.Riding != null;
            moves.Swimming = body.Swimming;
            person.Place(new Vector3(body.X, smoothY - (moves.Riding ? 0.35f : 0f), body.Z), yaw, moves, sky, light, run.LampOn, run.Bag.Held == Block.Torch, eye, Time.deltaTime);
        }

        /// <summary>What the legs have to do.</summary>
        void Move(float seconds, bool wants)
        {
            Vector2 ahead = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
            moves.Speed = siege.Riding != null ? 0f : Mathf.Lerp(moves.Speed, body.Grounded || body.Swimming ? velocity.magnitude : 0f, 1f - Mathf.Exp(-seconds * 14f));
            if (moves.Speed < 0.15f && !wants) moves.Speed = 0f;
            moves.Along = velocity.sqrMagnitude > 0.1f ? Vector2.Dot(velocity.normalized, ahead) : 1f;
            bool air = !body.Grounded && !body.Swimming && siege.Riding == null;
            if (air && !moves.InAir && Keyboard.current.spaceKey.isPressed && Random.value < 0.3f) Speak("hop", 0.35f);
            moves.InAir = air;
            if (wants) gesturing = 0f;
        }

        /// <summary>The camera stands behind a shoulder or before the face, but never in the rock.</summary>
        void StepAway(Quaternion gaze)
        {
            bool front = sight == Sight3.Front;
            Quaternion turn = front ? Quaternion.Euler(-pitch, yaw + 180f, 0f) : gaze;
            Vector3 beside = eyes + (front ? Vector3.down * 0.15f : gaze * new Vector3(0.45f, 0.12f, 0f)), back = turn * Vector3.back;
            if (!Free(beside)) beside = eyes;
            float free = 0f, most = front ? 2.8f : 3.3f;
            while (free < most && Free(beside + back * (free + 0.25f))) free += 0.1f;
            far = free < far ? free : Mathf.MoveTowards(far, free, Time.unscaledDeltaTime * 9f);
            eye.transform.SetPositionAndRotation(beside + back * far, turn);
            if (front) return;
            // The hand goes where the middle of the picture shows, not beside it.
            Vector3 seen = eye.transform.position;
            Vector3 aimed = Glubina.Core.Sight.Find(run.World, seen.x, seen.y, seen.z, along.x, along.y, along.z, far + Reach, out Aim there)
                ? seen + along * Mathf.Max(far + 0.6f, Vector3.Dot(WorldView.Centre(there.Hit) - seen, along)) : seen + along * (far + Reach);
            along = (aimed - eyes).normalized;
        }

        bool Free(Vector3 at)
        {
            const float room = 0.16f;
            for (int i = 0; i < 8; i++)
            {
                var corner = at + new Vector3((i & 1) == 0 ? -room : room, (i & 2) == 0 ? -room : room, (i & 4) == 0 ? -room : room);
                if (run.World.IsSolid(new Cell(Mathf.FloorToInt(corner.x), Mathf.FloorToInt(corner.y), Mathf.FloorToInt(corner.z)))) return false;
            }
            return true;
        }

        // Blows are played after Update, and the hands follow them.
        void LateUpdate()
        {
            if (person == null || !hand.gameObject.activeInHierarchy) return;
            person.Hands = true;
            Transform from = eye.transform;
            Vector3 elbow = from.TransformPoint(new Vector3(0.62f, -0.95f, 0.18f) + hand.localPosition);
            if (gripped)
            {
                Vector3 way = gripped.TransformDirection(Vector3.forward);
                person.ReachRight(gripped.TransformPoint(grip), way, elbow);
            }
            else if (tool)
            {
                // It lies on the hand, which comes from below.
                Vector3 at = tool.transform.localPosition + new Vector3(0.05f, -0.17f, 0.02f);
                person.ReachRight(hand.TransformPoint(at), from.TransformDirection(new Vector3(-0.35f, 0.25f, 1f).normalized), elbow);
            }
            else
            {
                Vector3 at = new Vector3(0.4f, -0.4f - 0.4f * rise * rise, 0.62f + 0.3f * Mathf.Sin(thrust * Mathf.PI));
                person.ReachRight(hand.TransformPoint(at), from.TransformDirection(new Vector3(-0.2f, 0.75f, 0.6f).normalized), elbow);
            }
            person.ReachLeft(lamp.position + from.up * 0.222f, from.right, from.TransformPoint(new Vector3(-1.25f, -0.44f, 0.3f) + hand.localPosition));
        }

        public Vector3 LampPosition => eyes + Quaternion.Euler(pitch, yaw, 0f) * new Vector3(-0.3f, -0.1f, 0.1f);
    }
}
