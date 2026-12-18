using UnityEngine;

namespace Collection.Story
{
    // A mirror on the laser island (LaserGrid): stands in a cell at a slant, its shiny side facing one of the
    // four diagonals. Used (its NPCTrigger's onActivate -> Turn) it turns a quarter round, clockwise from above.
    //
    // `turning` is the part that is seen to turn (the mirror on its post).
    public class LaserMirror : MonoBehaviour
    {
        public Vector2Int cell;
        [Tooltip("0: shiny side to the north-east (forward and right), 1 south-east, 2 south-west, 3 north-west.")]
        [Range(0, 3)] public int facing;
        public Transform turning;
        public float turnTime = 0.25f;
        public AudioClip turnSound;

        static readonly Vector2Int[] Normals = { new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 1) };

        float shownYaw;

        public Vector2Int Normal => Normals[facing & 3];
        float Yaw => 45f + 90f * facing;

        void Start()
        {
            shownYaw = Yaw;
            Show();
        }

        public void Turn()
        {
            facing = (facing + 1) & 3;
            if (turnSound != null)
                AudioSource.PlayClipAtPoint(turnSound, transform.position, 0.7f);
        }

        void Update()
        {
            float wanted = Yaw;
            shownYaw = Mathf.MoveTowardsAngle(shownYaw, wanted, 90f / Mathf.Max(0.01f, turnTime) * Time.deltaTime);
            Show();
        }

        void Show()
        {
            if (turning != null)
                turning.localRotation = Quaternion.Euler(0f, shownYaw, 0f);
        }
    }
}
