using UnityEngine;
using UnityEngine.AI;

namespace Collection.Story
{
    // One of the village's people at night, after the character (FieldStory's chase). Where it stands in the scene
    // is where it waits; once the chase is on and `delay` seconds have gone, it comes after the character as soon
    // as the character is within `notices` metres, and does not give up. It runs a little slower than the
    // character sprints. It does not follow into the place the story keeps safe (the lone house), and stands
    // still while anything is being said.
    //
    // Reaching the character is FieldStory's to deal with (Touched). It finds its way round the houses on the
    // field's navigation mesh (a NavMeshAgent, added here if it has none).
    [RequireComponent(typeof(NavMeshAgent))]
    public class Chaser : MonoBehaviour
    {
        [Tooltip("Seconds after the chase starts before this one joins in (the elder's head start for the player).")]
        public float delay;
        [Tooltip("How near the character has to come for this one to notice it (m).")]
        public float notices = 12f;
        [Tooltip("How fast it runs (m/s). The character sprints at 5.72.")]
        public float speed = 5.2f;
        [Tooltip("How near it has to get to the character to have caught it (m).")]
        public float reach = 1f;
        public Animator animator;

        [System.NonSerialized] public FieldStory story;

        static readonly int VelZParam = Animator.StringToHash("VelZ");
        static readonly int SpeedParam = Animator.StringToHash("Speed");

        NavMeshAgent agent;
        Vector3 home;
        Quaternion homeTurn;
        bool chasing;
        float nextPath;

        public bool Chasing => chasing;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.speed = speed;
            agent.acceleration = 24f;
            agent.angularSpeed = 720f;
            agent.stoppingDistance = reach * 0.5f;
            agent.autoBraking = false;
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (animator != null)
                animator.applyRootMotion = false;
            home = transform.position;
            homeTurn = transform.rotation;
        }

        // Back where it waits, not after anyone (the chase starting over).
        public void GoHome()
        {
            chasing = false;
            if (agent.isOnNavMesh)
            {
                agent.ResetPath();
                agent.Warp(home);
            }
            else
            {
                transform.position = home;
            }
            transform.rotation = homeTurn;
        }

        // The navigation area villagers never set foot in: the ground in and around the lone house (a
        // NavMeshModifierVolume there marks it). Only the chasers keep out; anything else walks it.
        public const string KeepOutArea = "Villagers Keep Out";

        void Start()
        {
            int keepOut = UnityEngine.AI.NavMesh.GetAreaFromName(KeepOutArea);
            if (keepOut >= 0)
                agent.areaMask &= ~(1 << keepOut);
        }

        void Update()
        {
            float moving = 0f;
            PlayerMovement player = PlayerMovement.Current;
            bool free = story != null && story.Chasing && player != null && agent.isOnNavMesh
                && Time.time >= story.ChaseStartedAt + delay && !Main.inst.dialogue.IsTalking();
            if (free)
            {
                Vector3 at = player.transform.position;
                Vector3 flat = at - transform.position;
                flat.y = 0f;
                if (!chasing && flat.magnitude <= notices)
                    chasing = true;
                if (chasing && !story.Safe(at))
                {
                    agent.isStopped = false;
                    if (Time.time >= nextPath)
                    {
                        nextPath = Time.time + 0.2f;
                        // Where the character stands may be ground they keep out of (by the lone house): then as
                        // near as they can get, at its edge.
                        Vector3 to = at;
                        if (NavMesh.SamplePosition(at, out NavMeshHit near, 12f, agent.areaMask))
                            to = near.position;
                        agent.SetDestination(to);
                    }
                    if (flat.magnitude <= reach && Mathf.Abs(at.y - transform.position.y) < 2f)
                        story.Touched(this);
                }
                else if (agent.hasPath)
                {
                    agent.isStopped = true;
                    agent.ResetPath();
                }
                moving = agent.velocity.magnitude;
            }
            else if (agent.isOnNavMesh && agent.hasPath)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            if (animator != null)
            {
                animator.SetFloat(VelZParam, moving, 0.1f, Time.deltaTime);
                animator.SetFloat(SpeedParam, moving, 0.1f, Time.deltaTime);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, notices);
        }
    }
}
