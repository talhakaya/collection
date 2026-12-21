using System.Collections;
using UnityEngine;

namespace Collection.Story
{
    // A raft on the sea (the ocean level), steered from its oar as the bicycle is ridden.
    //
    //   Swimming into it climbs on board (Swimming.Now, close to the deck's edge): the character is lifted up
    //   over the edge and put down on the deck. Walking off any edge drops it back into the water, to swim.
    //
    //   At the oar (`steerTrigger`, prompt "Steer"; its onActivate -> Steer) the character is taken over and
    //   stands at `helm`, and the stick steers as it does the bicycle: the way pushed, as the camera sees it. The
    //   raft is slow to get going, comes round lazily (more lazily still at a standstill), and drifts on when the
    //   stick is let go. Sprint: `fastTimes` as fast. Roll (Space, pad B) lets go of the oar. It runs up onto
    //   a shore: it stops when the sea bed `beached` of its length back from its front is less than `draft`
    //   under the water (so its front lies on the land, to step off onto, dry), or when the land ahead rises
    //   over the deck.
    //
    //   Not steered, it stands still, so that the deck can be walked on as any floor is (its collider is still;
    //   only what is seen of the raft bobs, `look`).
    //
    // Pointed to (its QuestTarget, in the bicycle's colour) while the character is not on it.
    public class Raft : MonoBehaviour
    {
        [Tooltip("The deck's collider: a box, still. Its top is walked on.")]
        public BoxCollider deck;
        [Tooltip("What is seen of the raft: bobs and rocks on the water.")]
        public Transform look;
        [Tooltip("Where the one steering stands, facing the way the raft goes.")]
        public Transform helm;
        [Tooltip("Getting at the oar.")]
        public NPCTrigger steerTrigger;
        [Tooltip("The oar, swung a little as the raft is steered (round its own up).")]
        public Transform oar;

        [Header("Going (m/s, degrees/s)")]
        public float topSpeed = 6.5f;
        public float fastTimes = 1.5f;
        public float speedUp = 2f;
        public float slowDown = 1f;
        public float turnRate = 55f;
        [Tooltip("Turning at a standstill, as a share of `turnRate`.")]
        public float turnStill = 0.45f;
        [Tooltip("How far under the water the sea bed must be for it to go on (m), `beached` of its length back from its front.")]
        public float draft = 0.05f;
        [Tooltip("How much of its length it runs up onto a shore (0 to 1).")]
        [Range(0f, 0.6f)] public float beached = 0.3f;

        [Tooltip("How long after first getting onto the raft the islands start to be pointed to (s; OceanIsland).")]
        public float islandsPointedAfter = 30f;

        [Header("Getting on")]
        [Tooltip("This close to the deck's edge (m), swimming: climbed on.")]
        public float climbReach = 0.55f;
        public float climbTime = 0.65f;

        [Header("On the water")]
        public float bobHeight = 0.04f;
        public float bobRate = 0.35f;
        public float rock = 1.8f;

        // The way to go, set by something other than the player's stick (a test). Zero: the stick.
        [System.NonSerialized] public Vector3 overrideDirection;

        public bool Steered => steerer != null;

        PlayerMovement steerer;
        PlayerControl steererControl;
        Animator steererAnimator;
        QuestTarget target;
        float speed;
        float steeringSince;
        bool climbing;
        Vector3 lookPlace;
        Quaternion lookTurn;
        float oarSwing;

        // Where it is, kept as it goes (StoryDirector saves it as the scene closes, when the raft may be gone).
        public Vector3 Place { get; private set; }
        public float Facing { get; private set; }

        // Put where it was left (StoryDirector, from the slot), on the water.
        public void PutAt(float x, float z, float facing)
        {
            transform.SetPositionAndRotation(new Vector3(x, transform.position.y, z), Quaternion.Euler(0f, facing, 0f));
            Physics.SyncTransforms();
            Remember();
        }

        void Remember()
        {
            Place = transform.position;
            Facing = transform.eulerAngles.y;
        }

        void Awake()
        {
            Remember();
            target = GetComponent<QuestTarget>();
            if (look != null)
            {
                lookPlace = look.localPosition;
                lookTurn = look.localRotation;
            }
        }

        // ---- Steering -------------------------------------------------------------------------------------------

        // For the oar's NPCTrigger.
        public void Steer()
        {
            if (Steered || climbing)
                return;
            PlayerMovement player = PlayerMovement.Current;
            if (player == null)
                return;
            PlayerControl control = PlayerControl.Of(player);
            if (!control.Free)
                return;
            steerer = player;
            steererControl = control;
            steererAnimator = player.GetComponentInChildren<Animator>();
            // Standing still at the oar, whatever it was doing.
            if (steererAnimator != null)
                foreach (string still in new[] { "VelX", "VelZ", "Speed", "Turn" })
                    steererAnimator.SetFloat(still, 0f);
            control.Take(this);
            steeringSince = Time.time;
            if (steerTrigger != null)
                steerTrigger.gameObject.SetActive(false);
        }

        void LetGo()
        {
            PlayerMovement player = steerer;
            PlayerControl control = steererControl;
            steerer = null;
            speed = 0f;
            Vector3 at = helm.position + Vector3.up * control.Standing;
            control.MoveTo(at, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            player.Velocity = Vector3.zero;
            // The press that let go is the roll's button, and is not a roll as well.
            PlayerRoll roll = player.GetComponent<PlayerRoll>();
            if (roll != null)
                roll.Wait(0.3f);
            control.Release(this);
            if (steerTrigger != null)
                steerTrigger.gameObject.SetActive(true);
        }

        const string BoardedMemory = "raft boarded";
        float boardedAt = -1f;

        void Start()
        {
            // Got onto before (this slot), the islands not yet pointed to: the wait goes on from now.
            if (StoryMemory.Is(BoardedMemory, "yes") && !OceanIsland.ArrowsOn)
                boardedAt = Time.time;
        }

        // The first time on board starts the wait; once it is over the islands are pointed to, for good.
        void CountToArrows(PlayerMovement player)
        {
            if (OceanIsland.ArrowsOn)
                return;
            if (boardedAt < 0f)
            {
                if (player == null || !(Steered || (!Swimming.Now && OnDeck(player.transform.position, 0f))))
                    return;
                boardedAt = Time.time;
                StoryMemory.Set(BoardedMemory, "yes");
            }
            if (Time.time - boardedAt >= islandsPointedAfter)
                StoryMemory.Set(OceanIsland.ArrowsMemory, "yes");
        }

        void Update()
        {
            PlayerMovement player = PlayerMovement.Current;
            CountToArrows(player);
            if (target != null)
                target.pointed = player != null && !Steered && !climbing && !OnDeck(player.transform.position, 0.3f);

            if (Steered)
            {
                Remember();
                if (Time.time > steeringSince + 0.3f && Main.inst.input.rollPressed)
                {
                    LetGo();
                    return;
                }
                Go(Time.deltaTime);
                return;
            }

            // Climbing on, out of the water.
            if (!climbing && player != null && Swimming.Now && PlayerControl.Of(player).Free
                && OnDeck(player.transform.position, climbReach + PlayerControl.Of(player).Radius))
                StartCoroutine(Climb(player));
        }

        void Go(float dt)
        {
            InputMan input = Main.inst.input;
            Vector3 wanted = overrideDirection != Vector3.zero ? overrideDirection
                : PlayerMovement.CameraRelative(Vector2.ClampMagnitude(input.move, 1f));
            float push = wanted.magnitude;
            float thrust = 0f;
            float yaw = transform.eulerAngles.y;
            float swing = 0f;
            if (push > 0.1f)
            {
                float wantedYaw = Mathf.Atan2(wanted.x, wanted.z) * Mathf.Rad2Deg;
                float off = Mathf.DeltaAngle(yaw, wantedYaw);
                float rate = turnRate * Mathf.Lerp(turnStill, 1f, Mathf.Clamp01(speed / topSpeed));
                yaw = Mathf.MoveTowardsAngle(yaw, wantedYaw, rate * dt);
                thrust = push * Mathf.Max(0f, Mathf.Cos(off * Mathf.Deg2Rad)) * topSpeed * (input.sprint ? fastTimes : 1f);
                swing = Mathf.Clamp(off, -35f, 35f);
            }
            speed = Mathf.MoveTowards(speed, thrust, (thrust > speed ? speedUp : slowDown) * dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Vector3 step = transform.forward * speed * dt;
            if (speed > 0.01f && Aground(step))
                speed = 0f;
            else
                transform.position += step;

            oarSwing = Mathf.Lerp(oarSwing, -swing, dt * 3f);
            steererControl.MoveTo(helm.position + Vector3.up * steererControl.Standing, transform.rotation);
        }

        // Whether the raft, moved by `step`, would be aground: `beached` of the way back from its front come to
        // the water's edge, or its front edge against land well over the deck (a bank, not a beach).
        bool Aground(Vector3 step)
        {
            Vector3 half = deck.size * 0.5f;
            float deckTop = deck.transform.TransformPoint(deck.center + Vector3.up * half.y).y;
            Vector3 front = deck.center + new Vector3(0f, 0f, half.z + 0.3f);
            Vector3 keel = deck.center + new Vector3(0f, 0f, half.z - deck.size.z * beached);
            foreach (float side in new[] { -half.x, 0f, half.x })
            {
                Vector3 across = new Vector3(side, 0f, 0f);
                if (SeaBed(transform.TransformPoint(keel + across) + step) > Swimming.Level - draft)
                    return true;
                if (SeaBed(transform.TransformPoint(front + across) + step) > deckTop + 0.4f)
                    return true;
            }
            return false;
        }

        float SeaBed(Vector3 at)
        {
            float highest = float.MinValue;
            foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 30f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == Swimming.Floor || hit.collider.transform.IsChildOf(transform))
                    continue;
                if (PlayerMovement.Current != null && hit.collider.transform.IsChildOf(PlayerMovement.Current.transform))
                    continue;
                highest = Mathf.Max(highest, hit.point.y);
            }
            return highest;
        }

        // Whether a place is over the deck, or within `reach` of its edge.
        bool OnDeck(Vector3 place, float reach)
        {
            Vector3 local = deck.transform.InverseTransformPoint(place) - deck.center;
            Vector3 half = deck.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x + reach && Mathf.Abs(local.z) <= half.z + reach;
        }

        // ---- Climbing on ----------------------------------------------------------------------------------------

        IEnumerator Climb(PlayerMovement player)
        {
            climbing = true;
            PlayerControl control = PlayerControl.Of(player);
            control.Take(this);
            Transform body = player.transform;
            Vector3 from = body.position;

            // To just inside the edge nearest it, on top of the deck.
            Vector3 local = deck.transform.InverseTransformPoint(from) - deck.center;
            Vector3 half = deck.size * 0.5f;
            Vector3 inside = new Vector3(Mathf.Clamp(local.x, -half.x + 0.5f, half.x - 0.5f), half.y,
                Mathf.Clamp(local.z, -half.z + 0.5f, half.z - 0.5f));
            Vector3 to = deck.transform.TransformPoint(deck.center + inside) + Vector3.up * control.Standing;
            Vector3 toward = to - from;
            toward.y = 0f;
            Quaternion facing = toward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toward) : body.rotation;

            // Up first (hauled up over the edge), then in.
            for (float t = 0f; t < climbTime; t += Time.deltaTime)
            {
                float done = t / climbTime;
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(done / 0.6f));
                float over = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((done - 0.35f) / 0.65f));
                Vector3 at = Vector3.Lerp(from, to, over);
                at.y = Mathf.Lerp(from.y, to.y + 0.15f, up) - 0.15f * over;
                control.MoveTo(at, Quaternion.Slerp(body.rotation, facing, Time.deltaTime * 10f));
                yield return null;
            }
            control.MoveTo(to, facing);
            player.Velocity = Vector3.zero;
            control.Release(this);
            climbing = false;
        }

        // ---- What is seen -------------------------------------------------------------------------------------

        void LateUpdate()
        {
            float t = Time.time * bobRate * Mathf.PI * 2f;
            if (look != null)
            {
                look.localPosition = lookPlace + Vector3.up * Mathf.Sin(t) * bobHeight;
                look.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.8f + 1f) * rock, 0f, Mathf.Sin(t * 0.6f) * rock) * lookTurn;
            }
            if (oar != null)
                oar.localRotation = Quaternion.Euler(0f, oarSwing, 0f);

            // The one steering: hands forward on the oar.
            if (Steered && steererAnimator != null && steererAnimator.isHuman)
            {
                Vector3 right = transform.right;
                foreach (HumanBodyBones arm in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
                {
                    Transform bone = steererAnimator.GetBoneTransform(arm);
                    if (bone != null)
                        bone.rotation = Quaternion.AngleAxis(-55f, right) * bone.rotation;
                }
                foreach (HumanBodyBones arm in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm })
                {
                    Transform bone = steererAnimator.GetBoneTransform(arm);
                    if (bone != null)
                        bone.rotation = Quaternion.AngleAxis(-25f, right) * bone.rotation;
                }
            }
        }
    }
}
