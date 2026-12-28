using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glubina
{
    /// <summary>Turns input into movement and digging, and animates the camera and the hands.</summary>
    public sealed class Player : MonoBehaviour
    {
        const float WalkSpeed = 4.3f, RunSpeed = 6.2f, Reach = 4.6f, MouseSpeed = 0.09f;

        static readonly string[] PickModels = { "PickStone", "PickIron", "PickCrystal" };
        static readonly string[] WeaponModels = { "Sword", "Bow", "Staff", "Bomb" }, SecondModels = { "Hammer", "Crossbow", "Wand" };
        static readonly string[] Tiers = { "Stone", "Iron", "Crystal" };

        Run run;
        Siege siege;
        WorldView view;
        Sounds sounds;
        Hud hud;
        Body body;
        Camera eye;
        Transform hand, lamp;
        GameObject tool;
        Animation swing;
        string shownTool;
        bool armed;
        Vector3 toolAt;
        float recoil;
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
            lamp.localPosition = new Vector3(-0.44f, -0.36f, 0.72f);
            lamp.localScale *= 0.34f;
            Place();
        }

        public void ShowHands(bool on) => hand.gameObject.SetActive(on);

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

        void ShowTool()
        {
            string wanted = armed ? (run.Second ? SecondModels : WeaponModels)[(int)run.Hero] + Tiers[run.WeaponTier] : PickModels[run.PickTier];
            if (shownTool == wanted) return;
            shownTool = wanted;
            if (tool) Destroy(tool);
            tool = new GameObject("Tool");
            tool.transform.SetParent(hand, false);
            if (!armed) Hold(new Vector3(0.4f, -0.46f, 0.72f), new Vector3(8f, 68f, 0f), 0.48f);
            else if (run.Hero == Hero.Sapper) Hold(new Vector3(0.36f, -0.32f, 0.7f), new Vector3(0f, 0f, -12f), 0.3f);
            else if (run.Hero == Hero.Archer && run.Second) Hold(new Vector3(0.3f, -0.34f, 0.66f), new Vector3(-4f, -4f, 0f), 0.62f);
            else if (run.Hero == Hero.Archer) Hold(new Vector3(0.3f, -0.42f, 0.7f), new Vector3(0f, -4f, -14f), 0.62f);
            else if (run.Hero == Hero.Mage && run.Second) Hold(new Vector3(0.36f, -0.36f, 0.66f), new Vector3(28f, 0f, 8f), 0.62f);
            else if (run.Hero == Hero.Mage) Hold(new Vector3(0.4f, -0.5f, 0.75f), new Vector3(16f, 0f, 6f), 0.62f);
            else Hold(new Vector3(0.38f, -0.42f, 0.66f), new Vector3(18f, 62f, 8f), 0.55f);
            GameObject model = Instantiate(Art.Load<GameObject>("Models/" + wanted), tool.transform);
            swing = model.GetComponentInChildren<Animation>();
        }

        void Hold(Vector3 at, Vector3 turn, float size)
        {
            toolAt = at;
            tool.transform.localPosition = at;
            tool.transform.localRotation = Quaternion.Euler(turn);
            tool.transform.localScale = Vector3.one * size;
        }

        /// <summary>Shows the weapon of the class at once, for the start of a run.</summary>
        public void Arm()
        {
            armed = true;
            ShowTool();
        }

        /// <summary>Reads input and moves. Called only while the run is being played.</summary>
        public void Play(float seconds)
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys == null || mouse == null) return;

            Vector2 look = mouse.delta.ReadValue() * (MouseSpeed * Settings.Now.mouse / 100f);
            yaw += look.x;
            pitch = Mathf.Clamp(pitch + (Settings.Now.invert ? look.y : -look.y), -89f, 89f);

            var wish = new Vector2(Axis(keys.dKey, keys.aKey), Axis(keys.wKey, keys.sKey));
            float speed = (keys.leftShiftKey.isPressed ? RunSpeed : WalkSpeed) * (run.Hero == Hero.Archer ? 1.1f : 1f);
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
            if (siege.Riding == null) body.Step(velocity.x, velocity.y, keys.spaceKey.isPressed, seconds);
            if (body.LandingDamage > 0f) run.Damage(body.LandingDamage);
            if (body.Grounded && siege.Riding == null) walked += new Vector2(body.X - x, body.Z - z).magnitude;
            if (walked >= stepAt)
            {
                stepAt = walked + 1.9f;
                if (walked > 0.1f)
                {
                    string ground = Sounds.Material(run.World.Get(body.Feet.Down));
                    if (body.Depth > 0.15f) sounds.Play("wade", null, 0.5f);
                    else sounds.Play(ground == "soft" ? "step_soft" : "step_stone", null, 0.8f);
                }
            }

            Place();
            if (!Fight(mouse)) Dig(mouse, seconds);
            if (keys.qKey.wasPressedThisFrame) Special();
            Blow(keys.hKey.isPressed, seconds);
            if (keys.gKey.wasPressedThisFrame) Eat();
            if (keys.fKey.wasPressedThisFrame)
            {
                run.ToggleLamp();
                sounds.Play("place", null, 0.4f);
            }
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl plus, UnityEngine.InputSystem.Controls.KeyControl minus) =>
            (plus.isPressed ? 1f : 0f) - (minus.isPressed ? 1f : 0f);

        /// <summary>The left button is the weapon when there is someone to hit, otherwise the pickaxe.</summary>
        bool Fight(Mouse mouse)
        {
            if (!mouse.leftButton.isPressed) return false;
            Vector3 from = eye.transform.position, along = eye.transform.forward;
            bool block = Sight.Find(run.World, from.x, from.y, from.z, along.x, along.y, along.z, Reach, out Cell ahead, out _) && run.World.IsSolid(ahead);
            // The last blow is finished before the pickaxe comes out.
            if (!siege.WantsWeapon(from.x, from.y, from.z, along.x, along.y, along.z, block)) return armed && swing && swing.isPlaying;
            Target = null;
            run.StopMining();
            armed = true;
            ShowTool();
            if (siege.Strike(from.x, from.y, from.z, along.x, along.y, along.z))
            {
                if (swing)
                {
                    swing.Stop();
                    swing.Play();
                }
                recoil = 1f;
                sounds.Play(run.Hero == Hero.Archer ? "bow" : run.Hero == Hero.Mage ? "cast" : "swing", null, run.Hero == Hero.Mage && run.Second ? 0.45f : 0.8f);
            }
            return true;
        }

        void Special()
        {
            Vector3 along = eye.transform.forward;
            if (!siege.Special(body, along.x, along.y, along.z))
            {
                if (siege.SpecialRest > 0f) hud.Say($"{Hud.SpecialName(run.Hero)}: будет через {Mathf.CeilToInt(siege.SpecialRest)} с");
                return;
            }
            recoil = 1f;
            if (run.Hero == Hero.Archer || run.Hero == Hero.Sapper)
            {
                armed = true;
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

        void Eat()
        {
            Block? meal = run.Eat();
            sounds.Play(meal.HasValue ? "place" : "deny", null, 0.7f);
            if (meal.HasValue) hud.Say(meal == Block.Stew ? "Горячая похлёбка: сытно, и раны затягиваются" : meal == Block.Berries ? "Ягоды" : meal == Block.Meat ? "Мясо с охоты: сытно" : "Сырой гриб. Из грибов и ягод у Горна выйдет похлёбка");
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
            Vector3 from = eye.transform.position, along = eye.transform.forward;
            bool found = Sight.Find(run.World, from.x, from.y, from.z, along.x, along.y, along.z, Reach, out Cell hit, out Cell before);
            Target = found ? hit : (Cell?)null;

            if (mouse.leftButton.isPressed && found)
            {
                Block block = run.World.Get(hit);
                bool can = run.CanMine(block) && (block != Block.Heart || run.HeartFree);
                if (armed)
                {
                    armed = false;
                    ShowTool();
                }
                if (swing && !swing.isPlaying) swing.Play();
                digSoundIn -= seconds;
                if (digSoundIn <= 0f)
                {
                    digSoundIn = 0.4f;
                    sounds.Play(can ? "dig_" + Sounds.Material(block) : "deny", WorldView.Centre(hit), 0.8f);
                    if (can) view.Burst(before, block, 4);
                    else hud.Say(block == Block.Heart && !run.HeartFree ? "Сердце не отдать, пока жив Хранитель" : block == Block.Site ? "Нажми E" : block == Block.Bedrock ? "Это не пробить" : "Нужна кирка получше");
                }
                if (run.Mine(hit, seconds))
                {
                    sounds.Play("break", WorldView.Centre(hit));
                    view.Burst(hit, block, 18);
                    if (block == Block.Chest) hud.Say("В сундуке припасы: руда, факелы и опоры");
                    else if (block == Block.Hearth) hud.Say("Горн в сумке. Поставь его там, где будет дом", 5f);
                    else if (block == Block.BerryBush) hud.Say($"Ягоды: {run.Count(Block.Berries)}. G — поесть", 3f);
                }
            }
            else
            {
                run.StopMining();
                digSoundIn = 0f;
            }

            if (mouse.rightButton.wasPressedThisFrame && found && hud.Selected == Block.Cart)
            {
                if (siege.PutCart(hit, along.x, along.z)) return;
                sounds.Play("deny", null, 0.5f);
                hud.Say(run.Count(Block.Cart) == 0 ? "Вагонетки нет: Tab, X, затем 7" : run.World.Get(hit) == Block.Rail ? "Здесь уже стоит вагонетка" : "Вагонетку ставят на рельсы");
                return;
            }
            if (mouse.rightButton.wasPressedThisFrame && found)
            {
                if (run.Place(before, hud.Selected, body.Feet))
                {
                    sounds.Play("place", WorldView.Centre(before));
                    if (hud.Selected == Block.Hearth) hud.Say("Теперь твой дом здесь: сюда вернёт рог, здесь очнёшься после смерти", 6f);
                }
                else
                {
                    sounds.Play("deny", null, 0.5f);
                    if (hud.Selected == Block.Torch && run.World.Water(before) > 1) hud.Say("Под водой факел не горит");
                }
            }
        }

        /// <summary>The cart has moved on, and the eyes with it.</summary>
        public void Ride() => Place();

        /// <summary>Puts the camera and hands where the body is.</summary>
        void Place()
        {
            ShowTool();
            // Steps up are smoothed, falls are not.
            sitting = Mathf.MoveTowards(sitting, siege.Riding != null ? 0.5f : 0f, Time.deltaTime * 2.5f);
            smoothY = siege.Riding == null && body.Y > smoothY && body.Y < smoothY + 1.6f ? Mathf.Lerp(smoothY, body.Y, 1f - Mathf.Exp(-Time.deltaTime * 18f)) : body.Y;
            // The camera itself never sways or shakes, only the hands do.
            float bob = Mathf.Sin(walked * 3.3f) * 0.035f * Mathf.Clamp01(velocity.magnitude / WalkSpeed);
            eye.transform.SetPositionAndRotation(
                new Vector3(body.X, smoothY + Body.EyeHeight - sitting, body.Z),
                Quaternion.Euler(pitch, yaw, 0f));
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 5f);
            if (tool && !swing) tool.transform.localPosition = toolAt + new Vector3(0f, 0f, -0.12f * recoil * recoil);
            hand.localPosition = new Vector3(Mathf.Sin(walked * 1.65f) * 0.012f, -Mathf.Abs(bob) * 0.6f, 0f);

            Cell head = body.Feet.Up;
            float sky = run.Light.Sky(head) / 15f, light = run.Light.Lamp(head) / 15f;
            view.Paint(tool, sky, light, 0f);
            view.Paint(lamp.gameObject, sky, light, run.LampOn ? 1.3f : 0f, view.Blue * 0.85f);
        }

        public Vector3 LampPosition => eye.transform.position + eye.transform.TransformVector(new Vector3(-0.3f, -0.1f, 0.1f));
    }
}
