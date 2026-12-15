using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // A close view for a conversation: the character and whoever it talks to (`subject`), side by side and both in
    // the picture, from low down and near. On the NPCTrigger's object; it comes on as the conversation starts and
    // goes as it ends, the Cinemachine brain blending in and out of it.
    //
    // The view is worked out as the conversation starts, from where the two are: across the line between them,
    // on the side the game's camera was on (so the picture does not flip over), turned round a little toward the
    // character's front (`toCharacter`) so that its face is seen more than its side. It is as near as it can be
    // with all of both of them and a margin round them in the picture, above the dialogue box; and higher, if the
    // land would be in the way. The artifacts' glows fade out while it is on: so near, they would fog it.
    //
    // The character is turned to face the subject. The tilt-shift blur is off while it is on: at this distance it
    // would blur the two of them.
    //
    // Or, with faceCloseUp, right in front of the subject's face instead (the cave guy's, a drawn mask): its head
    // filling the picture above the dialogue box, following the head as it moves and turns. The character is
    // hidden meanwhile: standing that near, it would be between the camera and the face.
    [RequireComponent(typeof(NPCTrigger))]
    public class TalkCamera : MonoBehaviour
    {
        [Tooltip("Who the character talks to: the middle of what is seen of it. Empty: this object.")]
        public Transform subject;
        public float fieldOfView = 40f;
        [Tooltip("How far the view looks down (degrees).")]
        public float pitch = 12f;
        [Tooltip("How far round toward the character's front from straight across (degrees).")]
        public float toCharacter = 45f;
        [Tooltip("Room round the two of them, a share of the picture on each side: more for further out.")]
        [Range(0f, 0.45f)] public float margin = 0.1f;
        public int priority = 40;
        public bool turnCharacter = true;

        [Tooltip("Where the top of the dialogue box is on the screen: -1 the bottom, 1 the top. The two are framed above it.")]
        public float clearBelow = -0.45f;

        [Header("Face close-up")]
        [Tooltip("Straight in front of the subject's face (its CharacterAppearance's head), not the two side by side.")]
        public bool faceCloseUp;
        [Tooltip("How much of the picture above the dialogue box the head fills, up and down.")]
        [Range(0.3f, 2.5f)] public float faceFill = 1.5f;

        static readonly int TiltShiftDisabledId = Shader.PropertyToID("_TiltShiftDisabled");
        static readonly int GlowHiddenId = Shader.PropertyToID("_GlowHidden");

        GameObject view;
        bool showing;
        Transform face, faceBody;
        Vector3 faceFrom, faceVelocity;
        readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
        float glowHidden, lastGlow = -1f;

        void Awake()
        {
            NPCTrigger trigger = GetComponent<NPCTrigger>();
            trigger.onConversationStart.AddListener(Show);
            trigger.onConversationEnd.AddListener(Hide);
        }

        public void Show()
        {
            PlayerMovement movement = PlayerMovement.Current;
            if (movement == null)
                return;
            Transform player = movement.transform;
            Transform them = subject != null ? subject : transform;
            face = null;
            if (faceCloseUp)
            {
                CharacterAppearance appearance = them.GetComponentInParent<CharacterAppearance>();
                if (appearance == null)
                    appearance = them.GetComponentInChildren<CharacterAppearance>();
                if (appearance != null)
                {
                    face = appearance.HeadPart;
                    faceBody = appearance.transform;
                }
            }

            Vector3 between = Vector3.ProjectOnPlane(them.position - player.position, Vector3.up);
            if (between.sqrMagnitude < 0.0001f)
                between = player.forward;
            between.Normalize();
            if (turnCharacter)
                player.rotation = Quaternion.LookRotation(between, Vector3.up);

            // What has to be in the picture: all of both of them.
            Bounds both = Seen(player);
            both.Encapsulate(Seen(them));
            Vector3 middle = both.center;

            // Across, on the game camera's side, and round toward the character's front.
            Vector3 across = Vector3.Cross(Vector3.up, between);
            Camera main = Camera.main;
            float side = main != null && Vector3.Dot(main.transform.position - middle, across) < 0f ? -1f : 1f;

            float aspect = main != null ? main.aspect : 16f / 9f;
            float tanHigh = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            // The picture above the dialogue box: from `clearBelow` (the box's top, -1 the bottom of the screen
            // and 1 the top) to near the top. The view is tipped down so that the two are in the middle of it.
            float top = 0.92f, bottom = clearBelow;
            float shift = Mathf.Atan(tanHigh * (top + bottom) * 0.5f) * Mathf.Rad2Deg;
            float usableHigh = tanHigh * (top - bottom) * 0.5f;
            float usableWide = tanHigh * aspect * 0.92f;

            // The first view that neither the land nor a wall is in the way of: on the game camera's side, round
            // toward the character's front, then less round, then more, then the same on the other side. None
            // clear (in a small room, say): the first, brought in to just this side of what is in the way.
            Vector3 from = middle;
            Quaternion facing = Quaternion.identity;
            bool found = false;
            Vector3 firstFrom = middle;
            Quaternion firstFacing = Quaternion.identity;
            float[] turns = { toCharacter, toCharacter * 0.4f, toCharacter * 1.6f, 0f };
            foreach (float onSide in new[] { side, -side })
            {
                foreach (float turn in turns)
                {
                    Vector3 out_ = Quaternion.AngleAxis(-onSide * turn, Vector3.up) * (across * onSide);
                    for (float down = pitch; down <= 70f; down += 5f)
                    {
                        Vector3 back = Quaternion.AngleAxis(down, Vector3.Cross(out_, Vector3.up)) * out_;
                        Quaternion look = Quaternion.LookRotation(-back, Vector3.up);
                        // Far enough for every corner of both to be in the picture, with the margin.
                        float distance = 0f;
                        foreach (Vector3 corner in Corners(both))
                        {
                            Vector3 local = Quaternion.Inverse(look) * (corner - middle);
                            distance = Mathf.Max(distance,
                                Mathf.Abs(local.x) / (usableWide * (1f - margin)) - local.z,
                                Mathf.Abs(local.y) / (usableHigh * (1f - margin)) - local.z);
                        }
                        from = middle + back * distance;
                        facing = look * Quaternion.Euler(shift, 0f, 0f);
                        if (!Clear(middle, from))
                            continue;
                        if (firstFrom == middle)
                        {
                            firstFrom = from;
                            firstFacing = facing;
                        }
                        if (Unblocked(middle, from, player, them, out _))
                        {
                            found = true;
                            break;
                        }
                        // Higher only gets round the land, not round a wall.
                        break;
                    }
                    if (found)
                        break;
                }
                if (found)
                    break;
            }
            if (!found && firstFrom != middle)
            {
                from = firstFrom;
                facing = firstFacing;
                if (!Unblocked(middle, from, player, them, out float reach))
                    from = middle + (from - middle).normalized * Mathf.Max(0.5f, reach - 0.3f);
            }

            if (face != null)
            {
                MakeView();
                PlaceOnFace(true);
                hidden.Clear();
                foreach (Renderer part in player.GetComponentsInChildren<Renderer>())
                    if (part.enabled)
                    {
                        part.enabled = false;
                        hidden.Add(part);
                    }
                view.SetActive(true);
                Shader.SetGlobalFloat(TiltShiftDisabledId, 1f);
                showing = true;
                return;
            }

            MakeView();
            view.transform.SetPositionAndRotation(from, facing);
            view.SetActive(true);
            Shader.SetGlobalFloat(TiltShiftDisabledId, 1f);
            showing = true;
        }

        void MakeView()
        {
            if (view == null)
            {
                view = new GameObject("CM Talk Camera");
                view.SetActive(false);
                var camera = view.AddComponent<CinemachineCamera>();
                LensSettings lens = camera.Lens;
                lens.FieldOfView = fieldOfView;
                camera.Lens = lens;
                camera.Priority = new PrioritySettings { Enabled = true, Value = priority };
            }
        }

        // In front of the head, level with it, near enough for it to fill the picture above the dialogue box, and
        // looking a little down into it so that it sits in the middle of that part. Eased after the head (which
        // bobs as it breathes and turns when it turns to the character), not stuck to it.
        void PlaceOnFace(bool now)
        {
            Bounds head = Seen(face, false);
            // (Level with the head and tipped down by `shift`, which puts the head in the middle of the part above
            // the box. The front is the body's: the head bone's own axes are the rig's.)
            Vector3 front = Vector3.ProjectOnPlane(faceBody.forward, Vector3.up);
            if (front.sqrMagnitude < 0.0001f)
                front = Vector3.forward;
            front.Normalize();

            float tanHigh = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            float top = 0.96f, bottom = clearBelow;
            float usableHigh = tanHigh * (top - bottom) * 0.5f;
            float shift = Mathf.Atan(tanHigh * (top + bottom) * 0.5f) * Mathf.Rad2Deg;
            float halfHead = head.extents.y;
            float halfDepth = Vector3.Dot(head.extents, new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z)));
            float distance = halfHead / (usableHigh * faceFill) + halfDepth;

            Vector3 wanted = head.center + front * distance;
            faceFrom = now ? wanted : Vector3.SmoothDamp(faceFrom, wanted, ref faceVelocity, 0.25f);
            if (now)
                faceVelocity = Vector3.zero;
            Vector3 look = head.center - faceFrom;
            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f)
                look = -front;
            Quaternion facing = Quaternion.LookRotation(look.normalized, Vector3.up) * Quaternion.Euler(shift, 0f, 0f);
            view.transform.SetPositionAndRotation(faceFrom, facing);
        }

        // The glows (Glow Billboard) out while it is on, and back after.
        void Update()
        {
            if (showing && face != null && view != null)
                PlaceOnFace(false);
            glowHidden = Mathf.MoveTowards(glowHidden, showing ? 1f : 0f, Time.deltaTime / 0.5f);
            if (showing || glowHidden > 0f || lastGlow != glowHidden)
                Shader.SetGlobalFloat(GlowHiddenId, glowHidden);
            lastGlow = glowHidden;
        }

        // The bounds of what is seen of something: its renderers (not glows, nor words).
        static Bounds Seen(Transform thing) => Seen(thing, true);

        static Bounds Seen(Transform thing, bool children)
        {
            var bounds = new Bounds(thing.position, Vector3.zero);
            Renderer[] renderers = children ? thing.GetComponentsInChildren<Renderer>() : thing.GetComponents<Renderer>();
            foreach (Renderer part in renderers)
            {
                if (!part.enabled || part is ParticleSystemRenderer || part.name == "Glow" || part.GetComponent<TMPro.TMP_Text>() != null)
                    continue;
                bounds.Encapsulate(part.bounds);
            }
            return bounds;
        }

        static System.Collections.Generic.IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
        }

        public void Hide()
        {
            if (view == null || !view.activeSelf)
                return;
            view.SetActive(false);
            Shader.SetGlobalFloat(TiltShiftDisabledId, 0f);
            showing = false;
            foreach (Renderer part in hidden)
                if (part != null)
                    part.enabled = true;
            hidden.Clear();
        }

        // Whether nothing solid (a wall, a roof) is between the middle of the two and the camera, but the two
        // themselves; and if something is, how far from the middle.
        static bool Unblocked(Vector3 middle, Vector3 camera, Transform player, Transform them, out float reach)
        {
            Vector3 way = camera - middle;
            reach = way.magnitude;
            Transform theirs = them.GetComponentInParent<CharacterAppearance>() is CharacterAppearance appearance ? appearance.transform : them;
            bool clear = true;
            foreach (RaycastHit hit in Physics.SphereCastAll(middle, 0.2f, way.normalized, way.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform found = hit.collider.transform;
                if (found.IsChildOf(player) || found.IsChildOf(theirs) || found.IsChildOf(them) || hit.distance <= 0f)
                    continue;
                if (hit.distance < reach || clear)
                    reach = Mathf.Min(reach, hit.distance);
                clear = false;
            }
            return clear;
        }

        // Whether the land is out of the way between the two points (sampled along the line).
        static bool Clear(Vector3 a, Vector3 b)
        {
            for (int i = 1; i <= 8; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / 8f);
                if (p.y < Ground.Land(p) + 0.4f)
                    return false;
            }
            return true;
        }

        void OnDisable()
        {
            Hide();
        }

        void OnDestroy()
        {
            if (view != null)
                Destroy(view);
        }
    }
}
