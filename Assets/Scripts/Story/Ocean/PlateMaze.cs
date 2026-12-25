using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // The labyrinth island (Garbage People's): a maze with walls of two colours. One colour stands while the
    // other lies sunk in the ground; stepping onto any of the plates swaps them. The artifact waits in the
    // middle.
    //
    // Two layouts (the user's ask): the way in, to the artifact, and, once it is won, the way out. Coming back
    // from its game in the maze, the walls are seen moving into the second layout (a cutscene through the
    // island's IslandMoments camera), and the artifact says so. Every wall place used by either layout has one
    // wall, which may be stone, red, blue or none (sunk) in each: `kindsA` / `kindsB`, one letter per wall,
    // '#' stone, 'r' red, 'b' blue, '.' none. The plates likewise: `platesA` / `platesB`, '1' there, '0' sunk
    // out of sight.
    //
    // The walls, plates and layouts are built by OceanIslandBuilder (from a solver); this only runs them.
    // Stepping onto a plate is noticed from where the character is each frame (as CaveZone does), so it counts
    // the same however the character got there. The plate's middle has to be stepped on (`plateSize`): from
    // there the character is too far from every wall for it to be held down (below), which would let it be
    // walked back through.
    //
    // A wall that is to come up while the character stands in its way waits until it has moved off. That is
    // decided once, as it starts: from then on it is solid to its full height at once (its collider stands
    // where the wall will), however far up it is seen to be, so it cannot be sprinted through as it rises.
    // (It used to look again every frame and go back down for the character, which let a sprint off a plate
    // reach the doorway before the wall was tall, and the wall then sank for them.)
    public class PlateMaze : MonoBehaviour
    {
        public List<Transform> walls = new List<Transform>();
        public string kindsA = "";
        public string kindsB = "";
        public List<Transform> plates = new List<Transform>();
        public string platesA = "";
        public string platesB = "";
        public Material stone, red, blue;
        [Tooltip("How wide the middle of a plate is (m): standing within it counts as on it.")]
        public float plateSize = 1f;
        [Tooltip("How far a sunk wall goes down (m), and how long it takes (s).")]
        public float sink = 2.4f;
        public float moveTime = 0.5f;
        [Tooltip("Half the maze's width (m), past the walls a little: the character is in it.")]
        public float halfSize = 9.5f;
        public Artifact artifact;
        public AudioClip flipSound;

        [Header("The walls moving")]
        [Tooltip("What the artifact says once they have.")]
        public NPCTrigger shiftVoice;
        [Tooltip("Where the camera watches from (this object's space).")]
        public Vector3 shiftEye = new Vector3(0f, 25f, -9f);
        [Tooltip("Each wall starts this much later (s) for each metre it is from the middle.")]
        public float shiftWave = 0.06f;

        const string MovedMemory = "labyrinth walls moved";

        // 0: red standing, blue down. 1: the other way.
        int phase;
        // 0 the way in, 1 the way out.
        int layout;
        bool shifting;
        float started;
        Transform onPlate;
        readonly Dictionary<Transform, Vector3> standing = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, Vector3> plateUp = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, Renderer> look = new Dictionary<Transform, Renderer>();
        readonly Dictionary<Transform, BoxCollider> solidOf = new Dictionary<Transform, BoxCollider>();
        // Rising, and solid to full height while they do.
        readonly HashSet<Transform> committed = new HashSet<Transform>();

        string Kinds => layout == 0 ? kindsA : kindsB;
        string PlateFlags => layout == 0 ? platesA : platesB;

        void Awake()
        {
            foreach (Transform wall in walls)
            {
                standing[wall] = wall.localPosition;
                look[wall] = wall.GetComponent<Renderer>();
                solidOf[wall] = wall.GetComponent<BoxCollider>();
            }
            foreach (Transform plate in plates)
                plateUp[plate] = plate.localPosition;
        }

        void Start()
        {
            started = Time.time;
            layout = artifact != null && artifact.Won && StoryMemory.Is(MovedMemory, "yes") ? 1 : 0;
            Snap();
        }

        // Every wall and plate straight to where the layout has it.
        void Snap()
        {
            for (int i = 0; i < walls.Count; i++)
            {
                Dress(i, layout);
                Place(walls[i], Up(Kinds[i]));
            }
            for (int i = 0; i < plates.Count; i++)
                plates[i].localPosition = PlateRest(i, layout);
        }

        // Stone, red or blue as layout `which` has it (none: as the other has it, it is out of sight anyway).
        void Dress(int i, int which)
        {
            char kind = (which == 0 ? kindsA : kindsB)[i];
            if (kind == '.')
                kind = (which == 0 ? kindsB : kindsA)[i];
            Renderer shown = look[walls[i]];
            if (shown != null)
                shown.sharedMaterial = kind == 'r' ? red : kind == 'b' ? blue : stone;
        }

        float Up(char kind)
        {
            switch (kind)
            {
                case '#': return 1f;
                case 'r': return phase == 0 ? 1f : 0f;
                case 'b': return phase == 1 ? 1f : 0f;
                default: return 0f;
            }
        }

        bool PlateOn(int i, int which) => (which == 0 ? platesA : platesB)[i] == '1';

        Vector3 PlateRest(int i, int which) => plateUp[plates[i]] + (PlateOn(i, which) ? Vector3.zero : Vector3.down * 0.25f);

        // `up` 1 standing, 0 sunk.
        void Place(Transform wall, float up)
        {
            float down = sink * (1f - up);
            wall.localPosition = standing[wall] + Vector3.down * down;
            // Committed to rising: the collider where the wall will stand, not where it is seen.
            if (solidOf.TryGetValue(wall, out BoxCollider solid) && solid != null)
                solid.center = committed.Contains(wall) ? Vector3.up * (down / Mathf.Max(0.01f, wall.localScale.y)) : Vector3.zero;
        }

        float UpNow(Transform wall) => 1f - (standing[wall].y - wall.localPosition.y) / sink;

        bool Inside(Vector3 feet)
        {
            Vector3 local = transform.InverseTransformPoint(feet);
            return Mathf.Abs(local.x) < halfSize && Mathf.Abs(local.z) < halfSize && Mathf.Abs(local.y) < 4f;
        }

        void Update()
        {
            if (shifting)
                return;
            PlayerMovement player = PlayerMovement.Current;
            if (player == null)
                return;
            Vector3 feet = player.transform.position;

            // Won: on to the way out, seen if the character is in the maze (back from the game).
            if (layout == 0 && artifact != null && artifact.Won && Time.time - started > 2f)
            {
                if (!Inside(feet))
                {
                    layout = 1;
                    phase = 0;
                    StoryMemory.Set(MovedMemory, "yes");
                    Snap();
                    return;
                }
                IslandMoments moments = GetComponentInParent<IslandMoments>();
                if (moments != null && moments.view != null && PlayerControl.Of(player).Free && !Main.inst.dialogue.IsTalking())
                {
                    shifting = true;
                    Vector3 eye = transform.TransformPoint(shiftEye);
                    StartCoroutine(moments.Cutscene(eye, transform.position, Shift(player), shiftVoice));
                    StartCoroutine(Unshifting(moments));
                    return;
                }
            }

            // Onto a plate (not just still on it).
            Transform plate = null;
            string flags = PlateFlags;
            for (int i = 0; i < plates.Count; i++)
            {
                if (flags[i] != '1')
                    continue;
                Transform p = plates[i];
                Vector3 off = feet - p.position;
                if (Mathf.Abs(off.x) < plateSize * 0.5f && Mathf.Abs(off.z) < plateSize * 0.5f && Mathf.Abs(off.y) < 2f)
                {
                    plate = p;
                    break;
                }
            }
            if (plate != null && plate != onPlate)
            {
                phase ^= 1;
                if (flipSound != null)
                    AudioSource.PlayClipAtPoint(flipSound, plate.position, 0.8f);
            }
            onPlate = plate;

            for (int i = 0; i < plates.Count; i++)
            {
                Transform p = plates[i];
                Vector3 to = PlateRest(i, layout) + (p == onPlate ? Vector3.down * 0.06f : Vector3.zero);
                p.localPosition = Vector3.MoveTowards(p.localPosition, to, Time.deltaTime * 0.6f);
            }

            float step = Time.deltaTime / Mathf.Max(0.01f, moveTime);
            float radius = PlayerControl.Of(player).Radius + 0.05f;
            string kinds = Kinds;
            for (int i = 0; i < walls.Count; i++)
                Move(walls[i], Up(kinds[i]), step, feet, radius);
        }

        void Move(Transform wall, float want, float step, Vector3 feet, float radius)
        {
            float now = UpNow(wall);
            if (want > now && !committed.Contains(wall))
            {
                // Held where it is while the character stands where it comes up; once clear, it rises.
                if (InTheWay(wall, feet, radius))
                    return;
                committed.Add(wall);
            }
            else if (want < now || now >= 0.999f)
            {
                committed.Remove(wall);
            }
            float next = Mathf.MoveTowards(now, want, step);
            if (!Mathf.Approximately(next, now))
                Place(wall, next);
        }

        IEnumerator Unshifting(IslandMoments moments)
        {
            // Until the cutscene is over (the character free again).
            yield return new WaitForSeconds(1f);
            PlayerMovement player = PlayerMovement.Current;
            while (player != null && !PlayerControl.Of(player).Free)
                yield return null;
            shifting = false;
        }

        // The walls going down and coming up again as the way out has them, in a wave out from the middle.
        IEnumerator Shift(PlayerMovement player)
        {
            const float down = 0.55f, up = 0.7f;
            int count = walls.Count;
            var from = new float[count];
            var to = new float[count];
            var delay = new float[count];
            var changes = new bool[count];
            var dressed = new bool[count];
            Vector3 feet = player.transform.position;
            float radius = PlayerControl.Of(player).Radius + 0.05f;
            int oldPhase = phase;
            phase = 0;
            float longest = 0f;
            for (int i = 0; i < count; i++)
            {
                Transform wall = walls[i];
                from[i] = UpNow(wall);
                to[i] = Up(kindsB[i]);
                // Not onto the character: it comes up once they have moved off (Update).
                if (to[i] > 0f && InTheWay(wall, feet, radius))
                    to[i] = 0f;
                char before = kindsA[i] == '.' ? kindsB[i] : kindsA[i];
                char after = kindsB[i] == '.' ? kindsA[i] : kindsB[i];
                changes[i] = before != after || kindsA[i] != kindsB[i] || !Mathf.Approximately(from[i], to[i]);
                Vector3 off = wall.localPosition;
                off.y = 0f;
                delay[i] = off.magnitude * shiftWave;
                if (changes[i])
                    longest = Mathf.Max(longest, delay[i]);
            }
            phase = oldPhase;
            if (flipSound != null)
                AudioSource.PlayClipAtPoint(flipSound, transform.position, 1f);
            bool rumbled = false;
            float total = longest + down + up;
            for (float t = 0f; ; t += Time.deltaTime)
            {
                bool last = t >= total;
                if (last)
                    t = total;
                for (int i = 0; i < count; i++)
                {
                    if (!changes[i])
                        continue;
                    float own = t - delay[i];
                    if (own <= 0f)
                        continue;
                    if (own < down)
                    {
                        Place(walls[i], Mathf.Lerp(from[i], 0f, Mathf.SmoothStep(0f, 1f, own / down)));
                        continue;
                    }
                    if (!dressed[i])
                    {
                        dressed[i] = true;
                        Dress(i, 1);
                    }
                    Place(walls[i], Mathf.Lerp(0f, to[i], Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((own - down) / up))));
                }
                // The plates: the old ones down while the walls are, the new ones up after.
                float k = Mathf.Clamp01(t / Mathf.Max(0.01f, total));
                for (int i = 0; i < plates.Count; i++)
                {
                    Vector3 sunk = plateUp[plates[i]] + Vector3.down * 0.25f;
                    bool was = PlateOn(i, 0), will = PlateOn(i, 1);
                    if (was == will)
                        continue;
                    plates[i].localPosition = was
                        ? Vector3.Lerp(plateUp[plates[i]], sunk, Mathf.Clamp01(k * 2f))
                        : Vector3.Lerp(sunk, plateUp[plates[i]], Mathf.Clamp01(k * 2f - 1f));
                }
                if (!rumbled && t > longest * 0.5f + down)
                {
                    rumbled = true;
                    if (flipSound != null)
                        AudioSource.PlayClipAtPoint(flipSound, transform.position, 1f);
                }
                if (last)
                    break;
                yield return null;
            }
            layout = 1;
            phase = 0;
            onPlate = null;
            StoryMemory.Set(MovedMemory, "yes");
            for (int i = 0; i < count; i++)
                Dress(i, 1);
            yield return new WaitForSeconds(0.8f);
        }

        // Whether the character stands where the wall would come up.
        static bool InTheWay(Transform wall, Vector3 feet, float radius)
        {
            Vector3 local = wall.InverseTransformPoint(feet);
            Vector3 half = new Vector3(0.5f + radius / Mathf.Max(0.01f, wall.lossyScale.x), 0f, 0.5f + radius / Mathf.Max(0.01f, wall.lossyScale.z));
            return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.z) < half.z;
        }
    }
}
