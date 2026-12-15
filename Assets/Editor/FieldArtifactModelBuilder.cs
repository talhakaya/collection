using TMPro;
using UnityEditor;
using UnityEngine;
using B = Collection.Story.EditorTools.ArtifactModelBuilder;

namespace Collection.Story.EditorTools
{
    // The grassy field's artifacts, from the user's drawing (2026-12-15): a can of gasoline, a flint stone, a
    // bundle of kindling and a pile of coal; crafted together they make a fire on the coals (Fire, the user's
    // flame drawings). Collection > Story > Build Field Artifact Models.
    //
    // Built with the desert's shapes (ArtifactModelBuilder: tubes swept along a line). Writes the meshes and the
    // prefabs Gasoline, Flint, Kindling, Coal and Campfire under Assets/Story/Artifacts, and the first time only
    // their materials (Blocky Pattern, toon and outlined, the drawing's colours: tune them freely, they are not
    // written over again; only their render queue is kept at 2460, in front of the artifact glow). The prefabs are made again each time. Each is about its own middle, sitting on y = 0
    // for the ones that lie on the ground (Coal, Campfire).
    public static class FieldArtifactModelBuilder
    {
        const string Folder = "Assets/Story/Artifacts";

        // The gasoline can: square across (all four sides the same), a light lid, the pipe mouth at the top on one side.
        const float CanWide = 0.34f, CanTall = 0.44f;

        [MenuItem("Collection/Story/Build Field Artifact Models")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Story", "Artifacts");
            if (!AssetDatabase.IsValidFolder(Folder + "/Meshes"))
                AssetDatabase.CreateFolder(Folder, "Meshes");

            Material can = Mat("Gasoline Can", new Color32(118, 138, 205, 255), 0.35f);
            Material lid = Mat("Gasoline Lid", new Color32(219, 212, 210, 255), 0.3f);
            Material flint = Mat("Flint", new Color32(92, 92, 92, 255), 0.3f);
            Material flintSpot = Mat("Flint Spot", new Color32(216, 211, 208, 255), 0.2f);
            Material wood = Mat("Kindling Wood", new Color32(192, 170, 130, 255), 0.1f);
            Material woodEnd = Mat("Kindling End", new Color32(232, 180, 100, 255), 0.1f);
            Material twine = Mat("Kindling Twine", new Color32(46, 40, 36, 255), 0.1f);
            Material coal = Mat("Coal", new Color32(28, 29, 34, 255), 0.5f);

            B.Save(Gasoline(can, lid), "Gasoline");
            B.Save(Flint(flint, flintSpot), "Flint");
            B.Save(Kindling(wood, woodEnd, twine), "Kindling");
            Mesh lump = Lump();
            B.Save(Coal(lump, coal), "Coal");
            B.Save(Campfire(lump, coal), "Campfire");
            AssetDatabase.SaveAssets();
            Debug.Log("Field artifact models built in " + Folder);
        }

        // ----- Gasoline -----

        static GameObject Gasoline(Material can, Material lid)
        {
            var root = new GameObject("Gasoline");
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);

            // The body: a box with rounded edges, standing.
            B.Part(model, "Gasoline Body", Upright(0f, CanTall, CanWide, CanWide, 6f, 32), can);
            // The lid: a light band round the top, a little in from the sides.
            B.Part(model, "Gasoline Lid", Upright(CanTall - 0.005f, CanTall + 0.045f, CanWide * 0.94f, CanWide * 0.94f, 6f, 32), lid);
            // The pipe mouth, at the top on one side, and its rim.
            var mouth = B.Part(model, "Gasoline Mouth", Upright(0f, 0.07f, 0.06f, 0.06f, 2f, 16), lid);
            mouth.transform.localPosition = new Vector3(CanWide * 0.28f, CanTall + 0.03f, 0f);
            var rim = B.Part(model, "Gasoline Rim", Upright(0f, 0.022f, 0.075f, 0.075f, 2f, 16), lid);
            rim.transform.localPosition = new Vector3(CanWide * 0.28f, CanTall + 0.085f, 0f);

            // GASOLINE, slanting up across every side, in red (the user's ask: the drawing's text, written in the engine).
            TMP_FontAsset hand = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Handwriting SDF.asset");
            for (int i = 0; i < 4; i++)
            {
                var words = new GameObject("Gasoline Words " + (i + 1));
                words.transform.SetParent(model, false);
                Quaternion round = Quaternion.Euler(0f, i * 90f, 0f);
                words.transform.localPosition = round * new Vector3(0f, CanTall * 0.47f, CanWide * 0.5f + 0.003f);
                // TextMeshPro reads from its -z side: turned to face out, then slanted up to the right.
                words.transform.localRotation = round * Quaternion.Euler(0f, 180f, 55f);
                var text = words.AddComponent<TextMeshPro>();
                text.text = "GASOLINE";
                if (hand != null)
                    text.font = hand;
                text.fontStyle = FontStyles.Bold;
                text.color = new Color(0.82f, 0.1f, 0.08f);
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.enableAutoSizing = true;
                text.fontSizeMin = 0.1f;
                text.fontSizeMax = 2f;
                text.rectTransform.sizeDelta = new Vector2(0.4f, 0.11f);
            }

            B.Centre(root.transform, model);
            return root;
        }

        // Straight up from `from` to `to`, a section `wide` by `deep` (exponent 2 round, higher boxier), capped.
        static Mesh Upright(float from, float to, float wide, float deep, float exponent, int sides)
        {
            const int steps = 4;
            var path = new Vector3[steps];
            var sizes = new Vector2[steps];
            for (int i = 0; i < steps; i++)
            {
                path[i] = new Vector3(0f, Mathf.Lerp(from, to, i / (steps - 1f)), 0f);
                sizes[i] = new Vector2(wide, deep);
            }
            return B.Sweep(path, sizes, sides, exponent, true, true, Vector3.forward, null);
        }

        // ----- Flint -----

        // A chipped stone, wide at the top, coming to a blunt point at the bottom, flattish, with light spots.
        static GameObject Flint(Material stone, Material spot)
        {
            var root = new GameObject("Flint");
            const float tall = 0.34f, wide = 0.2f, deep = 0.13f;
            const int count = 16;
            var path = new Vector3[count];
            var sizes = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Lerp(0.03f, 0.97f, i / (count - 1f));
                path[i] = new Vector3(Mathf.Sin(t * 2.2f) * 0.02f, (t - 0.5f) * tall, 0f);
                sizes[i] = new Vector2(wide, deep) * Profile(t);
            }
            B.Part(root.transform, "Flint Stone", B.Sweep(path, sizes, 9, 1.7f, true, true, Vector3.forward, Chips), stone);

            // The spots, lying on its faces (both sides, as drawn).
            Vector2[] spots = { new Vector2(0.78f, 0.6f), new Vector2(0.55f, 2.4f), new Vector2(0.35f, 1.2f), new Vector2(0.82f, 3.6f), new Vector2(0.45f, 4.9f) };
            for (int i = 0; i < spots.Length; i++)
            {
                float t = spots[i].x, angle = spots[i].y;
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                float r = Profile(t) * Chips(t, angle);
                // As Sweep lays a section out for an upright path with `up` forward: x across, z through.
                Vector3 surface = new Vector3(Mathf.Sin(t * 2.2f) * 0.02f + c * wide * 0.5f * r, (t - 0.5f) * tall, s * deep * 0.5f * r);
                Vector3 outward = new Vector3(c / wide, 0f, s / deep).normalized;
                var part = B.Part(root.transform, "Flint Spot " + (i + 1), B.Ellipsoid(new Vector3(0.032f, 0.026f, 0.01f) * Mathf.Lerp(0.8f, 1.2f, i / 4f), 10), spot);
                part.transform.localPosition = surface - outward * 0.004f;
                part.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(0f, 0f, i * 37f);
            }
            return root;
        }

        // How wide the stone is along its height (0 bottom, 1 top).
        static float Profile(float t)
        {
            return Mathf.Pow(Mathf.Sin(Mathf.PI * (1f - Mathf.Pow(1f - t, 0.55f))), 0.5f);
        }

        // Knapped faces: a few flat-ish chips round it.
        static float Chips(float t, float angle)
        {
            return 1f + 0.3f * (Mathf.PerlinNoise(angle * 0.9f + 3f, t * 3.2f) - 0.5f) + 0.08f * Mathf.Sin(angle * 3f + t * 4f);
        }

        // ----- Kindling -----

        // A bundle of sticks of three sides, their ends split to points, tied round the middle.
        static GameObject Kindling(Material wood, Material end, Material twine)
        {
            var root = new GameObject("Kindling");
            const float across = 0.05f;
            Vector2[] places = { Vector2.zero, new Vector2(0.045f, 0.01f), new Vector2(-0.04f, 0.025f), new Vector2(0.01f, 0.045f),
                new Vector2(-0.015f, -0.045f), new Vector2(0.04f, -0.035f), new Vector2(-0.048f, -0.02f) };
            var random = new System.Random(15);
            for (int i = 0; i < places.Length; i++)
            {
                float turn = (float)random.NextDouble() * Mathf.PI * 2f;
                Vector3 up = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                float low = -0.21f - (float)random.NextDouble() * 0.03f;
                float high = 0.2f + (float)random.NextDouble() * 0.04f;
                Vector3 at = new Vector3(places[i].x, 0f, places[i].y);
                float thick = across * (0.85f + (float)random.NextDouble() * 0.3f);

                // The stick, and a split point at each end.
                B.Part(root.transform, "Kindling Stick " + (i + 1), Bar(at, low, high, thick, up), wood);
                B.Part(root.transform, "Kindling Top " + (i + 1), Point(at, high, 0.035f + (float)random.NextDouble() * 0.03f, thick, up), end);
                B.Part(root.transform, "Kindling Bottom " + (i + 1), Point(at, low, -(0.025f + (float)random.NextDouble() * 0.025f), thick, up), end);
            }
            // The twine round the middle.
            B.Part(root.transform, "Kindling Twine", Upright(-0.035f, 0.035f, 0.165f, 0.165f, 2f, 20), twine);
            return root;
        }

        // A straight stick of three sides, `thick` across, from `low` to `high` on the upright.
        static Mesh Bar(Vector3 at, float low, float high, float thick, Vector3 up)
        {
            var path = new[] { at + Vector3.up * low, at + Vector3.up * ((low + high) * 0.5f), at + Vector3.up * high };
            var sizes = new[] { Vector2.one * thick, Vector2.one * thick, Vector2.one * thick };
            return B.Sweep(path, sizes, 3, 2f, true, true, up, null);
        }

        // The split end: from the stick's section at `from` to a point `length` further along (down if negative).
        static Mesh Point(Vector3 at, float from, float length, float thick, Vector3 up)
        {
            var path = new[] { at + Vector3.up * from, at + Vector3.up * (from + length * 0.5f), at + Vector3.up * (from + length) };
            var sizes = new[] { Vector2.one * thick, Vector2.one * (thick * 0.6f), Vector2.one * 0.004f };
            return B.Sweep(path, sizes, 3, 2f, false, true, up, null);
        }

        // ----- Coal -----

        // One lump: a squashed, bumpy ball.
        static Mesh Lump()
        {
            const int count = 12;
            var path = new Vector3[count];
            var sizes = new Vector2[count];
            Vector3 half = new Vector3(0.075f, 0.06f, 0.068f);
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                float angle = Mathf.Lerp(0.05f, Mathf.PI - 0.05f, t);
                path[i] = new Vector3(-Mathf.Cos(angle) * half.x, 0f, 0f);
                float s = Mathf.Pow(Mathf.Sin(angle), 0.8f);
                sizes[i] = new Vector2(half.z * 2f * s, half.y * 2f * s);
            }
            Mesh mesh = B.Sweep(path, sizes, 12, 2.2f, true, true, Vector3.up,
                (t, angle) => 1f + 0.22f * (Mathf.PerlinNoise(angle * 1.1f + 7f, t * 4f) - 0.5f));
            return B.SaveMesh(mesh, "Coal Lump");
        }

        // Lumps heaped up: a ring of them on the ground, a few on those, one on top.
        static readonly Vector4[] Heap =
        {
            // x, z, height (in lumps), size
            new Vector4(0.12f, 0f, 0f, 1.15f), new Vector4(0.04f, 0.12f, 0f, 1.05f), new Vector4(-0.1f, 0.08f, 0f, 1.2f),
            new Vector4(-0.11f, -0.07f, 0f, 1f), new Vector4(0.03f, -0.12f, 0f, 1.1f),
            new Vector4(0.04f, 0.03f, 0.9f, 0.95f), new Vector4(-0.05f, 0f, 0.85f, 1f), new Vector4(0.01f, -0.06f, 0.8f, 0.9f),
            new Vector4(0f, 0.01f, 1.65f, 0.85f),
        };

        static GameObject Coal(Mesh lump, Material coal)
        {
            var root = new GameObject("Coal");
            AddHeap(root.transform, lump, coal);
            return root;
        }

        static void AddHeap(Transform parent, Mesh lump, Material coal)
        {
            string path = AssetDatabase.GetAssetPath(lump);
            for (int i = 0; i < Heap.Length; i++)
            {
                var part = new GameObject("Coal Lump " + (i + 1));
                part.transform.SetParent(parent, false);
                part.AddComponent<MeshFilter>().sharedMesh = lump;
                part.AddComponent<MeshRenderer>().sharedMaterial = coal;
                float size = Heap[i].w;
                part.transform.localPosition = new Vector3(Heap[i].x, 0.055f * size + Heap[i].z * 0.075f, Heap[i].y);
                part.transform.localRotation = Quaternion.Euler(i * 23f % 30f - 15f, i * 71f, i * 41f % 24f - 12f);
                part.transform.localScale = Vector3.one * size;
            }
        }

        // The crafted fire: the coal with the user's flames on it, lit.
        static GameObject Campfire(Mesh lump, Material coal)
        {
            var root = new GameObject("Campfire");
            var heap = new GameObject("Coal").transform;
            heap.SetParent(root.transform, false);
            AddHeap(heap, lump, coal);

            var flames = new GameObject("Fire");
            flames.transform.SetParent(root.transform, false);
            flames.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var fire = flames.AddComponent<Fire>();
            fire.drawings = FlameDrawings();
            fire.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Story/Fire/Flame.mat");
            // Soft: close over the coal, a strong light washes it out.
            fire.lightIntensity = 1.5f;
            return root;
        }

        public static Texture2D[] FlameDrawings()
        {
            var drawings = new Texture2D[5];
            for (int i = 0; i < drawings.Length; i++)
                drawings[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Story/Fire/Flame {i + 1}.png");
            return drawings;
        }

        // ----- Assets -----

        // The desert's materials (Blocky Pattern, plain), and the first time only: toon and outlined.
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
