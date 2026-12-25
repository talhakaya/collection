using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // A cape with real cloth physics (the user's ask: CapeSway, springs guessing at the motion from the
    // character's speed, did not give the secondary motion it was for). Experimental: switch this component off
    // and the old hinged cape (CapeSway) is back.
    //
    // A grid of points (Verlet: each remembers where it was, and keeps going), the top row pinned along the
    // collar to the bone this hangs from; held together by sticks between neighbours (along, across, the
    // diagonals, and every other point for a little stiffness); pulled down, slowed by the air, and pushed out
    // of the body (capsules between the character's bones). It is simulated in world
    // space, so it trails behind on its own when the character runs, turns or stops.
    //
    // Drawn as a mesh made here, both sides, a little thick; with the old cape's material and colours (its
    // pieces' look, which CharacterAppearance sets), and the old pieces hidden.
    [DefaultExecutionOrder(200)]
    public class CapeCloth : MonoBehaviour
    {
        [Header("Shape (m, in this object's space: hanging down its -y)")]
        public int columns = 7;
        public int rows = 12;
        public float topWidth = 0.44f;
        public float bottomWidth = 0.34f;
        public float length = 0.95f;
        [Tooltip("How far the collar curves round the back at its middle.")]
        public float collarCurve = 0.04f;
        public float thickness = 0.015f;

        [Header("Cloth")]
        public float gravity = 9.81f;
        [Tooltip("How much the air slows it (per second): higher floats more and flutters less.")]
        public float airDrag = 1.6f;
        [Tooltip("Of the collar's own movement, how much is given straight to the whole cape (0: none, it all has " +
                 "to be pulled along; 1: it moves as one, no trailing).")]
        [Range(0f, 1f)] public float carried = 0.15f;
        [Range(0f, 1f)] public float bendStiffness = 0.5f;
        [Tooltip("A gentle pull back toward hanging straight from the collar (per second), so it reads as a cape and " +
                 "never stays tangled: 0 none.")]
        public float shapeKeep = 0.7f;
        public int iterations = 8;
        [Tooltip("Steps a second.")]
        public float stepRate = 100f;
        [Tooltip("A light gusting, so it lives when standing still (m/s²).")]
        public float breeze = 0.6f;
        [Tooltip("A sudden move of the collar further than this in a frame (m) is a teleport: the cape is hung afresh.")]
        public float teleport = 1.5f;

        [Header("Body")]
        public float torsoRadius = 0.2f;
        public float legRadius = 0.12f;
        public float armRadius = 0.09f;
        [Tooltip("How far off the body the cloth is kept (m).")]
        public float clearance = 0.025f;

        [Header("Old cape")]
        public CapeSway sway;
        [Tooltip("The old cape's pieces: hidden, and their look (material, colours) taken.")]
        public Transform oldPieces;

        struct Stick
        {
            public int a, b;
            public float length, stiffness;
        }

        struct Capsule
        {
            public Transform from, to;
            public float radius;
        }

        Vector3[] now, before, rest;
        bool[] pinned;
        readonly List<Stick> sticks = new List<Stick>();
        readonly List<Capsule> body = new List<Capsule>();
        float carry;
        Vector3 lastCollar;
        bool hung;

        Mesh mesh;
        Vector3[] vertices, normals;
        Vector3[] pointNormals;
        MeshRenderer shown;
        Renderer lookFrom;
        MaterialPropertyBlock block;

        void OnEnable()
        {
            if (sway != null)
                sway.enabled = false;
            ShowOld(false);
            if (mesh == null)
                Build();
            if (shown != null)
                shown.enabled = true;
            hung = false;
        }

        void OnDisable()
        {
            if (shown != null)
                shown.enabled = false;
            ShowOld(true);
            if (sway != null)
                sway.enabled = true;
        }

        void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
        }

        void ShowOld(bool on)
        {
            if (oldPieces == null)
                return;
            foreach (Renderer part in oldPieces.GetComponentsInChildren<Renderer>(true))
            {
                part.enabled = on;
                if (lookFrom == null)
                    lookFrom = part;
            }
        }

        void Build()
        {
            int count = columns * rows;
            now = new Vector3[count];
            before = new Vector3[count];
            rest = new Vector3[count];
            pinned = new bool[count];
            for (int y = 0; y < rows; y++)
            {
                float v = (float)y / (rows - 1);
                float width = Mathf.Lerp(topWidth, bottomWidth, v);
                for (int x = 0; x < columns; x++)
                {
                    float u = (float)x / (columns - 1) * 2f - 1f;
                    float curve = y == 0 ? collarCurve * (1f - u * u) : 0f;
                    rest[Index(x, y)] = new Vector3(u * width * 0.5f, -length * v, -curve);
                    pinned[Index(x, y)] = y == 0;
                }
            }
            void Link(int ax, int ay, int bx, int by, float stiffness)
            {
                if (bx < 0 || bx >= columns || by >= rows)
                    return;
                int a = Index(ax, ay), b = Index(bx, by);
                sticks.Add(new Stick { a = a, b = b, length = Vector3.Distance(rest[a], rest[b]), stiffness = stiffness });
            }
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    Link(x, y, x + 1, y, 1f);
                    Link(x, y, x, y + 1, 1f);
                    Link(x, y, x + 1, y + 1, 0.8f);
                    Link(x, y, x - 1, y + 1, 0.8f);
                    Link(x, y, x + 2, y, bendStiffness);
                    Link(x, y, x, y + 2, bendStiffness);
                }

            // The mesh: both sides, each point twice.
            mesh = new Mesh { name = "Cape Cloth" };
            mesh.MarkDynamic();
            vertices = new Vector3[count * 2];
            normals = new Vector3[count * 2];
            pointNormals = new Vector3[count];
            var uv = new Vector2[count * 2];
            var triangles = new List<int>();
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    Vector2 at = new Vector2((float)x / (columns - 1), 1f - (float)y / (rows - 1));
                    uv[Index(x, y)] = at;
                    uv[count + Index(x, y)] = at;
                    if (x == columns - 1 || y == rows - 1)
                        continue;
                    int a = Index(x, y), b = Index(x + 1, y), c = Index(x, y + 1), d = Index(x + 1, y + 1);
                    // Outside (away from the body) and inside, wound the other way.
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                    triangles.AddRange(new[] { count + a, count + c, count + b, count + b, count + c, count + d });
                }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.SetTriangles(triangles, 0);

            var go = new GameObject("Cape Cloth");
            go.layer = gameObject.layer;
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            shown = go.AddComponent<MeshRenderer>();
            block = new MaterialPropertyBlock();

            FindBody();
        }

        int Index(int x, int y) => y * columns + x;

        void FindBody()
        {
            body.Clear();
            var appearance = GetComponentInParent<CharacterAppearance>();
            Transform root = appearance != null ? appearance.transform : transform.root;
            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (!bones.ContainsKey(t.name) && t.GetComponentInParent<ClothingPiece>() == null)
                    bones[t.name] = t;
            void Add(string from, string to, float radius)
            {
                if (bones.TryGetValue(from, out Transform a) && bones.TryGetValue(to, out Transform b))
                    body.Add(new Capsule { from = a, to = b, radius = radius });
            }
            Add("Hips", "Neck", torsoRadius);
            foreach (string side in new[] { "Left", "Right" })
            {
                Add(side + "UpperLeg", side + "LowerLeg", legRadius);
                Add(side + "LowerLeg", side + "Foot", legRadius * 0.85f);
                Add(side + "UpperArm", side + "LowerArm", armRadius);
                Add(side + "LowerArm", side + "Hand", armRadius * 0.9f);
            }
            // Not the head: a television, in the collection, a ball so big it reaches below the collar, and
            // pushed the top of the cape up over the back of it.
        }

        void Hang()
        {
            for (int i = 0; i < now.Length; i++)
            {
                now[i] = transform.TransformPoint(rest[i]);
                before[i] = now[i];
            }
            lastCollar = transform.position;
            carry = 0f;
            hung = true;
        }

        void LateUpdate()
        {
            if (mesh == null)
                return;
            if (!hung || (transform.position - lastCollar).magnitude > teleport)
                Hang();

            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                float step = 1f / Mathf.Max(30f, stepRate);
                carry = Mathf.Min(carry + dt, step * 4f);
                Vector3 collarFrom = lastCollar;
                Vector3 collarTo = transform.position;
                int steps = Mathf.FloorToInt(carry / step);
                for (int s = 0; s < steps; s++)
                {
                    carry -= step;
                    // Of the collar's move this step, the part given straight to the whole cape.
                    Vector3 moved = (collarTo - collarFrom) / steps * carried;
                    Simulate(step, moved, (s + 1f) / steps);
                }
                lastCollar = collarTo;
            }
            Draw();
        }

        void Simulate(float dt, Vector3 moved, float along)
        {
            Vector3 down = Vector3.down * gravity;
            float t = Time.time;
            Vector3 gust = new Vector3(Mathf.PerlinNoise(t * 0.7f, 0.3f) - 0.5f, 0f, Mathf.PerlinNoise(0.6f, t * 0.6f) - 0.5f) * (2f * breeze);
            float keep = Mathf.Exp(-airDrag * dt);
            for (int i = 0; i < now.Length; i++)
            {
                if (pinned[i])
                    continue;
                Vector3 velocity = (now[i] - before[i]) * keep;
                before[i] = now[i] + moved;
                now[i] = now[i] + moved + velocity + (down + gust) * (dt * dt);
            }
            // Back toward hanging, a little.
            if (shapeKeep > 0f)
            {
                float pull = 1f - Mathf.Exp(-shapeKeep * dt);
                for (int i = 0; i < now.Length; i++)
                    if (!pinned[i])
                        now[i] += (transform.TransformPoint(rest[i]) - now[i]) * pull;
            }
            // The collar, where the bone has it (moved along the frame's way, step by step, is not needed: the
            // bone is where it is this frame).
            for (int i = 0; i < now.Length; i++)
                if (pinned[i])
                    now[i] = before[i] = transform.TransformPoint(rest[i]);

            for (int k = 0; k < iterations; k++)
            {
                foreach (Stick stick in sticks)
                {
                    Vector3 a = now[stick.a], b = now[stick.b];
                    Vector3 apart = b - a;
                    float distance = apart.magnitude;
                    if (distance < 1e-6f)
                        continue;
                    Vector3 fix = apart * ((distance - stick.length) / distance * stick.stiffness);
                    bool pa = pinned[stick.a], pb = pinned[stick.b];
                    if (pa && pb)
                        continue;
                    if (pa)
                        now[stick.b] -= fix;
                    else if (pb)
                        now[stick.a] += fix;
                    else
                    {
                        now[stick.a] += fix * 0.5f;
                        now[stick.b] -= fix * 0.5f;
                    }
                }
                Collide();
            }
        }

        void Collide()
        {
            foreach (Capsule part in body)
            {
                if (part.from == null || part.to == null)
                    continue;
                Vector3 a = part.from.position, b = part.to.position;
                float reach = part.radius + clearance;
                for (int i = 0; i < now.Length; i++)
                {
                    if (pinned[i])
                        continue;
                    Vector3 p = now[i];
                    Vector3 ab = b - a;
                    float along = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    Vector3 nearest = a + ab * along;
                    Vector3 off = p - nearest;
                    float distance = off.magnitude;
                    if (distance < reach)
                        now[i] = nearest + (distance > 1e-5f ? off / distance : -transform.forward) * reach;
                }
            }
        }

        void Draw()
        {
            int count = now.Length;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    Vector3 across = now[Index(Mathf.Min(x + 1, columns - 1), y)] - now[Index(Mathf.Max(x - 1, 0), y)];
                    Vector3 along = now[Index(x, Mathf.Min(y + 1, rows - 1))] - now[Index(x, Mathf.Max(y - 1, 0))];
                    Vector3 n = Vector3.Cross(along, across);
                    pointNormals[Index(x, y)] = n.sqrMagnitude > 1e-10f ? n.normalized : -transform.forward;
                }
            Transform space = shown.transform;
            float half = thickness * 0.5f;
            for (int i = 0; i < count; i++)
            {
                Vector3 n = pointNormals[i];
                // n points at the body (down x across): the first side, wound to face away from it, is the
                // outside.
                vertices[i] = space.InverseTransformPoint(now[i] - n * half);
                vertices[count + i] = space.InverseTransformPoint(now[i] + n * half);
                Vector3 local = space.InverseTransformDirection(n);
                normals[i] = -local;
                normals[count + i] = local;
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();

            // The old cape's look: CharacterAppearance colours its pieces, after this was made.
            if (lookFrom != null)
            {
                if (shown.sharedMaterial != lookFrom.sharedMaterial)
                    shown.sharedMaterial = lookFrom.sharedMaterial;
                lookFrom.GetPropertyBlock(block);
                shown.SetPropertyBlock(block);
            }
        }
    }
}
