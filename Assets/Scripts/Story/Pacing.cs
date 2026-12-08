using UnityEngine;

namespace Collection.Story
{
    // A character walking to and fro along a line (the cave guy): `reach` metres each way from where it stands,
    // along its own left and right, stopping at each end for a moment before turning back. Walks with the
    // Locomotion controller's parameters, as FieldArrival's helper does.
    //
    // While its conversation (an NPCTrigger on it or under it) is on, it stops and turns to the character; after,
    // it carries on.
    public class Pacing : MonoBehaviour
    {
        [Tooltip("How far each way it walks from where it starts (m).")]
        public float reach = 3.5f;
        public float speed = 1.3f;
        [Tooltip("Seconds it stands at each end.")]
        public float pause = 1.6f;
        [Tooltip("Degrees a second it turns.")]
        public float turnSpeed = 300f;

        static readonly int VelZParam = Animator.StringToHash("VelZ");
        static readonly int SpeedParam = Animator.StringToHash("Speed");

        Animator animator;
        Vector3 middle, along;
        float side = 1f, waited;
        bool talking;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            middle = transform.position;
            along = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            foreach (NPCTrigger trigger in GetComponentsInChildren<NPCTrigger>(true))
            {
                trigger.onConversationStart.AddListener(() => talking = true);
                trigger.onConversationEnd.AddListener(() => talking = false);
            }
        }

        void Update()
        {
            float moving = 0f;
            if (talking)
            {
                PlayerMovement player = PlayerMovement.Current;
                if (player != null)
                    Face(player.transform.position - transform.position);
            }
            else
            {
                Vector3 end = middle + along * (reach * side);
                Vector3 off = end - transform.position;
                off.y = 0f;
                if (off.magnitude < 0.05f)
                {
                    // At the end: a moment, then back.
                    waited += Time.deltaTime;
                    if (waited >= pause)
                    {
                        waited = 0f;
                        side = -side;
                    }
                }
                else
                {
                    // Turned toward where it is going before it sets off.
                    bool facing = Face(off);
                    if (facing)
                    {
                        transform.position += off.normalized * Mathf.Min(speed * Time.deltaTime, off.magnitude);
                        moving = speed;
                    }
                }
            }

            if (animator != null)
            {
                animator.SetFloat(VelZParam, moving, 0.15f, Time.deltaTime);
                animator.SetFloat(SpeedParam, moving, 0.15f, Time.deltaTime);
            }
        }

        // Turns toward a way; whether it is (nearly) facing it.
        bool Face(Vector3 way)
        {
            way.y = 0f;
            if (way.sqrMagnitude < 0.0001f)
                return true;
            Quaternion to = Quaternion.LookRotation(way.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, to, turnSpeed * Time.deltaTime);
            return Quaternion.Angle(transform.rotation, to) < 20f;
        }

        void OnDrawGizmosSelected()
        {
            Vector3 from = Application.isPlaying ? middle : transform.position;
            Vector3 dir = Application.isPlaying ? along : Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(from - dir * reach, from + dir * reach);
        }
    }
}
