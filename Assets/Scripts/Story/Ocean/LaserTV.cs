using UnityEngine;

namespace Collection.Story
{
    // An old television at the edge of the laser island (LaserGrid): dark until the beam reaches it, then on for
    // good, its screen showing static (the TV Noise material) and a little light.
    public class LaserTV : MonoBehaviour
    {
        [Tooltip("The cell just outside the square that it stands in.")]
        public Vector2Int cell;
        public Renderer screen;
        public Material off;
        public Material on;
        public Light glow;
        public AudioClip switchOnSound;

        public bool On { get; private set; }
        public Vector3 ScreenPoint => screen != null ? screen.bounds.center : transform.position + Vector3.up;

        void Awake()
        {
            if (screen != null && off != null)
                screen.sharedMaterial = off;
            if (glow != null)
                glow.enabled = false;
        }

        public void SwitchOn(bool withSound)
        {
            if (On)
                return;
            On = true;
            if (screen != null && on != null)
                screen.sharedMaterial = on;
            if (glow != null)
                glow.enabled = true;
            if (withSound && switchOnSound != null)
                AudioSource.PlayClipAtPoint(switchOnSound, transform.position);
        }
    }
}
