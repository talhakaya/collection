using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // The labyrinth island (Garbage People's): a maze with walls of two colours. One colour stands while the
    // other lies sunk in the ground; stepping onto any of the plates swaps them. The artifact waits in the
    // middle.
    //
    // The walls, plates and layout are built by OceanIslandBuilder; this only runs them. Stepping onto a plate
    // is noticed from where the character is each frame (as CaveZone does), so it counts the same however the
    // character got there.
    //
    // A wall that is to come up while the character stands in its way waits until it has moved off.
    public class PlateMaze : MonoBehaviour
    {
        public List<Transform> redWalls = new List<Transform>();
        public List<Transform> blueWalls = new List<Transform>();
        public List<Transform> plates = new List<Transform>();
        [Tooltip("How wide a plate is (m): standing within it counts as on it.")]
        public float plateSize = 1.6f;
        [Tooltip("How far a sunk wall goes down (m), and how long it takes (s).")]
        public float sink = 2.4f;
        public float moveTime = 0.5f;
        public Artifact artifact;
        public AudioClip flipSound;

        // 0: red standing, blue down. 1: the other way.
        int phase;
        Transform onPlate;
        readonly Dictionary<Transform, Vector3> standing = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, Vector3> plateUp = new Dictionary<Transform, Vector3>();
        bool solved;

        void Awake()
        {
            foreach (Transform wall in redWalls)
                standing[wall] = wall.localPosition;
            foreach (Transform wall in blueWalls)
                standing[wall] = wall.localPosition;
            foreach (Transform plate in plates)
                plateUp[plate] = plate.localPosition;
        }

        void Start()
        {
            // Once its artifact is won every coloured wall stays down: whatever way out is open.
            solved = artifact != null && artifact.Won;
            foreach (Transform wall in redWalls)
                Place(wall, solved ? 0f : 1f);
            foreach (Transform wall in blueWalls)
                Place(wall, 0f);
        }

        // `up` 1 standing, 0 sunk.
        void Place(Transform wall, float up)
        {
            wall.localPosition = standing[wall] + Vector3.down * (sink * (1f - up));
        }

        void Update()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null)
                return;
            Vector3 feet = player.transform.position;

            // Onto a plate (not just still on it).
            Transform plate = null;
            if (!solved)
            {
                foreach (Transform p in plates)
                {
                    Vector3 off = feet - p.position;
                    if (Mathf.Abs(off.x) < plateSize * 0.5f && Mathf.Abs(off.z) < plateSize * 0.5f && Mathf.Abs(off.y) < 2f)
                    {
                        plate = p;
                        break;
                    }
                }
            }
            if (plate != null && plate != onPlate)
            {
                phase ^= 1;
                if (flipSound != null)
                    AudioSource.PlayClipAtPoint(flipSound, plate.position, 0.8f);
            }
            onPlate = plate;

            foreach (Transform p in plates)
            {
                Vector3 to = plateUp[p] + (p == onPlate ? Vector3.down * 0.06f : Vector3.zero);
                p.localPosition = Vector3.MoveTowards(p.localPosition, to, Time.deltaTime * 0.6f);
            }

            float step = Time.deltaTime / Mathf.Max(0.01f, moveTime);
            float radius = PlayerControl.Of(player).Radius + 0.05f;
            foreach (Transform wall in redWalls)
                Move(wall, !solved && phase == 0, step, feet, radius);
            foreach (Transform wall in blueWalls)
                Move(wall, !solved && phase == 1, step, feet, radius);
        }

        void Move(Transform wall, bool up, float step, Vector3 feet, float radius)
        {
            float now = 1f - (standing[wall].y - wall.localPosition.y) / sink;
            if (up && now < 0.999f && InTheWay(wall, feet, radius))
                up = false;
            float next = Mathf.MoveTowards(now, up ? 1f : 0f, step);
            if (!Mathf.Approximately(next, now))
                Place(wall, next);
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
