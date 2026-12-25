using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // Whatever is solid between the character and the camera is not drawn while it is, so the camera never
    // shows the inside of something, or loses the character behind it (the user found the follow camera inside
    // the flying island, from under it). Looked for both ways along the line, from the character's chest to the
    // camera and back, so that the camera being inside something counts too: from inside, only the faces seen
    // from there are hit.
    //
    // Only renderers on the colliders hit; nothing huge (the sea), nor the character. forceRenderingOff, which
    // nothing else uses, so it does not fight RoofFade or ShaftCamera over the shadows. Added to the main camera
    // by CameraMan.
    [DefaultExecutionOrder(1000)]
    public class SightLine : MonoBehaviour
    {
        [Tooltip("How thick the line is (m).")]
        public float radius = 0.25f;
        [Tooltip("Nothing bigger than this across (m) is hidden.")]
        public float largest = 120f;

        readonly HashSet<Renderer> hidden = new HashSet<Renderer>();
        readonly HashSet<Renderer> now = new HashSet<Renderer>();
        readonly RaycastHit[] hits = new RaycastHit[32];

        void OnDisable()
        {
            foreach (Renderer shown in hidden)
                if (shown != null)
                    shown.forceRenderingOff = false;
            hidden.Clear();
        }

        void LateUpdate()
        {
            now.Clear();
            PlayerMovement player = PlayerMovement.Current;
            if (player != null)
            {
                Vector3 chest = player.transform.position + Vector3.up * 1f;
                Vector3 eye = transform.position;
                Look(chest, eye, player.transform);
                Look(eye, chest, player.transform);
            }
            foreach (Renderer shown in hidden)
                if (shown != null && !now.Contains(shown))
                    shown.forceRenderingOff = false;
            foreach (Renderer shown in now)
                shown.forceRenderingOff = true;
            hidden.Clear();
            hidden.UnionWith(now);
        }

        void Look(Vector3 from, Vector3 to, Transform character)
        {
            Vector3 line = to - from;
            float length = line.magnitude;
            if (length < 0.1f)
                return;
            int count = Physics.SphereCastNonAlloc(from, radius, line / length, hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider solid = hits[i].collider;
                if (solid.transform.IsChildOf(character))
                    continue;
                if (!solid.TryGetComponent(out Renderer shown))
                    continue;
                if (shown.bounds.size.magnitude > largest)
                    continue;
                now.Add(shown);
            }
        }
    }
}
