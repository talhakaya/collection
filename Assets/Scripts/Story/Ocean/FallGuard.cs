using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // Inside the flying island (Herbie's), on the way down its shaft: there is no jumping, only stepping off
    // ledges. Falling further than `failDrop` below where the character left the ground is too far: it goes
    // limp (Ragdoll), hits whatever is below, lies there `lieFor` seconds, then the screen goes black and it is
    // back at the last checkpoint it stood at.
    //
    // Only inside the box `zone` (this object's space), and not below `floor` (local height): the way out at the
    // bottom drops into the sea, which is fine.
    public class FallGuard : MonoBehaviour
    {
        public Vector3 zoneCentre = new Vector3(0f, -12f, 0f);
        public Vector3 zoneSize = new Vector3(20f, 30f, 20f);
        [Tooltip("Local height of the shaft's floor: falls from no higher than just above it are never stopped.")]
        public float floor = -24f;
        public float failDrop = 5f;
        public List<Transform> checkpoints = new List<Transform>();
        [Tooltip("This near a checkpoint (m, across), standing: it is the one to come back to.")]
        public float checkpointReach = 2.5f;
        public AudioClip failSound;
        [Tooltip("How long the fallen body lies where it landed before the screen goes black (s).")]
        public float lieFor = 1f;

        Transform current;
        float leftGroundAt;
        bool inZone;
        bool resetting;

        bool Inside(Vector3 at)
        {
            Vector3 local = transform.InverseTransformPoint(at) - zoneCentre;
            return Mathf.Abs(local.x) < zoneSize.x * 0.5f && Mathf.Abs(local.y) < zoneSize.y * 0.5f && Mathf.Abs(local.z) < zoneSize.z * 0.5f;
        }

        void Update()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null || resetting)
                return;
            Vector3 at = player.transform.position;
            if (!Inside(at))
            {
                inZone = false;
                return;
            }
            if (!inZone)
            {
                // Just come in (from the top, through the hole): back to the first checkpoint if it goes wrong.
                inZone = true;
                leftGroundAt = at.y;
                if (current == null && checkpoints.Count > 0)
                    current = checkpoints[0];
            }
            PlayerControl control = PlayerControl.Of(player);
            CharacterController body = player.GetComponent<CharacterController>();
            bool grounded = body != null && body.enabled && body.isGrounded;

            if (grounded)
            {
                leftGroundAt = at.y;
                foreach (Transform point in checkpoints)
                {
                    Vector3 off = point.position - at;
                    if (Mathf.Abs(off.y) < 1.6f && new Vector2(off.x, off.z).magnitude < checkpointReach)
                        current = point;
                }
            }

            float floorY = transform.TransformPoint(0f, floor, 0f).y;
            if (!grounded && control.Free && current != null && leftGroundAt > floorY + 1f && at.y < leftGroundAt - failDrop)
                StartCoroutine(SendBack(player, control));
        }

        IEnumerator SendBack(PlayerMovement player, PlayerControl control)
        {
            resetting = true;
            if (failSound != null)
                AudioSource.PlayClipAtPoint(failSound, player.transform.position);

            // Limp the rest of the way down, then lying there a moment.
            Ragdoll body = player.GetComponent<Ragdoll>();
            if (body != null)
            {
                body.held = true;
                body.Fall();
                // Landed: no longer coming down. (The ragdoll's own landing looks at the terrain, far below
                // this island, and never comes.)
                float lastY = player.transform.position.y;
                float still = 0f;
                for (float t = 0f; t < 4f; t += Time.deltaTime)
                {
                    yield return null;
                    float y = player.transform.position.y;
                    still = lastY - y < 0.5f * Time.deltaTime ? still + Time.deltaTime : 0f;
                    lastY = y;
                    if (t > 0.3f && still > 0.12f)
                        break;
                }
                PlayerVoice voice = PlayerVoice.Of(body);
                if (voice != null)
                    voice.HitBig();
                yield return new WaitForSeconds(lieFor);
            }
            control.Take(this);

            CanvasGroup black = Main.inst.camera.screenFade;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                if (black != null) black.alpha = t / 0.35f;
                yield return null;
            }
            if (black != null) black.alpha = 1f;
            if (body != null)
            {
                body.held = false;
                body.StandUpNow();
            }
            control.MoveTo(current.position + Vector3.up * control.Standing, current.rotation);
            player.Velocity = Vector3.zero;
            leftGroundAt = current.position.y;
            // Long enough, in the dark, for the body to have righted itself (Ragdoll.getUpTime).
            yield return new WaitForSeconds(0.8f);
            control.Release(this);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                if (black != null) black.alpha = 1f - t / 0.5f;
                yield return null;
            }
            if (black != null) black.alpha = 0f;
            resetting = false;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.12f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(zoneCentre, zoneSize);
        }
    }
}
