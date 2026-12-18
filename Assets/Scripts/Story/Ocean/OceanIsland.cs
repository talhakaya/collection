using System.Collections;
using UnityEngine;

namespace Collection.Story
{
    // One of the ocean's five islands, each a little puzzle that leads to its artifact.
    //
    //   Pointed to (its QuestTarget, in the artifacts' colour) while its artifact is not won and the character is
    //   not on it (further than `radius` from this object). Free order: all five are pointed to at once.
    //
    //   `hideArtifact`: the artifact is not there until the puzzle is solved (Solve, called by the island's
    //   puzzle), then comes up out of `revealFrom` with a little light. Once won it follows the character as any
    //   artifact does, so solving is never asked for again.
    [RequireComponent(typeof(QuestTarget))]
    public class OceanIsland : MonoBehaviour
    {
        public Artifact artifact;
        [Tooltip("Further than this from the island's middle (m): not on it.")]
        public float radius = 26f;
        [Tooltip("The artifact is away until Solve.")]
        public bool hideArtifact = true;
        [Tooltip("How far under its place the artifact starts when it comes up (m), and how long it takes (s).")]
        public float revealDepth = 1.5f;
        public float revealTime = 1.6f;
        public AudioClip solvedSound;

        QuestTarget target;

        public bool Solved { get; private set; }
        public bool Won => artifact != null && artifact.Won;
        public bool PlayerOn
        {
            get
            {
                PlayerMovement player = PlayerMovement.Current;
                if (player == null)
                    return false;
                Vector3 off = player.transform.position - transform.position;
                off.y = 0f;
                return off.magnitude < radius;
            }
        }

        void Awake()
        {
            target = GetComponent<QuestTarget>();
        }

        void Start()
        {
            // The islands are pointed to, not their artifacts (some of which are out of sight until solved).
            StoryDirector director = FindFirstObjectByType<StoryDirector>();
            if (director != null)
                director.pointToArtifacts = false;
            Solved = Won;
            if (hideArtifact && !Solved && artifact != null)
                artifact.gameObject.SetActive(false);
        }

        void Update()
        {
            target.pointed = !Won && !PlayerOn;
        }

        // For the island's puzzle, once it is done.
        public void Solve()
        {
            if (Solved)
                return;
            Solved = true;
            if (solvedSound != null)
                AudioSource.PlayClipAtPoint(solvedSound, artifact != null ? artifact.transform.position : transform.position);
            if (hideArtifact && artifact != null && !artifact.Won)
                StartCoroutine(Reveal());
        }

        IEnumerator Reveal()
        {
            Transform thing = artifact.transform;
            Vector3 place = thing.position;
            thing.position = place + Vector3.down * revealDepth;
            artifact.gameObject.SetActive(true);
            for (float t = 0f; t < revealTime; t += Time.deltaTime)
            {
                thing.position = Vector3.Lerp(place + Vector3.down * revealDepth, place, Mathf.SmoothStep(0f, 1f, t / revealTime));
                yield return null;
            }
            thing.position = place;
        }
    }
}
