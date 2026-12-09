using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // The character as a ragdoll: for falling over and getting up again.
    //
    //   Fall: the Animator and the character's own movement stop, and the body's parts (hips, back, head, upper
    //   and lower arms and legs) become rigid bodies joined at the joints, starting from the pose and the speed
    //   the character has. The character's own object keeps up with the hips along the ground, so the camera and
    //   everything else that follows the character follows the fall.
    //
    //   Down, the television head keeps its full size (it has a collider that size, so it lies on the ground and
    //   not in it) and shows `emote`.
    //
    //   Getting up: after `downFor` seconds (and not while `held`), on moving or pressing something. The Animator takes over again and
    //   the body goes from where it lay to the animated pose over `getUpTime` seconds. (There is no getting-up
    //   animation; the body simply rights itself.)
    //
    // The rigid bodies, colliders and joints are made here the first time they are needed, from the Animator's
    // humanoid bones, so the character needs nothing set up by hand and its look (CharacterAppearance) can change.
    [RequireComponent(typeof(CharacterController))]
    public class Ragdoll : MonoBehaviour
    {
        public Animator animator;
        [Tooltip("Seconds on the ground before it can get up.")]
        public float downFor = 5f;
        [Tooltip("Seconds from lying to standing.")]
        public float getUpTime = 0.6f;
        [Tooltip("The face shown while down.")]
        public string emote = "scared";
        [Tooltip("What the body lands on.")]
        public LayerMask ground = ~0;

        public bool Down { get; private set; }
        // The noise the character makes as the falling body hits the ground (PlayerVoice): a cry of pain, unless
        // whatever made it fall has said otherwise for this fall (the drop into the field: FallDown).
        public enum Landing { Hit, FallDown, Nothing }
        [System.NonSerialized] public Landing landing = Landing.Hit;
        bool landed;
        // Set by whatever has the character lying there for its own reasons (a cutscene): it cannot get up,
        // whatever is pressed, until this is cleared.
        [System.NonSerialized] public bool held;
        public bool GettingUp => rising > 0f;

        class Part
        {
            public Transform bone;
            public Rigidbody body;
            public Collider collider;
            public Vector3 lyingPosition;
            public Quaternion lyingRotation;
        }

        readonly List<Part> parts = new List<Part>();
        CharacterController controller;
        PlayerMovement movement;
        PlayerControl control;
        Transform model;
        Transform hips;
        Vector3 modelPlace;
        Quaternion modelFacing;
        float downTime;
        float rising;
        Quaternion[] animated;
        PhysicsMaterial rough;
        TelevisionHead head;
        ScreenFace face;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            movement = GetComponent<PlayerMovement>();
            control = PlayerControl.Of(this);
            model = animator.transform;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            head = GetComponentInChildren<TelevisionHead>();
            face = GetComponentInChildren<ScreenFace>();
        }

        // `modelPlace` and `modelFacing`: where the model belongs under the character when standing, for a fall
        // that starts with the model moved (the roll).
        public void Fall(Vector3 velocity, Vector3 spin, Vector3 modelPlace, Quaternion modelFacing)
        {
            if (Down)
                return;
            if (parts.Count == 0)
                Build();

            this.modelPlace = modelPlace;
            this.modelFacing = modelFacing;
            Down = true;
            downTime = 0f;
            rising = 0f;
            landed = false;

            if (head != null)
                head.keepFullSize = true;
            if (face != null && !string.IsNullOrEmpty(emote))
                face.Show(emote, true);

            animator.enabled = false;
            control.Take(this);

            Vector3 middle = hips.position;
            foreach (Part part in parts)
            {
                part.collider.enabled = true;
                part.body.isKinematic = false;
                // Turning about the hips as it was, so each part's speed is the whole's plus its share of the turn.
                part.body.linearVelocity = velocity + Vector3.Cross(spin, part.body.worldCenterOfMass - middle);
                part.body.angularVelocity = spin;
            }
        }

        // Turns the whole body as it falls, for one physics step (radians/s² about the axis given): for a fall
        // that is meant to tumble all the way down. The parts are damped, and stop turning by themselves.
        public void Tumble(Vector3 turning)
        {
            if (!Down)
                return;
            foreach (Part part in parts)
                part.body.AddTorque(turning, ForceMode.Acceleration);
        }

        public void Fall()
        {
            Fall(controller.velocity, Vector3.zero, model.localPosition, model.localRotation);
        }

        void Update()
        {
            if (!Down)
                return;
            downTime += Time.deltaTime;
            // Landed: the hips near the ground, coming down no longer.
            if (!landed && downTime > 0.15f && hips.position.y - Ground.Land(hips.position) < 0.45f)
            {
                landed = true;
                PlayerVoice voice = PlayerVoice.Of(this);
                if (voice != null)
                {
                    if (landing == Landing.Hit)
                        voice.Hit();
                    else if (landing == Landing.FallDown)
                    {
                        voice.Quiet();
                        voice.FallDown();
                    }
                }
                landing = Landing.Hit;
            }
            if (downTime >= downFor && !held && Main.inst.input.anyPressed)
                GetUp();
        }

        // Up at once, whatever is pressed and however long it has lain (a story starting a moment over: the chase).
        public void StandUpNow()
        {
            if (Down)
                GetUp();
        }

        void GetUp()
        {
            Down = false;

            foreach (Part part in parts)
            {
                part.body.isKinematic = true;
                part.collider.enabled = false;
                part.lyingPosition = part.bone.position;
                part.lyingRotation = part.bone.rotation;
            }

            // The character stands where the hips are, on the ground under them, facing as it did.
            Vector3 place = hips.position;
            // Not in a pond (thrown off the bicycle into one): on the nearest dry land, or the steep shore under
            // the water keeps the character there.
            if (Ground.Wet(place))
            {
                Vector3 dry = Ground.Dry(place, controller.radius, controller.height, 25f, 0.5f, transform);
                place = new Vector3(dry.x, Mathf.Max(place.y, dry.y + 1f), dry.z);
            }
            float feet = place.y - 1f;
            // The first thing under the hips that is not the character itself. With nothing under them the body
            // has ended up under the ground (the land came up through it): then the first thing under the sky.
            float under;
            if (Ground.Under(place + Vector3.up * 0.5f, 20f, ground, out under, transform)
                || Ground.Under(place + Vector3.up * 200f, 200f, ground, out under, transform))
                feet = under;
            place.y = feet + control.Standing;
            control.MoveTo(place);
            model.localPosition = modelPlace;
            model.localRotation = modelFacing;

            animator.enabled = true;
            movement.Velocity = Vector3.zero;
            // Back to the player, unless something else has the character meanwhile (a cutscene).
            control.Release(this);
            rising = getUpTime;
            if (rising <= 0f && head != null)
                head.keepFullSize = false;
            if (face != null)
                face.ShowIdle();
        }

        void LateUpdate()
        {
            if (Down)
            {
                // The character's own object along with the hips, without moving the body, which hangs under it.
                Vector3 place = hips.position;
                Quaternion turn = hips.rotation;
                // (At standing height over the hips, so that the character's own place stays a sound one to
                // save and to follow.)
                Vector3 to = new Vector3(place.x, place.y + controller.height * 0.5f - controller.center.y, place.z);
                if ((to - transform.position).sqrMagnitude > 0.0001f)
                {
                    transform.position = to;
                    hips.SetPositionAndRotation(place, turn);
                }
                return;
            }

            if (rising <= 0f)
                return;

            // From where each part lay to where the Animator has it this frame. The animated places are read
            // first, all of them, because moving a part moves the parts under it.
            rising -= Time.deltaTime;
            float lying = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rising / getUpTime));
            if (animated == null || animated.Length != parts.Count)
                animated = new Quaternion[parts.Count];
            for (int i = 0; i < parts.Count; i++)
                animated[i] = parts[i].bone.rotation;
            Vector3 hipsAnimated = hips.position;

            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.bone == hips)
                    part.bone.position = Vector3.Lerp(hipsAnimated, part.lyingPosition, lying);
                part.bone.rotation = Quaternion.Slerp(animated[i], part.lyingRotation, lying);
            }

            // Up: the head may be small near the ground again. (Once, here, and not every frame after: the head
            // is anything else's to keep full size too.)
            if (rising <= 0f && head != null)
                head.keepFullSize = false;
        }

        // ---- Making the ragdoll ---------------------------------------------------------------------------------

        void Build()
        {
            // Parents before children: the order they are moved in when getting up.
            Part hipsPart = Add(HumanBodyBones.Hips, null, HumanBodyBones.Spine, 0.13f, 12f);
            Part back = Add(Has(HumanBodyBones.Chest) ? HumanBodyBones.Chest : HumanBodyBones.Spine, hipsPart, HumanBodyBones.Head, 0.13f, 12f);
            Add(HumanBodyBones.Head, back, HumanBodyBones.Head, 0.14f, 4f);
            foreach (bool left in new[] { true, false })
            {
                Part upperArm = Add(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, back,
                    left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, 0.055f, 2f);
                Add(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, upperArm,
                    left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, 0.05f, 1.5f);
                Part upperLeg = Add(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, hipsPart,
                    left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, 0.075f, 5f);
                Add(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, upperLeg,
                    left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, 0.06f, 3f);
            }
        }

        bool Has(HumanBodyBones bone)
        {
            return animator.GetBoneTransform(bone) != null;
        }

        // A part: a capsule from the bone to `toward` (a ball when that is the bone itself), joined to `parent`.
        Part Add(HumanBodyBones which, Part parent, HumanBodyBones toward, float radius, float mass)
        {
            Transform bone = animator.GetBoneTransform(which);
            Transform end = animator.GetBoneTransform(toward);
            if (bone == null)
                return parent;

            // Sizes are given in metres; the collider's own are in the bone's, which may be scaled.
            float scale = Mathf.Max(0.0001f, Mathf.Abs(bone.lossyScale.x));
            Collider collider;
            if (end == null || end == bone)
            {
                var ball = bone.gameObject.AddComponent<SphereCollider>();
                ball.radius = radius / scale;
                ball.center = bone.InverseTransformVector(Vector3.up * radius * 0.6f);
                // The head is the television: a ball the size it is (a sphere of radius 1, scaled), where it is.
                if (head != null && head.transform.parent == bone)
                {
                    ball.radius = head.FullRadius / scale;
                    ball.center = head.transform.localPosition;
                }
                collider = ball;
            }
            else
            {
                Vector3 along = bone.InverseTransformPoint(end.position);
                var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
                Vector3 size = new Vector3(Mathf.Abs(along.x), Mathf.Abs(along.y), Mathf.Abs(along.z));
                capsule.direction = size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2;
                capsule.center = along * 0.5f;
                capsule.radius = radius / scale;
                capsule.height = along.magnitude + capsule.radius;
                collider = capsule;
            }
            collider.enabled = false;
            // Rough, so the body comes to rest where it falls and does not slide on.
            if (rough == null)
                rough = new PhysicsMaterial("Ragdoll") { dynamicFriction = 0.9f, staticFriction = 0.9f, frictionCombine = PhysicsMaterialCombine.Maximum };
            collider.sharedMaterial = rough;

            var body = bone.gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.isKinematic = true;
            body.linearDamping = 0.5f;
            body.angularDamping = 1.5f;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;

            if (parent != null)
            {
                var joint = bone.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent.body;
                joint.enableProjection = true;
                joint.lowTwistLimit = new SoftJointLimit { limit = -35f };
                joint.highTwistLimit = new SoftJointLimit { limit = 35f };
                joint.swing1Limit = new SoftJointLimit { limit = 50f };
                joint.swing2Limit = new SoftJointLimit { limit = 50f };
            }

            var part = new Part { bone = bone, body = body, collider = collider };
            parts.Add(part);
            return part;
        }
    }
}
