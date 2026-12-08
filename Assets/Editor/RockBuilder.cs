using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Collection.Story.EditorTools
{
    // Rocks and pebbles for dressing the levels: lumpy, faceted stones, each a sphere pushed in and out by a
    // smooth noise, flattened underneath and squashed a little, with flat faces (one normal a triangle) to sit with
    // the blocky characters. Some size about a metre (rocks), some a few centimetres (pebbles): the same shapes,
    // scaled where they are placed.
    //
    // Collection > Story > Build Rock Meshes writes them to Assets/Story/Rocks/Meshes (Rock 1.asset ...); the
    // material, Assets/Story/Rocks/Rock.mat, is made once (Blocky Pattern) and then left to be tuned.
    public static class RockBuilder
    {
        const string Folder = "Assets/Story/Rocks";
        const string MeshFolder = Folder + "/Meshes";
        public const int Count = 6;

        [MenuItem("Collection/Story/Build Rock Meshes")]
        public static void Build()
        {
            Directory.CreateDirectory(MeshFolder);
            for (int i = 0; i < Count; i++)
            {
                Mesh mesh = Make(1000 + i * 37);
                mesh.name = "Rock " + (i + 1);
                string path = MeshFolder + "/Rock " + (i + 1) + ".asset";
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (old != null)
                {
                    old.Clear();
                    EditorUtility.CopySerialized(mesh, old);
                }
                else
                    AssetDatabase.CreateAsset(mesh, path);
            }
            Material();
            AssetDatabase.SaveAssets();
        }

        public static Mesh Load(int i) =>
            AssetDatabase.LoadAssetAtPath<Mesh>(MeshFolder + "/Rock " + (i % Count + 1) + ".asset");

        public static Material Material()
        {
            string path = Folder + "/Rock.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Collection/Story/Blocky Pattern"));
            material.SetColor("_BaseColor", new Color(0.66f, 0.55f, 0.42f));
            material.SetColor("_ShadeColor", new Color(0.47f, 0.38f, 0.29f));
            material.SetTexture("_PatternMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Terrain/Mountain_Seamless.png"));
            material.SetFloat("_PatternSize", 0.9f);
            material.SetFloat("_PatternStrength", 1f);
            material.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // A stone about a metre across, resting on y = 0 (a little of it below, to sink into the ground).
        static Mesh Make(int seed)
        {
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            Vector3 offset = new Vector3(R() * 100f, R() * 100f, R() * 100f);
            float lumps = 1.2f + R() * 0.8f;
            Vector3 squash = new Vector3(1f + R() * 0.4f, 0.55f + R() * 0.35f, 0.8f + R() * 0.3f);

            Ico(2, out List<Vector3> points, out List<int> triangles);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                float n = Noise(p * lumps + offset) * 0.45f + Noise(p * lumps * 2.3f + offset * 1.7f) * 0.18f;
                p *= 0.5f * (1f + n);
                p = Vector3.Scale(p, squash);
                // Flat underneath, where it sits.
                if (p.y < -0.12f)
                    p.y = -0.12f + (p.y + 0.12f) * 0.25f;
                points[i] = p;
            }

            // Resting on 0, a little sunk.
            float bottom = float.MaxValue;
            foreach (Vector3 p in points)
                bottom = Mathf.Min(bottom, p.y);
            for (int i = 0; i < points.Count; i++)
                points[i] -= Vector3.up * (bottom + 0.06f);

            // Flat faces: three corners of its own for each triangle.
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            for (int t = 0; t < triangles.Count; t += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    indices.Add(vertices.Count);
                    vertices.Add(points[triangles[t + k]]);
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // A smooth noise from about -1 to 1.
        static float Noise(Vector3 p)
        {
            float a = Mathf.PerlinNoise(p.x, p.y);
            float b = Mathf.PerlinNoise(p.y + 31.7f, p.z);
            float c = Mathf.PerlinNoise(p.z + 57.1f, p.x + 13.3f);
            return (a + b + c) / 1.5f - 1f;
        }

        // An icosphere of radius 1.
        static void Ico(int divisions, out List<Vector3> points, out List<int> triangles)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            points = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < points.Count; i++)
                points[i] = points[i].normalized;
            triangles = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int d = 0; d < divisions; d++)
            {
                var middles = new Dictionary<long, int>();
                var next = new List<int>();
                List<Vector3> pts = points;
                int Middle(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (middles.TryGetValue(key, out int at))
                        return at;
                    pts.Add(((pts[a] + pts[b]) * 0.5f).normalized);
                    middles[key] = pts.Count - 1;
                    return pts.Count - 1;
                }
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                triangles = next;
            }
        }
    }
}
