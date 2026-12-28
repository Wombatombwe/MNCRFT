using System;

namespace Glubina.Core
{
    /// <summary>
    /// Attackers with ways of their own. A flyer goes over walls and spikes, circles above its prey and dives at it.
    /// A blaster runs for the Hearth with a keg on its back and blows up whatever stands in its way.
    /// </summary>
    public sealed partial class Siege
    {
        const float Cruise = 4f, DiveFrom = 7f, DiveSpeed = 1.6f;
        public const float BlasterFuse = 1.1f, BlasterReach = 3.2f, BlasterDamage = 26f, BlasterToHearth = 45f, BlasterToOthers = 32f, Breach = 2.6f;

        void Swoop(Enemy enemy, Body player, float pace, float seconds)
        {
            EnemyInfo info = enemy.Info;
            Body body = enemy.Body;
            enemy.Idle += seconds;
            float px = player.X - body.X, py = player.Y + 1f - body.Y, pz = player.Z - body.Z;
            float notice = Weather == Weather.Fog && Outside(body.Feet) ? FogNotice : Notice;
            bool atPlayer = enemy.Guard || (px * px + py * py + pz * pz < notice * notice && Clear(enemy, player.X, player.Y + 1f, player.Z));
            // Just above the bowl of the Hearth, not inside it.
            float tx = atPlayer ? player.X : world.Hearth.X + 0.5f, ty = atPlayer ? player.Y + 1f : world.Hearth.Y + 1.2f, tz = atPlayer ? player.Z : world.Hearth.Z + 0.5f;
            float x = tx - body.X, y = ty - body.Y, z = tz - body.Z;
            float flat = Math.Max(0.01f, (float)Math.Sqrt(x * x + z * z)), away = (float)Math.Sqrt(flat * flat + y * y);
            if ((int)away < enemy.Nearest)
            {
                enemy.Nearest = (int)away;
                enemy.Idle = 0f;
            }

            float goX, goY, goZ, speed = info.Speed;
            bool open = Free(body.X, body.Y + body.Height / 2f, body.Z, tx, ty, tz);
            if (enemy.Rest <= 0f && away < info.Reach && open)
            {
                enemy.Rest = info.Every;
                enemy.Diving = false;
                enemy.Idle = 0f;
                Face(enemy, x, z);
                if (atPlayer)
                {
                    run.Damage(info.Damage * run.Exposed);
                    Note(SiegeEvent.EnemyStrikes, player.X, player.Y + 1f, player.Z);
                }
                else HurtHearth(info.Damage);
            }
            if (flat < DiveFrom && !open)
            {
                // A roof over the prey: it settles right above and gnaws through in one place. Below ground it goes straight on.
                enemy.Diving = false;
                bool above = !enemy.Guard && flat > 0.4f;
                goX = above ? x / flat : x / away;
                goZ = above ? z / flat : z / away;
                goY = above ? Math.Max(-1f, Math.Min(1f, Math.Max(Roof(body.X, body.Z), Roof(body.X + goX, body.Z + goZ)) + 0.4f - body.Y)) : y / away;
                if (!above && Sight.Find(world, body.X, body.Y + body.Height / 2f, body.Z, x, y, z, 1.2f, out Cell roof, out _)) Break(enemy, roof);
            }
            else if (enemy.Rest <= 0f && flat < DiveFrom)
            {
                if (!enemy.Diving) Note(SiegeEvent.FlyerDives, body.X, body.Y, body.Z);
                enemy.Diving = true;
                goX = x / away;
                goY = y / away;
                goZ = z / away;
                speed *= DiveSpeed;
            }
            else
            {
                enemy.Diving = false;
                float height;
                if (flat > DiveFrom)
                {
                    goX = x / flat;
                    goZ = z / flat;
                    height = enemy.Guard ? ty + 0.5f : Math.Max(Roof(body.X, body.Z), Roof(body.X + goX * 3f, body.Z + goZ * 3f)) + Cruise;
                }
                else
                {
                    // Circles, half of them one way and half the other.
                    float side = enemy.Turns, inward = Math.Max(-1f, Math.Min(1f, flat - 4.5f));
                    goX = -z / flat * side + x / flat * inward;
                    goZ = x / flat * side + z / flat * inward;
                    height = ty + (enemy.Guard ? 0.8f : 2.6f);
                }
                if (enemy.Stuck > 0.15f && !enemy.Guard) height = body.Y + 3f;
                goY = Math.Max(-1f, Math.Min(1f, height - body.Y));
            }

            if (goX != 0f || goZ != 0f) Face(enemy, goX, goZ);
            float fromX = body.X, fromZ = body.Z;
            body.Float(goX * speed * pace + enemy.PushX, goY * speed * pace, goZ * speed * pace + enemy.PushZ, seconds);
            float wanted = (Math.Abs(goX) + Math.Abs(goZ)) * speed * pace * seconds, moved = Math.Abs(body.X - fromX) + Math.Abs(body.Z - fromZ);
            enemy.Stuck = moved < wanted * 0.2f ? enemy.Stuck + seconds : 0f;
            if (enemy.Stuck > 1.2f)
            {
                Cell ahead = Ahead(enemy);
                if (!Break(enemy, ahead)) Break(enemy, body.Feet.Up);
            }
            if (enemy.Idle < Patience || enemy.Guard) return;
            // A siege ends only when everyone is dead, so nobody may stay lost somewhere.
            enemy.Idle = 0f;
            Cell top = Generator.TopCell(world, world.Hearth.X + (int)(4 * enemy.Turns), world.Hearth.Z);
            body.MoveTo(top + new Cell(0, 4, 0));
        }

        float Roof(float x, float z)
        {
            int cx = Math.Max(0, Math.Min(world.SizeX - 1, (int)Math.Floor(x))), cz = Math.Max(0, Math.Min(world.SizeZ - 1, (int)Math.Floor(z)));
            return Generator.TopCell(world, cx, cz).Y;
        }

        void LightFuse(Enemy enemy)
        {
            if (enemy.Fuse != null) return;
            enemy.Fuse = BlasterFuse;
            enemy.Idle = 0f;
            Note(SiegeEvent.BlasterFizzes, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
        }

        /// <summary>
        /// The keg on the back goes off. When it was lit on purpose it also opens walls and hurts the player and the Hearth;
        /// shot down before that, a blaster only takes its own kind along.
        /// </summary>
        void BlowUp(Enemy blaster, Body player, bool lit)
        {
            blaster.Health = 0f;
            blaster.Blown = true;
            float x = blaster.Body.X, y = blaster.MiddleY, z = blaster.Body.Z;
            Note(SiegeEvent.BlasterBlows, x, y, z);
            foreach (Enemy enemy in enemies)
            {
                if (enemy == blaster || enemy == Keeper || enemy.Health <= 0f || Away(enemy, x, blaster.Body.Y, z) > BlasterReach
                    || !Free(x, y, z, enemy.Body.X, enemy.MiddleY, enemy.Body.Z)) continue;
                Hurt(enemy, BlasterToOthers, x, z, 7f);
            }
            LightKegs(x, y, z, BlasterReach);
            if (!lit) return;

            float px = player.X - x, py = player.Y + 0.9f - y, pz = player.Z - z;
            if (px * px + py * py + pz * pz < BlasterReach * BlasterReach && Free(x, y, z, player.X, player.Y + 0.9f, player.Z))
                run.Damage(BlasterDamage * run.Exposed);
            float hx = world.Hearth.X + 0.5f - x, hy = world.Hearth.Y + 0.5f - y, hz = world.Hearth.Z + 0.5f - z;
            if (hx * hx + hy * hy + hz * hz < Breach * Breach && Free(x, y, z, world.Hearth.X + 0.5f, world.Hearth.Y + 0.5f, world.Hearth.Z + 0.5f)) HurtHearth(BlasterToHearth);

            Cell feet = blaster.Body.Feet;
            int far = (int)Math.Ceiling(Breach);
            bool broken = false;
            // The ground stays, or every siege would dig the camp in.
            for (int cy = 0; cy <= far; cy++)
            for (int cz = -far; cz <= far; cz++)
            for (int cx = -far; cx <= far; cx++)
            {
                if (cx * cx + cy * cy + cz * cz > Breach * Breach) continue;
                Cell c = feet + new Cell(cx, cy, cz);
                Block block = world.Get(c);
                if (block == Block.Air || block == Block.Bedrock || block == Block.Hearth || block == Block.Site || block == Block.Keg) continue;
                broken = true;
                wallDamage.Remove(c);
                world.Set(c, Block.Air);
                if (world.Get(c.Up) == Block.Torch) world.Set(c.Up, Block.Air);
            }
            if (broken) Note(SiegeEvent.WallBreaks, feet);
        }
    }
}
