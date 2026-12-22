using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // The pen on the cat island. A cat that comes inside (the box `inside`, in this object's space) is caught:
    // it goes to a spot of its own in the pen and sits there for good. Every cat in: the island is solved.
    // With the island's artifact won, the cats are in their spots from the start.
    //
    // A cat carried here is put down with `putTrigger` (PutIn), shown only while one is carried. Each spot has a
    // pad, red until a cat sits on it, then green (the laser island's signal colours).
    public class CatPen : MonoBehaviour
    {
        public OceanIsland island;
        public List<Cat> cats = new List<Cat>();
        public Vector3 insideCentre = new Vector3(0f, 0.5f, 0f);
        public Vector3 insideSize = new Vector3(3f, 2f, 3f);
        [Tooltip("Where caught cats sit, one each, in this object's space.")]
        public List<Vector3> spots = new List<Vector3>();
        public AudioClip caughtSound;
        public NPCTrigger putTrigger;
        [Tooltip("One per spot, in the same order.")]
        public List<Renderer> pads = new List<Renderer>();
        public Material padOff, padOn;

        // The cat being carried, if one is (set by it).
        [System.NonSerialized] public Cat Carried;

        int caught;

        void Awake()
        {
            foreach (Cat cat in cats)
                if (cat != null)
                    cat.pen = this;
        }

        // Whether a place is in the pen, or within `margin` of it (m).
        public bool Contains(Vector3 place, float margin = 0f)
        {
            Vector3 local = transform.InverseTransformPoint(place) - insideCentre;
            return Mathf.Abs(local.x) <= insideSize.x * 0.5f + margin && Mathf.Abs(local.z) <= insideSize.z * 0.5f + margin;
        }

        void Start()
        {
            if (island != null && island.SolvedBefore)
                foreach (Cat cat in cats)
                {
                    SetPad(caught, true);
                    cat.SitAt(transform.TransformPoint(spots[caught++ % spots.Count]));
                }
        }

        void SetPad(int i, bool on)
        {
            if (i >= 0 && i < pads.Count && pads[i] != null)
                pads[i].sharedMaterial = on ? padOn : padOff;
        }

        // For the put trigger: the carried cat down onto the next spot.
        public void PutIn()
        {
            if (Carried == null)
                return;
            Cat cat = Carried;
            cat.PutDown(transform.TransformPoint(spots[caught % Mathf.Max(1, spots.Count)]));
            Count(cat);
        }

        void Count(Cat cat)
        {
            SetPad(caught, true);
            caught++;
            if (caughtSound != null)
                AudioSource.PlayClipAtPoint(caughtSound, cat.transform.position, 0.7f);
            if (island != null && caught >= cats.Count)
                island.Solve();
        }

        void Update()
        {
            if (putTrigger != null && putTrigger.gameObject.activeSelf != (Carried != null))
                putTrigger.gameObject.SetActive(Carried != null);
            foreach (Cat cat in cats)
            {
                // Herded in on foot also counts.
                if (cat == null || cat.Caught || cat.Carried)
                    continue;
                if (!Contains(cat.transform.position))
                    continue;
                cat.Catch(transform.TransformPoint(spots[caught % Mathf.Max(1, spots.Count)]));
                Count(cat);
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.25f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(insideCentre, insideSize);
        }
    }
}
