using UnityEngine;

namespace Collection.Story
{
    // Something that turns round its own up at a steady rate and carries the character round with it while it
    // stands on it: the arm in the flying island's shaft.
    public class Spinner : MonoBehaviour
    {
        [Tooltip("Degrees a second; less than nothing turns the other way.")]
        public float rate = 20f;

        Collider[] parts;

        void Awake()
        {
            parts = GetComponentsInChildren<Collider>();
        }

        void Update()
        {
            float turn = rate * Time.deltaTime;
            PlayerMovement player = PlayerMovement.Current;
            bool carrying = player != null && OnIt(player);
            transform.Rotate(Vector3.up, turn, Space.World);
            if (!carrying)
                return;
            // Round the same middle by the same amount, and facing round with it.
            Vector3 at = player.transform.position;
            Vector3 moved = transform.position + Quaternion.AngleAxis(turn, Vector3.up) * (at - transform.position);
            var body = player.GetComponent<CharacterController>();
            if (body != null && body.enabled)
                body.Move(moved - at);
            player.transform.Rotate(Vector3.up, turn, Space.World);
        }

        bool OnIt(PlayerMovement player)
        {
            if (!PlayerControl.Of(player).Free)
                return false;
            Vector3 from = player.transform.position;
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore))
                foreach (Collider part in parts)
                    if (hit.collider == part)
                        return true;
            return false;
        }
    }
}
