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
        static readonly string[] SwordModels = { "SwordStone", "SwordIron", "SwordCrystal" };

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
        float yaw, pitch, walked, stepAt, digSoundIn, smoothY;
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

        internal void Look(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = newPitch;
        }

        void ShowTool()
        {
            string wanted = armed ? SwordModels[run.SwordTier] : PickModels[run.PickTier];
            if (shownTool == wanted) return;
            shownTool = wanted;
            if (tool) Destroy(tool);
            tool = new GameObject("Tool");
            tool.transform.SetParent(hand, false);
            tool.transform.localPosition = armed ? new Vector3(0.38f, -0.42f, 0.66f) : new Vector3(0.4f, -0.46f, 0.72f);
            tool.transform.localRotation = armed ? Quaternion.Euler(18f, 62f, 8f) : Quaternion.Euler(8f, 68f, 0f);
            tool.transform.localScale = Vector3.one * (armed ? 0.55f : 0.48f);
            GameObject model = Instantiate(Art.Load<GameObject>("Models/" + wanted), tool.transform);
            swing = model.GetComponentInChildren<Animation>();
        }

        /// <summary>Reads input and moves. Called only while the run is being played.</summary>
        public void Play(float seconds)
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys == null || mouse == null) return;

            Vector2 look = mouse.delta.ReadValue() * MouseSpeed;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);

            var wish = new Vector2(Axis(keys.dKey, keys.aKey), Axis(keys.wKey, keys.sKey));
            float speed = keys.leftShiftKey.isPressed ? RunSpeed : WalkSpeed;
            float angle = yaw * Mathf.Deg2Rad;
            wish = Vector2.ClampMagnitude(wish, 1f) * speed;
            wish = new Vector2(wish.x * Mathf.Cos(angle) + wish.y * Mathf.Sin(angle), wish.y * Mathf.Cos(angle) - wish.x * Mathf.Sin(angle));
            velocity = Vector2.Lerp(velocity, wish, 1f - Mathf.Exp(-seconds * (body.Grounded ? 14f : 4f)));

            float x = body.X, z = body.Z;
            body.Step(velocity.x, velocity.y, keys.spaceKey.isPressed, seconds);
            if (body.LandingDamage > 0f) run.Damage(body.LandingDamage);
            if (body.Grounded) walked += new Vector2(body.X - x, body.Z - z).magnitude;
            if (walked >= stepAt)
            {
                stepAt = walked + 1.9f;
                if (walked > 0.1f)
                {
                    string ground = Sounds.Material(run.World.Get(body.Feet.Down));
                    sounds.Play(ground == "soft" ? "step_soft" : "step_stone", null, 0.8f);
                }
            }

            Place();
            if (!Fight(mouse)) Dig(mouse, seconds);
            if (keys.qKey.wasPressedThisFrame) Slam();
            Blow(keys.hKey.isPressed, seconds);
            if (keys.fKey.wasPressedThisFrame)
            {
                run.ToggleLamp();
                sounds.Play("place", null, 0.4f);
            }
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl plus, UnityEngine.InputSystem.Controls.KeyControl minus) =>
            (plus.isPressed ? 1f : 0f) - (minus.isPressed ? 1f : 0f);

        /// <summary>The left button is a sword when an attacker is in front, otherwise a pickaxe.</summary>
        bool Fight(Mouse mouse)
        {
            if (!mouse.leftButton.isPressed) return false;
            Vector3 from = eye.transform.position, along = eye.transform.forward;
            if (!siege.InReach(from.x, from.y, from.z, along.x, along.y, along.z)) return false;
            Target = null;
            run.StopMining();
            armed = true;
            ShowTool();
            if (siege.Strike(from.x, from.y, from.z, along.x, along.y, along.z))
            {
                swing.Stop();
                swing.Play();
                sounds.Play("swing", null, 0.8f);
            }
            return true;
        }

        void Slam()
        {
            if (!siege.Slam(body))
            {
                if (siege.SlamRest > 0f) hud.Say($"Удар оземь будет готов через {Mathf.CeilToInt(siege.SlamRest)} с");
                return;
            }
            sounds.Play("slam");
            Block ground = run.World.Get(body.Feet.Down);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                view.Burst(body.Feet + new Cell(Mathf.RoundToInt(Mathf.Cos(angle) * 3f), 0, Mathf.RoundToInt(Mathf.Sin(angle) * 3f)), ground, 6);
            }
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
                bool can = run.CanMine(block);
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
                    else hud.Say(block == Block.Hearth ? "Это Горн: его надо защищать" : block == Block.Bedrock ? "Это не пробить" : "Нужна кирка получше");
                }
                if (run.Mine(hit, seconds))
                {
                    sounds.Play("break", WorldView.Centre(hit));
                    view.Burst(hit, block, 18);
                    if (block == Block.Chest) hud.Say("В сундуке припасы: руда, факелы и опоры");
                }
            }
            else
            {
                run.StopMining();
                digSoundIn = 0f;
            }

            if (mouse.rightButton.wasPressedThisFrame && found)
            {
                if (run.Place(before, hud.Selected, body.Feet)) sounds.Play("place", WorldView.Centre(before));
                else sounds.Play("deny", null, 0.5f);
            }
        }

        /// <summary>Puts the camera and hands where the body is.</summary>
        void Place()
        {
            ShowTool();
            // Steps up are smoothed, falls are not.
            smoothY = body.Y > smoothY && body.Y < smoothY + 1.6f ? Mathf.Lerp(smoothY, body.Y, 1f - Mathf.Exp(-Time.deltaTime * 18f)) : body.Y;
            // The camera itself never sways or shakes, only the hands do.
            float bob = Mathf.Sin(walked * 3.3f) * 0.035f * Mathf.Clamp01(velocity.magnitude / WalkSpeed);
            eye.transform.SetPositionAndRotation(
                new Vector3(body.X, smoothY + Body.EyeHeight, body.Z),
                Quaternion.Euler(pitch, yaw, 0f));
            hand.localPosition = new Vector3(Mathf.Sin(walked * 1.65f) * 0.012f, -Mathf.Abs(bob) * 0.6f, 0f);

            Cell head = body.Feet.Up;
            float sky = run.Light.Sky(head) / 15f, light = run.Light.Lamp(head) / 15f;
            view.Paint(tool, sky, light, 0f);
            view.Paint(lamp.gameObject, sky, light, run.LampOn ? 1.3f : 0f);
        }

        public Vector3 LampPosition => eye.transform.position + eye.transform.TransformVector(new Vector3(-0.3f, -0.1f, 0.1f));
    }
}
