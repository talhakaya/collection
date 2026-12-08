using System.Collections;
using Collection.Saving;
using Unity.Cinemachine;
using UnityEngine;

namespace Collection.Story
{
    // A session on the couch, between levels: the character sits on a couch on black, and someone who is never seen
    // talks to it (the Therapist: centred lines, no name - DialogueUI's speakerStyles). A level's final boss is
    // offered from one (LevelBoss), and the next level can open on one before it begins (FieldArrival).
    //
    // The couch, an armchair for one, is far too big for the character, which sits back in it with its legs
    // straight out along the seat, like a child's. The view is handheld, by someone not much trying to keep it
    // still: it rises and falls with their breathing, drifts about, and trembles. It is built when needed, from boxes, out of the way of the level, and seen in the studio view
    // (CameraMan.EnterStudio): the character's layer alone, on black. The character is posed sitting in code, over
    // its idle.
    //
    // Open, from a black screen: the couch, the character on it, the view, and the black fading away.
    // Talk: a conversation, if its Yarn node is written and it has not been had in the slot yet.
    // Close: back to black, and everything as it was.
    public class TherapySession : MonoBehaviour
    {
        public Transform player;
        public Material couchMaterial;
        [Tooltip("Where the couch is put: anywhere out of the way of the level.")]
        public Vector3 place = new Vector3(0f, 400f, 0f);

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

        [Header("Sitting")]
        [Tooltip("How high the hip joints are over the seat (m): enough for the thighs to rest on it, not in it.")]
        public float hipsOverSeat = 0.15f;
        [Tooltip("How far the legs point up from the seat, and out from straight ahead (degrees).")]
        public float legsUp = 6f;
        public float legsApart = 4f;

        [Header("The view")]
        [Tooltip("How far off the camera stands, how high, and how far round from straight in front (degrees).")]
        public float cameraDistance = 9.5f;
        public float cameraHeight = 2.6f;
        public float cameraRound = 28f;
        [Tooltip("How high over the seat the camera looks, and how far to the right of the couch (m): the couch a little left of the middle of the picture.")]
        public float lookAbove = 0.1f;
        public float lookAside = 0.9f;
        [Tooltip("Where the centred lines are said, while on the couch: up from the middle of the screen, in the dialogue canvas's units (1080 high). Under the couch.")]
        public float linesAt = -350f;
        public float fieldOfView = 34f;
        public int priority = 120;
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

        public bool IsOpen { get; private set; }

        Transform couch;
        GameObject view;
        Animator body;
        Transform model;
        Vector3 modelPlace;
        Quaternion modelFacing;
        TelevisionHead head;
        Transform hips, spine, chest, leftUpperLeg, rightUpperLeg, leftLowerLeg, rightLowerLeg, leftFoot, rightFoot;
        Transform leftUpperArm, rightUpperArm, leftLowerArm, rightLowerArm;
        Vector3 placeBefore;
        Quaternion facingBefore;
        Vector3 viewPlace;
        Quaternion viewFacing;
        float viewSince;
        RectTransform lines;
        Vector2 linesBefore;

        // From a black screen.
        public IEnumerator Open()
        {
            if (IsOpen)
                yield break;
            IsOpen = true;
            CanvasGroup black = Main.inst.camera.screenFade;
            if (black != null)
                black.alpha = 1f;

            PlayerControl.Of(player).Take(this);
            placeBefore = player.position;
            facingBefore = player.rotation;
            body = player.GetComponentInChildren<Animator>();
            body.enabled = true;
            model = body.transform;
            modelPlace = model.localPosition;
            modelFacing = model.localRotation;
            head = player.GetComponentInChildren<TelevisionHead>();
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

            // The couch faces +z; the character sits in its middle, facing the same way.
            couch = Build(player.gameObject.layer);
            couch.position = place;
            player.SetPositionAndRotation(place, Quaternion.identity);

            Quaternion round = Quaternion.Euler(0f, cameraRound, 0f);
            Vector3 from = place + round * new Vector3(0f, cameraHeight, cameraDistance);
            // (The camera's right, looking back at the couch, is the couch's left.)
            Vector3 aim = place + new Vector3(0f, seatHeight + lookAbove, 0f) + round * Vector3.left * lookAside;
            view = new GameObject("CM Couch Camera");
            view.SetActive(false);
            var camera = view.AddComponent<CinemachineCamera>();
            LensSettings lens = camera.Lens;
            lens.FieldOfView = fieldOfView;
            camera.Lens = lens;
            camera.Priority = new PrioritySettings { Enabled = true, Value = priority };
            viewPlace = from;
            viewFacing = Quaternion.LookRotation(aim - from, Vector3.up);
            viewSince = Random.Range(0f, 100f);
            view.transform.SetPositionAndRotation(viewPlace, viewFacing);
            Main.inst.camera.EnterStudio(view);

            DialogueUI ui = Main.inst.dialogue.dialogueUIMain;
            if (ui.centreMenu != null)
            {
                lines = (RectTransform)ui.centreMenu.transform;
                linesBefore = lines.anchoredPosition;
                lines.anchoredPosition = new Vector2(linesBefore.x, linesAt);
            }

            // A frame for the view to cut to it and the pose to take, then out of the black.
            yield return null;
            yield return null;
            yield return Fade(black, 1f, 0f);
        }

        // A conversation on the couch, once in a slot. Nothing if its node is not in the Yarn script yet.
        public IEnumerator Talk(NPCTrigger talk)
        {
            if (!Due(talk))
                yield break;
            DialogueMan dialogue = Main.inst.dialogue;
            talk.gameObject.SetActive(true);
            talk.TryStartDialogue();
            yield return null;
            while (dialogue.IsTalking())
                yield return null;
        }

        // Whether a conversation is there to be had: written, and not had yet.
        public static bool Due(NPCTrigger talk)
        {
            if (talk == null || SaveManager.Slot.story.conversations.Contains(talk.conversation))
                return false;
            var runner = Main.inst.dialogue.dialogueUIMain.dialogueRunner;
            bool written = runner.YarnProject != null && System.Linq.Enumerable.Contains(runner.YarnProject.NodeNames, talk.conversation);
            if (!written)
                Debug.LogWarning($"TherapySession: the Yarn script has no node \"{talk.conversation}\" yet; skipped.");
            return written;
        }

        // To black, and everything put back.
        public IEnumerator Close()
        {
            if (!IsOpen)
                yield break;
            CanvasGroup black = Main.inst.camera.screenFade;
            yield return Fade(black, black != null ? black.alpha : 0f, 1f);

            IsOpen = false;
            if (lines != null)
                lines.anchoredPosition = linesBefore;
            model.localPosition = modelPlace;
            model.localRotation = modelFacing;
            if (head != null)
                head.keepFullSize = false;
            Main.inst.camera.ExitStudio(view);
            Destroy(view);
            Destroy(couch.gameObject);
            PlayerControl control = PlayerControl.Of(player);
            control.MoveTo(placeBefore, facingBefore);
            control.Release(this);
        }

        // The camera held by hand, before the Cinemachine brain takes its place for the frame.
        void Update()
        {
            if (!IsOpen || view == null)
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

        // Sitting, after the Animator has posed the body for the frame: the legs straight out ahead, the back
        // against the cushion, the hands on the seat beside the thighs. Then the whole of it put so that the hips
        // are on the seat, back against the cushion.
        void LateUpdate()
        {
            if (!IsOpen)
                return;
            model.localPosition = modelPlace;
            model.localRotation = modelFacing;
            Vector3 across = model.right;
            Pose.Bend(spine, across, -6f);
            Pose.Bend(chest, across, -4f);
            // The legs pointed, not bent by so much from the idle (which stands a little differently on each
            // side): along the seat, a touch up from it, and a little apart.
            Vector3 ahead = Quaternion.AngleAxis(-legsUp, across) * model.forward;
            Point(leftUpperLeg, leftLowerLeg, Quaternion.AngleAxis(-legsApart, model.up) * ahead);
            Point(rightUpperLeg, rightLowerLeg, Quaternion.AngleAxis(legsApart, model.up) * ahead);
            Point(leftLowerLeg, leftFoot, Quaternion.AngleAxis(-legsApart, model.up) * ahead);
            Point(rightLowerLeg, rightFoot, Quaternion.AngleAxis(legsApart, model.up) * ahead);
            Pose.Bend(leftUpperArm, across, -12f);
            Pose.Bend(rightUpperArm, across, -12f);
            Pose.Bend(leftUpperArm, model.forward, -14f);
            Pose.Bend(rightUpperArm, model.forward, 14f);
            Pose.Bend(leftLowerArm, across, -25f);
            Pose.Bend(rightLowerArm, across, -25f);

            Vector3 seat = place + new Vector3(0f, seatHeight + hipsOverSeat, -seatDepth * 0.5f + 0.18f);
            model.position += seat - hips.position;
        }

        // Turns a bone so that the next one along is in a direction from it.
        static void Point(Transform bone, Transform next, Vector3 direction)
        {
            if (bone != null && next != null)
                bone.rotation = Quaternion.FromToRotation(next.position - bone.position, direction) * bone.rotation;
        }

        // The couch, its seat's front edge along z = seatDepth / 2 and its middle at the origin: a base, a seat
        // cushion, a back, and two arms, all boxes.
        Transform Build(int layer)
        {
            var made = new GameObject("Couch").transform;
            float half = width * 0.5f;
            float baseHeight = seatHeight - 0.28f;
            float depth = seatDepth + backThick;
            float middleZ = seatDepth * 0.5f - depth * 0.5f;
            Box(made, "Base", new Vector3(0f, baseHeight * 0.5f, middleZ), new Vector3(width, baseHeight, depth));
            Box(made, "Seat", new Vector3(0f, baseHeight + 0.14f, 0.02f), new Vector3(width - armThick * 2f - 0.02f, 0.28f, seatDepth + 0.02f));
            Box(made, "Back", new Vector3(0f, backHeight * 0.5f, -seatDepth * 0.5f - backThick * 0.5f), new Vector3(width, backHeight, backThick));
            for (int side = -1; side <= 1; side += 2)
                Box(made, side < 0 ? "Left Arm" : "Right Arm", new Vector3(side * (half - armThick * 0.5f), armHeight * 0.5f, middleZ + 0.02f), new Vector3(armThick, armHeight, depth + 0.04f));
            foreach (Transform part in made.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = layer;
            return made;
        }

        void Box(Transform parent, string name, Vector3 at, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.localPosition = at;
            box.transform.localScale = size;
            if (couchMaterial != null)
                box.GetComponent<MeshRenderer>().sharedMaterial = couchMaterial;
        }
    }
}
