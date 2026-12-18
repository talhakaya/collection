using System.Collections;
using UnityEngine;

namespace Collection.Story
{
    // The lift up to the flying island (Herbie's): a platform on a mast from a little islet in the sea up to the
    // flying island's edge. Used (its NPCTrigger, which rides with it: "Ride up" at the bottom, "Ride down" at the
    // top) it carries the character from one end to the other.
    public class SkyLift : MonoBehaviour
    {
        public Transform platform;
        public NPCTrigger trigger;
        [Tooltip("The platform's local heights at the bottom and the top.")]
        public float bottom = 0f;
        public float top = 40f;
        public float rideTime = 7f;
        public AudioClip rideSound;

        bool atTop;
        bool riding;

        void Start()
        {
            // Starts where the character is nearer to.
            PlayerMovement player = PlayerMovement.Current;
            atTop = player != null && player.transform.position.y > transform.TransformPoint(0f, (bottom + top) * 0.5f, 0f).y;
            SetHeight(atTop ? top : bottom);
            Label();
        }

        void SetHeight(float y)
        {
            Vector3 at = platform.localPosition;
            at.y = y;
            platform.localPosition = at;
        }

        void Label()
        {
            if (trigger != null)
                trigger.prompt = atTop ? "Ride down" : "Ride up";
        }

        // For the trigger.
        public void Ride()
        {
            if (!riding)
                StartCoroutine(Go());
        }

        IEnumerator Go()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null)
                yield break;
            PlayerControl control = PlayerControl.Of(player);
            if (!control.Free)
                yield break;
            riding = true;
            control.Take(this);
            // Standing still on it, whatever it was doing (the walk would otherwise go on playing: nothing
            // updates the animator while the character is taken).
            Animator animator = player.GetComponentInChildren<Animator>();
            if (animator != null)
                foreach (string still in new[] { "VelX", "VelZ", "Speed", "Turn" })
                    animator.SetFloat(still, 0f);
            if (trigger != null)
                trigger.gameObject.SetActive(false);
            if (rideSound != null)
                AudioSource.PlayClipAtPoint(rideSound, platform.position, 0.7f);

            // The character to the middle of the platform first.
            Vector3 onIt = player.transform.position - platform.position;
            onIt.y = player.transform.position.y - platform.position.y;
            Vector3 middle = new Vector3(0f, onIt.y, 0f);
            float from = atTop ? top : bottom;
            float to = atTop ? bottom : top;
            for (float t = 0f; t < rideTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / rideTime);
                SetHeight(Mathf.Lerp(from, to, k));
                Vector3 place = platform.position + Vector3.Lerp(new Vector3(onIt.x, onIt.y, onIt.z), middle, Mathf.Clamp01(t / 0.6f));
                control.MoveTo(place);
                yield return null;
            }
            SetHeight(to);
            control.MoveTo(platform.position + middle);
            player.Velocity = Vector3.zero;
            atTop = !atTop;
            Label();
            control.Release(this);
            if (trigger != null)
                trigger.gameObject.SetActive(true);
            riding = false;
        }
    }
}
