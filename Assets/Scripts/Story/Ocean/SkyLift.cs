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

        const float WalkSpeed = 1.9f;

        // The walk (forward at `speed`, m/s) or, at 0, standing; eased as PlayerMovement eases it.
        static void Animate(Animator animator, float speed)
        {
            if (animator == null)
                return;
            float dt = Time.deltaTime;
            animator.SetFloat("VelX", 0f, 0.1f, dt);
            animator.SetFloat("VelZ", speed, 0.1f, dt);
            animator.SetFloat("Speed", speed, 0.1f, dt);
            animator.SetFloat("Turn", 0f, 0.15f, dt);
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
            if (trigger != null)
                trigger.gameObject.SetActive(false);
            Animator animator = player.GetComponentInChildren<Animator>();

            // First it walks to the middle of the platform (walking, as it would itself), then stands still for
            // the ride: nothing updates the animator while the character is taken, so it is done here.
            Vector3 onIt = player.transform.position - platform.position;
            Vector3 middle = new Vector3(0f, onIt.y, 0f);
            Vector3 across = middle - onIt;
            float walk = across.magnitude / WalkSpeed;
            if (walk > 0.1f)
            {
                Quaternion facing = Quaternion.LookRotation(across);
                for (float t = 0f; t < walk; t += Time.deltaTime)
                {
                    Quaternion turned = Quaternion.Slerp(player.transform.rotation, facing, Time.deltaTime * 10f);
                    control.MoveTo(platform.position + Vector3.Lerp(onIt, middle, t / walk), turned);
                    Animate(animator, WalkSpeed);
                    yield return null;
                }
            }
            control.MoveTo(platform.position + middle);

            if (rideSound != null)
                AudioSource.PlayClipAtPoint(rideSound, platform.position, 0.7f);
            float from = atTop ? top : bottom;
            float to = atTop ? bottom : top;
            for (float t = 0f; t < rideTime; t += Time.deltaTime)
            {
                SetHeight(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / rideTime)));
                control.MoveTo(platform.position + middle);
                Animate(animator, 0f);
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
