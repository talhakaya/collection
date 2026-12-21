using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // The flying island's shaft is gone down ledge by ledge, so what is under the character matters more than
    // what is around it; the cave camera, close over the character's head, shows neither the ledges below nor
    // the arm turning under them. This one hangs well above the character, a little in from them toward the
    // shaft's middle, and looks steeply down past them: the ledges below and the floor are in view.
    //
    // Switched on with the shaft's lamps (CaveZone.onlyInside) and over the cave camera while on.
    [RequireComponent(typeof(CinemachineCamera))]
    public class ShaftCamera : MonoBehaviour
    {
        [Tooltip("The shaft's middle line: its top (this island's origin), going straight down.")]
        public Transform axis;
        [Tooltip("How high over the character the camera hangs (m).")]
        public float above = 11f;
        [Tooltip("How far in from the character toward the middle (m).")]
        public float inward = 4f;
        [Tooltip("Where it looks: this far under the character (m), and this far in from them: the picture leans down toward the next ledges.")]
        public float lookBelow = 5f;
        public float lookInward = 1.5f;
        public float smoothing = 4f;

        bool placed;

        void OnEnable()
        {
            placed = false;
            GetComponent<CinemachineCamera>().Priority = 20;
        }

        void LateUpdate()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null || axis == null)
                return;
            Vector3 at = player.transform.position;
            Vector3 out_ = at - axis.position;
            out_.y = 0f;
            float fromMiddle = out_.magnitude;
            Vector3 away = fromMiddle > 0.1f ? out_ / fromMiddle : axis.forward;
            // Never further in than the middle, so crossing the landing does not swing it round.
            Vector3 want = at - away * Mathf.Min(inward, fromMiddle) + Vector3.up * above;
            Vector3 lookAt = at - away * Mathf.Min(lookInward, fromMiddle) + Vector3.down * lookBelow;
            // Up the picture: away from the middle (straight down, any other way is undefined).
            Quaternion look = Quaternion.LookRotation(lookAt - want, away);
            if (!placed)
            {
                transform.SetPositionAndRotation(want, look);
                placed = true;
                return;
            }
            float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, want, t), Quaternion.Slerp(transform.rotation, look, t));
        }
    }
}
