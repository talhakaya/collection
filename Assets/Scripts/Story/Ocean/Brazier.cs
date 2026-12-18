using UnityEngine;

namespace Collection.Story
{
    // A brazier on the storm island: cold until the torch (StormTorch) is held to it, then burning for good,
    // under its own little roof so the rain cannot put it out; the torch can be lit from it again.
    public class Brazier : MonoBehaviour
    {
        public Fire fire;
        public AudioClip lightSound;

        public bool Lit { get; private set; }
        public Vector3 FirePoint => fire != null ? fire.transform.position : transform.position;

        void Start()
        {
            if (!Lit && fire != null)
            {
                fire.strength = 0f;
                fire.PutOut();
            }
        }

        public void Light(bool withSound)
        {
            if (Lit)
                return;
            Lit = true;
            if (fire != null)
                fire.Light();
            if (withSound && lightSound != null)
                AudioSource.PlayClipAtPoint(lightSound, FirePoint);
        }
    }
}
