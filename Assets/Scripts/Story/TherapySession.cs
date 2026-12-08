using System.Collections;
using System.Collections.Generic;
using Collection.Saving;
using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // The couch, between levels: a scene of its own (GameContext.TherapyScene), loaded whenever the slot has a
    // session due there or a boss (StoryLevels.OnTheCouch). The character sits on a couch on black, and someone
    // who is never seen talks to it (the Therapist: centred lines, no name - DialogueUI's speakerStyles).
    //
    //   Out of the black, the session due (StorySave.therapy: a Yarn node, once in a slot; skipped while it is not
    //   written). Then, if a level's boss is due (LevelBoss), its game is offered, with no way back
    //   (StoryGames.AskBoss); beaten, the story comes back here for the session after it, if there is one.
    //   Otherwise, back to black and on to the slot's level.
    //
    // The couch, an armchair for one, is far too big for the character, which sits back in it with its legs
    // straight out along the seat, like a child's. But the character grows from one visit to the next (growth: one
    // a boss): bigger, then sitting like a grown-up with its feet on the floor, then too big for it, knees up. It is made of boxes, under `couch` (Build Couch, from the
    // component's menu, makes them again after its sizes are changed); the character is posed sitting on it in
    // code, over its idle. The view is `view`, where it stands in the scene, held by hand by someone not much
    // trying to keep it still: it rises and falls with their breathing, drifts about, and trembles.
    //
    // The scene's own light and looks are the couch's, whatever level it comes between.
    public class TherapySession : MonoBehaviour
    {
        public Transform player;
        [Tooltip("The couch: its boxes are made under this (Build Couch). Faces its +z; the character sits in its middle.")]
        public Transform couch;
        public Material couchMaterial;
        [Tooltip("The camera, where it stands in the scene. Held by hand from there.")]
        public CinemachineCamera view;
        [Tooltip("Says the session's lines: an NPCTrigger of its own, onlyOnce, that does nothing by itself. Its conversation is set to the session due.")]
        public NPCTrigger talk;

        [Header("The couch (m)")]
        [Tooltip("For one: the seat between the arms only a little wider than the character.")]
        public float width = 2.1f;
        [Tooltip("How high the top of the seat cushion is.")]
        public float seatHeight = 0.95f;
        [Tooltip("From the front of the seat to the back cushion: longer than the character's legs.")]
        public float seatDepth = 1.25f;
        public float backHeight = 2.5f;
        public float backThick = 0.45f;
        public float armHeight = 1.55f;
        public float armThick = 0.5f;

        [System.Serializable]
        public class Growth
        {
            [Tooltip("The character's size on this visit.")]
            public float scale = 1f;
            [Tooltip("Sitting like a grown-up: feet on the floor in front of the couch (knees as high as the legs make them), not legs out along the seat.")]
            public bool feetDown;
            [Tooltip("How much further back (and up) the camera is, to have all of it in the picture: 1 as the scene has it, 2 twice as far.")]
            public float viewDistance = 1f;
        }
        [Header("Growing up")]
        [Tooltip("One for each visit to the couch (each boss, before its game and after): the first, the second... The last one stays for any after.")]
        public List<Growth> growth = new List<Growth>
        {
            new Growth { scale = 1f },
            new Growth { scale = 1.6f, viewDistance = 1.1f },
            new Growth { scale = 2.45f, feetDown = true, viewDistance = 1.3f },
            new Growth { scale = 3.6f, feetDown = true, viewDistance = 1.7f },
        };
        [Tooltip("To try a visit out in the editor: 1 to 4. 0: the one the save is at.")]
        public int tryVisit;
        [Tooltip("Where the feet go, feet down: this far in front of the seat's edge (m, as a share of the character's size).")]
        public float feetPastEdge = 0.05f;

        [Header("Sitting")]
        [Tooltip("How high the hip joints are over the seat (m): enough for the thighs to rest on it, not in it.")]
        public float hipsOverSeat = 0.15f;
        [Tooltip("How far the legs point up from the seat, and out from straight ahead (degrees).")]
        public float legsUp = 6f;
        public float legsApart = 4f;

        [Header("The view")]
        [Tooltip("Where the centred lines are said: up from the middle of the screen, in the dialogue canvas's units (1080 high). Under the couch.")]
        public float linesAt = -350f;
        [Tooltip("Seconds the black takes to fade, in and out.")]
        public float fadeTime = 1.2f;

        [Header("Handheld")]
        [Tooltip("How fast all of the movement below goes: 1 as given, less for slower.")]
        public float pace = 0.2f;
        [Tooltip("Breaths a second, and how far each lifts the camera (m) and tips it (degrees).")]
        public float breathRate = 0.23f;
        public float breathLift = 0.07f;
        public float breathTip = 0.8f;
        [Tooltip("The slow wander of tired hands: how fast (about once in this many seconds), how far (m), and how much it turns (degrees: up and down, side to side, rolled).")]
        public float driftSeconds = 3.5f;
        public float driftMove = 0.14f;
        public Vector3 driftTurn = new Vector3(2.2f, 3f, 2.4f);
        [Tooltip("The quick shake of the hands (degrees), and how fast it is (a second).")]
        public float tremor = 0.35f;
        public float tremorRate = 4f;

        bool sitting;
        Growth grown;
        Animator body;
        Transform model;
        Vector3 modelPlace;
        Quaternion modelFacing;
        Transform hips, spine, chest, leftUpperLeg, rightUpperLeg, leftLowerLeg, rightLowerLeg, leftFoot, rightFoot;
        Transform leftUpperArm, rightUpperArm, leftLowerArm, rightLowerArm;
        Vector3 viewPlace;
        Quaternion viewFacing;
        float viewSince;

        void Start()
        {
            // Whatever game was being played from the story is over: this is the story.
            StoryGames.Arrive();
            CanvasGroup black = Main.inst.camera.screenFade;
            if (black != null)
                black.alpha = 1f;

            if (couch.childCount == 0)
                BuildCouch();
            Sit();

            viewFacing = view.transform.rotation;
            // Back along its line of sight, from the couch's seat, as far as the character's size needs.
            Vector3 lookingAt = couch.TransformPoint(new Vector3(0f, seatHeight, 0f));
            viewPlace = lookingAt + (view.transform.position - lookingAt) * grown.viewDistance;
            view.transform.position = viewPlace;
            viewSince = Random.Range(0f, 100f);
            // On black, only the character's layer (the couch is on it too), without the tilt-shift blur.
            Main.inst.camera.EnterStudio(view.gameObject);

            DialogueUI ui = Main.inst.dialogue.dialogueUIMain;
            if (ui.centreMenu != null)
            {
                var lines = (RectTransform)ui.centreMenu.transform;
                lines.anchoredPosition = new Vector2(lines.anchoredPosition.x, linesAt);
            }

            StartCoroutine(Session());
        }

        IEnumerator Session()
        {
            CanvasGroup black = Main.inst.camera.screenFade;
            // Everything else in the scene has had its Start, and the pose and the view have had a frame.
            yield return null;
            yield return null;
            yield return Fade(black, 1f, 0f);

            StorySave story = SaveManager.Slot.story;
            if (Due(story.therapy))
            {
                talk.conversation = story.therapy;
                talk.onlyOnce = true;
                talk.gameObject.SetActive(true);
                talk.TryStartDialogue();
                yield return null;
                while (Main.inst.dialogue.IsTalking())
                    yield return null;
            }

            if (story.bossDue)
            {
                // From here the game, and back here after it.
                StoryGames.AskBoss(story.bossGame);
                yield break;
            }

            story.therapy = "";
            SaveManager.Save();
            yield return Fade(black, black != null ? black.alpha : 0f, 1f);
            StoryLevels.Load();
        }

        // Whether a session is there to be had: one named, written, and not had yet.
        static bool Due(string node)
        {
            if (string.IsNullOrEmpty(node) || SaveManager.Slot.story.conversations.Contains(node))
                return false;
            var runner = Main.inst.dialogue.dialogueUIMain.dialogueRunner;
            bool written = runner.YarnProject != null && System.Linq.Enumerable.Contains(runner.YarnProject.NodeNames, node);
            if (!written)
                Debug.LogWarning($"TherapySession: the Yarn script has no node \"{node}\" yet; skipped.");
            return written;
        }

        void Sit()
        {
            PlayerControl.Of(player).Take(this);
            body = player.GetComponentInChildren<Animator>();
            model = body.transform;
            modelPlace = model.localPosition;
            modelFacing = model.localRotation;
            TelevisionHead head = player.GetComponentInChildren<TelevisionHead>();
            if (head != null)
                head.keepFullSize = true;
            hips = body.GetBoneTransform(HumanBodyBones.Hips);
            spine = body.GetBoneTransform(HumanBodyBones.Spine);
            chest = body.GetBoneTransform(HumanBodyBones.Chest);
            leftUpperLeg = body.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightUpperLeg = body.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            leftLowerLeg = body.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            rightLowerLeg = body.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            leftFoot = body.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = body.GetBoneTransform(HumanBodyBones.RightFoot);
            leftUpperArm = body.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpperArm = body.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftLowerArm = body.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightLowerArm = body.GetBoneTransform(HumanBodyBones.RightLowerArm);
            player.SetPositionAndRotation(couch.position, couch.rotation);
            grown = growth.Count > 0 ? growth[Mathf.Clamp(Visit() - 1, 0, growth.Count - 1)] : new Growth();
            player.localScale = Vector3.one * grown.scale;
            sitting = true;
        }

        // Which visit to the couch this is, from 1: a boss's, before its game (the level not yet left) or after it
        // (the level already moved on from).
        int Visit()
        {
            if (tryVisit > 0)
                return tryVisit;
            StorySave story = SaveManager.Slot.story;
            return Mathf.Max(1, story.bossDue ? story.level + 1 : story.level);
        }

        IEnumerator Fade(CanvasGroup black, float from, float to)
        {
            if (black == null)
                yield break;
            for (float t = 0f; t < fadeTime; t += Time.deltaTime)
            {
                black.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / fadeTime));
                yield return null;
            }
            black.alpha = to;
        }

        // The camera held by hand, before the Cinemachine brain takes its place for the frame.
        void Update()
        {
            if (!sitting)
                return;
            viewSince += Time.deltaTime * pace;
            float t = viewSince;
            float breath = Mathf.Sin(t * breathRate * Mathf.PI * 2f);
            float drift = 1f / Mathf.Max(0.1f, driftSeconds);
            Vector3 move = new Vector3(Wander(t * drift, 0f), Wander(t * drift, 10f) * 0.6f, Wander(t * drift, 20f)) * driftMove
                + Vector3.up * (breath * breathLift);
            Vector3 turn = new Vector3(
                Wander(t * drift, 30f) * driftTurn.x + breath * breathTip + Wander(t * tremorRate, 60f) * tremor,
                Wander(t * drift, 40f) * driftTurn.y + Wander(t * tremorRate, 70f) * tremor,
                Wander(t * drift, 50f) * driftTurn.z + Wander(t * tremorRate, 80f) * tremor * 0.5f);
            view.transform.SetPositionAndRotation(viewPlace + viewFacing * move, viewFacing * Quaternion.Euler(turn));
        }

        // Smooth noise from -1 to 1, a different line of it for each `lane`.
        static float Wander(float t, float lane)
        {
            return (Mathf.PerlinNoise(t, lane) - 0.5f) * 2f + (Mathf.PerlinNoise(t * 2.3f, lane + 5f) - 0.5f) * 0.6f;
        }

        // Sitting, after the Animator has posed the body for the frame: the legs straight out ahead, the back
        // against the cushion, the hands on the seat beside the thighs. Then the whole of it put so that the hips
        // are on the seat, back against the cushion.
        void LateUpdate()
        {
            if (!sitting)
                return;
            model.localPosition = modelPlace;
            model.localRotation = modelFacing;
            Vector3 across = model.right;
            Pose.Bend(spine, across, -6f);
            Pose.Bend(chest, across, -4f);
            // The legs pointed, not bent by so much from the idle (which stands a little differently on each
            // side): along the seat, a touch up from it, and a little apart. (Feet down, they are put after the
            // body is on the seat: they go to the floor.)
            if (grown == null || !grown.feetDown)
            {
                Vector3 ahead = Quaternion.AngleAxis(-legsUp, across) * model.forward;
                Point(leftUpperLeg, leftLowerLeg, Quaternion.AngleAxis(-legsApart, model.up) * ahead);
                Point(rightUpperLeg, rightLowerLeg, Quaternion.AngleAxis(legsApart, model.up) * ahead);
                Point(leftLowerLeg, leftFoot, Quaternion.AngleAxis(-legsApart, model.up) * ahead);
                Point(rightLowerLeg, rightFoot, Quaternion.AngleAxis(legsApart, model.up) * ahead);
            }
            Pose.Bend(leftUpperArm, across, -12f);
            Pose.Bend(rightUpperArm, across, -12f);
            Pose.Bend(leftUpperArm, model.forward, -14f);
            Pose.Bend(rightUpperArm, model.forward, 14f);
            Pose.Bend(leftLowerArm, across, -25f);
            Pose.Bend(rightLowerArm, across, -25f);

            Vector3 seat = couch.TransformPoint(new Vector3(0f, seatHeight + hipsOverSeat * Size, -seatDepth * 0.5f + 0.18f * Size));
            model.position += seat - hips.position;

            if (grown != null && grown.feetDown)
            {
                FootDown(leftUpperLeg, leftLowerLeg, leftFoot);
                FootDown(rightUpperLeg, rightLowerLeg, rightFoot);
            }
        }

        float Size => grown != null ? grown.scale : 1f;

        // A leg with its foot on the floor in front of the couch, straight ahead of its hip (a little wider), the
        // knee where the two lengths of the leg put it: up and forward.
        void FootDown(Transform upper, Transform lower, Transform foot)
        {
            if (upper == null || lower == null || foot == null)
                return;
            float thigh = Vector3.Distance(upper.position, lower.position);
            float shin = Vector3.Distance(lower.position, foot.position);
            Vector3 hip = upper.position;
            Vector3 forward = couch.forward;
            // The ankle's height over the floor, as the character's size has it (the foot stands under it).
            float ankle = 0.08f * Size;
            Vector3 local = couch.InverseTransformPoint(hip);
            float edge = seatDepth * 0.5f + feetPastEdge * Size;
            float wide = local.x * 1.25f;
            // Not further than the thigh reaches with the shin straight down: no further out than sitting.
            float reach = Mathf.Min(edge, local.z + thigh * 0.95f);
            Vector3 target = couch.TransformPoint(new Vector3(wide, 0f, reach)) + Vector3.up * ankle;

            Vector3 toFoot = target - hip;
            float d = Mathf.Clamp(toFoot.magnitude, Mathf.Abs(thigh - shin) + 0.001f, thigh + shin - 0.001f);
            Vector3 dir = toFoot.normalized;
            // Mostly up: legs too long for the floor fold with the knees rising (and only so far forward).
            Vector3 pole = Vector3.ProjectOnPlane(Vector3.up + forward * 0.35f, dir).normalized;
            float cosHip = Mathf.Clamp((thigh * thigh + d * d - shin * shin) / (2f * thigh * d), -1f, 1f);
            Vector3 knee = hip + dir * (thigh * cosHip) + pole * (thigh * Mathf.Sqrt(1f - cosHip * cosHip));

            Point(upper, lower, knee - hip);
            Point(lower, foot, (hip + dir * d) - lower.position);
            // The foot flat, toes ahead.
            if (foot.childCount > 0)
                Point(foot, foot.GetChild(0), forward);
        }

        // Turns a bone so that the next one along is in a direction from it.
        static void Point(Transform bone, Transform next, Vector3 direction)
        {
            if (bone != null && next != null)
                bone.rotation = Quaternion.FromToRotation(next.position - bone.position, direction) * bone.rotation;
        }

        // The couch's boxes, under `couch`, from its sizes: its seat's front edge along z = seatDepth / 2 and its
        // middle at the origin; a base, a seat cushion, a back, and two arms. On the character's layer, which is
        // all the view shows.
        [ContextMenu("Build Couch")]
        public void BuildCouch()
        {
            for (int i = couch.childCount - 1; i >= 0; i--)
                DestroyNow(couch.GetChild(i).gameObject);
            float half = width * 0.5f;
            float baseHeight = seatHeight - 0.28f;
            float depth = seatDepth + backThick;
            float middleZ = seatDepth * 0.5f - depth * 0.5f;
            Box("Base", new Vector3(0f, baseHeight * 0.5f, middleZ), new Vector3(width, baseHeight, depth));
            Box("Seat", new Vector3(0f, baseHeight + 0.14f, 0.02f), new Vector3(width - armThick * 2f - 0.02f, 0.28f, seatDepth + 0.02f));
            Box("Back", new Vector3(0f, backHeight * 0.5f, -seatDepth * 0.5f - backThick * 0.5f), new Vector3(width, backHeight, backThick));
            for (int side = -1; side <= 1; side += 2)
                Box(side < 0 ? "Left Arm" : "Right Arm", new Vector3(side * (half - armThick * 0.5f), armHeight * 0.5f, middleZ + 0.02f), new Vector3(armThick, armHeight, depth + 0.04f));
            foreach (Transform part in couch.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = player.gameObject.layer;
        }

        void Box(string name, Vector3 at, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            DestroyNow(box.GetComponent<Collider>());
            box.transform.SetParent(couch, false);
            box.transform.localPosition = at;
            box.transform.localScale = size;
            if (couchMaterial != null)
                box.GetComponent<MeshRenderer>().sharedMaterial = couchMaterial;
        }

        static void DestroyNow(Object thing)
        {
            if (Application.isPlaying)
                Destroy(thing);
            else
                DestroyImmediate(thing);
        }
    }
}
