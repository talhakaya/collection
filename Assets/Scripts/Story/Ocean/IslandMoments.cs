using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // An ocean island's two moments, so the player always knows why they are there (the user's ask):
    //
    //   Arriving: the first time the character sets foot on the island (within `arriveRadius` of its middle,
    //   out of the water), it stands still and the camera goes over to where the artifact is, or will be
    //   (`spot`); there the artifact, unseen, speaks (`voice`, its Yarn node): solve this and you'll find me.
    //   Once per slot.
    //
    //   Solved: the camera goes to the artifact and watches it come up (or grow), as on the laser island
    //   (OceanIsland.Solve calls ShowReveal). The laser island shows its own (LaserShow): `showReveal` off there.
    [RequireComponent(typeof(OceanIsland))]
    public class IslandMoments : MonoBehaviour
    {
        [Tooltip("The camera the moments are seen through: switched on for them, over the others.")]
        public CinemachineCamera view;
        [Tooltip("The artifact speaking, unseen: an NPCTrigger with its conversation, no collider.")]
        public NPCTrigger voice;
        [Tooltip("What the camera looks at while it speaks: where the artifact is or will be.")]
        public Transform spot;
        [Tooltip("This near the island's middle (m), out of the water: arrived.")]
        public float arriveRadius = 20f;
        public bool showReveal = true;

        [Header("Framing (m)")]
        public float viewDistance = 8f;
        public float viewHeight = 4.5f;

        [Header("Timing (s)")]
        public float move = 1.1f;
        public float beforeTalk = 0.4f;
        public float afterArtifact = 1.4f;

        OceanIsland island;
        bool busy;
        PlayerMovement player;
        PlayerControl control;

        string GreetedMemory => island.artifact.id + " island greeted";

        void Awake()
        {
            island = GetComponent<OceanIsland>();
        }

        void Start()
        {
            if (view != null)
                view.gameObject.SetActive(false);
        }

        void Update()
        {
            if (busy || island.artifact == null || island.SolvedBefore || voice == null || StoryMemory.Is(GreetedMemory, "yes"))
                return;
            PlayerMovement current = PlayerMovement.Current;
            if (current == null || Swimming.Now)
                return;
            Vector3 off = current.transform.position - transform.position;
            off.y = 0f;
            if (off.magnitude > arriveRadius)
                return;
            if (!PlayerControl.Of(current).Free || Main.inst.dialogue.IsTalking())
                return;
            StartCoroutine(Arrive());
        }

        IEnumerator Arrive()
        {
            busy = true;
            StoryMemory.Set(GreetedMemory, "yes");
            yield return Begin();
            Vector3 look = spot != null ? spot.position : island.artifact.transform.position;
            yield return Move(view.transform, ViewOf(look), look, move);
            yield return Wait(beforeTalk);
            Main.inst.dialogue.StartDialogue(voice);
            yield return null;
            while (Main.inst.dialogue.IsTalking())
                yield return null;
            yield return End();
        }

        // For OceanIsland.Solve: the artifact coming out, watched.
        public void ShowReveal()
        {
            StartCoroutine(Reveal());
        }

        IEnumerator Reveal()
        {
            while (busy)
                yield return null;
            busy = true;
            yield return Begin();
            Vector3 look = island.artifact.transform.position;
            yield return Move(view.transform, ViewOf(look, 0.8f), look, move);
            yield return Wait(0.3f);
            yield return island.Reveal();
            yield return Wait(afterArtifact);
            yield return End();
        }

        // Any other moment the island's puzzle has (the labyrinth's walls moving): the camera goes to `eye`,
        // looking at `look`, `during` is run there, then `say` is spoken, if any, and back to the game.
        public IEnumerator Cutscene(Vector3 eye, Vector3 look, IEnumerator during, NPCTrigger say)
        {
            while (busy)
                yield return null;
            busy = true;
            yield return Begin();
            yield return Move(view.transform, eye, look, move * 1.5f);
            yield return Wait(0.3f);
            if (during != null)
                yield return during;
            if (say != null)
            {
                Main.inst.dialogue.StartDialogue(say);
                yield return null;
                while (Main.inst.dialogue.IsTalking())
                    yield return null;
            }
            yield return End();
        }

        // Where to see a place from: on the character's side of it, back and up.
        Vector3 ViewOf(Vector3 look, float nearer = 1f)
        {
            Vector3 toPlayer = player != null ? player.transform.position - look : -transform.forward;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.5f)
                toPlayer = -transform.forward;
            return look + toPlayer.normalized * (viewDistance * nearer) + Vector3.up * (viewHeight * nearer);
        }

        // The character still, and the camera taken over from exactly where the game's is (no jump into it).
        IEnumerator Begin()
        {
            player = PlayerMovement.Current;
            control = player != null ? PlayerControl.Of(player) : null;
            if (control != null)
            {
                control.Take(this);
                Animator animator = player.GetComponentInChildren<Animator>();
                if (animator != null)
                    foreach (string still in new[] { "VelX", "VelZ", "Speed", "Turn" })
                        animator.SetFloat(still, 0f);
                player.Velocity = Vector3.zero;
            }
            Camera main = Camera.main;
            if (main != null)
                view.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            view.Priority = 30;
            view.gameObject.SetActive(true);
            yield return null;
        }

        // Back to the game's camera (the brain blends there), and the character to the player.
        IEnumerator End()
        {
            view.gameObject.SetActive(false);
            yield return Wait(0.6f);
            if (control != null)
                control.Release(this);
            busy = false;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
                yield return null;
        }

        static IEnumerator Move(Transform eye, Vector3 to, Vector3 lookAt, float time)
        {
            Vector3 fromPlace = eye.position;
            Quaternion fromTurn = eye.rotation;
            Quaternion toTurn = Quaternion.LookRotation(lookAt - to);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / time);
                eye.SetPositionAndRotation(Vector3.Lerp(fromPlace, to, k), Quaternion.Slerp(fromTurn, toTurn, k));
                yield return null;
            }
            eye.SetPositionAndRotation(to, toTurn);
        }
    }
}
