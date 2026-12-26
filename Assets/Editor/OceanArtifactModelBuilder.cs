using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using B = Collection.Story.EditorTools.ArtifactModelBuilder;

namespace Collection.Story.EditorTools
{
    // The ocean's artifacts, from the user's drawing (2026-12-26): a ball of yarn (the cat island), worms (the storm
    // island), a hook (the labyrinth), a reel (the laser island) and a bobber (the flying island). With the raft's
    // oar (comically big for it, the user's choice; the raft's own as it is, the drawing only sketched it) they are
    // crafted into a fishing rod: the reel at the oar's handle, the yarn's line hanging from the blade end through
    // the bobber's ring to the hook.
    // Collection > Story > Build Ocean Artifact Models.
    //
    // Built with the desert's shapes (ArtifactModelBuilder: tubes swept along a line), in metres. Writes the meshes
    // and the prefabs Yarn, Worms, Hook, Reel, Bobber, Oar and Fishing Rod (and the dive's sea junk: Tyre, Boot,
    // Junk TV) under Assets/Story/Artifacts, and the first time only their materials (Blocky Pattern, toon and
    // outlined, the drawing's colours: tune them freely, they are not written over again; only their render queue
    // is kept at 2460, in front of the artifact glow). The prefabs are made again each time. Each artifact is about its own middle and upright as drawn. The oar and the
    // rod lie along +x from the blade's middle, the pole toward +x, broad side to z. The oar uses the raft's Raft Wood.
    public static class OceanArtifactModelBuilder
    {
        const string Folder = "Assets/Story/Artifacts";

        // The oar (the raft's): pole from the blade's middle (x 0) to its handle end; the reel near that end.
        const float ShaftLength = 2.8f, ShaftThick = 0.07f;
        const float BladeLong = 0.7f, BladeTall = 0.3f, BladeThin = 0.04f;
        const float ReelAt = 2.6f;
        // The yarn's ball and the bobber, for placing the line on the rod.
        const float BobberRing = 0.085f;
        const float HookTop = 0.17f;

        [MenuItem("Collection/Story/Build Ocean Artifact Models")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Story", "Artifacts");
            if (!AssetDatabase.IsValidFolder(Folder + "/Meshes"))
                AssetDatabase.CreateFolder(Folder, "Meshes");

            var m = new Materials
            {
                yarn = Mat("Yarn", new Color32(52, 50, 54, 255), 0.05f),
                thread = Mat("Yarn Thread", new Color32(216, 210, 208, 255), 0.1f),
                worm = Mat("Worm", new Color32(190, 112, 124, 255), 0.45f),
                hook = Mat("Hook", new Color32(176, 176, 178, 255), 0.5f),
                red = Mat("Fishing Red", new Color32(236, 72, 72, 255), 0.35f),
                ink = Mat("Fishing Ink", new Color32(24, 20, 22, 255), 0.1f),
                ring = Mat("Bobber Ring", new Color32(216, 210, 208, 255), 0.3f),
                oar = AssetDatabase.LoadAssetAtPath<Material>("Assets/Story/Materials/Raft Wood.mat"),
            };

            B.Save(Single("Yarn", p => AddYarn(p, m, true)), "Yarn");
            B.Save(Single("Worms", p => AddWorms(p, m)), "Worms");
            B.Save(Single("Hook", p => AddHook(p, m)), "Hook");
            B.Save(Single("Reel", p => AddReel(p, m)), "Reel");
            B.Save(Single("Bobber", p => AddBobber(p, m)), "Bobber");

            var oar = new GameObject("Oar");
            AddOar(oar.transform, m);
            B.Save(oar, "Oar");

            B.Save(Rod(m), "Fishing Rod");

            Material rubber = Mat("Junk Rubber", new Color32(38, 38, 42, 255), 0.2f);
            Material leather = Mat("Junk Leather", new Color32(112, 78, 52, 255), 0.15f);
            Material tvBody = Mat("Junk TV", new Color32(150, 146, 140, 255), 0.2f);
            Material tvScreen = Mat("Junk Screen", new Color32(44, 56, 62, 255), 0.7f);
            B.Save(Single("Tyre", p => AddTyre(p, rubber)), "Tyre");
            B.Save(Single("Boot", p => AddBoot(p, leather, rubber)), "Boot");
            B.Save(Single("Junk TV", p => AddJunkTv(p, tvBody, tvScreen, rubber)), "Junk TV");
            AssetDatabase.SaveAssets();
            Debug.Log("Ocean artifact models built in " + Folder);
        }

        class Materials
        {
            public Material yarn, thread, worm, hook, red, ink, ring, oar;
        }

        // An artifact: its parts under "Model", moved so that their middle is the root's.
        static GameObject Single(string name, System.Action<Transform> add)
        {
            var root = new GameObject(name);
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            add(model);
            B.Centre(root.transform, model);
            return root;
        }

        // ----- Yarn -----

        // A wound ball, squarish from every side (as drawn, the same turned 90 degrees): dark, with light wavy
        // strands round it; the loose end curling up and to the right from its top, a short tail out of its bottom.
        const float YarnWide = 0.34f, YarnTall = 0.27f, YarnSquare = 3.5f;

        static void AddYarn(Transform parent, Materials m, bool withEnd)
        {
            const int steps = 14;
            var path = new Vector3[steps];
            var sizes = new Vector2[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = i / (steps - 1f);
                path[i] = new Vector3(0f, t * YarnTall, 0f);
                sizes[i] = Vector2.one * YarnWidth(t);
            }
            B.Part(parent, "Yarn Ball", B.Sweep(path, sizes, 28, YarnSquare, true, true, Vector3.forward, null), m.yarn);

            // The strands: wavy loops round it, each a little tilted.
            const int strands = 10;
            for (int k = 0; k < strands; k++)
            {
                float t = Mathf.Lerp(0.14f, 0.86f, k / (strands - 1f));
                const int count = 57;
                var loop = new Vector3[count];
                var thick = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    float angle = i / (count - 1f) * Mathf.PI * 2f;
                    float wave = 0.045f * Mathf.Sin(angle * 2f + k * 1.7f) + 0.02f * Mathf.Sin(angle * 5f + k);
                    float tt = Mathf.Clamp(t + wave, 0.06f, 0.94f);
                    float half = YarnWidth(tt) * 0.5f + 0.004f;
                    float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                    float power = 2f / YarnSquare;
                    loop[i] = new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), power) * half, tt * YarnTall,
                        Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), power) * half);
                    thick[i] = Vector2.one * 0.01f;
                }
                B.Part(parent, "Yarn Strand " + (k + 1), B.Sweep(loop, thick, 6, 2f, false, false, Vector3.up, null), m.thread);
            }

            // And over the top and under, the other way, so that the ball reads from the game's high camera too.
            const int overs = 3;
            for (int k = 0; k < overs; k++)
            {
                Quaternion turn = Quaternion.Euler(0f, 25f + k * 60f, 0f);
                const int count = 57;
                var loop = new Vector3[count];
                var thick = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    float angle = i / (count - 1f) * Mathf.PI * 2f;
                    float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                    float power = 2f / YarnSquare;
                    float y = 0.5f + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), power) * 0.5f;
                    float half = YarnWidth(Mathf.Clamp01(y)) * 0.5f + 0.006f;
                    float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), power) * half;
                    loop[i] = turn * new Vector3(x, y * (YarnTall + 0.012f) - 0.006f, 0.012f * Mathf.Sin(angle * 3f + k));
                    thick[i] = Vector2.one * 0.01f;
                }
                B.Part(parent, "Yarn Over " + (k + 1), B.Sweep(loop, thick, 6, 2f, false, false, Vector3.forward, null), m.thread);
            }

            if (!withEnd)
                return;
            // The loose end, out of the top: up and to the right, then over.
            Tube(parent, "Yarn End", m.thread, 0.024f, 0.014f, false, true,
                new Vector3(-0.02f, YarnTall - 0.02f, 0f), new Vector3(0.07f, YarnTall + 0.04f, 0f),
                new Vector3(-0.03f, YarnTall + 0.24f, 0f), new Vector3(0.2f, YarnTall + 0.24f, 0f));
            // The tail, out of the bottom.
            Tube(parent, "Yarn Tail", m.thread, 0.022f, 0.006f, false, true,
                new Vector3(0f, 0.02f, 0.02f), new Vector3(0f, -0.03f, 0.03f),
                new Vector3(-0.02f, -0.05f, 0.03f), new Vector3(-0.04f, -0.09f, 0.03f));
        }

        // Across, along its height (0 bottom, 1 top): square sides with rounded top and bottom edges.
        static float YarnWidth(float t)
        {
            float h = Mathf.Abs(t * 2f - 1f);
            return YarnWide * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(h, 4f)), 0.25f) * 0.85f + YarnWide * 0.15f;
        }

        // ----- Worms -----

        // A tangle of five pink worms, ringed.
        static readonly Vector3[][] WormPaths =
        {
            new[] { new Vector3(-0.12f, 0.02f, 0f), new Vector3(-0.17f, 0.17f, 0.03f), new Vector3(0.0f, 0.21f, -0.02f), new Vector3(0.02f, 0.05f, 0.05f) },
            new[] { new Vector3(0.08f, 0.18f, -0.03f), new Vector3(0.16f, 0.12f, 0.0f), new Vector3(0.12f, -0.05f, 0.04f), new Vector3(0.05f, -0.1f, 0f) },
            new[] { new Vector3(-0.17f, -0.06f, 0.02f), new Vector3(-0.05f, -0.01f, -0.06f), new Vector3(0.05f, -0.05f, 0.07f), new Vector3(0.16f, 0.0f, -0.02f) },
            new[] { new Vector3(-0.1f, -0.13f, -0.04f), new Vector3(0.0f, -0.17f, 0.0f), new Vector3(0.06f, -0.1f, -0.06f), new Vector3(0.15f, -0.15f, 0.02f) },
            new[] { new Vector3(-0.04f, 0.13f, 0.06f), new Vector3(-0.01f, 0.0f, 0.09f), new Vector3(-0.13f, 0.0f, -0.04f), new Vector3(-0.08f, 0.11f, -0.07f) },
        };

        static void AddWorms(Transform parent, Materials m)
        {
            for (int w = 0; w < WormPaths.Length; w++)
            {
                Vector3[] c = WormPaths[w];
                const int count = 40;
                var path = new Vector3[count];
                var sizes = new Vector2[count];
                float thick = 0.034f * (1f + 0.06f * (w % 3));
                for (int i = 0; i < count; i++)
                {
                    float t = i / (count - 1f);
                    path[i] = Vector3.Scale(Bezier(c[0], c[1], c[2], c[3], t), new Vector3(1f, 1f, 2.6f));
                    // (Spread through z: a heap, not a doodle.)
                    // Rounded at both ends.
                    float end = Mathf.Min(t, 1f - t);
                    float round = Mathf.Sqrt(Mathf.Clamp01(end / 0.08f));
                    sizes[i] = Vector2.one * (thick * Mathf.Lerp(0.35f, 1f, round));
                }
                int phase = w;
                B.Part(parent, "Worm " + (w + 1), B.Sweep(path, sizes, 10, 2f, true, true, Vector3.forward,
                    (t, angle) => 1f + 0.16f * Mathf.Abs(Mathf.Sin(t * 34f + phase))), m.worm);
            }
        }

        // ----- Hook -----

        // A bent nail: its head flattened out to the left at the top, the shank down, the bend, and up to a point at
        // the right.
        static void AddHook(Transform parent, Materials m)
        {
            Vector3[] points =
            {
                new Vector3(0f, HookTop, 0f), new Vector3(0.002f, 0.05f, 0f), new Vector3(0.005f, -0.07f, 0f),
                new Vector3(0.03f, -0.125f, 0f), new Vector3(0.1f, -0.13f, 0f), new Vector3(0.15f, -0.085f, 0f),
                new Vector3(0.17f, -0.0f, 0f),
            };
            Vector3[] path = CatmullRom(points, 10);
            var sizes = new Vector2[path.Length];
            for (int i = 0; i < path.Length; i++)
            {
                float t = i / (path.Length - 1f);
                float point = Mathf.Clamp01((t - 0.72f) / 0.28f);
                sizes[i] = Vector2.one * Mathf.Lerp(0.045f, 0.006f, point * point);
            }
            B.Part(parent, "Hook Wire", B.Sweep(path, sizes, 10, 3f, true, true, Vector3.forward, null), m.hook);

            // The head, bent over to the left.
            var head = B.Part(parent, "Hook Head", B.Ellipsoid(new Vector3(0.066f, 0.016f, 0.04f), 12), m.hook);
            head.transform.localPosition = new Vector3(-0.04f, HookTop, 0f);
            head.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
        }

        // ----- Reel -----

        // A red wheel, its face toward +z, with short black strokes round its face (both sides) and across its rim.
        const float ReelWide = 0.3f, ReelThick = 0.1f;

        static void AddReel(Transform parent, Materials m)
        {
            var path = new Vector3[4];
            var sizes = new Vector2[4];
            float[] zs = { -0.5f, -0.42f, 0.42f, 0.5f };
            float[] ws = { 0.93f, 1f, 1f, 0.93f };
            for (int i = 0; i < 4; i++)
            {
                path[i] = new Vector3(0f, 0f, zs[i] * ReelThick);
                sizes[i] = Vector2.one * (ws[i] * ReelWide);
            }
            B.Part(parent, "Reel Wheel", B.Sweep(path, sizes, 32, 2f, true, true, Vector3.up, null), m.red);

            // The strokes on its faces: radial, a little uneven, as drawn.
            Mesh dash = Box(new Vector3(0.009f, 0.038f, 0.004f));
            var random = new System.Random(26);
            for (int side = 0; side < 2; side++)
            {
                float z = (side == 0 ? 1f : -1f) * (ReelThick * 0.5f + 0.001f);
                const int strokes = 11;
                for (int i = 0; i < strokes; i++)
                {
                    float angle = (i + (float)random.NextDouble() * 0.4f) * Mathf.PI * 2f / strokes;
                    float r = ReelWide * (0.3f + (float)random.NextDouble() * 0.06f);
                    var part = Place(parent, $"Reel Stroke {side + 1}.{i + 1}", dash, m.ink);
                    part.localPosition = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, z);
                    part.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f + ((float)random.NextDouble() - 0.5f) * 30f);
                }
            }
            // Across the rim.
            Mesh notch = Box(new Vector3(0.012f, 0.004f, ReelThick * 0.55f));
            const int notches = 20;
            for (int i = 0; i < notches; i++)
            {
                float angle = i * Mathf.PI * 2f / notches;
                var part = Place(parent, "Reel Notch " + (i + 1), notch, m.ink);
                part.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (ReelWide * 0.5f + 0.001f);
                part.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f);
            }
        }

        // ----- Bobber -----

        // Red, rounded, a spike up and one down, a light ring round it above the middle.
        static void AddBobber(Transform parent, Materials m)
        {
            const int steps = 16;
            var path = new Vector3[steps];
            var sizes = new Vector2[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = i / (steps - 1f);
                float h = Mathf.Abs(t * 2f - 1f);
                path[i] = new Vector3(0f, (t - 0.5f) * 0.22f, 0f);
                sizes[i] = Vector2.one * (0.1f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(h, 5f)), 0.2f) * 0.8f + 0.02f);
            }
            B.Part(parent, "Bobber Body", B.Sweep(path, sizes, 20, 2f, true, true, Vector3.forward, null), m.red);
            Spike(parent, "Bobber Top", m.red, 0.09f, 0.12f, 0.034f);
            Spike(parent, "Bobber Bottom", m.red, -0.09f, -0.14f, 0.028f);

            // The ring.
            var ring = new Vector3[4];
            var ringSizes = new Vector2[4];
            float[] ys = { 0.026f, 0.031f, 0.044f, 0.049f };
            float[] ws = { 0.9f, 1f, 1f, 0.9f };
            for (int i = 0; i < 4; i++)
            {
                ring[i] = new Vector3(0f, ys[i], 0f);
                ringSizes[i] = Vector2.one * (BobberRing * 2f * ws[i]);
            }
            B.Part(parent, "Bobber Ring", B.Sweep(ring, ringSizes, 24, 2f, true, true, Vector3.forward, null), m.ring);
        }

        // Upright from `from`, `length` further (down if negative), `thick` across at its root, to a point.
        static void Spike(Transform parent, string name, Material material, float from, float length, float thick)
        {
            const int steps = 8;
            var path = new Vector3[steps];
            var sizes = new Vector2[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = i / (steps - 1f);
                path[i] = new Vector3(0f, from + length * t, 0f);
                sizes[i] = Vector2.one * Mathf.Lerp(thick, 0.005f, Mathf.Pow(t, 0.7f));
            }
            B.Part(parent, name, B.Sweep(path, sizes, 12, 2f, false, true, Vector3.forward, null), material);
        }

        // ----- Oar and rod -----

        // The raft's own oar (the user's ask: theirs was drawn, not meant to differ): the same pole and blade, the
        // same sizes and wood (the ocean scene's Raft > Oar: a cylinder 0.07 across and 2.8 long, a box 0.3 x 0.7 x
        // 0.04 centred on the pole's end). Here the pole lies along +x from the blade's middle (x 0), its broad face
        // toward z.
        static void AddOar(Transform parent, Materials m)
        {
            var pole = Builtin(parent, "Oar Pole", "Cylinder.fbx", m.oar);
            pole.localPosition = new Vector3(ShaftLength * 0.5f, 0f, 0f);
            pole.localRotation = Quaternion.Euler(0f, 0f, 90f);
            pole.localScale = new Vector3(ShaftThick, ShaftLength * 0.5f, ShaftThick);

            var blade = Builtin(parent, "Oar Blade", "Cube.fbx", m.oar);
            blade.localScale = new Vector3(BladeLong, BladeTall, BladeThin);
        }

        // One of Unity's own shapes, as the raft's oar is made.
        static Transform Builtin(Transform parent, string name, string shape, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(shape);
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        // The crafted rod, as drawn: the oar, the reel on it near the handle, and the line from the blade end down
        // past the bobber's ring to the hook. (The yarn is the line; the worms go on the hook when fishing.)
        static GameObject Rod(Materials m)
        {
            var root = new GameObject("Fishing Rod");
            AddOar(root.transform, m);

            var reel = new GameObject("Reel").transform;
            reel.SetParent(root.transform, false);
            // Beside the pole, on its -z side (the side the drawing shows it on).
            reel.localPosition = new Vector3(ReelAt, 0f, -(ShaftThick + ReelThick) * 0.5f);
            AddReel(reel, m);

            // The line: from under the pole where the blade ends, down past the bobber's ring to the hook's head.
            Vector3 top = new Vector3(BladeLong * 0.5f + 0.03f, -ShaftThick * 0.4f, 0f);
            Vector3 bobberAt = new Vector3(top.x - BobberRing + 0.008f, -0.62f, 0f);
            Vector3 hookAt = new Vector3(top.x, -1.12f, 0f);
            Tube(root.transform, "Rod Line", m.thread, 0.01f, 0.01f, false, false,
                top, Vector3.Lerp(top, hookAt, 0.33f), Vector3.Lerp(top, hookAt, 0.66f), hookAt + Vector3.up * (HookTop - 0.01f));

            var bobber = new GameObject("Bobber").transform;
            bobber.SetParent(root.transform, false);
            bobber.localPosition = bobberAt;
            AddBobber(bobber, m);

            var hook = new GameObject("Hook").transform;
            hook.SetParent(root.transform, false);
            hook.localPosition = hookAt;
            AddHook(hook, m);

            // Where the line leaves the oar, for fishing (OceanEnding draws the line from here).
            var lineTop = new GameObject("Line Top").transform;
            lineTop.SetParent(root.transform, false);
            lineTop.localPosition = top;
            return root;
        }

        // ----- Sea junk (what the character is dragged down past: OceanEnding's dive) -----

        // A tyre: a fat dark ring, lying in its own x-y plane.
        static void AddTyre(Transform parent, Material rubber)
        {
            const int count = 41;
            var loop = new Vector3[count];
            var sizes = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float angle = i / (count - 1f) * Mathf.PI * 2f;
                loop[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.3f;
                sizes[i] = new Vector2(0.2f, 0.17f);
            }
            B.Part(parent, "Tyre Ring", B.Sweep(loop, sizes, 12, 3f, false, false, Vector3.forward, null), rubber);
        }

        // An old boot: the leg up, the foot forward (+x), a dark sole.
        static void AddBoot(Transform parent, Material leather, Material sole)
        {
            const int steps = 6;
            var leg = new Vector3[steps];
            var legSizes = new Vector2[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = i / (steps - 1f);
                leg[i] = new Vector3(-0.03f, Mathf.Lerp(0.06f, 0.4f, t), 0f);
                legSizes[i] = new Vector2(0.13f, 0.14f) * Mathf.Lerp(1f, 1.12f, t);
            }
            B.Part(parent, "Boot Leg", B.Sweep(leg, legSizes, 14, 3f, true, false, Vector3.forward, null), leather);

            var foot = new Vector3[steps];
            var footSizes = new Vector2[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = i / (steps - 1f);
                foot[i] = new Vector3(Mathf.Lerp(-0.1f, 0.2f, t), 0.07f - 0.01f * t, 0f);
                float toe = Mathf.Sqrt(Mathf.Clamp01((1f - t) / 0.25f));
                footSizes[i] = new Vector2(0.13f * Mathf.Lerp(0.6f, 1f, toe), 0.13f * Mathf.Lerp(0.55f, 1f, toe));
            }
            B.Part(parent, "Boot Foot", B.Sweep(foot, footSizes, 14, 3f, true, true, Vector3.up, null), leather);
            var bottom = Place(parent, "Boot Sole", Box(new Vector3(0.14f, 0.03f, 0.33f)), sole);
            bottom.localPosition = new Vector3(0.04f, 0.0f, 0f);
            bottom.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }

        // A sunken television: a box, its dark screen on its front (-z), two feelers up in a V.
        static void AddJunkTv(Transform parent, Material body, Material screen, Material wire)
        {
            Place(parent, "Junk TV Body", Box(new Vector3(0.5f, 0.4f, 0.38f)), body);
            var glass = Place(parent, "Junk TV Screen", Box(new Vector3(0.38f, 0.29f, 0.02f)), screen);
            glass.localPosition = new Vector3(0f, 0f, -0.19f);
            for (int side = -1; side <= 1; side += 2)
                Tube(parent, side < 0 ? "Junk TV Feeler L" : "Junk TV Feeler R", wire, 0.014f, 0.01f, false, true,
                    new Vector3(0f, 0.19f, 0f), new Vector3(side * 0.05f, 0.27f, 0f),
                    new Vector3(side * 0.1f, 0.35f, 0f), new Vector3(side * 0.15f, 0.43f, 0f));
        }

        // ----- Shapes -----

        // A round tube along a Bezier curve, `from` across at its start to `to` at its end.
        static void Tube(Transform parent, string name, Material material, float from, float to, bool capStart, bool capEnd,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            const int count = 28;
            var path = new Vector3[count];
            var sizes = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                path[i] = Bezier(a, b, c, d, t);
                sizes[i] = Vector2.one * Mathf.Lerp(from, to, t);
            }
            B.Part(parent, name, B.Sweep(path, sizes, 8, 2f, capStart, capEnd, Vector3.forward, null), material);
        }

        // A box with slightly rounded edges, about its middle, `size` across (x, y, z), lying along z.
        static Mesh Box(Vector3 size)
        {
            // (Three points: Sweep looks at the ring after the middle one.)
            var path = new[] { new Vector3(0f, 0f, -size.z * 0.5f), Vector3.zero, new Vector3(0f, 0f, size.z * 0.5f) };
            var sizes = new[] { new Vector2(size.x, size.y), new Vector2(size.x, size.y), new Vector2(size.x, size.y) };
            // Sweep's section x is along the tangent crossed with up: with the path along +z and up +y, that is -x.
            return B.Sweep(path, sizes, 12, 8f, true, true, Vector3.up, null);
        }

        // A part with a mesh shared by several (saved once under the first name given to it).
        static readonly Dictionary<Mesh, Mesh> saved = new Dictionary<Mesh, Mesh>();

        static Transform Place(Transform parent, string name, Mesh mesh, Material material)
        {
            if (!saved.TryGetValue(mesh, out Mesh asset) || asset == null)
            {
                // Its name less any number at the end ("Reel Stroke 1.3": "Reel Stroke").
                string meshName = System.Text.RegularExpressions.Regex.Replace(name, @" [\d.]+$", "");
                asset = B.SaveMesh(Object.Instantiate(mesh), meshName);
                saved[mesh] = asset;
            }
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = asset;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        // Through every point, `each` steps between two.
        static Vector3[] CatmullRom(Vector3[] points, int each)
        {
            var path = new List<Vector3>();
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector3 p0 = points[Mathf.Max(0, i - 1)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(points.Length - 1, i + 2)];
                for (int j = 0; j < each; j++)
                {
                    float t = j / (float)each;
                    path.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }
            path.Add(points[points.Length - 1]);
            return path.ToArray();
        }

        // ----- Assets -----

        // As the field's: Blocky Pattern, plain, and the first time only toon and outlined.
        static Material Mat(string name, Color colour, float smoothness)
        {
            bool fresh = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/{name}.mat") == null;
            Material material = B.Mat(name, colour, smoothness);
            if (fresh)
            {
                material.SetFloat("_Toon", 1f);
                material.SetFloat("_Outline", 1f);
            }
            // Drawn after the glow behind the artifacts (Glow Billboard, queue 2450), so that it stays in front of it.
            material.renderQueue = 2460;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
