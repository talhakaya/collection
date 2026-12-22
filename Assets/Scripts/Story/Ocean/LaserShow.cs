using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // The laser island's little moments, as an old adventure game's: each time a television comes on, the
    // character stands still and the camera goes to it (in front of its screen, whichever way that faces), then
    // over to the three signal lights by the artifact's plinth, where the next one goes from red to green. They
    // light in order, one, two, three, whichever television it was. After the third the artifact grows on its
    // plinth (OceanIsland.Solve) before the camera comes back.
    public class LaserShow : MonoBehaviour
    {
        public LaserGrid grid;
        public OceanIsland island;
        [Tooltip("The camera the moments are seen through: switched on for them, over the others.")]
        public CinemachineCamera view;
        [Tooltip("The signal lights, in the order they come on.")]
        public Renderer[] lights;
        public Light[] lightGlows;
        public Material lightOff;
        public Material lightOn;
        [Tooltip("Where the camera looks at the lights and the plinth from, and what at.")]
        public Transform lightsView;
        public Transform lightsLookAt;
        public AudioClip lightSound;

        [Header("Timing (s)")]
        public float move = 0.9f;
        public float atTelevision = 1.1f;
        public float beforeLight = 0.45f;
        public float afterLight = 0.9f;
        public float afterArtifact = 1.4f;

        int lit;
        readonly Queue<LaserTV> waiting = new Queue<LaserTV>();
        bool showing;

        void Start()
        {
            if (view != null)
                view.gameObject.SetActive(false);
            lit = island != null && island.SolvedBefore ? lights.Length : 0;
            for (int i = 0; i < lights.Length; i++)
                SetLight(i, i < lit);
        }

        void SetLight(int i, bool on)
        {
            if (lights[i] != null)
                lights[i].sharedMaterial = on ? lightOn : lightOff;
            if (lightGlows != null && i < lightGlows.Length && lightGlows[i] != null)
                lightGlows[i].enabled = on;
        }

        // For the grid: a television has just come on.
        public void SwitchedOn(LaserTV tv)
        {
            waiting.Enqueue(tv);
            if (!showing)
                StartCoroutine(Show());
        }

        IEnumerator Show()
        {
            showing = true;
            PlayerMovement player = PlayerMovement.Current;
            PlayerControl control = player != null ? PlayerControl.Of(player) : null;
            if (control != null)
            {
                control.Take(this);
                Animator animator = player.GetComponentInChildren<Animator>();
                if (animator != null)
                    foreach (string still in new[] { "VelX", "VelZ", "Speed", "Turn" })
                        animator.SetFloat(still, 0f);
                player.Velocity = Vector3.zero;
            }

            // From exactly where the game's camera is, so there is no jump into it.
            Transform eye = view.transform;
            Camera main = Camera.main;
            if (main != null)
                eye.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            view.Priority = 30;
            view.gameObject.SetActive(true);
            yield return null;

            while (waiting.Count > 0)
            {
                LaserTV tv = waiting.Dequeue();

                // The television, from in front of its screen and a little above and to one side.
                Vector3 screen = tv.ScreenPoint;
                Vector3 front = tv.transform.forward;
                Vector3 side = Vector3.Cross(Vector3.up, front);
                Vector3 from = screen + front * 4.2f + side * 1.2f + Vector3.up * 1.4f;
                yield return Move(eye, from, screen, move);
                yield return Wait(atTelevision);

                // The lights, and the next of them on.
                yield return Move(eye, lightsView.position, lightsLookAt.position, move);
                yield return Wait(beforeLight);
                if (lit < lights.Length)
                {
                    SetLight(lit, true);
                    if (lightSound != null)
                        AudioSource.PlayClipAtPoint(lightSound, lights[lit].transform.position);
                    StartCoroutine(Pop(lights[lit].transform));
                    lit++;
                }
                yield return Wait(afterLight);

                // All on: the artifact, on its plinth in the same view.
                if (lit >= lights.Length && island != null && !island.Solved)
                {
                    island.Solve();
                    yield return Wait(island.revealTime + afterArtifact);
                }
            }

            // Back to the game's camera (the brain moves there), and the character to the player.
            view.gameObject.SetActive(false);
            yield return Wait(0.6f);
            if (control != null)
                control.Release(this);
            showing = false;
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

        // A light coming on swells a little and settles.
        static IEnumerator Pop(Transform thing)
        {
            Vector3 size = thing.localScale;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                thing.localScale = size * (1f + 0.35f * Mathf.Sin(t / 0.35f * Mathf.PI));
                yield return null;
            }
            thing.localScale = size;
        }
    }
}
