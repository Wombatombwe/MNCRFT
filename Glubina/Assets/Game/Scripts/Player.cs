using System.Linq;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glubina
{
    /// <summary>Turns input into movement and digging, and animates the camera and the hands.</summary>
    public sealed class Player : MonoBehaviour
    {
        const float WalkSpeed = 4.3f, RunSpeed = 6.2f, GuardPace = 0.55f, ReelPace = 0.35f, Buffer = 0.25f, Reach = 4.6f, MouseSpeed = 0.09f;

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
        string shownTool;
        Vector3 toolAt;
        /// <summary>From 1 to 0: a shot kicks back, a blow with the hand goes forward, a new thing comes up from below.</summary>
        float recoil, thrust, rise;
        bool toldPick;
        /// <summary>The movements of the tool or weapon in the hand, and what is seen of it before the eyes.</summary>
        readonly ArmPlay play = new ArmPlay();
        ArmModel armed;
        Gleam gleam;
        /// <summary>The hands before the eyes are as much smaller as the person is nearer, and farther away than real arms would be.</summary>
        const float Near = 0.62f;
        static readonly Vector3 Eyes = new Vector3(0.29f, -0.33f, 0.64f);
        /// <summary>A blow has begun and will land; how many blows a tool has struck; something is still in the air.</summary>
        bool coming, thrown;
        int struckBlows, shots;
        float lampAside, breath;
        float yaw, pitch, walked, stepAt, digSoundIn, smoothY, sitting;
        Vector2 velocity;
        /// <summary>A key pressed a moment too early still counts.</summary>
        float rollWish, blowWish;
        bool rolled;

        /// <summary>The movements of the tool or weapon in the hand.</summary>
        internal ArmPlay Wielding => play;
        public Cell Feet => body.Feet;
        public Body Body => body;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Cell? Target { get; private set; }
        /// <summary>The mouse is needed for something else: nothing is dug, struck or put down.</summary>
        public bool HandsBusy;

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
            gleam = new Gleam(hand);
            Dress();
            Place();
        }

        void OnDestroy()
        {
            person?.Destroy();
            gleam?.Destroy();
        }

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
            Arm? arm = run.Arm;
            GameObject wood = view.Woods.Model(held) ?? view.Sown.Model(held) ?? view.Wild.Model(held) ?? view.Panes.Model(held);
            string model = wood || Pieces.Has(held) ? "Piece" + (int)held + (held == Block.Bucket && run.BucketWater > 0 ? " full" : "") : Pictures.Model(held), wanted = held == Block.Air ? "" : arm is Arm it ? $"Arm {it.Kind} {it.Ore} {it.Own}" : model ?? view.Style + held;
            if (shownTool == wanted) return;
            shownTool = wanted;
            if (tool) Destroy(tool);
            tool = null;
            armed = null;
            coming = false;
            play.Take(arm);
            gripped = null;
            rise = 1f;
            if (held == Block.Air)
            {
                person.Give(null, false, Vector3.zero, 1f);
                return;
            }
            tool = new GameObject("Tool");
            tool.transform.SetParent(hand, false);
            if (arm is Arm inHand)
            {
                armed = new ArmModel(inHand, tool.transform);
                person.Give(inHand);
                return;
            }
            if (model == null)
            {
                Hold(new Vector3(0.5f, -0.42f, 0.82f), new Vector3(6f, 38f, 0f), 0.2f);
                view.Carve(held, tool.transform);
                person.Give(tool, true, Vector3.zero, 0.36f);
                return;
            }
            GameObject made = Instantiate(wood ? wood : Pieces.Has(held) ? Pieces.Now.Model(held) : Art.Load<GameObject>("Models/" + model), tool.transform);
            made.SetActive(true);
            HoldThing(held, made);
            if (Grip(held) is Vector3 at)
            {
                gripped = made.GetComponentInChildren<MeshFilter>().transform;
                grip = at;
                person.Give(made, false, grip, 1f);
            }
            else person.Give(tool, true, Vector3.zero, tool.transform.localScale.x * 1.25f);
        }

        /// <summary>Where a thing is held, or null when it only lies on the hand.</summary>
        Vector3? Grip(Block held)
        {
            Vector3 At(float along, float back = 0f) => new Vector3(0f, back, along) / 16f;
            return held == Block.Torch ? At(3f) : (Vector3?)null;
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
            bool tall = held == Glazing.Item(Pane.Door) || held == Block.Torch || held == Block.Door || held == Block.Branch || Blocks.IsSapling(held);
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
            if (!busy && !HandsBusy && mouse.middleButton.wasPressedThisFrame) Watch();
            if (siege.Locked is Enemy foe && !busy) Follow(foe, seconds);
            else
            {
                yaw += look.x;
                pitch = Mathf.Clamp(pitch + (Settings.Now.invert ? look.y : -look.y), -89f, 89f);
            }

            Vector2 wish = busy ? Vector2.zero : new Vector2(Axis(keys.dKey, keys.aKey), Axis(keys.wKey, keys.sKey));
            bool hurries = keys.leftShiftKey.isPressed && wish != Vector2.zero && !siege.Guarding && siege.Reeling <= 0f && !siege.Rolling && siege.Riding == null && siege.Sprint(body, seconds);
            float speed = (hurries ? RunSpeed : WalkSpeed) * (siege.Reeling > 0f ? ReelPace : siege.Guarding ? GuardPace : 1f) * (run.Hero == Hero.Archer ? 1.1f : 1f) * siege.Pace;
            float angle = yaw * Mathf.Deg2Rad;
            wish = Vector2.ClampMagnitude(wish, 1f) * speed;
            wish = new Vector2(wish.x * Mathf.Cos(angle) + wish.y * Mathf.Sin(angle), wish.y * Mathf.Cos(angle) - wish.x * Mathf.Sin(angle));
            if (siege.Riding != null)
            {
                Vector2 way = wish / speed;
                siege.Drive(way.x, way.y);
                wish = velocity = Vector2.zero;
            }
            Duel(keys, mouse, busy, wish, angle, seconds);
            // A roll ends where the rules say, without sliding on.
            if (rolled && !siege.Rolling) velocity = wish;
            rolled = siege.Rolling;
            velocity = rolled ? new Vector2(siege.RollX, siege.RollZ) : Vector2.Lerp(velocity, wish, 1f - Mathf.Exp(-seconds * (body.Grounded ? 14f : 4f)));

            float x = body.X, z = body.Z;
            if (siege.Riding == null) body.Step(velocity.x, velocity.y, !busy && !siege.Rolling && keys.spaceKey.isPressed, seconds);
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
                if (HandsBusy || siege.Rolling || siege.Reeling > 0f)
                {
                    run.StopMining();
                    coming = false;
                    furrow = null;
                    play.Keep(false, seconds);
                }
                else
                {
                    if (Till()) run.StopMining();
                    else if (!Fight(mouse)) Dig(mouse, seconds);
                    if (mouse.rightButton.wasPressedThisFrame) Put();
                }
            }
            else
            {
                run.StopMining();
                coming = false;
                furrow = null;
                play.Keep(false, seconds);
            }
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

        /// <summary>Rolls, guards and pushes blows aside.</summary>
        void Duel(Keyboard keys, Mouse mouse, bool busy, Vector2 wish, float angle, float seconds)
        {
            bool free = !busy && !HandsBusy;
            rollWish = !free ? 0f : keys.leftCtrlKey.wasPressedThisFrame ? Buffer : rollWish - seconds;
            blowWish = !free ? 0f : mouse.leftButton.wasPressedThisFrame ? Buffer : blowWish - seconds;
            var ahead = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            if (rollWish > 0f)
            {
                // Without a way to go it goes back, away from the blow.
                Vector2 way = wish.sqrMagnitude > 0.01f ? wish : -ahead;
                if (siege.Roll(body, way.x, way.y))
                {
                    rollWish = 0f;
                    moves.RollWay = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
                    BreakOff();
                }
            }
            bool armedForIt = run.Arm is Arm arm && arm.Group != ArmGroup.Shot;
            if (free && keys.rKey.wasPressedThisFrame && armedForIt && siege.Parry(ahead.x, ahead.y))
            {
                BreakOff();
                play.Parry();
                sounds.Play("swing", null, 0.6f);
            }
            Plough(free, mouse);
            siege.Guard(free && armedForIt && !coming && !ploughing && mouse.rightButton.isPressed, ahead.x, ahead.y);
            play.Guards = siege.Guarding;
            if (siege.Guarding || siege.Rolling) gesturing = 0f;
        }

        /// <summary>The right button was pressed to plough with the hoe, and is still held: until then it raises no guard.</summary>
        bool ploughing;
        /// <summary>Where the hoe is about to fall.</summary>
        Cell? furrow;

        /// <summary>With a hoe the right button ploughs when it is pressed over earth and nobody near means harm. In a fight, and over anything else, it guards as with every tool.</summary>
        void Plough(bool free, Mouse mouse)
        {
            bool held = free && mouse.rightButton.isPressed && run.Arm?.Kind == ArmKind.Hoe && !siege.Threatened(body);
            if (!held) ploughing = false;
            else if (mouse.rightButton.wasPressedThisFrame)
            {
                ploughing = found && run.CanTill(hit);
                if (!ploughing && found && Run.Ploughs(run.World.Get(hit))) hud.Say("Пахать можно только открытую землю: сверху не должно быть ни блоков, ни воды", 3f);
            }
        }

        /// <summary>Ploughs one place after another as long as the button is held. True while the hoe is at it.</summary>
        bool Till()
        {
            if (furrow is Cell c)
            {
                if (run.Arm?.Kind != ArmKind.Hoe || !play.Busy) furrow = null;
                else if (play.Lands())
                {
                    furrow = null;
                    int seeds = Seeds();
                    if (run.Till(c))
                    {
                        Find(seeds);
                        sounds.Play("dig_" + Sounds.Material(Block.Tilled), WorldView.Centre(c), 0.9f);
                        view.Burst(c.Up, Block.Dirt, 10);
                    }
                }
                return true;
            }
            if (!ploughing) return false;
            if (play.Busy || !found || !run.CanTill(hit)) return true;
            furrow = hit;
            Swing(run.Arm.Value.Info.Wind);
            return true;
        }

        /// <summary>A blow that has begun does not land.</summary>
        void BreakOff()
        {
            furrow = null;
            coming = false;
            run.StopMining();
            play.Stop();
        }

        /// <summary>Keeps an enemy in view, or lets go of it.</summary>
        void Watch()
        {
            bool had = siege.Locked != null;
            if (siege.Lock(eyes.x, eyes.y, eyes.z, along.x, along.y, along.z)) sounds.Play("lever", null, 0.3f);
            else if (!had) hud.Say("Рядом нет врага, за которым можно следить", 2f);
        }

        static Vector3 Middle(Enemy foe) => new Vector3(foe.Body.X, foe.MiddleY, foe.Body.Z);

        /// <summary>The eyes go after an enemy, quickly but not at once.</summary>
        void Follow(Enemy foe, float seconds)
        {
            Vector3 to = Middle(foe) - eyes;
            var flat = new Vector2(to.x, to.z);
            float soon = 1f - Mathf.Exp(-seconds * 12f);
            // Someone right overhead or underfoot would only spin the picture.
            if (flat.magnitude > 0.3f) yaw += Mathf.DeltaAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) * soon;
            pitch = Mathf.Clamp(Mathf.Lerp(pitch, -Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg * 0.8f + (sight == Sight3.Eyes ? 0f : 6f), soon), -70f, 70f);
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

        /// <summary>
        /// The weapon strikes whenever it is in the hand: first the arm draws back, then the blow lands. Anything else hits only who
        /// stands in the way.
        /// </summary>
        bool Fight(Mouse mouse)
        {
            bool pressed = mouse.leftButton.isPressed;
            Vector3 from = eyes;
            if (siege.Guarding && !mouse.leftButton.wasPressedThisFrame) pressed = false;
            if (!Arms.IsWeapon(run.Bag.Held))
            {
                if (!pressed || !siege.Punch(from.x, from.y, from.z, along.x, along.y, along.z, out bool hitting)) return false;
                run.StopMining();
                if (!hitting) return true;
                Swing(0.06f);
                sounds.Play("swing", null, 0.5f);
                return true;
            }
            run.StopMining();
            Motion motion = play.Motion;
            if (motion.Steady)
            {
                play.Keep(pressed, Time.deltaTime);
                if (!pressed || !siege.Strike(from.x, from.y, from.z, along.x, along.y, along.z)) return true;
                gesturing = 0f;
                view.Breathe(Muzzle, along, run.Oil > 0f);
                if ((digSoundIn -= siege.WeaponEvery) > 0f) return true;
                digSoundIn = 0.3f;
                sounds.Play(motion.Sound, null, motion.Loud);
                return true;
            }
            if (coming && play.Lands())
            {
                coming = false;
                if (siege.Strike(from.x, from.y, from.z, along.x, along.y, along.z))
                {
                    shots++;
                    if (run.Arm?.Group == ArmGroup.Shot) sounds.Play(motion.Sound, null, motion.Loud);
                    if (run.Arm is Arm gun && Arms.IsGun(gun.Kind)) view.Flash(Muzzle, along, gun.Kind == ArmKind.Revolver || gun.Kind == ArmKind.Pistol ? 0.7f : gun.Kind == ArmKind.Musket ? 1f : 1.6f);
                }
            }
            pressed |= blowWish > 0f;
            if (!pressed) return coming;
            // Breathless or still pushing a blow aside: the arm does not even rise.
            if (!siege.Fit) return true;
            ArmInfo info = siege.Armed.Info;
            float every = siege.WeaponEvery, wind = info.Wind * every / info.Every;
            if (coming || thrown || siege.WeaponRest > wind || play.Reloading || play.Rise > 0.5f) return true;
            if (found && !toldPick && siege.Enemies.All(e => e.Asleep) && mouse.leftButton.wasPressedThisFrame && run.World.IsSolid(hit))
            {
                toldPick = true;
                hud.Say("Оружием породу не взять: возьми в руку кирку", 4f);
            }
            coming = true;
            blowWish = 0f;
            gesturing = 0f;
            play.Guards = false;
            play.Strike(siege.Blow, wind, every);
            return true;
        }

        Vector3 Muzzle => (sight == Sight3.Eyes ? armed : person.Held).Point(play.Motion.Muzzle);

        /// <summary>A blow with a tool, a push with anything else.</summary>
        void Swing(float wind)
        {
            strike = 1f;
            gesturing = 0f;
            if (run.Arm is Arm arm) play.Strike(struckBlows++, wind, Mathf.Max(arm.Info.Every, wind + 0.15f));
            else thrust = 1f;
        }

        /// <summary>What goes on by itself: loading, catching, and the sounds of it.</summary>
        void Handle(float seconds)
        {
            Motion motion = play.Motion;
            if (motion == null) return;
            if (thrown && !siege.Thrown && play.Arm?.Kind == ArmKind.Boomerang)
            {
                play.Reload(0.3f);
                sounds.Play("catch", null, 0.7f);
            }
            thrown = siege.Thrown && play.Arm?.Kind == ArmKind.Boomerang;
            if (siege.Reloading && !play.Busy && siege.WeaponRest > 0.3f) play.Reload(siege.WeaponRest);
            if (motion.Loading != null && (play.Reloading ? play.Passes(motion.LoadAt) : motion.Reload == null && play.Passes(motion.LoadAt))) sounds.Play(motion.Loading, null, 0.6f);
            // Air is heard before the blow is felt.
            if (coming && run.Arm?.Group == ArmGroup.Melee && play.Passes(0.6f)) sounds.Play(motion.Sound, null, motion.Loud);
            if (play.Arm?.Kind == ArmKind.Sling && play.Passes(0.15f)) sounds.Play("spin", null, 0.5f);
        }

        void Special()
        {
            if (!siege.Special(body, along.x, along.y, along.z))
            {
                if (siege.SpecialRest > 0f) hud.Say($"{Hud.SpecialName(run.Hero)}: будет через {Mathf.CeilToInt(siege.SpecialRest)} с");
                return;
            }
            recoil = 1f;
            if (Arms.IsWeapon(run.Bag.Held) && !coming && !play.Motion.Steady) play.Strike(2, 0.06f, 0.6f);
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
                hud.Say(meal == Block.Stew ? "Горячая похлёбка: сытно, и раны затягиваются" : meal == Block.Berries ? "Ягоды" : meal == Block.Meat ? "Мясо с охоты: сытно" : Crops.FruitOf(meal.Value) is var fruit && fruit != CropKind.None ? Hud.Name(fruit) + ": прямо с грядки" : "Сырой гриб. Из грибов и ягод у Горна выйдет похлёбка");
            }
            else hud.Say(run.HasFood ? "Ты сыт" : "Нечего есть: ягоды растут на лугах, грибы в пещерах, а мясо даёт охота", 3f);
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
            if (!mouse.leftButton.isPressed || !found || siege.Guarding)
            {
                run.StopMining();
                digSoundIn = 0f;
                play.Keep(false, seconds);
                return;
            }
            Block block = run.World.Get(hit), thing = run.World.Thing(hit);
            bool free = block != Block.Heart || run.HeartFree, can = run.CanBreak(block) && free;
            Arm? arm = run.Arm;
            bool steady = play.Motion?.Steady ?? false, beats = arm != null && !steady;
            play.Keep(true, seconds);
            if (beats ? !play.Busy : !steady && thrust <= 0f) Swing(arm?.Info.Wind ?? 0f);
            digSoundIn -= seconds;
            // The rock is heard when the pick meets it.
            if (beats ? play.Lands() : digSoundIn <= 0f)
            {
                digSoundIn = 0.4f;
                if (steady) sounds.Play(play.Motion.Sound, null, play.Motion.Loud);
                sounds.Play(can ? "dig_" + Sounds.Material(thing) : "deny", WorldView.Centre(hit), 0.8f);
                if (can) view.Burst(before, thing, 4);
                else hud.Say(!free ? "Сердце не отдать, пока жив Хранитель" : block == Block.Site ? "Нажми E" : block == Block.Bedrock ? "Это не пробить" : run.CanMine(block) ? "Возьми в руку кирку" : "Нужна кирка получше");
            }
            run.Facing = (along.x, along.z);
            bool felled = block == Block.Tree || Blocks.IsTree(block) && run.World.Get(Trees.Foot(run.World, hit)) == Block.Tree;
            int seeds = Seeds();
            if (!run.Mine(hit, seconds, aim.Side)) return;
            // A falling tree has sounds of its own.
            if (felled) return;
            sounds.Play("break", WorldView.Centre(hit));
            view.Burst(hit, thing, 18);
            if (block == Block.Chest) hud.Say("В сундуке припасы: руда, факелы и опоры");
            else if (block == Block.Hearth) hud.Say("Горн в сумке. Поставь его там, где будет дом", 5f);
            else if (block == Block.BerryBush) hud.Say("Ягоды можно съесть: G", 3f);
            else if (block != Block.Crop) Find(seeds);
        }

        /// <summary>The right button: puts down or eats what is in the hand.</summary>
        void Put()
        {
            Block held = run.Bag.Held;
            if (held == Block.Air || run.Arm != null) return;
            bool food = Run.Meal(held).food > 0f;
            CropKind sown = Crops.Sown(held);
            if (held == Block.Bucket) Water();
            else if (held == Block.Compost || held == Block.EtherFeed) Feed(held);
            else if (held == Block.Cart)
            {
                if (!found || siege.PutCart(hit, along.x, along.z)) return;
                sounds.Play("deny", null, 0.5f);
                hud.Say(run.World.Get(hit) == Block.Rail ? "Здесь уже стоит вагонетка" : "Вагонетку ставят на рельсы");
            }
            else if (found && run.Build(aim, held, body.Feet, along.x, along.z))
            {
                thrust = 1f;
                sounds.Play("place", WorldView.Centre(before));
                if (Blocks.IsSapling(held)) hud.Say($"Посажено. Через {Hud.Days(Grove.DaysForAnAge)} подрастёт, через {Hud.Days(Grove.DaysForAnAge * 3f)} станет взрослым", 4f);
                if (sown != CropKind.None) SaySown(sown);
                if (held == Block.Hearth) hud.Say("Теперь твой дом здесь: сюда вернёт рог, здесь очнёшься после смерти", 6f);
            }
            // Whoever aims at a field wants to sow and not to eat.
            else if (food && !(sown != CropKind.None && found && (run.World.Get(hit) == Block.Tilled || run.World.Get(hit) == Block.Crop))) Eat(held);
            else if (Blocks.IsArmour(held)) Wear(held);
            else if (found)
            {
                sounds.Play("deny", null, 0.5f);
                if (run.Refused == Planting.NoSoil) hud.Say(Hud.Soil(Trees.KindOf(held)), 4f);
                else if (run.Refused == Planting.TooClose) hud.Say($"Слишком близко к другому дереву ({Hud.Name(run.Neighbour).ToLowerInvariant()}): когда вырастут, им не хватит места. Отойди подальше", 5f);
                else if (sown != CropKind.None) hud.Say(run.World.Get(hit) == Block.Crop || run.World.Get(hit) == Block.Tilled && run.World.Get(hit.Up) == Block.Crop ? "Здесь уже растёт" : run.Unsown == Sowing.NotBelow ? "Здесь слишком светло: " + Hud.Name(sown).ToLowerInvariant() + " растёт только под землёй" : run.Unsown == Sowing.NoField ? "Сеют на вспаханную землю: возьми мотыгу и нажми правую кнопку на траве или земле" : "Здесь уже что-то растёт", 4f);
                else if (held == Block.Torch && run.World.Water(before) > 1) hud.Say("Под водой факел не горит");
                else if (Glazing.IsItem(held)) hud.Say("Здесь не поместится");
                else if (Blocks.IsItem(held)) hud.Say(Hud.Describe(held, run).title + ": " + Hud.Describe(held, run).text.ToLowerInvariant(), 3f);
            }
        }

        int Seeds()
        {
            int all = 0;
            for (CropKind kind = (CropKind)1; (int)kind < Crops.Count; kind++) all += run.Count(Crops.Seed(kind));
            return all;
        }

        /// <summary>Tells of seeds that lay in the ground.</summary>
        void Find(int before)
        {
            if (Seeds() > before) hud.Say("В земле нашлось, что посеять: смотри в сумке", 4f);
        }

        void SaySown(CropKind kind)
        {
            CropInfo info = Crops.Info(kind);
            bool early = !info.Below && (info.Seasons & siege.Season) == 0 && !siege.Fields.IsSheltered(before);
            hud.Say(early ? $"Посеяно, но будет ждать своего сезона: {Hud.Name(kind).ToLowerInvariant()} растёт {Hud.When(kind)}, а в теплице круглый год"
                : !Crops.IsWet(run.World, before.Down) ? "Посеяно. Полей из ведра: в сухой земле ничего не растёт" : $"Посеяно. Урожай через {Hud.Days(Fields.DaysForAStage * 2f)}", 5f);
        }

        /// <summary>The bucket: dips it into water, or waters a field from it.</summary>
        void Water()
        {
            if (run.BucketWater < Run.BucketHolds && run.WaterAhead(eyes.x, eyes.y, eyes.z, along.x, along.y, along.z) is Cell pond && run.Scoop(pond))
            {
                thrust = 1f;
                sounds.Play("splash", WorldView.Centre(pond), 0.6f);
                hud.Say($"Ведро полное: хватит на {Run.BucketHolds} грядок", 3f);
                return;
            }
            if (found && run.Pour(hit))
            {
                thrust = 1f;
                sounds.Play("wade", WorldView.Centre(hit), 0.8f);
                hud.Say(run.BucketWater > 0 ? $"Полито. Воды ещё на {run.BucketWater}" : "Полито. Ведро пустое", 2f);
                return;
            }
            sounds.Play("deny", null, 0.5f);
            bool field = found && run.World.Get(run.FieldOf(hit)) == Block.Tilled;
            hud.Say(field && Crops.IsWet(run.World, run.FieldOf(hit)) ? "Земля ещё влажная" : run.BucketWater == 0 ? "Ведро пустое: зачерпни воду, нажав правую кнопку на воде" : "Поливают вспаханную землю", 3f);
        }

        void Feed(Block food)
        {
            Feeding came = found ? run.Feed(hit, food, body.Feet) : Feeding.NoPlant;
            if (came == Feeding.Fine)
            {
                thrust = 1f;
                sounds.Play("place", WorldView.Centre(hit));
                view.Burst(before, Block.Leaves, 14);
                hud.Say(food == Block.EtherFeed ? "Выросло!" : "Подросло", 2f);
                return;
            }
            sounds.Play("deny", null, 0.5f);
            hud.Say(came == Feeding.Grown ? "Здесь удобрение уже ни к чему" : came == Feeding.NoRoom ? "Дереву некуда расти: убери то, что мешает, и отойди от ствола" : "Удобряют грядки и посаженные деревья", 3f);
        }

        /// <summary>Gathers a ripe harvest without the plant being dug up.</summary>
        internal bool Reap(Cell c)
        {
            CropKind kind = Crops.KindAt(run.World, c);
            if (kind == CropKind.None) return false;
            Block fruit = Crops.Fruit(kind), seed = Crops.Seed(kind);
            int fruits = run.Count(fruit), seeds = run.Count(seed);
            if (!run.Reap(c)) return false;
            thrust = 1f;
            sounds.Play("dig_soft", WorldView.Centre(c), 0.9f);
            view.Burst(c, Block.Crop, 12);
            hud.Say($"{Hud.Name(kind)} +{run.Count(fruit) - fruits}" + (seed != fruit ? $", {(kind == CropKind.Glowcap ? "споры" : "семена")} +{run.Count(seed) - seeds}" : "") + (Crops.Info(kind).Regrows ? ". Куст принесёт ещё" : ""), 3f);
            return true;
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
            moves.Roll = siege.RollPart;
            moves.Reel = Mathf.MoveTowards(moves.Reel, siege.Reeling > 0f ? 1f : 0f, Time.deltaTime * 6f);
            // From the eyes a roll is only a dive: nobody likes to see the world turn over.
            if (sight == Sight3.Eyes) eyes.y -= 0.65f * Mathf.Sin(moves.Roll * Mathf.PI);
            Quaternion gaze = Quaternion.Euler(pitch, yaw, 0f);
            along = gaze * Vector3.forward;
            if (sight == Sight3.Eyes) eye.transform.SetPositionAndRotation(eyes, gaze);
            else StepAway(gaze);
            Enemy foe = siege.Locked;
            // What is struck by hand goes at the one who is watched, wherever the camera stands.
            if (foe != null && run.Arm?.Group == ArmGroup.Melee) along = (Middle(foe) - eyes).normalized;
            Vector3 there = foe == null ? default : eye.WorldToViewportPoint(Middle(foe) + Vector3.up * (foe.Body.Height * 0.55f + 0.15f));
            hud.Watch(shown ? foe : null, there.z > 0f ? new Vector2(there.x, there.y) : (Vector2?)null, Time.deltaTime);
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 5f);
            thrust = Mathf.MoveTowards(thrust, 0f, Time.deltaTime * 4.5f);
            rise = Mathf.MoveTowards(rise, 0f, Time.deltaTime * 6f);
            play.Tick(Time.deltaTime);
            if (armed != null) Wield();
            else if (tool) tool.transform.localPosition = toolAt + new Vector3(0f, -0.4f * rise * rise, -0.12f * recoil * recoil + 0.2f * Mathf.Sin(thrust * Mathf.PI));
            // The lamp makes room when both hands are needed.
            lampAside = Mathf.MoveTowards(lampAside, armed != null && (play.Motion.Left != null || armed.Twin) ? 1f : 0f, Time.deltaTime * 8f);
            lamp.localPosition = new Vector3(-0.47f, -0.42f - 0.5f * lampAside * lampAside, 0.78f);
            hand.localPosition = new Vector3(Mathf.Sin(walked * 1.65f) * 0.012f, -Mathf.Abs(bob) * 0.6f - 0.28f * Mathf.Sin(moves.Roll * Mathf.PI), 0f);

            Cell head = body.Feet.Up;
            float sky = run.Light.Sky(head) / 15f, light = run.Light.Lamp(head) / 15f;
            if (tool) view.Paint(tool, sky, light, run.Bag.Held == Block.Torch ? 1.2f : 0f);
            view.Paint(lamp.gameObject, sky, light, run.LampOn ? 1.3f : 0f, view.Blue * 0.85f);
            moves.Down = pitch;
            moves.Holding = run.Bag.Held != Block.Air && armed == null;
            moves.Lamp = true;
            Pose held = play.Now;
            (moves.Lean, moves.Twist) = armed != null ? (held.Lean, held.Twist * (1f - play.Calm)) : (0f, 0f);
            strike = Mathf.MoveTowards(strike, 0f, Time.deltaTime * 3.4f);
            moves.Strike = armed != null ? 0f : strike;
            moves.ToMouth = Mathf.Max(Mathf.Sin(toMouth * Mathf.PI), siege.Recalling > 0f ? 1f : 0f);
            toMouth = Mathf.MoveTowards(toMouth, 0f, Time.deltaTime * 1.6f);
            moves.Gesture = run.Looks[Trait.Gesture];
            moves.Gesturing = gesturing = Mathf.MoveTowards(gesturing, 0f, Time.deltaTime);
            moves.Riding = siege.Riding != null;
            moves.Swimming = body.Swimming;
            person.Place(new Vector3(body.X, smoothY - (moves.Riding ? 0.35f : 0f), body.Z), yaw, moves, sky, light, run.LampOn, run.Bag.Held == Block.Torch, eye, Time.deltaTime, play, shots, siege.Thrown);
            Handle(Time.deltaTime);
        }

        /// <summary>Puts the tool or weapon before the eyes where its movement wants it.</summary>
        void Wield()
        {
            Pose pose = play.Now;
            float up = play.Rise * play.Rise;
            breath += Time.deltaTime;
            Vector3 sway = new Vector3(Mathf.Sin(breath * 0.9f) * 0.004f, Mathf.Sin(breath * 1.7f) * 0.006f + play.Motion.Lift - 0.75f * up, 0f);
            armed.Hold((pose.At + Eyes + sway) * Near, Quaternion.Euler(play.Motion.Flourish * up, 0f, 0f) * pose.Turn, Near);
            if (armed.Twin)
            {
                Pose twin = play.Twin;
                armed.HoldTwin((twin.At + Eyes + sway) * Near, twin.Turn, Near);
            }
            Vector3 down = Quaternion.Inverse(eye.transform.rotation) * Vector3.down;
            if (sight != Sight3.Eyes) return;
            armed.Tick(play, pose, shots, siege.Thrown, down, Vector3.forward, Time.deltaTime);
            gleam.Tick(play.Cuts && armed.Gleams, armed.Edge, Gleam.Of(armed.Arm.Ore), Time.deltaTime);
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
            // In a fight hand to hand it stands farther aside and looks across, so that the player does not hide the enemy.
            fencing = Mathf.MoveTowards(fencing, !front && Fences() ? 1f : 0f, Time.deltaTime * 2.5f);
            float aside = Mathf.SmoothStep(0f, 1f, fencing);
            Quaternion turn = front ? Quaternion.Euler(-pitch, yaw + 180f, 0f) : Quaternion.Euler(pitch + 4f * aside, yaw - Across * aside, 0f);
            Vector3 back = turn * Vector3.back, off = front ? Vector3.down * 0.15f : gaze * Vector3.Lerp(new Vector3(0.45f, 0.12f, 0f), new Vector3(1.4f, 0.6f, 0f), aside);
            // By a wall there is less room.
            float room = 1f;
            while (room > 0f && !Free(eyes + off * room)) room -= 0.125f;
            roomy = room < roomy ? room : Mathf.MoveTowards(roomy, room, Time.unscaledDeltaTime * 3f);
            Vector3 beside = eyes + off * Mathf.Max(0f, roomy);
            float free = 0f, most = front ? 2.8f : Mathf.Lerp(3.3f, 2.4f, aside);
            while (free < most && Free(beside + back * (free + 0.25f))) free += 0.1f;
            far = free < far ? free : Mathf.MoveTowards(far, free, Time.unscaledDeltaTime * 9f);
            eye.transform.SetPositionAndRotation(beside + back * far, turn);
            // A blow goes where the player looks, not where the camera does.
            if (front || aside > 0.5f) return;
            // The hand goes where the middle of the picture shows, not beside it.
            Vector3 seen = eye.transform.position;
            Vector3 aimed = Glubina.Core.Sight.Find(run.World, seen.x, seen.y, seen.z, along.x, along.y, along.z, far + Reach, out Aim there)
                ? seen + along * Mathf.Max(far + 0.6f, Vector3.Dot(WorldView.Centre(there.Hit) - seen, along)) : seen + along * (far + Reach);
            along = (aimed - eyes).normalized;
        }

        const float Across = 14f, FenceReach = 7f;
        /// <summary>0..1: how far the camera has gone aside for a fight, and how much of that the walls allow.</summary>
        float fencing, roomy = 1f;

        /// <summary>A weapon for close quarters is in the hand, and there is somebody to use it on.</summary>
        bool Fences()
        {
            if (run.Arm?.Group != ArmGroup.Melee) return false;
            if (siege.Locked != null || siege.Training) return true;
            foreach (Enemy enemy in siege.Enemies)
                if (enemy.Health > 0f && !enemy.Asleep && (Middle(enemy) - eyes).sqrMagnitude < FenceReach * FenceReach) return true;
            return false;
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
            if (armed != null)
            {
                var (fist, along) = armed.Right;
                person.ReachRight(fist, along, elbow);
                if (lampAside > 0.5f)
                {
                    var (other, way) = armed.Left(play.Now);
                    person.ReachLeft(other, way, from.TransformPoint(new Vector3(-0.6f, -0.95f, 0.12f) + hand.localPosition), true);
                    return;
                }
            }
            else if (gripped)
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
