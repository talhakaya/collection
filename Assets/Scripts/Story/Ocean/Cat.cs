using UnityEngine;

namespace Collection.Story
{
    // A cat on the cat island (Love's First Week's), to be herded into the pen (CatPen).
    //
    // Built from boxes when it wakes (body, head, ears, four legs, a tail of three pieces), in the Blocky Pattern
    // material given, in its own colours; animated in code: legs swinging in diagonal pairs, the tail swaying,
    // sitting down on its back legs now and then.
    //
    // Left alone it wanders slowly and sits. The character coming within `fleeFrom` metres (further when
    // running) sends it off the other way at `fleeSpeed`, quicker than walking and slower than running. It looks
    // for the way that is most away and still open: nothing solid in front, dry land under it (cats keep out of
    // the sea), so cornered it slips out sideways. Once in the pen (Catch) it goes to its spot there and stays.
    //
    // Caught up (its NPCTrigger, `grab` -> PickUp) it is held over the character's head, both arms up, until
    // put down in the pen (CatPen.PutIn). Off the island, it goes back to where it started.
    //
    // A hiding cat (`hiding`) stays sitting in its hiding place, there to be found, until it is picked up.
    public class Cat : MonoBehaviour
    {
        public Material material;
        public Color colour = new Color(0.95f, 0.6f, 0.3f);
        public Color shade = new Color(0.4f, 0.22f, 0.12f);
        public Texture pattern;
        [Tooltip("How big it is, about a real cat's.")]
        public float scale = 1f;

        [Header("Going")]
        public float wanderSpeed = 0.7f;
        public float fleeSpeed = 3.6f;
        public float fleeFrom = 4.5f;
        public float fleeFromRunning = 7f;
        [Tooltip("It stays within this far of the island's middle (m).")]
        public Transform home;
        public float roam = 22f;
        public float turnRate = 540f;

        [Header("Held")]
        [Tooltip("Stays put where it is, to be found.")]
        public bool hiding;
        public NPCTrigger grab;
        [Tooltip("How far up over the hands it is held (m), and how far the arms are opened (0 straight up).")]
        public float overHands = 0.02f;
        public float armsOut = 0.28f;
        public AudioClip pickUpSound;

        public bool Caught { get; private set; }
        public bool Carried { get; private set; }
        // The pen (set by it): a cat only goes in running from the character, never wandering.
        [System.NonSerialized] public CatPen pen;

        Transform body, head, tail1, tail2, tail3;
        Transform[] legs = new Transform[4];
        Vector3 velocity;
        Vector3 wanderTo;
        float wanderUntil;
        float sitUntil;
        float sitting;
        float stride;
        Vector3 spot;
        bool scared;
        Vector3 startAt;
        Quaternion startTurn;
        Animator holder;
        float headTop;
        float raised;
        Vector3 dropFrom;
        float dropping = 1f;

        void Awake()
        {
            startAt = transform.position;
            startTurn = transform.rotation;
            Build();
            PickWander();
        }

        // ---- Built --------------------------------------------------------------------------------------------

        Transform Box(Transform parent, string partName, Vector3 at, Vector3 size, bool dark = false)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = partName;
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.localPosition = at;
            box.transform.localScale = size;
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", dark ? shade : colour);
            block.SetColor("_ShadeColor", dark ? shade * 0.6f : shade);
            if (pattern != null)
                block.SetTexture("_PatternMap", pattern);
            renderer.SetPropertyBlock(block);
            return box.transform;
        }

        // A joint: an empty to turn, with a box hanging from it.
        Transform Joint(Transform parent, string partName, Vector3 at)
        {
            var joint = new GameObject(partName).transform;
            joint.SetParent(parent, false);
            joint.localPosition = at;
            return joint;
        }

        void Build()
        {
            var model = new GameObject("Cat Model").transform;
            model.SetParent(transform, false);
            model.localScale = Vector3.one * scale;
            body = Joint(model, "Body", new Vector3(0f, 0.2f, 0f));
            Box(body, "Trunk", Vector3.zero, new Vector3(0.18f, 0.16f, 0.42f));
            head = Joint(body, "Head", new Vector3(0f, 0.09f, 0.22f));
            Box(head, "Skull", new Vector3(0f, 0.03f, 0.04f), new Vector3(0.17f, 0.14f, 0.13f));
            Box(head, "Snout", new Vector3(0f, -0.005f, 0.11f), new Vector3(0.08f, 0.05f, 0.04f), true);
            Transform earL = Box(head, "Ear L", new Vector3(-0.055f, 0.115f, 0.03f), new Vector3(0.05f, 0.06f, 0.025f));
            earL.localRotation = Quaternion.Euler(0f, 0f, 14f);
            Transform earR = Box(head, "Ear R", new Vector3(0.055f, 0.115f, 0.03f), new Vector3(0.05f, 0.06f, 0.025f));
            earR.localRotation = Quaternion.Euler(0f, 0f, -14f);
            Box(head, "Eye L", new Vector3(-0.042f, 0.045f, 0.106f), new Vector3(0.025f, 0.03f, 0.01f), true);
            Box(head, "Eye R", new Vector3(0.042f, 0.045f, 0.106f), new Vector3(0.025f, 0.03f, 0.01f), true);

            Vector3[] hips = { new Vector3(-0.06f, -0.04f, 0.15f), new Vector3(0.06f, -0.04f, 0.15f), new Vector3(-0.06f, -0.04f, -0.15f), new Vector3(0.06f, -0.04f, -0.15f) };
            for (int i = 0; i < 4; i++)
            {
                legs[i] = Joint(body, "Leg " + i, hips[i]);
                Box(legs[i], "Leg", new Vector3(0f, -0.07f, 0f), new Vector3(0.05f, 0.15f, 0.05f), false);
                Box(legs[i], "Paw", new Vector3(0f, -0.145f, 0.012f), new Vector3(0.055f, 0.025f, 0.07f), true);
            }

            tail1 = Joint(body, "Tail", new Vector3(0f, 0.05f, -0.21f));
            Box(tail1, "Tail 1", new Vector3(0f, 0.06f, -0.03f), new Vector3(0.04f, 0.04f, 0.14f));
            tail2 = Joint(tail1, "Tail 2", new Vector3(0f, 0.1f, -0.09f));
            Box(tail2, "Tail 2", new Vector3(0f, 0.05f, 0f), new Vector3(0.035f, 0.12f, 0.035f));
            tail3 = Joint(tail2, "Tail 3", new Vector3(0f, 0.11f, 0f));
            Box(tail3, "Tail 3", new Vector3(0f, 0.05f, 0f), new Vector3(0.033f, 0.1f, 0.033f), true);
        }

        // ---- Caught -------------------------------------------------------------------------------------------

        // For the pen: from now on it goes to `place` and stays there.
        public void Catch(Vector3 place)
        {
            Caught = true;
            spot = place;
            if (grab != null)
                grab.gameObject.SetActive(false);
        }

        // For its trigger: caught up over the character's head.
        public void PickUp()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null || Caught || Carried || (pen != null && pen.Carried != null))
                return;
            Animator animator = player.GetComponentInChildren<Animator>();
            holder = animator != null && animator.isHuman ? animator : null;
            // It lies on top of the head (the television is bigger than the arms reach over).
            headTop = 1.2f;
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer))
                    headTop = Mathf.Max(headTop, r.bounds.max.y - player.transform.position.y);
            Carried = true;
            hiding = false;
            raised = 0f;
            velocity = Vector3.zero;
            sitting = 0f;
            if (pen != null)
                pen.Carried = this;
            if (grab != null)
                grab.gameObject.SetActive(false);
            if (pickUpSound != null)
                AudioSource.PlayClipAtPoint(pickUpSound, transform.position, 0.7f);
        }

        // For the pen: let down from over the head onto `place`, and there for good.
        public void PutDown(Vector3 place)
        {
            Carried = false;
            if (pen != null && pen.Carried == this)
                pen.Carried = null;
            dropFrom = transform.position;
            dropping = 0f;
            Catch(place);
        }

        // Dropped off the island: back where it started.
        void GoHome()
        {
            Carried = false;
            if (pen != null && pen.Carried == this)
                pen.Carried = null;
            transform.SetPositionAndRotation(startAt, startTurn);
            velocity = Vector3.zero;
            if (grab != null)
                grab.gameObject.SetActive(true);
        }

        // Straight there (the pen already full on loading).
        public void SitAt(Vector3 place)
        {
            Catch(place);
            transform.position = place;
            sitting = 1f;
        }

        // ---- Going --------------------------------------------------------------------------------------------

        void PickWander()
        {
            Vector3 centre = home != null ? home.position : transform.position;
            for (int tries = 0; tries < 10; tries++)
            {
                Vector2 r = Random.insideUnitCircle * roam * 0.8f;
                wanderTo = new Vector3(centre.x + r.x, transform.position.y, centre.z + r.y);
                if (pen == null || !pen.Contains(wanderTo, 2f))
                    break;
            }
            wanderUntil = Time.time + Random.Range(4f, 9f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 at = transform.position;
            Vector3 wanted = Vector3.zero;
            float speed = 0f;
            scared = false;

            PlayerMovement player = PlayerMovement.Current;
            if (Carried)
            {
                if (pen != null && pen.island != null && !pen.island.PlayerOn || player == null || Swimming.Now)
                    GoHome();
                Animate(dt);
                return;
            }
            if (dropping < 1f)
            {
                // Let down in an arc onto its spot.
                dropping = Mathf.MoveTowards(dropping, 1f, dt / 0.45f);
                float e = Mathf.SmoothStep(0f, 1f, dropping);
                transform.position = Vector3.Lerp(dropFrom, spot, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.4f;
                sitting = Mathf.MoveTowards(sitting, 1f, dt * 2.5f);
                Animate(dt);
                return;
            }
            if (hiding && !Caught)
            {
                sitUntil = Time.time + 1f;
                velocity = Vector3.zero;
                Animate(dt);
                return;
            }
            if (Caught)
            {
                Vector3 off = spot - at;
                off.y = 0f;
                if (off.magnitude > 0.15f)
                {
                    wanted = off.normalized;
                    speed = Mathf.Min(wanderSpeed * 1.5f, off.magnitude * 2f);
                }
            }
            else
            {
                Vector3 away = Vector3.zero;
                if (player != null)
                {
                    away = at - player.transform.position;
                    away.y = 0f;
                    float from = Main.inst.input.sprint ? fleeFromRunning : fleeFrom;
                    scared = away.magnitude < from;
                }
                if (scared)
                {
                    wanted = away.normalized;
                    speed = fleeSpeed;
                    sitUntil = 0f;
                }
                else if (Time.time < sitUntil)
                {
                    speed = 0f;
                }
                else
                {
                    Vector3 off = wanderTo - at;
                    off.y = 0f;
                    if (off.magnitude < 0.5f || Time.time > wanderUntil)
                    {
                        PickWander();
                        if (Random.value < 0.5f)
                            sitUntil = Time.time + Random.Range(2f, 6f);
                    }
                    wanted = off.normalized;
                    speed = wanderSpeed;
                }
                // Kept on its island.
                if (home != null)
                {
                    Vector3 fromHome = at - home.position;
                    fromHome.y = 0f;
                    if (fromHome.magnitude > roam)
                        wanted = (wanted - fromHome.normalized * 2f).normalized;
                }
            }

            // The most wanted way that is open.
            Vector3 way = Vector3.zero;
            if (speed > 0.01f && wanted.sqrMagnitude > 0.01f)
            {
                float best = float.MinValue;
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * 22.5f;
                    Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                    float score = Vector3.Dot(dir, wanted) + 0.15f * Vector3.Dot(dir, transform.forward);
                    if (score <= best)
                        continue;
                    if (!Open(at, dir, scared ? 1.2f : 0.7f))
                        continue;
                    best = score;
                    way = dir;
                }
                // Nowhere open that is any good: stand and turn.
                if (best < -0.2f && !Caught)
                    way = Vector3.zero;
            }

            Vector3 target = way * speed;
            velocity = Vector3.MoveTowards(velocity, target, (scared ? 14f : 4f) * dt);
            Vector3 next = at + velocity * dt;
            if (Ground(next, out float y))
                next.y = y;
            else
            {
                next = at;
                velocity = Vector3.zero;
            }
            // Never into something solid (it once ended up inside a bush, for good).
            if (next != at && Inside(next) && !Inside(at))
            {
                next = at;
                velocity = Vector3.zero;
            }
            transform.position = next;
            if (velocity.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(velocity.normalized), turnRate * dt);

            Animate(dt);
        }

        // Whether it can go `ahead` metres that way: nothing solid in front, and dry land all along.
        bool Open(Vector3 at, Vector3 dir, float ahead)
        {
            // Not into the pen (or its mouth) unless scared into it.
            if (!scared && !Caught && pen != null && pen.Contains(at + dir * ahead, 1.2f) && !pen.Contains(at, 1.2f))
                return false;
            Vector3 from = at + Vector3.up * 0.18f * scale;
            foreach (RaycastHit hit in Physics.SphereCastAll(from, 0.12f * scale, dir, ahead, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<Cat>() != null)
                    continue;
                if (PlayerMovement.Current != null && hit.collider.transform.IsChildOf(PlayerMovement.Current.transform))
                    continue;
                if (hit.collider == Swimming.Floor)
                    continue;
                // The ground itself, met where it rises gently, is not in the way.
                if (hit.normal.y > 0.7f)
                    continue;
                return false;
            }
            return Ground(at + dir * ahead, out _) && Ground(at + dir * (ahead * 0.5f), out _);
        }

        // Whether its body there would be in something solid.
        bool Inside(Vector3 at)
        {
            float r = 0.13f * scale;
            foreach (Collider c in Physics.OverlapSphere(at + Vector3.up * (0.2f * scale), r, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform) || c == Swimming.Floor || c.GetComponent<LatheLand>() != null)
                    continue;
                if (c.GetComponentInParent<Cat>() != null)
                    continue;
                if (PlayerMovement.Current != null && c.transform.IsChildOf(PlayerMovement.Current.transform))
                    continue;
                return true;
            }
            return false;
        }

        // Held: both arms raised, it lying across over the head between the hands. After the animator has
        // posed the character, so the arms are bent up over whatever it is doing.
        void LateUpdate()
        {
            if (!Carried)
                return;
            PlayerMovement player = PlayerMovement.Current;
            if (player == null)
                return;
            raised = Mathf.MoveTowards(raised, 1f, Time.deltaTime / 0.25f);
            Transform root = player.transform;
            Vector3 handsAt;
            if (holder != null)
            {
                Raise(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -root.right);
                Raise(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, root.right);
                handsAt = (holder.GetBoneTransform(HumanBodyBones.LeftHand).position + holder.GetBoneTransform(HumanBodyBones.RightHand).position) * 0.5f;
            }
            else
                handsAt = root.position + Vector3.up * 2f;
            Vector3 held = new Vector3(handsAt.x, root.position.y + headTop + overHands - 0.17f * scale, handsAt.z);
            transform.position = Vector3.Lerp(transform.position, held, raised);
            transform.rotation = Quaternion.LookRotation(root.right, Vector3.up);
        }

        void Raise(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 side)
        {
            Transform u = holder.GetBoneTransform(upper), l = holder.GetBoneTransform(lower), h = holder.GetBoneTransform(hand);
            if (u == null || l == null || h == null)
                return;
            Vector3 up = Vector3.up, forward = holder.transform.forward;
            Point(u, l.position, (up + side * armsOut + forward * 0.08f).normalized);
            Point(l, h.position, (up - side * 0.12f + forward * 0.05f).normalized);
        }

        // Turns a bone so that the way to its child points `dir` (by `raised`, eased in).
        void Point(Transform bone, Vector3 child, Vector3 dir)
        {
            Vector3 now = child - bone.position;
            if (now.sqrMagnitude < 1e-6f)
                return;
            Quaternion turn = Quaternion.FromToRotation(now.normalized, dir);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, raised) * bone.rotation;
        }

        // The dry ground under a place, if there is some there.
        bool Ground(Vector3 at, out float height)
        {
            float best = float.MinValue;
            foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider == Swimming.Floor)
                    continue;
                if (PlayerMovement.Current != null && hit.collider.transform.IsChildOf(PlayerMovement.Current.transform))
                    continue;
                // Not steep, and no higher than a cat steps up (the top of a fence is not ground).
                if (hit.normal.y < 0.6f || hit.point.y > at.y + 0.35f)
                    continue;
                best = Mathf.Max(best, hit.point.y);
            }
            height = best > float.MinValue ? best : at.y;
            return best > float.MinValue && best > Swimming.Level + 0.1f;
        }

        // ---- Animated -----------------------------------------------------------------------------------------

        void Animate(float dt)
        {
            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            bool sitNow = speed < 0.05f && (Caught || Time.time < sitUntil);
            sitting = Mathf.MoveTowards(sitting, sitNow ? 1f : 0f, dt * 2.5f);
            stride += dt * Mathf.Lerp(0f, 9f, Mathf.Clamp01(speed / 1.2f)) + dt * speed * 3.2f;
            float swing = Mathf.Clamp01(speed / 0.8f) * (speed > 2f ? 42f : 30f);

            for (int i = 0; i < 4; i++)
            {
                // Diagonal pairs: front left with back right.
                float offset = (i == 0 || i == 3) ? 0f : Mathf.PI;
                float a = Mathf.Sin(stride + offset) * swing;
                // Sitting: the back legs fold forward under it, the front ones straight.
                if (i >= 2)
                    a = Mathf.Lerp(a, -70f, sitting);
                // Held up: the legs hang and paddle a little.
                if (Carried)
                    a = Mathf.Sin(Time.time * 7f + offset + i) * 14f;
                legs[i].localRotation = Quaternion.Euler(a, 0f, 0f);
            }

            float bob = Mathf.Abs(Mathf.Sin(stride)) * 0.012f * Mathf.Clamp01(speed);
            body.localPosition = new Vector3(0f, 0.2f + bob - sitting * 0.05f, -sitting * 0.03f);
            body.localRotation = Quaternion.Euler(-28f * sitting + (scared ? 4f : 0f), 0f, 0f);
            head.localRotation = Quaternion.Euler(24f * sitting + Mathf.Sin(Time.time * 0.7f + transform.position.x) * 6f,
                Mathf.Sin(Time.time * 0.4f + transform.position.z) * 20f * (1f - Mathf.Clamp01(speed)), 0f);

            float t = Time.time * (scared ? 5f : 2f) + transform.position.x;
            float up = Carried ? -60f : scared ? 50f : Mathf.Lerp(20f, -10f, sitting);
            tail1.localRotation = Quaternion.Euler(-up, Mathf.Sin(t) * 25f, 0f);
            tail2.localRotation = Quaternion.Euler(-10f, Mathf.Sin(t - 0.8f) * 25f, 0f);
            tail3.localRotation = Quaternion.Euler(-10f, Mathf.Sin(t - 1.6f) * 30f, 0f);
        }
    }
}
