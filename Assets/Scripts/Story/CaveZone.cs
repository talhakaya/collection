using UnityEngine;

namespace Collection.Story
{
    // A volume covering a cave's inside. Tells CameraMan when the character goes in and comes out.
    //
    // It looks at where the character is each frame, not at the physics engine's reports of entering and leaving:
    // those come from the character's own collider, which is switched off while the character is a ragdoll or is
    // riding something, and a cave gone into or out of in that state was never noticed (the view then stayed the
    // cave's, dark, out in the open).
    [RequireComponent(typeof(BoxCollider))]
    public class CaveZone : MonoBehaviour
    {
        [Tooltip("Switched on only while the character is inside: the cave's own lights, which would otherwise light the ground outside its walls.")]
        public GameObject onlyInside;
        [Tooltip("Switched off while the character is inside: things the cave view would otherwise draw over or around it, as a house on this one's roof, or the house under this one.")]
        public GameObject[] hiddenInside;
        [Tooltip("A soft house whose outline the character must also be inside (the box alone would take in the bits outside a house that is not a rectangle).")]
        public SoftHouse shape;

        BoxCollider box;
        bool inside;

        void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
        }

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            if (onlyInside != null)
                onlyInside.SetActive(false);
        }

        void Update()
        {
            PlayerMovement movement = PlayerMovement.Current;
            if (movement == null)
                return;
            Transform player = movement.transform;

            // In the box's own space, where it is a plain box about its centre.
            Vector3 at = transform.InverseTransformPoint(player.position) - box.center;
            Vector3 half = box.size * 0.5f;
            bool now = Mathf.Abs(at.x) <= half.x && Mathf.Abs(at.y) <= half.y && Mathf.Abs(at.z) <= half.z;
            if (now && shape != null)
                now = shape.Contains(shape.transform.InverseTransformPoint(player.position));
            if (now == inside)
                return;
            inside = now;
            if (onlyInside != null)
                onlyInside.SetActive(inside);
            Hide(inside);
            if (inside)
                Main.inst.camera.EnterCave();
            else
                Main.inst.camera.ExitCave();
        }

        void OnDisable()
        {
            if (inside && Main.inst != null && Main.inst.camera != null)
                Main.inst.camera.ExitCave();
            if (onlyInside != null)
                onlyInside.SetActive(false);
            if (inside)
                Hide(false);
            inside = false;
        }

        void Hide(bool hidden)
        {
            if (hiddenInside == null)
                return;
            foreach (GameObject thing in hiddenInside)
                if (thing != null)
                    thing.SetActive(!hidden);
        }
    }
}
