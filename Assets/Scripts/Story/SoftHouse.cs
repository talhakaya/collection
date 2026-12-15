using System;
using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // A house of soft shapes, made from a few numbers (the user's Pink_Village drawing): an outline seen from above
    // with its corners rounded, walls standing on it with arched holes for doors, a floor, and a roof - flat (to walk
    // on, with holes for stairs) or a muffin top (a cap over the walls with a rounded lip and a dome).
    //
    // The meshes are made whenever the component is enabled, in the editor too, and are never saved: the scene keeps
    // only the numbers. They go on three children it makes and looks after ("Soft Floor", "Soft Walls", "Soft Roof"),
    // each with a mesh collider of the same shape. The houses' old box pieces stay in the scene, switched off.
    //
    // All in the house's own space: x and z across, y up from the floor's top, the outline the walls' outer face.
    [ExecuteAlways]
    public class SoftHouse : MonoBehaviour
    {
        [Serializable]
        public class Door
        {
            [Tooltip("Where the door is, from above (x, z): a point on a straight stretch of the outline.")]
            public Vector2 center;
            public float width = 2.6f;
            [Tooltip("Height of the arch's top. Its sides go straight up to width/2 below that.")]
            public float height = 3f;
        }

        public enum RoofKind { Flat, Muffin }

        [Header("Shape")]
        [Tooltip("Corners of the outline from above (x, z), either way round.")]
        public Vector2[] outline =
        {
            new Vector2(-4f, -3f), new Vector2(4f, -3f), new Vector2(4f, 3f), new Vector2(-4f, 3f)
        };
        public float cornerRadius = 0.6f;
        [Range(1, 16)] public int cornerSegments = 6;

        [Header("Walls")]
        public float wallHeight = 4f;
        public float wallThickness = 0.4f;
        public List<Door> doors = new List<Door>();

        [Header("Floor")]
        public float floorTop = 0.05f;
        public float floorBottom = -0.25f;

        [Header("Roof")]
        public RoofKind roof = RoofKind.Muffin;
        [Tooltip("How far the roof reaches out past the walls.")]
        public float overhang = 0.3f;
        [Tooltip("Flat roof: its thickness.")]
        public float roofThickness = 0.3f;
        [Tooltip("Flat roof: holes through it (x, z, width, depth), for stairs.")]
        public Rect[] roofHoles = new Rect[0];
        [Tooltip("Muffin top: how far its lip reaches out past the walls.")]
        public float muffinOverhang = 0.55f;
        [Tooltip("Muffin top: the lip's thickness.")]
        public float lipThickness = 0.9f;
        [Tooltip("Muffin top: how high the dome rises above the lip.")]
        public float domeHeight = 2.2f;
        [Range(4, 32)] public int domeRings = 14;

        [Header("Looks")]
        public Material floorMaterial;
        public Material wallMaterial;
        public Material roofMaterial;
        public int floorLayer;
        public int wallLayer;
        public int roofLayer;

        const float ArchStep = 0.12f;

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

        // Whether a point (in the house's space) is inside the outline, seen from above. For CaveZone.
        public bool Contains(Vector3 local)
        {
            footprint ??= Outline(0f);
            return InPolygon(footprint, new Vector2(local.x, local.z));
        }

        List<Vector2> footprint;

        [ContextMenu("Build")]
        public void Build()
        {
            if (outline == null || outline.Length < 3)
                return;
            footprint = Outline(0f);
            Put("Soft Floor", BuildFloor(), floorMaterial, floorLayer);
            Put("Soft Walls", BuildWalls(), wallMaterial, wallLayer);
            Put("Soft Roof", roof == RoofKind.Flat ? BuildFlatRoof() : BuildMuffin(), roofMaterial, roofLayer);
        }

        void Put(string childName, Mesh mesh, Material material, int layer)
        {
            Transform child = transform.Find(childName);
            if (child == null)
            {
                child = new GameObject(childName).transform;
                child.SetParent(transform, false);
            }
            child.gameObject.layer = layer;
            // Not ??: in the editor a missing component is a stand-in that only == null sees as null.
            if (!child.TryGetComponent(out MeshFilter filter)) filter = child.gameObject.AddComponent<MeshFilter>();
            if (!child.TryGetComponent(out MeshRenderer renderer)) renderer = child.gameObject.AddComponent<MeshRenderer>();
            if (!child.TryGetComponent(out MeshCollider collider)) collider = child.gameObject.AddComponent<MeshCollider>();

            mesh.name = name + " " + childName;
            mesh.hideFlags = HideFlags.DontSave;
            Mesh old = filter.sharedMesh;
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            collider.sharedMesh = null;
            collider.sharedMesh = mesh;
            if (old != null && old != mesh && (old.hideFlags & HideFlags.DontSave) != 0)
            {
                if (Application.isPlaying) Destroy(old);
                else DestroyImmediate(old);
            }
        }

        // ------------------------------------------------------------------ outline

        // The outline with its corners rounded, anticlockwise from above, `grow` further out (in by a negative).
        List<Vector2> Outline(float grow)
        {
            var corners = new List<Vector2>(outline);
            if (SignedArea(corners) < 0f)
                corners.Reverse();
            var round = new List<Vector2>();
            int n = corners.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = corners[i], a = corners[(i + n - 1) % n], b = corners[(i + 1) % n];
                Vector2 u = (a - p).normalized, v = (b - p).normalized;
                float angle = Mathf.Acos(Mathf.Clamp(Vector2.Dot(u, v), -1f, 1f));
                float tanHalf = Mathf.Tan(angle * 0.5f);
                if (cornerRadius <= 0f || tanHalf < 1e-4f || angle > Mathf.PI - 1e-3f)
                {
                    round.Add(p);
                    continue;
                }
                float reach = Mathf.Min(cornerRadius / tanHalf, 0.45f * Mathf.Min((a - p).magnitude, (b - p).magnitude));
                float radius = reach * tanHalf;
                Vector2 p0 = p + u * reach, p1 = p + v * reach;
                Vector2 centre = p + (u + v).normalized * (radius / Mathf.Sin(angle * 0.5f));
                float a0 = Mathf.Atan2(p0.y - centre.y, p0.x - centre.x);
                float a1 = Mathf.Atan2(p1.y - centre.y, p1.x - centre.x);
                float delta = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                for (int k = 0; k <= cornerSegments; k++)
                {
                    float t = a0 + delta * k / cornerSegments;
                    round.Add(centre + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius);
                }
            }
            return grow == 0f ? round : Offset(round, grow);
        }

        // Outward normals of an anticlockwise loop, per point (the two edges' normals averaged).
        static List<Vector2> Normals(List<Vector2> loop)
        {
            int n = loop.Count;
            var normals = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 before = EdgeNormal(loop[(i + n - 1) % n], loop[i]);
                Vector2 after = EdgeNormal(loop[i], loop[(i + 1) % n]);
                normals.Add((before + after).normalized);
            }
            return normals;
        }

        static Vector2 EdgeNormal(Vector2 a, Vector2 b)
        {
            Vector2 e = (b - a).normalized;
            return new Vector2(e.y, -e.x);
        }

        // Every point moved out along its normal by `by`, mitred so the edges stay `by` away.
        static List<Vector2> Offset(List<Vector2> loop, float by)
        {
            int n = loop.Count;
            var result = new List<Vector2>(n);
            List<Vector2> normals = Normals(loop);
            for (int i = 0; i < n; i++)
            {
                Vector2 edge = EdgeNormal(loop[i], loop[(i + 1) % n]);
                float cos = Mathf.Max(0.5f, Vector2.Dot(normals[i], edge));
                result.Add(loop[i] + normals[i] * (by / cos));
            }
            return result;
        }

        static float SignedArea(List<Vector2> loop)
        {
            float area = 0f;
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 a = loop[i], b = loop[(i + 1) % loop.Count];
                area += a.x * b.y - b.x * a.y;
            }
            return area * 0.5f;
        }

        static bool InPolygon(List<Vector2> loop, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = loop.Count - 1; i < loop.Count; j = i++)
            {
                Vector2 a = loop[i], b = loop[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        static Vector3 At(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // ------------------------------------------------------------------ mesh building

        class Builder
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> triangles = new List<int>();

            public int Add(Vector3 position, Vector3 normal, Vector2 uv)
            {
                vertices.Add(position);
                normals.Add(normal);
                uvs.Add(uv);
                return vertices.Count - 1;
            }

            // Front face towards `facing`.
            public void Triangle(int a, int b, int c, Vector3 facing)
            {
                Vector3 n = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                if (Vector3.Dot(n, facing) >= 0f) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }
                else { triangles.Add(a); triangles.Add(c); triangles.Add(b); }
            }

            public void Quad(int a, int b, int c, int d, Vector3 facing)
            {
                Triangle(a, b, c, facing);
                Triangle(a, c, d, facing);
            }

            // A flat quad with its own normal.
            public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
            {
                Vector3 n = facing.normalized;
                Quad(Add(a, n, uvA), Add(b, n, uvB), Add(c, n, uvC), Add(d, n, uvD), facing);
            }

            // A flat polygon (anticlockwise from above, holes clockwise and already bridged in) at height y.
            public void Polygon(List<Vector2> loop, float y, bool up)
            {
                Vector3 n = up ? Vector3.up : Vector3.down;
                int start = vertices.Count;
                foreach (Vector2 p in loop)
                    Add(At(p, y), n, p);
                foreach (var t in Triangulate(loop))
                    Triangle(start + t.x, start + t.y, start + t.z, n);
            }

            // Upright band round a loop from y0 to y1, facing out (or in).
            public void Band(List<Vector2> loop, float y0, float y1, bool outward)
            {
                List<Vector2> normals2 = Normals(loop);
                int n = loop.Count;
                float s = 0f;
                int first = vertices.Count;
                for (int i = 0; i <= n; i++)
                {
                    Vector2 p = loop[i % n];
                    if (i > 0) s += (p - loop[i - 1]).magnitude;
                    Vector3 normal = At(normals2[i % n], 0f) * (outward ? 1f : -1f);
                    Add(At(p, y0), normal, new Vector2(s, y0));
                    Add(At(p, y1), normal, new Vector2(s, y1));
                }
                for (int i = 0; i < n; i++)
                {
                    int a = first + i * 2;
                    Vector3 facing = At(EdgeNormal(loop[i], loop[(i + 1) % n]), 0f) * (outward ? 1f : -1f);
                    Quad(a, a + 2, a + 3, a + 1, facing);
                }
            }

            public Mesh Mesh()
            {
                var mesh = new Mesh();
                if (vertices.Count > 65000)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // Ear clipping of an anticlockwise polygon (points may repeat where a hole is bridged in).
        static List<Vector3Int> Triangulate(List<Vector2> loop)
        {
            var result = new List<Vector3Int>();
            var index = new List<int>();
            for (int i = 0; i < loop.Count; i++)
                index.Add(i);
            int guard = loop.Count * loop.Count;
            while (index.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < index.Count; i++)
                {
                    int ia = index[(i + index.Count - 1) % index.Count], ib = index[i], ic = index[(i + 1) % index.Count];
                    Vector2 a = loop[ia], b = loop[ib], c = loop[ic];
                    if (Cross(b - a, c - b) <= 1e-7f)
                        continue;
                    bool empty = true;
                    foreach (int j in index)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        Vector2 p = loop[j];
                        if (p == a || p == b || p == c) continue;
                        if (InTriangle(p, a, b, c)) { empty = false; break; }
                    }
                    if (!empty) continue;
                    result.Add(new Vector3Int(ia, ib, ic));
                    index.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped)
                    break;
            }
            if (index.Count == 3)
                result.Add(new Vector3Int(index[0], index[1], index[2]));
            return result;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            return Cross(b - a, p - a) >= 0f && Cross(c - b, p - b) >= 0f && Cross(a - c, p - c) >= 0f;
        }

        // The outer loop with a hole (clockwise) joined in by a seam from the hole's point to an outer point in sight.
        static List<Vector2> Bridge(List<Vector2> outer, List<Vector2> hole)
        {
            int best = -1, holeAt = 0;
            float bestDistance = float.MaxValue;
            for (int h = 0; h < hole.Count; h++)
            {
                for (int o = 0; o < outer.Count; o++)
                {
                    float d = (outer[o] - hole[h]).sqrMagnitude;
                    if (d >= bestDistance || Crosses(outer[o], hole[h], outer) || Crosses(outer[o], hole[h], hole))
                        continue;
                    bestDistance = d;
                    best = o;
                    holeAt = h;
                }
            }
            if (best < 0)
                return outer;
            var merged = new List<Vector2>();
            for (int i = 0; i <= best; i++) merged.Add(outer[i]);
            for (int i = 0; i <= hole.Count; i++) merged.Add(hole[(holeAt + i) % hole.Count]);
            for (int i = best; i < outer.Count; i++) merged.Add(outer[i]);
            return merged;
        }

        // Whether a-b crosses one of the loop's edges (touching an end does not count).
        static bool Crosses(Vector2 a, Vector2 b, List<Vector2> loop)
        {
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 c = loop[i], d = loop[(i + 1) % loop.Count];
                if (c == a || c == b || d == a || d == b) continue;
                float d1 = Cross(b - a, c - a), d2 = Cross(b - a, d - a), d3 = Cross(d - c, a - c), d4 = Cross(d - c, b - c);
                if (((d1 > 0f) != (d2 > 0f)) && ((d3 > 0f) != (d4 > 0f)))
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ floor

        Mesh BuildFloor()
        {
            var b = new Builder();
            List<Vector2> loop = Outline(0f);
            b.Polygon(loop, floorTop, true);
            b.Polygon(loop, floorBottom, false);
            b.Band(loop, floorBottom, floorTop, true);
            return b.Mesh();
        }

        // ------------------------------------------------------------------ walls

        struct Sample
        {
            public float s;
            public Vector2 outer, inner, normal, along;
            public float bottom;
            public int door;   // -1 outside a door
        }

        Mesh BuildWalls()
        {
            var b = new Builder();
            List<Vector2> loop = Outline(0f);
            List<Vector2> inner = Offset(loop, -wallThickness);
            List<Vector2> normals = Normals(loop);
            int n = loop.Count;
            var lengths = new float[n + 1];
            for (int i = 0; i < n; i++)
                lengths[i + 1] = lengths[i] + (loop[(i + 1) % n] - loop[i]).magnitude;
            float perimeter = lengths[n];

            // Each door's stretch of the outline.
            var spans = new List<(float s0, float s1, float centre, float spring, float half, int edge)>();
            foreach (Door door in doors)
            {
                int edge = -1;
                float bestDistance = float.MaxValue, along = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = loop[i], c = loop[(i + 1) % n];
                    float len = (c - a).magnitude;
                    if (len < door.width) continue;
                    float t = Mathf.Clamp(Vector2.Dot(door.center - a, (c - a) / len), door.width * 0.5f, len - door.width * 0.5f);
                    float d = (a + (c - a) / len * t - door.center).magnitude;
                    if (d < bestDistance) { bestDistance = d; edge = i; along = t; }
                }
                if (edge < 0 || bestDistance > 1f)
                {
                    Debug.LogWarning($"[SoftHouse] {name}: no straight wall long enough near the door at {door.center}.", this);
                    continue;
                }
                float half = door.width * 0.5f;
                float centre = lengths[edge] + along;
                spans.Add((centre - half, centre + half, centre, door.height - half, half, edge));
            }

            Sample Make(float s, int door, float bottom)
            {
                s = Mathf.Repeat(s, perimeter);
                int i = 0;
                while (i < n - 1 && lengths[i + 1] <= s) i++;
                Vector2 a = loop[i], c = loop[(i + 1) % n];
                float len = Mathf.Max(1e-5f, lengths[i + 1] - lengths[i]);
                float t = (s - lengths[i]) / len;
                Vector2 dir = (c - a) / len;
                bool atCorner = door < 0 && t < 1e-4f;
                Vector2 normal = atCorner ? normals[i] : EdgeNormal(a, c);
                Vector2 outerPoint = atCorner ? a : Vector2.Lerp(a, c, t);
                Vector2 innerPoint = atCorner ? inner[i] : outerPoint - normal * wallThickness;
                return new Sample { s = s, outer = outerPoint, inner = innerPoint, normal = normal, along = dir, bottom = bottom, door = door };
            }

            var samples = new List<Sample>();
            for (int i = 0; i < n; i++)
            {
                bool inDoor = false;
                foreach (var span in spans)
                    if (lengths[i] > span.s0 - 1e-4f && lengths[i] < span.s1 + 1e-4f) inDoor = true;
                if (!inDoor)
                    samples.Add(Make(lengths[i], -1, 0f));
            }
            for (int d = 0; d < spans.Count; d++)
            {
                var span = spans[d];
                samples.Add(Make(span.s0, -1, 0f));
                int steps = Mathf.Max(6, Mathf.CeilToInt(Mathf.PI * span.half / ArchStep));
                for (int k = 0; k <= steps; k++)
                {
                    // Round the arch by angle, so its top is as smooth as its sides.
                    float angle = Mathf.PI * (1f - (float)k / steps);
                    float x = span.centre + Mathf.Cos(angle) * span.half;
                    float y = span.spring + Mathf.Sin(angle) * span.half;
                    samples.Add(Make(x, d, y));
                }
                samples.Add(Make(span.s1, -1, 0f));
            }
            samples.Sort((p, q) =>
            {
                int bys = p.s.CompareTo(q.s);
                if (bys != 0) return bys;
                // At a door's edge: the wall's full-height sample before the door's, at the start; after it at the end.
                bool pStart = p.door < 0, qStart = q.door < 0;
                foreach (var span in spans)
                {
                    if (Mathf.Abs(p.s - span.s0) < 1e-4f) return pStart == qStart ? 0 : (pStart ? -1 : 1);
                    if (Mathf.Abs(p.s - span.s1) < 1e-4f) return pStart == qStart ? 0 : (pStart ? 1 : -1);
                }
                return 0;
            });

            float h = wallHeight;
            int count = samples.Count;
            for (int i = 0; i < count; i++)
            {
                Sample p = samples[i], q = samples[(i + 1) % count];
                float sq = q.s < p.s ? q.s + perimeter : q.s;
                if (sq - p.s < 1e-5f)
                {
                    // A door's jamb, from the floor up to where the arch starts.
                    Sample low = p.bottom < q.bottom ? p : q, high = p.bottom < q.bottom ? q : p;
                    var span = spans[high.door];
                    Vector3 facing = At(low.along, 0f) * (Mathf.Abs(p.s - span.s0) < 1e-3f ? 1f : -1f);
                    b.FlatQuad(At(p.outer, 0f), At(p.inner, 0f), At(p.inner, high.bottom), At(p.outer, high.bottom), facing,
                        new Vector2(0f, 0f), new Vector2(wallThickness, 0f), new Vector2(wallThickness, high.bottom), new Vector2(0f, high.bottom));
                    continue;
                }

                Vector3 outN0 = At(p.normal, 0f), outN1 = At(q.normal, 0f);
                Vector3 facingOut = At(EdgeNormal(p.outer, q.outer), 0f);
                int a0 = b.Add(At(p.outer, p.bottom), outN0, new Vector2(p.s, p.bottom));
                int a1 = b.Add(At(q.outer, q.bottom), outN1, new Vector2(sq, q.bottom));
                int a2 = b.Add(At(q.outer, h), outN1, new Vector2(sq, h));
                int a3 = b.Add(At(p.outer, h), outN0, new Vector2(p.s, h));
                b.Quad(a0, a1, a2, a3, facingOut);

                int c0 = b.Add(At(p.inner, p.bottom), -outN0, new Vector2(p.s, p.bottom));
                int c1 = b.Add(At(q.inner, q.bottom), -outN1, new Vector2(sq, q.bottom));
                int c2 = b.Add(At(q.inner, h), -outN1, new Vector2(sq, h));
                int c3 = b.Add(At(p.inner, h), -outN0, new Vector2(p.s, h));
                b.Quad(c0, c1, c2, c3, -facingOut);

                // The wall's top.
                b.FlatQuad(At(p.outer, h), At(q.outer, h), At(q.inner, h), At(p.inner, h), Vector3.up,
                    new Vector2(p.s, 0f), new Vector2(sq, 0f), new Vector2(sq, wallThickness), new Vector2(p.s, wallThickness));

                // Under the arch.
                if (p.door >= 0 && q.door >= 0 && p.door == q.door)
                {
                    var span = spans[p.door];
                    float midS = (p.s + sq) * 0.5f, midY = (p.bottom + q.bottom) * 0.5f;
                    Vector3 toCentre = At(p.along, 0f) * (span.centre - midS) + Vector3.up * (span.spring - midY);
                    b.FlatQuad(At(p.outer, p.bottom), At(q.outer, q.bottom), At(q.inner, q.bottom), At(p.inner, p.bottom), toCentre,
                        new Vector2(p.s, 0f), new Vector2(sq, 0f), new Vector2(sq, wallThickness), new Vector2(p.s, wallThickness));
                }
            }
            return b.Mesh();
        }

        // ------------------------------------------------------------------ roofs

        Mesh BuildFlatRoof()
        {
            var b = new Builder();
            List<Vector2> loop = Outline(overhang);
            float y0 = wallHeight, y1 = wallHeight + roofThickness;
            List<Vector2> merged = loop;
            var holes = new List<List<Vector2>>();
            foreach (Rect r in roofHoles)
            {
                // Clockwise, for a hole.
                var hole = new List<Vector2> { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) };
                holes.Add(hole);
                merged = Bridge(merged, hole);
            }
            b.Polygon(merged, y1, true);
            b.Polygon(merged, y0, false);
            b.Band(loop, y0, y1, true);
            foreach (var hole in holes)
            {
                var anticlockwise = new List<Vector2>(hole);
                anticlockwise.Reverse();
                b.Band(anticlockwise, y0, y1, false);
            }
            return b.Mesh();
        }

        // A cap over a rectangular house: flat underneath, a rounded lip all round, a dome on top.
        Mesh BuildMuffin()
        {
            var b = new Builder();
            Vector2 min = outline[0], max = outline[0];
            foreach (Vector2 p in outline) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            Vector2 centre = (min + max) * 0.5f, half = (max - min) * 0.5f;
            float shortHalf = Mathf.Min(half.x, half.y);
            float lipRadius = lipThickness * 0.5f;
            float h = wallHeight;
            float lipOut = muffinOverhang - lipRadius;

            // Each part a run of rings (how far out past the walls, height), with its own vertices so the creases between
            // the parts stay sharp.
            var ceiling = new List<Vector2> { new Vector2(0f, h), new Vector2(-shortHalf * 0.5f, h), new Vector2(-shortHalf + 0.01f, h) };
            var under = new List<Vector2> { new Vector2(-0.01f, h), new Vector2(lipOut, h) };
            var lip = new List<Vector2>();
            for (int k = 0; k <= 8; k++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * k / 8f;
                lip.Add(new Vector2(lipOut + Mathf.Cos(a) * lipRadius, h + lipRadius + Mathf.Sin(a) * lipRadius));
            }
            var dome = new List<Vector2>();
            float top = h + lipThickness;
            float reach = lipOut + shortHalf - 0.01f;
            for (int k = 0; k <= domeRings; k++)
            {
                float v = (float)k / domeRings;
                // Quick to rise at the lip, flat at the top.
                dome.Add(new Vector2(lipOut - reach * v, top + domeHeight * (1f - (1f - v) * (1f - v))));
            }

            Rings(b, centre, half, ceiling, Vector3.down, true);
            Rings(b, centre, half, under, Vector3.down);
            Rings(b, centre, half, lip, Vector3.zero);
            Rings(b, centre, half, dome, Vector3.up, true, true);
            var mesh = b.Mesh();
            mesh.RecalculateNormals();
            return mesh;
        }

        // Rings of a rounded rectangle, each grown by profile.x and at height profile.y, joined into a surface. `facing`
        // zero means outwards, sideways from the middle.
        void Rings(Builder b, Vector2 centre, Vector2 half, List<Vector2> profile, Vector3 facing, bool cap = false, bool rounder = false)
        {
            int perRing = 0, first = b.vertices.Count;
            for (int k = 0; k < profile.Count; k++)
            {
                Vector2 step = profile[k];
                Vector2 ringHalf = half + Vector2.one * step.x;
                float radius = Mathf.Max(0.001f, cornerRadius + step.x);
                // The dome's rings get rounder as they go up (no creases running in from the corners): from the lip's
                // corner to as round as the ring can be at the top.
                if (rounder)
                    radius = Mathf.Lerp(radius, Mathf.Min(ringHalf.x, ringHalf.y), (float)k / (profile.Count - 1));
                List<Vector2> ring = RoundedRect(centre, ringHalf, radius);
                perRing = ring.Count;
                foreach (Vector2 p in ring)
                    b.Add(At(p, step.y), Vector3.up, p);
            }
            // The last ring, when it is the top of the dome or the middle of the ceiling, is a sliver (long and a
            // hair wide on a house that is not square): closed with a fan from its middle, or it is a slit.
            if (cap)
            {
                Vector2 last = profile[profile.Count - 1];
                int lastRing = first + (profile.Count - 1) * perRing;
                int middle = b.Add(At(centre, last.y), Vector3.up, centre);
                for (int i = 0; i < perRing; i++)
                    b.Triangle(lastRing + i, lastRing + (i + 1) % perRing, middle, facing);
            }
            for (int r = 0; r + 1 < profile.Count; r++)
            {
                for (int i = 0; i < perRing; i++)
                {
                    int a = first + r * perRing + i, c = first + r * perRing + (i + 1) % perRing;
                    Vector3 face = facing;
                    if (face == Vector3.zero)
                    {
                        Vector3 mid = (b.vertices[a] + b.vertices[c]) * 0.5f;
                        face = new Vector3(mid.x - centre.x, 0f, mid.z - centre.y);
                    }
                    b.Quad(a, c, c + perRing, a + perRing, face);
                }
            }
        }

        List<Vector2> RoundedRect(Vector2 centre, Vector2 half, float radius)
        {
            half = Vector2.Max(half, Vector2.one * 0.002f);
            radius = Mathf.Min(radius, Mathf.Min(half.x, half.y) - 0.001f);
            radius = Mathf.Max(radius, 0.0005f);
            var points = new List<Vector2>();
            Vector2[] corners =
            {
                new Vector2(half.x - radius, -half.y + radius), new Vector2(half.x - radius, half.y - radius),
                new Vector2(-half.x + radius, half.y - radius), new Vector2(-half.x + radius, -half.y + radius)
            };
            for (int c = 0; c < 4; c++)
            {
                float start = -Mathf.PI * 0.5f + c * Mathf.PI * 0.5f;
                for (int k = 0; k <= cornerSegments; k++)
                {
                    float a = start + Mathf.PI * 0.5f * k / cornerSegments;
                    points.Add(centre + corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            }
            return points;
        }
    }
}
