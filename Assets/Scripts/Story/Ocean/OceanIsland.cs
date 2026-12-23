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
    //   puzzle), then comes up out of the ground (or grows, `revealGrowing`). Solving is kept in the slot, so the
    //   puzzle stays done and the artifact out after its game is left unwon; once won it follows the character
    //   as any artifact does.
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
        [Tooltip("It grows where it is instead of coming up out of the ground.")]
        public bool revealGrowing;
        public AudioClip solvedSound;

        QuestTarget target;

        public bool Solved { get; private set; }
        public bool Won => artifact != null && artifact.Won;
        // Solved before, in this slot, or its artifact won: the puzzle is shown done and the artifact out (for
        // the puzzles as they start, so that leaving the game unwon does not set the puzzle again).
        public bool SolvedBefore => Won || (artifact != null && StoryMemory.Is(SolvedMemory, "yes"));
        string SolvedMemory => artifact.id + " island solved";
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
            Solved = SolvedBefore;
            if (hideArtifact && !Solved && artifact != null)
                artifact.gameObject.SetActive(false);
        }

        void Update()
        {
            target.pointed = ArrowsOn && !Won && !PlayerOn;
        }

        // The islands are pointed to only from a while after the raft was first got onto (Raft), so that the
        // sea is first had to oneself; kept in the slot from then on.
        public const string ArrowsMemory = "ocean islands pointed";
        public static bool ArrowsOn => StoryMemory.Is(ArrowsMemory, "yes");

        // For the island's puzzle, once it is done.
        public void Solve()
        {
            if (Solved)
                return;
            Solved = true;
            if (artifact != null)
                StoryMemory.Set(SolvedMemory, "yes");
            if (solvedSound != null)
                AudioSource.PlayClipAtPoint(solvedSound, artifact != null ? artifact.transform.position : transform.position);
            if (hideArtifact && artifact != null && !artifact.Won)
            {
                // Watched, if the island has its moments (IslandMoments); otherwise just coming out.
                if (TryGetComponent(out IslandMoments moments) && moments.showReveal && moments.view != null)
                    moments.ShowReveal();
                else
                    StartCoroutine(Reveal());
            }
        }

        // The artifact coming out (for IslandMoments to watch).
        public IEnumerator Reveal()
        {
            Transform thing = artifact.transform;
            if (revealGrowing)
            {
                Vector3 size = thing.localScale;
                thing.localScale = size * 0.01f;
                artifact.gameObject.SetActive(true);
                for (float t = 0f; t < revealTime; t += Time.deltaTime)
                {
                    // Up a little past its size, and back.
                    float k = t / revealTime;
                    float grown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.75f)) + 0.15f * Mathf.Sin(Mathf.Clamp01((k - 0.5f) / 0.5f) * Mathf.PI);
                    thing.localScale = size * Mathf.Max(0.01f, grown);
                    yield return null;
                }
                thing.localScale = size;
                yield break;
            }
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
