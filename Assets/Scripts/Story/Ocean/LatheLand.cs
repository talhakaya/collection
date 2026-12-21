using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // A round piece of land made by turning a profile about this object's up: the ocean's islands, the flying
    // island's shell and the shaft inside it.
    //
    // The profile is a list of (distance from the middle, height) points, from the inside out. A first point at
    // distance 0 closes the middle; one further out leaves a hole. Each ring is pushed in and out a little by
    // `wobble` so it is not a perfect circle (the same every time: `seed`). `inward` turns the faces to look
    // in toward the middle (a shaft's wall seen from inside it).
    //
    // The mesh and its collider are made from the numbers whenever this is switched on or changed, and never
    // saved (as SoftHouse's).
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class LatheLand : MonoBehaviour
    {
        public Vector2[] profile =
        {
            new Vector2(0f, 1f), new Vector2(14f, 1f), new Vector2(17f, 0.3f), new Vector2(22f, -1.5f), new Vector2(30f, -8f),
        };
        [Range(8, 128)] public int sides = 48;
        [Tooltip("How far the rings are pushed in and out (m), and how many bumps go round.")]
        public float wobble = 1.2f;
        public float bumps = 5f;
        public int seed = 1;
        [Tooltip("Faces look in toward the middle.")]
        public bool inward;
        public bool withCollider = true;

        void OnEnable()
        {
            Build();
        }

        void OnValidate()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled)
                    Build();
            };
#endif
        }

        float Wobble(float angle, float distance)
        {
            if (wobble <= 0f || distance <= 0.01f)
                return 0f;
            // Whole numbers of waves round the circle, so that it comes back to where it started (it did not, and
            // the land had a crack where the circle closes).
            float a = angle * Mathf.Max(1f, Mathf.Round(bumps));
            float s = seed * 1.37f;
            return wobble * (Mathf.Sin(a + s) * 0.6f + Mathf.Sin(a * 2f + s * 2.1f) * 0.3f + Mathf.Sin(a * 5f + s * 0.7f) * 0.1f);
        }

        [ContextMenu("Build")]
        public void Build()
        {
            if (profile == null || profile.Length < 2)
                return;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            int ring = sides + 1;
            float along = 0f;
            for (int p = 0; p < profile.Length; p++)
            {
                if (p > 0)
                    along += Vector2.Distance(profile[p], profile[p - 1]);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    float r = profile[p].x;
                    // Points at the very middle are not pushed; the rest by an amount that grows over the first metres.
                    float push = Wobble(angle, r) * Mathf.Clamp01(r / 4f);
                    r = Mathf.Max(0f, r + push);
                    vertices.Add(new Vector3(Mathf.Cos(angle) * r, profile[p].y, Mathf.Sin(angle) * r));
                    uvs.Add(new Vector2(s / (float)sides * Mathf.Max(1f, profile[p].x) * 0.5f, along * 0.5f));
                }
            }
            for (int p = 0; p < profile.Length - 1; p++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = p * ring + s, b = a + 1, c = a + ring, d = c + 1;
                    if (inward)
                    {
                        triangles.Add(a); triangles.Add(c); triangles.Add(b);
                        triangles.Add(b); triangles.Add(c); triangles.Add(d);
                    }
                    else
                    {
                        triangles.Add(a); triangles.Add(b); triangles.Add(c);
                        triangles.Add(b); triangles.Add(d); triangles.Add(c);
                    }
                }
            }

            var mesh = new Mesh { name = name + " Land", hideFlags = HideFlags.DontSave };
            mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // The first and last point of each ring are one place: one normal for both, or a seam shows.
            Vector3[] normals = mesh.normals;
            for (int p = 0; p < profile.Length; p++)
            {
                int first = p * ring, last = first + sides;
                Vector3 both = (normals[first] + normals[last]).normalized;
                normals[first] = both;
                normals[last] = both;
            }
            mesh.normals = normals;
            mesh.RecalculateBounds();

            var filter = GetComponent<MeshFilter>();
            Mesh old = filter.sharedMesh;
            filter.sharedMesh = mesh;
            if (withCollider)
            {
                if (!TryGetComponent(out MeshCollider collider))
                    collider = gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = null;
                collider.sharedMesh = mesh;
            }
            if (old != null && old != mesh && (old.hideFlags & HideFlags.DontSave) != 0)
            {
                if (Application.isPlaying) Destroy(old);
                else DestroyImmediate(old);
            }
        }
    }
}
