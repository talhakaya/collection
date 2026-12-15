using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Collection.Story.EditorTools
{
    // The desert's artifacts, modelled from the drawings (a stick, a bottle of glue, the hard bit of a hammer),
    // and the hammer they make: Collection > Story > Build Artifact Models.
    //
    // Every part is a tube swept along a line, with a cross-section that is a circle or a rounded box and can
    // change size along the way: the stick, the bottle (turned, like on a lathe), the glue coming out of it, the
    // hammer's claw, body, neck and face. Sizes are measured off the drawing, in its pixels (Px metres each),
    // with the drawing's x to the right and y down.
    //
    // Writes the meshes, the prefabs (Stick, Glue, Hard Bit, Hammer) and, the first time only, their materials
    // (Blocky Pattern, plain colours from the drawing: tune them freely, they are not written over again), all
    // under Assets/Story/Artifacts. The prefabs are made again each time.
    public static class ArtifactModelBuilder
    {
        const string Folder = "Assets/Story/Artifacts";
        const string MeshFolder = Folder + "/Meshes";
        // Metres a pixel of the drawing: the stick, 320 pixels, is 0.9 m.
        const float Px = 0.0028f;
        // How many times GLUE is written round the label.
        const int GlueWords = 4;

        [MenuItem("Collection/Story/Build Artifact Models")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Story", "Artifacts");
            if (!AssetDatabase.IsValidFolder(MeshFolder))
                AssetDatabase.CreateFolder(Folder, "Meshes");

            Material wood = Mat("Wood", new Color(0.43f, 0.19f, 0.13f), 0.1f);
            Material knot = Mat("Knot", new Color(0.17f, 0.07f, 0.06f), 0.1f);
            Material metal = Mat("Metal", new Color(0.6f, 0.6f, 0.6f), 0.4f);
            Material bottle = Mat("Bottle", new Color(0.52f, 0.68f, 0.71f), 0.35f);
            Material label = Mat("Label", new Color(0.86f, 0.84f, 0.83f), 0.15f);
            Material cap = Mat("Cap", new Color(0.97f, 0.89f, 0.47f), 0.3f);
            Material glue = Mat("Glue", new Color(0.87f, 0.85f, 0.84f), 0.65f);
            Material line = Mat("Line", new Color(0.06f, 0.06f, 0.06f), 0.1f);

            GameObject stick = Stick(wood, knot);
            Save(stick, "Stick");
            GameObject bottleModel = GlueBottle(bottle, label, cap, glue, line);
            Save(bottleModel, "Glue");
            GameObject hardBit = HardBit(metal);
            Save(hardBit, "Hard Bit");
            GameObject hammer = Hammer(wood, knot, metal, glue);
            Save(hammer, "Hammer");
            AssetDatabase.SaveAssets();
            Debug.Log("Artifact models built in " + Folder);
        }

        // ----- The models -----

        // Straight up, about its middle: a knot (a bulge with a dark eye on the front) above the middle, a nub on
        // one side below it.
        static GameObject Stick(Material wood, Material knot)
        {
            var root = new GameObject("Stick");
            AddStick(root.transform, Vector3.zero, wood, knot, "Stick");
            return root;
        }

        // The stick, its middle at `at`. The knot is toward its top.
        static void AddStick(Transform parent, Vector3 at, Material wood, Material knot, string meshName)
        {
            const float length = 320f * Px;
            const float radius = 18f * Px;
            int count = 40;
            var path = new Vector3[count];
            var sizes = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                float y = (t - 0.5f) * length;
                // A little crooked, as drawn.
                float x = Mathf.Sin(t * 5.1f + 0.4f) * 4f * Px + (t > 0.55f ? (t - 0.55f) * 6f * Px : 0f);
                path[i] = at + new Vector3(x, y, 0f);
                float r = radius * (1f + 0.45f * Bell(t, 0.64f, 0.05f) + 0.06f * Mathf.Sin(t * 23f));
                sizes[i] = Vector2.one * (r * 2f);
            }
            // The nub, on the right side, below the knot.
            Func<float, float, float> bumps = (t, angle) =>
                1f + 0.35f * Bell(t, 0.38f, 0.03f) * Mathf.Max(0f, Mathf.Cos(angle))
                + 0.05f * (Mathf.PerlinNoise(angle * 1.3f, t * 9f) - 0.5f);
            Part(parent, meshName, Sweep(path, sizes, 10, 2f, true, true, Vector3.forward, bumps), wood);

            // The knot's eye, on the front of the bulge, and a nick in the nub.
            float knotY = (0.64f - 0.5f) * length;
            Vector3 knotAt = at + new Vector3(Mathf.Sin(0.64f * 5.1f + 0.4f) * 4f * Px + 0.09f * 6f * Px, knotY, radius * 1.3f);
            Part(parent, meshName + " Knot", Ellipsoid(new Vector3(11f, 17f, 5f) * Px, 10), knot).transform.localPosition = knotAt;
            float nubY = (0.38f - 0.5f) * length;
            Vector3 nubAt = at + new Vector3(radius * 1.28f + Mathf.Sin(0.38f * 5.1f + 0.4f) * 4f * Px, nubY, 0f);
            Part(parent, meshName + " Nick", Ellipsoid(new Vector3(2.5f, 9f, 4f) * Px, 8), knot).transform.localPosition = nubAt;
        }

        // Standing, a blue bottle with a light label round its middle and a yellow cap, glue coming out of its
        // nozzle and up over to its left in a blob. About its middle.
        static GameObject GlueBottle(Material bottle, Material label, Material cap, Material glue, Material line)
        {
            var root = new GameObject("Glue");
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);

            // (height from the bottom, radius), in the drawing's pixels.
            Lathe(model, "Glue Bottom", bottle, false, false,
                new Vector2(0, 0), new Vector2(1, 28), new Vector2(6, 46), new Vector2(17, 56), new Vector2(40, 60),
                new Vector2(65, 59), new Vector2(82, 56));
            Lathe(model, "Glue Label", label, false, false,
                new Vector2(82, 56), new Vector2(105, 53), new Vector2(130, 52), new Vector2(155, 54), new Vector2(175, 57));
            Lathe(model, "Glue Top", bottle, false, false,
                new Vector2(175, 57), new Vector2(190, 58), new Vector2(202, 55), new Vector2(211, 47), new Vector2(218, 38));
            Lathe(model, "Glue Cap", cap, true, false,
                new Vector2(216, 44), new Vector2(218, 46), new Vector2(228, 46), new Vector2(233, 42), new Vector2(240, 32),
                new Vector2(250, 20), new Vector2(262, 12), new Vector2(272, 8), new Vector2(278, 5), new Vector2(281, 0));
            // The drawn lines round the label's edges.
            Lathe(model, "Glue Line Low", line, false, false,
                new Vector2(79, 54), new Vector2(80, 58.5f), new Vector2(84, 58.2f), new Vector2(85, 54));
            Lathe(model, "Glue Line High", line, false, false,
                new Vector2(172, 55), new Vector2(173, 59.5f), new Vector2(177, 59.7f), new Vector2(178, 55));

            // GLUE, slanting up across the label, in the handwriting: round it `GlueWords` times, so that it
            // reads from any side.
            TMP_FontAsset hand = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Handwriting SDF.asset");
            for (int i = 0; i < GlueWords; i++)
            {
                var words = new GameObject("Glue Words " + (i + 1));
                words.transform.SetParent(model, false);
                Quaternion round = Quaternion.Euler(0f, i * 360f / GlueWords, 0f);
                words.transform.localPosition = round * new Vector3(0f, 128f * Px, 54f * Px);
                words.transform.localRotation = round * Quaternion.Euler(0f, 180f, 55f);
                var text = words.AddComponent<TextMeshPro>();
                text.text = "GLUE";
                if (hand != null)
                    text.font = hand;
                text.fontSize = 0.75f;
                text.fontStyle = FontStyles.Bold;
                text.color = new Color(0.5f, 0.2f, 0.15f);
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.rectTransform.sizeDelta = new Vector2(0.4f, 0.12f);
            }

            // The glue: out of the nozzle, up and over to the left (+x: the model is seen from its front, +z), thickening into a blob.
            AddGlueStream(model, glue, "Glue Stream");

            Centre(root.transform, model);
            return root;
        }

        static void AddGlueStream(Transform parent, Material glue, string meshName)
        {
            Vector3 p0 = new Vector3(0f, 279f, 0f) * Px;
            Vector3 p1 = new Vector3(0f, 312f, 0f) * Px;
            Vector3 p2 = new Vector3(38f, 318f, 0f) * Px;
            Vector3 p3 = new Vector3(82f, 328f, 0f) * Px;
            int count = 24;
            var path = new Vector3[count];
            var sizes = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                path[i] = Bezier(p0, p1, p2, p3, t);
                sizes[i] = Vector2.one * (Mathf.Lerp(5f, 13f, t * t) * Px * 2f);
            }
            Part(parent, meshName, Sweep(path, sizes, 10, 2f, false, false, Vector3.forward, null), glue);
            var blob = Part(parent, meshName + " Blob", Ellipsoid(new Vector3(50f, 30f, 32f) * Px, 14), glue);
            blob.transform.localPosition = new Vector3(122f, 342f, 0f) * Px;
            blob.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
        }

        // The hard bit, as it is on the hammer: its striking face to the left (-x), the claw curving down to the
        // right; about the middle of its length.
        static GameObject HardBit(Material metal)
        {
            var root = new GameObject("Hard Bit");
            AddHead(root.transform, metal, "Hard Bit");
            return root;
        }

        // The head, about the line the handle goes up (x = 215 in the drawing) at its middle height (y = 805),
        // so that the face is HeadHalf to the left.
        static void AddHead(Transform parent, Material metal, string meshName)
        {
            // Body: a rounded block, the handle's socket under it.
            Part(parent, meshName + " Body", Straight(new Vector2(163, 807), new Vector2(252, 807), new Vector2(65, 104), 4f, 8), metal);
            // Neck, to the face.
            Part(parent, meshName + " Neck", Straight(new Vector2(246, 802), new Vector2(322, 802), new Vector2(54, 60), 4f, 6), metal);
            // Face: round, a little bevelled at both ends.
            {
                float[] xs = { 316, 320, 358, 364 };
                float[] ds = { 100, 110, 110, 98 };
                var path = new Vector3[xs.Length];
                var sizes = new Vector2[xs.Length];
                for (int i = 0; i < xs.Length; i++)
                {
                    path[i] = Drawn(xs[i], 800f);
                    sizes[i] = Vector2.one * (ds[i] * Px);
                }
                Part(parent, meshName + " Face", Sweep(path, sizes, 16, 2f, true, true, Vector3.up, null), metal);
            }
            // Claw: a horn out of the body's far end, curving down to a point.
            {
                Vector2 c0 = new Vector2(192, 796), c1 = new Vector2(140, 788), c2 = new Vector2(100, 828), c3 = new Vector2(68, 877);
                int count = 24;
                var path = new Vector3[count];
                var sizes = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    float t = i / (count - 1f);
                    Vector2 p = Bezier(c0, c1, c2, c3, t);
                    path[i] = Drawn(p.x, p.y);
                    // (Along B: across the curve, in the drawing's plane. Along N: through it, its thickness.)
                    float tall = 78f * Mathf.Pow(1f - t, 0.85f) + 3f;
                    float thick = 60f * (1f - 0.65f * t) + 2f;
                    sizes[i] = new Vector2(tall, thick) * Px;
                }
                Part(parent, meshName + " Claw", Sweep(path, sizes, 12, 3f, true, true, Vector3.forward, null), metal);
            }
        }

        // The hammer: the hard bit on top of the stick, a blob of glue between them. About the head's middle,
        // the face to the left (as HammerGame has it).
        static GameObject Hammer(Material wood, Material knot, Material metal, Material glue)
        {
            var root = new GameObject("Hammer");
            AddHead(root.transform, metal, "Hammer Head");
            float under = (805f - 859f) * Px;
            AddStick(root.transform, new Vector3(0f, under - 160f * Px + 8f * Px, 0f), wood, knot, "Hammer Stick");
            var blob = Part(root.transform, "Hammer Glue", Ellipsoid(new Vector3(36f, 9f, 28f) * Px, 14), glue);
            blob.transform.localPosition = new Vector3(0f, under - 2f * Px, 0f);
            return root;
        }

        // ----- Shapes -----

        // A tube along `path`, each point's cross-section a superellipse (`exponent` 2: an ellipse; higher, a
        // rounder-cornered box) `sizes[i]` across: x along the side (the tangent crossed with `up`), y along
        // `up` as carried along the path. `bumps` (along 0..1, angle round) scales the radius where given.
        internal static Mesh Sweep(Vector3[] path, Vector2[] sizes, int sides, float exponent, bool capStart, bool capEnd,
            Vector3 up, Func<float, float, float> bumps)
        {
            int count = path.Length;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var tangents = new Vector3[count];
            var normals = new Vector3[count];
            var binormals = new Vector3[count];

            for (int i = 0; i < count; i++)
            {
                Vector3 a = path[Mathf.Max(0, i - 1)], b = path[Mathf.Min(count - 1, i + 1)];
                tangents[i] = (b - a).normalized;
            }
            Vector3 n = Vector3.ProjectOnPlane(up, tangents[0]);
            if (n.sqrMagnitude < 1e-6f)
                n = Vector3.ProjectOnPlane(Vector3.right, tangents[0]);
            n.Normalize();
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                    n = (Quaternion.FromToRotation(tangents[i - 1], tangents[i]) * n);
                n = Vector3.ProjectOnPlane(n, tangents[i]).normalized;
                normals[i] = n;
                binormals[i] = Vector3.Cross(tangents[i], n);
            }

            float power = 2f / exponent;
            for (int i = 0; i < count; i++)
            {
                float along = i / (count - 1f);
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * Mathf.PI * 2f / sides;
                    float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                    float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), power) * sizes[i].x * 0.5f;
                    float y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), power) * sizes[i].y * 0.5f;
                    float scale = bumps != null ? bumps(along, angle) : 1f;
                    vertices.Add(path[i] + (binormals[i] * x + normals[i] * y) * scale);
                }
            }
            for (int i = 0; i < count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * sides + j, b = i * sides + (j + 1) % sides;
                    int c = a + sides, d = b + sides;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            // Outward, whichever way round the sections went.
            if (count > 1)
            {
                int middle = (count / 2) * sides;
                Vector3 face = Vector3.Cross(vertices[middle + sides] - vertices[middle], vertices[middle + 1] - vertices[middle]);
                Vector3 outward = vertices[middle] - path[count / 2];
                if (Vector3.Dot(face, outward) < 0f)
                    Flip(triangles, 0);
            }

            if (capStart)
                Cap(vertices, triangles, path[0], 0, sides, -tangents[0]);
            if (capEnd)
                Cap(vertices, triangles, path[count - 1], (count - 1) * sides, sides, tangents[count - 1]);

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // A flat end: its own vertices, for a hard edge, facing `facing`.
        static void Cap(List<Vector3> vertices, List<int> triangles, Vector3 centre, int ring, int sides, Vector3 facing)
        {
            int middle = vertices.Count;
            vertices.Add(centre);
            for (int j = 0; j < sides; j++)
                vertices.Add(vertices[ring + j]);
            int first = triangles.Count;
            for (int j = 0; j < sides; j++)
                triangles.AddRange(new[] { middle, middle + 1 + j, middle + 1 + (j + 1) % sides });
            Vector3 face = Vector3.Cross(vertices[middle + 1] - centre, vertices[middle + 2] - centre);
            if (Vector3.Dot(face, facing) < 0f)
                Flip(triangles, first);
        }

        static void Flip(List<int> triangles, int from)
        {
            for (int i = from; i < triangles.Count; i += 3)
                (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
        }

        // Turned about the upright: (height, radius) pairs in the drawing's pixels.
        static void Lathe(Transform parent, string name, Material material, bool capStart, bool capEnd, params Vector2[] profile)
        {
            var path = new Vector3[profile.Length];
            var sizes = new Vector2[profile.Length];
            for (int i = 0; i < profile.Length; i++)
            {
                path[i] = new Vector3(0f, profile[i].x * Px, 0f);
                sizes[i] = Vector2.one * (profile[i].y * 2f * Px);
            }
            // (A section of no height would have no tangent of its own: the path is straight up all along.)
            Part(parent, name, Sweep(path, sizes, 20, 2f, capStart, capEnd, Vector3.forward, null), material);
        }

        // Straight from one point of the drawing to another, the same section all along.
        static Mesh Straight(Vector2 from, Vector2 to, Vector2 size, float exponent, int steps)
        {
            var path = new Vector3[steps];
            var sizes = new Vector2[steps];
            for (int i = 0; i < steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, i / (steps - 1f));
                path[i] = Drawn(p.x, p.y);
                sizes[i] = size * Px;
            }
            return Sweep(path, sizes, 16, exponent, true, true, Vector3.up, null);
        }

        // An ellipsoid with these half sizes, about its middle.
        internal static Mesh Ellipsoid(Vector3 half, int sides)
        {
            int count = sides;
            var path = new Vector3[count];
            var sizes = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                float angle = Mathf.Lerp(0.02f, Mathf.PI - 0.02f, t);
                path[i] = new Vector3(-Mathf.Cos(angle) * half.x, 0f, 0f);
                float s = Mathf.Sin(angle);
                sizes[i] = new Vector2(half.z * 2f * s, half.y * 2f * s);
            }
            return Sweep(path, sizes, sides, 2f, true, true, Vector3.up, null);
        }

        // The hammer head's drawing to metres: x mirrored, about the handle's line and the head's middle height.
        static Vector3 Drawn(float x, float y)
        {
            return new Vector3((215f - x) * Px, (805f - y) * Px, 0f);
        }

        static float Bell(float t, float at, float width)
        {
            float d = (t - at) / width;
            return Mathf.Exp(-d * d);
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            return Bezier((Vector3)a, (Vector3)b, (Vector3)c, (Vector3)d, t);
        }

        // ----- Assets -----

        internal static GameObject Part(Transform parent, string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, name);
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        // Written over in place, so that what uses it keeps it.
        internal static Mesh SaveMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            string path = $"{MeshFolder}/{name}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        // Made the first time only: after that, the material is the user's.
        internal static Material Mat(string name, Color colour, float smoothness)
        {
            string path = $"{Folder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Collection/Story/Blocky Pattern"));
            material.SetColor("_BaseColor", colour);
            material.SetColor("_ShadeColor", colour * 0.6f);
            material.SetFloat("_PatternStrength", 0f);
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // The model moved so that its bounds' middle is the root's.
        internal static void Centre(Transform root, Transform model)
        {
            var bounds = new Bounds();
            bool any = false;
            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter == null)
                    continue;
                Bounds b = filter.sharedMesh.bounds;
                b.center += renderer.transform.localPosition;
                if (any)
                    bounds.Encapsulate(b);
                else
                    bounds = b;
                any = true;
            }
            model.localPosition = -bounds.center;
        }

        internal static void Save(GameObject root, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
