using UnityEngine;

namespace Collection.Story
{
    // Swimming in a level with deep water (the ocean).
    //
    // There is no swimming as such: an invisible floor lies `floorDepth` under the water everywhere, and the
    // character walks on it with its head above the water. Where the sea bed is higher than that (a shore), it
    // walks on the sea bed, and so walks up out of the water. What makes it swimming is the look and the pace:
    // while its feet are more than `swimFrom` under the water it goes at `speedShare` of its walking speed, its
    // walking clips are kept still, and over them it is posed in code (as the bicycle poses its rider): lying
    // forward in the water, more so the faster it goes, arms going round (a crawl) when it is moving and
    // sculling when it is not, legs kicking, bobbing. It cannot roll and makes no footsteps (PlayerRoll,
    // Footsteps look at `Now`).
    //
    // On anything that has taken the character (the raft, a cutscene) the pose is left alone.
    [DefaultExecutionOrder(50)]
    public class Swimming : MonoBehaviour
    {
        [Tooltip("The water: its height is the water's level.")]
        public Transform water;
        [Tooltip("How far under the water the invisible floor is (m): about the character's chest height, so its head is out.")]
        public float floorDepth = 1.2f;
        [Tooltip("Feet this far under the water and more: swimming (m). A little less (by `hysteresis`): walking again.")]
        public float swimFrom = 0.75f;
        public float hysteresis = 0.15f;
        [Tooltip("The speed swimming, as a share of the speed walking (and of running, with Sprint held).")]
        public float speedShare = 0.5f;
        [Tooltip("Seconds to go into the swimming pose and out of it.")]
        public float blendTime = 0.35f;

        [Header("The pose (degrees, and strokes a second)")]
        [Tooltip("Lying forward in the water: still, and at full swimming speed.")]
        public float leanStill = 12f;
        public float leanMoving = 50f;
        public float strokesStill = 0.45f;
        public float strokesMoving = 0.9f;
        [Tooltip("The arms out to the sides while treading water, and how far they sweep.")]
        public float armsOut = 65f;
        public float scull = 28f;
        public float kick = 22f;
        [Tooltip("Up and down in the water (m), and how often (a second).")]
        public float bob = 0.05f;
        public float bobRate = 0.6f;

        // Whether the character is swimming (for the roll and the footsteps).
        public static bool Now { get; private set; }
        // The invisible floor, for whatever looks for the ground and should not count it (the raft's shore check).
        public static Collider Floor { get; private set; }
        public static float Level { get; private set; }

        PlayerMovement player;
        PlayerControl control;
        Animator animator;
        Transform model;
        Vector3 modelPlace;
        bool modelPlaceKnown;
        Transform hips, chest, head, leftUpperArm, rightUpperArm, leftLowerArm, rightLowerArm,
            leftUpperLeg, rightUpperLeg, leftLowerLeg, rightLowerLeg;
        bool swimming;
        float weight;
        float moving;
        float phase;

        void Awake()
        {
            Level = water != null ? water.position.y : transform.position.y;
            var floor = new GameObject("Swimming Floor");
            floor.transform.SetParent(transform, false);
            floor.transform.position = new Vector3(0f, Level - floorDepth - 0.5f, 0f);
            var box = floor.AddComponent<BoxCollider>();
            box.size = new Vector3(4000f, 1f, 4000f);
            Floor = box;
        }

        void OnDestroy()
        {
            Now = false;
            if (player != null)
            {
                player.speedScale = 1f;
                player.stillClips = false;
            }
        }

        bool Find()
        {
            if (player != null && animator != null)
                return true;
            player = PlayerMovement.Current;
            if (player == null)
                return false;
            control = PlayerControl.Of(player);
            animator = player.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman)
                return false;
            model = animator.transform;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            return true;
        }

        void Update()
        {
            if (!Find())
                return;
            float feet = player.transform.position.y - control.Standing;
            float under = Level - feet;
            if (!control.Free)
                swimming = false;
            else if (swimming)
                swimming = under > swimFrom - hysteresis;
            else
                swimming = under > swimFrom;

            Now = swimming;
            player.speedScale = swimming ? speedShare : 1f;
            player.stillClips = swimming;
        }

        void LateUpdate()
        {
            if (player == null || animator == null)
                return;
            float dt = Time.deltaTime;
            weight = Mathf.MoveTowards(weight, swimming ? 1f : 0f, dt / Mathf.Max(0.01f, blendTime));
            if (!modelPlaceKnown)
            {
                modelPlace = model.localPosition;
                modelPlaceKnown = true;
            }
            if (weight <= 0f || !control.Free)
            {
                if (weight <= 0f)
                    model.localPosition = modelPlace;
                return;
            }

            Vector3 velocity = player.Velocity;
            float fast = Mathf.Clamp01(velocity.magnitude / 1.2f);
            moving = Mathf.MoveTowards(moving, fast, dt * 2.5f);
            phase += dt * Mathf.Lerp(strokesStill, strokesMoving, moving);
            float turn = phase * 360f;

            Transform body = player.transform;
            Vector3 right = body.right, forward = body.forward, up = Vector3.up;

            // Bobbing, and down a little more when lying forward (the body is lower in the water).
            model.localPosition = modelPlace + Vector3.up * (Mathf.Sin(Time.time * bobRate * Mathf.PI * 2f) * bob * weight);

            // Lying forward, the head kept looking ahead.
            float lean = Mathf.Lerp(leanStill, leanMoving, moving) * weight;
            Turn(hips, right, lean);
            Turn(head, right, -lean * 0.75f);
            if (chest != null)
                Turn(chest, up, Mathf.Sin(turn * Mathf.Deg2Rad) * 8f * moving * weight);

            // The arms: going round, one after the other (moving); out to the sides and sweeping (still).
            Arm(leftUpperArm, leftLowerArm, right, forward, up, turn, 1f);
            Arm(rightUpperArm, rightLowerArm, right, forward, up, turn + 180f, -1f);

            // The legs: kicking, quick and small; slower and wider, treading water.
            float kickNow = Mathf.Lerp(kick * 1.3f, kick, moving);
            float legTurn = turn * Mathf.Lerp(1f, 2f, moving);
            Turn(leftUpperLeg, right, Mathf.Sin(legTurn * Mathf.Deg2Rad) * kickNow * weight);
            Turn(rightUpperLeg, right, -Mathf.Sin(legTurn * Mathf.Deg2Rad) * kickNow * weight);
            float bend = (1f - moving) * 25f;
            Turn(leftLowerLeg, right, -(bend + Mathf.Max(0f, Mathf.Sin(legTurn * Mathf.Deg2Rad)) * 20f) * weight);
            Turn(rightLowerLeg, right, -(bend + Mathf.Max(0f, -Mathf.Sin(legTurn * Mathf.Deg2Rad)) * 20f) * weight);
        }

        // `side`: 1 for the left arm, -1 for the right.
        void Arm(Transform upper, Transform lower, Vector3 right, Vector3 forward, Vector3 up, float turn, float side)
        {
            if (upper == null)
                return;
            Quaternion before = upper.rotation;
            // Treading water: out to the side, sweeping forward and back.
            Quaternion still = Quaternion.AngleAxis(Mathf.Sin(turn * Mathf.Deg2Rad) * scull * side, up)
                * Quaternion.AngleAxis(-armsOut * side, forward) * before;
            // The crawl: round about the shoulder's own line, forward over the head and back down.
            Quaternion crawl = Quaternion.AngleAxis(-turn, right) * before;
            upper.rotation = Quaternion.Slerp(before, Quaternion.Slerp(still, crawl, moving), weight);
            if (lower != null)
                Turn(lower, right, -25f * weight);
        }

        static void Turn(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null)
                bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
