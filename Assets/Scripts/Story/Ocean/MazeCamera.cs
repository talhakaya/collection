using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // The labyrinth island's walls stand higher than the character's head, so the usual camera, low behind
    // them, shows walls and little of the plates. While the character is inside the maze this one hangs high
    // over them, a little to the south, and looks steeply down: the plates and the walls around are in view.
    [RequireComponent(typeof(CinemachineCamera))]
    public class MazeCamera : MonoBehaviour
    {
        [Tooltip("The maze: its origin is the middle of its floor.")]
        public Transform area;
        [Tooltip("Half the maze's width (m), past the walls a little: inside this the camera takes over.")]
        public float halfSize = 9.5f;
        [Tooltip("How high over the character the camera hangs (m), and how far south of them.")]
        public float above = 14f;
        public float back = 4f;
        public float smoothing = 5f;

        bool placed;
        CinemachineCamera view;

        void OnEnable()
        {
            placed = false;
            view = GetComponent<CinemachineCamera>();
            view.Priority = -1;
        }

        void LateUpdate()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null || area == null)
                return;
            Vector3 at = player.transform.position;
            Vector3 local = area.InverseTransformPoint(at);
            bool inside = Mathf.Abs(local.x) < halfSize && Mathf.Abs(local.z) < halfSize && Mathf.Abs(local.y) < 4f;
            view.Priority = inside ? 20 : -1;
            if (!inside)
            {
                placed = false;
                return;
            }
            Vector3 want = at + Vector3.up * above - area.forward * back;
            Quaternion look = Quaternion.LookRotation(at + Vector3.up * 0.5f - want, area.forward);
            if (!placed)
            {
                transform.SetPositionAndRotation(want, look);
                placed = true;
                return;
            }
            float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, want, t), Quaternion.Slerp(transform.rotation, look, t));
        }
    }
}
