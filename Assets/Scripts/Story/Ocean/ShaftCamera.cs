using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // The flying island's shaft is gone down ledge by ledge, so what is under the character matters more than
    // what is around it; the cave camera, close over the character's head, shows neither the ledges below nor
    // the arm turning under them. This one hangs well above the character, a little in from them toward the
    // shaft's middle, and looks steeply down past them: the ledges below and the floor are in view.
    //
    // Switched on with the shaft's lamps (CaveZone.onlyInside); takes over from the cave camera only once the
    // character is down off the landing and the first ledge (the way in is seen as any cave is).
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
        [Tooltip("Takes over below this height (local to the axis): under the first ledge's.")]
        public float below = -4.5f;
        [Tooltip("What may stand between it and the character (the landing, ledges higher up, the arm): not drawn while it does, its shadow still is.")]
        public Renderer[] seeThrough;

        bool placed;
        CinemachineCamera view;
        readonly System.Collections.Generic.HashSet<Renderer> inTheWay = new System.Collections.Generic.HashSet<Renderer>();
        readonly RaycastHit[] hits = new RaycastHit[16];

        void OnEnable()
        {
            placed = false;
            view = GetComponent<CinemachineCamera>();
            view.Priority = -1;
        }

        void OnDisable()
        {
            Show(null);
        }

        // Draws again all but those in `now` (null: all), and stops drawing those.
        void Show(System.Collections.Generic.HashSet<Renderer> now)
        {
            if (seeThrough == null)
                return;
            foreach (Renderer part in seeThrough)
            {
                if (part == null)
                    continue;
                bool hide = now != null && now.Contains(part);
                part.shadowCastingMode = hide ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        // Those of `seeThrough` across the sight line from the camera to the character.
        void FindInTheWay(Vector3 from, Vector3 at)
        {
            inTheWay.Clear();
            if (seeThrough == null)
                return;
            Vector3 to = at + Vector3.up * 0.9f;
            Vector3 line = to - from;
            int count = Physics.SphereCastNonAlloc(from, 0.5f, line.normalized, hits, line.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Renderer shown = hits[i].collider.GetComponent<Renderer>();
                if (shown != null && System.Array.IndexOf(seeThrough, shown) >= 0)
                    inTheWay.Add(shown);
            }
        }

        void LateUpdate()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null || axis == null)
                return;
            Vector3 at = player.transform.position;
            bool down = axis.InverseTransformPoint(at).y < below;
            view.Priority = down ? 20 : -1;
            if (!down)
            {
                placed = false;
                inTheWay.Clear();
                Show(null);
                return;
            }
            FindInTheWay(Camera.main != null ? Camera.main.transform.position : transform.position, at);
            Show(inTheWay);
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
