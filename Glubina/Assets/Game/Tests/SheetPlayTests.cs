using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>
    /// No test but a tool: takes a picture of every block, shape and tree just as the game draws them.
    /// tools/assets/block_sheet.py puts them together on sheets. Runs only when it is asked for by name.
    /// </summary>
    public sealed partial class PlayTests
    {
        const int Side = 320;
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static object Field(object of, string name) => of.GetType().GetField(name, Hidden).GetValue(of);

        [UnityTest, Explicit, Timeout(1200000)]
        public IEnumerator EverythingIsPictured()
        {
            string folder = Environment.GetEnvironmentVariable("GLUBINA_SHOTS");
            if (string.IsNullOrEmpty(folder)) yield break;
            yield return Tap(Key.Enter);
            WorldView view = UnityEngine.Object.FindAnyObjectByType<WorldView>();
            Shader shader = Art.Load<Shader>("Shaders/Icon");
            Material solid = new Material(shader), glass = new Material(shader);
            glass.SetFloat("_Glass", 1f);
            foreach (Material each in new[] { solid, glass })
            {
                each.SetTexture("_Colours", (Texture)Field(view, "tileLooks"));
                each.SetTexture("_Reliefs", (Texture)Field(view, "tileReliefs"));
                each.SetVector(WorldView.TurfId, Solids.Turf);
                each.SetVector(WorldView.LeavesId, Solids.Leaves);
            }
            MethodInfo fill = typeof(WorldView).GetMethod("Fill", Hidden, null, new[] { typeof(Mesh), typeof(MeshData) }, null), shaped = typeof(WorldView).GetMethod("Shaped", Hidden);
            var names = new StringBuilder();
            Vector3 even = new Vector3(-0.566f, 0.62f, -0.566f).normalized, turned = new Vector3(-0.72f, 0.62f, -0.5f).normalized;
            int made = 0;

            Mesh Meshed(MeshData data, out bool panes)
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                panes = (bool)fill.Invoke(view, new object[] { mesh, data });
                return mesh;
            }

            void Take(string name, string title, Vector3 way, List<(Mesh mesh, Vector3 at, bool panes)> parts)
            {
                Picture(Path.Combine(folder, name), way, parts, solid, glass);
                foreach (var part in parts) UnityEngine.Object.Destroy(part.mesh);
                names.Append(name).Append('\t').Append(title).Append('\n');
                made++;
            }

            for (Block block = Block.Grass; block <= Block.PalmLeaves; block++)
            {
                if (block >= Block.Cube && !Blocks.IsWork(block) && !Blocks.IsNature(block) || !Blocks.IsOpaque(block) || !Enum.IsDefined(typeof(Block), block)) continue;
                Mesh mesh = Meshed((MeshData)shaped.Invoke(null, new object[] { block }), out bool panes);
                Take($"block_{block}", HudWords(block), even, new List<(Mesh, Vector3, bool)> { (mesh, Vector3.zero, panes) });
                if (made % 10 == 0) yield return null;
            }
            foreach (Block shape in Stuffs.All)
            for (Stuff stuff = Stuff.Oak; (int)stuff < Stuffs.Count; stuff++)
            {
                if (!Stuffs.Fits(shape, stuff) && !(shape == Block.Cube && Stuffs.Info(stuff).Whole != Block.Air)) continue;
                var parts = new List<(Mesh, Vector3, bool)>();
                if (shape == Block.Bed)
                {
                    // Both halves of it.
                    var room = new World(3, 3, 4);
                    room.Set(new Cell(1, 1, 1), Block.Bed, Shapes.Look(stuff, 2));
                    room.Set(new Cell(1, 1, 1) + Cell.Sideways[2], Block.BedHead, Shapes.Look(stuff, 2));
                    var data = new MeshData();
                    Mesher.Build(room, new LightMap(room), new Cell(0, 0, 0), data, true);
                    parts.Add((Meshed(data, out bool panes), Vector3.zero, panes));
                }
                else parts.Add((Meshed((MeshData)shaped.Invoke(null, new object[] { Blocks.Of(shape, stuff) }), out bool panes), Vector3.zero, panes));
                Take($"shape_{shape}_{stuff}", Hud.Shape(shape).title + "|" + Hud.Name(stuff), shape == Block.Cube || shape == Block.Clear ? even : turned, parts);
                if (made % 10 == 0) yield return null;
            }

            var land = new Land(7);
            const int x = 8, y = 9, z = 8;
            foreach ((string name, string title, string way, object[] how) in new (string, string, string, object[])[]
            {
                ("oak", "Дуб", "Oak", new object[] { 5, Block.Leaves }),
                ("giant", "Старый дуб", "Giant", new object[] { 9 }),
                ("birch_green", "Берёза", "Birch", new object[] { 7, Block.Leaves }),
                ("birch", "Золотая берёза", "Birch", new object[] { 8, Block.GoldLeaves }),
                ("gold_oak", "Золотой дуб", "Oak", new object[] { 6, Block.GoldLeaves }),
                ("cherry", "Вишня", "Cherry", new object[] { 5 }),
                ("spruce", "Ель", "Spruce", new object[] { 12, false }),
                ("snow_spruce", "Ель в снегу", "Spruce", new object[] { 12, true }),
                ("willow", "Болотная ива", "Willow", new object[] { 7 }),
                ("maple", "Клён", "Maple", new object[] { 6 }),
                ("acacia", "Акация", "Acacia", new object[] { 5 }),
                ("palm", "Пальма", "Palm", new object[] { 8 }),
                ("redwood", "Секвойя", "Redwood", new object[] { 22 }),
                ("bamboo", "Бамбук", "Canes", new object[] { 9 }),
                ("cactus", "Кактус", "Cactus", new object[] { 4, 1 }),
                ("dead", "Сухое дерево", "Dead", new object[] { 5, 1 }),
                ("boulder", "Валун", "Boulder", new object[] { 2.3f }),
                ("umbrella", "Дерево корневого сада", "Umbrella", new object[] { 6, 2.6f, Block.Timber, Block.Leaves }),
                ("moss_umbrella", "Дерево моховых чертогов", "Umbrella", new object[] { 8, 4.6f, Block.Spruce, Block.Needles }),
                ("red_cap", "Красный гриб-великан", "Cap", new object[] { 8, 4.5f, Block.RedCap, false }),
                ("blue_cap", "Синий гриб-великан", "Cap", new object[] { 7, 4.1f, Block.BlueCap, true }),
                ("burnt", "Огнедрево", "Burnt", new object[] { 9, 41 }),
                ("amethyst", "Аметистовая друза", "Spear", new object[] { 1, 9f, 30, Block.Amethyst }),
                ("frost", "Ледяной шип", "Spear", new object[] { 1, 7f, 80, Block.Frost })
            })
            {
                Type kind = typeof(Land).GetNestedType("Draft", Hidden);
                object draft = Activator.CreateInstance(kind, 0, 0);
                var column = (Column)Field(draft, "Column");
                Block floor = name == "acacia" ? Block.RedSand : way == "Cactus" || name == "dead" || name == "palm" ? Block.Sand : name == "snow_spruce" ? Block.Snow : name.EndsWith("cap") ? Block.Mycelium
                    : name == "burnt" ? Block.Ash : name == "amethyst" ? Block.Basalt : name == "frost" ? Block.Ice : name == "moss_umbrella" || name == "umbrella" ? Block.Moss : Block.Grass;
                for (int dx = -3; dx <= 3; dx++) for (int dz = -3; dz <= 3; dz++)
                    if (dx * dx + dz * dz < (name == "bamboo" ? 14 : 7)) column.Put(x + dx, y - 1, z + dz, floor);
                var all = new List<object> { draft, x, y, z };
                all.AddRange(how);
                typeof(Land).GetMethod(way, Hidden).Invoke(land, all.ToArray());
                // The middle one of three by three columns, so that nothing touches the edge of the world.
                var room = new World(48, 48, 48);
                for (int i = 0; i < 16; i++) for (int j = 1; j < 40; j++) for (int k = 0; k < 16; k++)
                    if (column.Get(i, j, k) != Block.Air) room.Set(new Cell(16 + i, j, 16 + k), column.Get(i, j, k), column.LookAt(i, j, k));
                var light = new LightMap(room);
                var parts = new List<(Mesh, Vector3, bool)>();
                for (int up = 0; up < 3; up++)
                {
                    var data = new MeshData();
                    Mesher.Build(room, light, new Cell(1, up, 1), data, true);
                    if (data.Triangles.Count + data.Solids.Count > 0) parts.Add((Meshed(data, out bool panes), Vector3.up * up * 16, panes));
                }
                Take($"tree_{name}", title, turned, parts);
                yield return null;
            }
            File.WriteAllText(Path.Combine(folder, "names.tsv"), names.ToString());
            UnityEngine.Object.Destroy(solid);
            UnityEngine.Object.Destroy(glass);
            Assert.Greater(made, 400);
        }

        static string HudWords(Block block) => Hud.Describe(block, null).title;

        /// <summary>Two pictures, on black and on white: what differs between them is what one sees through.</summary>
        static void Picture(string path, Vector3 way, List<(Mesh mesh, Vector3 at, bool panes)> parts, Material solid, Material glass)
        {
            Matrix4x4 look = Matrix4x4.TRS(Vector3.zero, Quaternion.LookRotation(-way), new Vector3(1f, 1f, -1f)).inverse;
            Vector2 least = Vector2.one * 1000f, most = -least;
            foreach (var part in parts)
            {
                Vector3[] corners = part.mesh.vertices;
                for (int sub = 0; sub < part.mesh.subMeshCount; sub++)
                    foreach (int corner in part.mesh.GetTriangles(sub))
                    {
                        Vector3 at = look.MultiplyPoint3x4(corners[corner] + part.at);
                        least = Vector2.Min(least, at);
                        most = Vector2.Max(most, at);
                    }
            }
            Vector2 middle = (least + most) / 2f;
            float half = Mathf.Max(most.x - least.x, most.y - least.y, 1.05f) * 0.51f;
            Matrix4x4 lens = Matrix4x4.Ortho(middle.x - half, middle.x + half, middle.y - half, middle.y + half, -100f, 100f);
            RenderTexture fine = RenderTexture.GetTemporary(new RenderTextureDescriptor(Side * 2, Side * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
            RenderTexture small = RenderTexture.GetTemporary(new RenderTextureDescriptor(Side, Side, RenderTextureFormat.ARGB32, 0) { sRGB = true });
            fine.filterMode = FilterMode.Bilinear;
            var commands = new CommandBuffer();
            var picture = new Texture2D(Side, Side, TextureFormat.RGBA32, false);
            foreach (bool white in new[] { false, true })
            {
                commands.Clear();
                commands.SetRenderTarget(fine);
                commands.ClearRenderTarget(true, true, white ? Color.white : Color.black);
                commands.SetViewProjectionMatrices(look, lens);
                foreach (var part in parts) commands.DrawMesh(part.mesh, Matrix4x4.Translate(part.at), solid, 0);
                foreach (var part in parts) if (part.panes) commands.DrawMesh(part.mesh, Matrix4x4.Translate(part.at), glass, 1);
                commands.Blit(fine, small);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture before = RenderTexture.active;
                RenderTexture.active = small;
                picture.ReadPixels(new Rect(0, 0, Side, Side), 0, 0);
                RenderTexture.active = before;
                File.WriteAllBytes(path + (white ? "_white.png" : "_black.png"), picture.EncodeToPNG());
            }
            commands.Release();
            UnityEngine.Object.Destroy(picture);
            RenderTexture.ReleaseTemporary(fine);
            RenderTexture.ReleaseTemporary(small);
        }
    }
}
