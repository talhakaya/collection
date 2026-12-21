using System.Collections;
using UnityEngine;

namespace Collection.Story
{
    // The lid over the way out at the bottom of the flying island's shaft. Shut until the artifact down there has
    // been touched (its trigger's onActivate -> Open), whether or not its game was then won: the way down is
    // the puzzle, and once at the bottom there is no climbing back up. It slides away under the floor.
    //
    // Open from the start once it has been opened in this save slot (StoryMemory), or the artifact is won.
    public class ShaftHatch : MonoBehaviour
    {
        const string Memory = "flying island hatch";

        public OceanIsland island;
        [Tooltip("Where it slides to, opened (local, from where it is shut).")]
        public Vector3 openOffset = new Vector3(3.4f, -0.35f, 0f);
        public float openTime = 1.2f;
        public AudioClip openSound;

        Vector3 shut;
        bool open;

        void Awake()
        {
            shut = transform.localPosition;
        }

        void Start()
        {
            if (StoryMemory.Is(Memory, "open") || (island != null && island.Won))
            {
                open = true;
                transform.localPosition = shut + openOffset;
            }
        }

        // For the artifact's trigger.
        public void Open()
        {
            if (open)
                return;
            open = true;
            StoryMemory.Set(Memory, "open");
            StartCoroutine(Slide());
        }

        IEnumerator Slide()
        {
            if (openSound != null)
                AudioSource.PlayClipAtPoint(openSound, transform.position);
            // Down a little first, out of the floor, then away under it.
            Vector3 down = new Vector3(0f, openOffset.y, 0f);
            for (float t = 0f; t < openTime; t += Time.deltaTime)
            {
                float k = t / openTime;
                float drop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.3f));
                float slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.3f) / 0.7f));
                transform.localPosition = shut + down * drop + new Vector3(openOffset.x, 0f, openOffset.z) * slide;
                yield return null;
            }
            transform.localPosition = shut + openOffset;
        }
    }
}
