using UnityEngine;

namespace Collection.Story
{
    // A roof that is not drawn while the character stands under it (its shadow still is), so that the camera,
    // which looks down from above, does not lose the character under it: the storm island's shelters and
    // canopies, the cat pen's roof.
    [RequireComponent(typeof(Renderer))]
    public class RoofFade : MonoBehaviour
    {
        [Tooltip("How far past the roof's edges still counts as under it (m).")]
        public float margin = 0.4f;

        Renderer shown;

        void Awake()
        {
            shown = GetComponent<Renderer>();
        }

        void LateUpdate()
        {
            PlayerMovement player = PlayerMovement.Current;
            bool under = false;
            if (player != null)
            {
                Vector3 at = player.transform.position;
                Bounds bounds = shown.bounds;
                under = at.y < bounds.max.y && at.x > bounds.min.x - margin && at.x < bounds.max.x + margin
                    && at.z > bounds.min.z - margin && at.z < bounds.max.z + margin;
            }
            shown.shadowCastingMode = under ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }
}
