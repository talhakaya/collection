using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // A view for being called from afar (the elder from his roof): from just behind the character's shoulder, up
    // at whoever is calling (`subject`), narrower the further off they are, so that they are seen. The character
    // is turned toward them. On the NPCTrigger's object; on while its conversation is.
    [RequireComponent(typeof(NPCTrigger))]
    public class LookUpAtCamera : MonoBehaviour
    {
        public Transform subject;
        [Tooltip("The height on the subject that is looked at (m above its place).")]
        public float subjectHeight = 1.5f;
        [Tooltip("How far behind the character, to the side and above its place the view is (m).")]
        public float behind = 2.2f;
        public float side = 0.7f;
        public float above = 1.9f;
        [Tooltip("About how much of the picture's height the subject is to fill.")]
        [Range(0.05f, 0.6f)] public float fill = 0.22f;
        public float widest = 50f, narrowest = 12f;
        public int priority = 40;

        GameObject view;

        void Awake()
        {
            NPCTrigger trigger = GetComponent<NPCTrigger>();
            trigger.onConversationStart.AddListener(Show);
            trigger.onConversationEnd.AddListener(Hide);
        }

        public void Show()
        {
            PlayerMovement movement = PlayerMovement.Current;
            if (movement == null || subject == null)
                return;
            Transform player = movement.transform;
            Vector3 target = subject.position + Vector3.up * subjectHeight;
            Vector3 way = Vector3.ProjectOnPlane(target - player.position, Vector3.up);
            if (way.sqrMagnitude < 0.0001f)
                way = player.forward;
            way.Normalize();
            player.rotation = Quaternion.LookRotation(way, Vector3.up);
            // And the one calling turned to the character.
            subject.rotation = Quaternion.LookRotation(-way, Vector3.up);

            Vector3 across = Vector3.Cross(Vector3.up, way);
            Vector3 from = player.position - way * behind + across * side + Vector3.up * (above - 1f);
            float distance = Vector3.Distance(from, target);
            // The subject (about two metres) filling `fill` of the picture's height.
            float fov = 2f * Mathf.Atan(2f / fill * 0.5f / Mathf.Max(1f, distance)) * Mathf.Rad2Deg;

            if (view == null)
            {
                view = new GameObject("CM Look Up Camera");
                view.SetActive(false);
                var made = view.AddComponent<CinemachineCamera>();
                made.Priority = new PrioritySettings { Enabled = true, Value = priority };
            }
            var camera = view.GetComponent<CinemachineCamera>();
            LensSettings lens = camera.Lens;
            lens.FieldOfView = Mathf.Clamp(fov, narrowest, widest);
            camera.Lens = lens;
            view.transform.SetPositionAndRotation(from, Quaternion.LookRotation(target - from, Vector3.up));
            view.SetActive(true);
        }

        public void Hide()
        {
            if (view != null)
                view.SetActive(false);
        }

        void OnDestroy()
        {
            if (view != null)
                Destroy(view);
        }
    }
}
