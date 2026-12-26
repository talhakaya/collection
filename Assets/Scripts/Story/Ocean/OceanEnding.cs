using System.Collections;
using System.Collections.Generic;
using Collection.Controls;
using Collection.Saving;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace Collection.Story
{
    // The ocean's ending, the user's idea (2026-12-25/26):
    //
    //   All five artifacts won: they say so (`allFiveVoice`), and the raft is the only thing pointed to.
    //
    //   At the raft, "Craft" (`craftTrigger`): only where the line would land on open sea from one of the raft's
    //   sides (else `tooMuchLand` says to row out first). A jigsaw (OceanJigsaw) puts the raft's oar, the reel, the
    //   bobber, the yarn and the hook together into a fishing rod. Kept in the slot ("ocean rod" = crafted): from
    //   then on the oar is gone from the raft, which is not steered any more, and the artifacts are the rod.
    //
    //   Fishing, at the raft where it is (`fishTrigger`, "Fish", after a quit), from the side whose water is open:
    //   one button casts, the same held reels in. Two casts catch nothing (the artifacts chatter: `firstTalk`,
    //   `secondTalk`); on the third the bobber bobs, sinks slowly, and something huge pulls the character in.
    //
    //   The dive (on the studio view: only the character's layer, on water that darkens to black): dragged down
    //   head first by the rod, left and right to dodge sea junk coming up (no failing: a hit just knocks the
    //   character aside, "ouf"), for `diveTime`. At the bottom, "LET GO" (the interact button): the rod goes on down, its
    //   reel spinning free, the character turns over, sinking a little; "SWIM UP": it swims up, and the user's fish (`fish`, a photo) comes up from below the
    //   screen and swallows it: black at once, silence, and the couch: the level's boss (`boss`, Nykrig).
    public class OceanEnding : MonoBehaviour
    {
        public StoryDirector director;
        public Raft raft;
        public LevelBoss boss;
        public OceanJigsaw jigsaw;
        [Tooltip("The made rod (Fishing Rod): held while fishing and diving.")]
        public GameObject rodPrefab;
        [Tooltip("What the character is dragged down past (Tyre, Boot, Junk TV).")]
        public GameObject[] junk;

        [Header("Talk (NPCTriggers)")]
        public NPCTrigger craftTrigger;
        public NPCTrigger fishTrigger;
        [Tooltip("Said once, when all five are won.")]
        public NPCTrigger allFiveVoice;
        [Tooltip("Said when no side of the raft has open water to cast into.")]
        public NPCTrigger tooMuchLand;
        public NPCTrigger firstTalk;
        public NPCTrigger secondTalk;

        [Header("Fishing")]
        [Tooltip("How far out from the raft's edge the bobber lands (m).")]
        public float castDistance = 6f;
        [Tooltip("The sea bed at least this far under the water all the way out, for a side to be cast from (m).")]
        public float openDepth = 0.6f;
        public float castTime = 0.9f;
        [Tooltip("Seconds of nothing before the artifacts speak, in the first two rounds.")]
        public float emptyWait = 4.5f;
        [Tooltip("Metres a second the bobber comes in while reeling.")]
        public float reelSpeed = 2.8f;
        [Tooltip("The rod's lean up from level while fishing (degrees).")]
        public float rodLean = 28f;
        public string castWord = "CAST";
        public string reelWord = "REEL";

        [Header("The dive")]
        public float diveTime = 45f;
        [Tooltip("How far above the sea the dive is played (m). It is seen alone (the studio view), so anywhere will do; not low: under -30 m the director puts a fallen character back on land.")]
        public float diveHeight = 60f;
        public float diveCameraDistance = 9f;
        // How far below the character the dive camera looks: the character high on the screen, the junk coming
        // up from below seen early.
        public float diveLookDown = 1.2f;
        public string letGoWord = "LET GO";
        public string swimUpWord = "SWIM UP";
        [Tooltip("How far left and right the character can go (m).")]
        public float diveHalfWidth = 3.3f;
        public float diveSideSpeed = 4.5f;
        [Tooltip("How fast the junk comes up: at the start and at the end (m/s).")]
        public float junkSpeedFrom = 4f;
        public float junkSpeedTo = 8f;
        [Tooltip("Seconds between pieces of junk: at the start and at the end.")]
        public float junkEveryFrom = 1.5f;
        public float junkEveryTo = 0.6f;
        public Color waterTop = new Color(0.12f, 0.34f, 0.46f);
        public Color waterDeep = new Color(0.005f, 0.01f, 0.025f);
        public string ouf = "ouf";

        [Header("The swallow")]
        [Tooltip("The fish that swallows the character, mouth up: comes up from below the screen over it.")]
        public Texture2D fish;
        [Tooltip("Seconds swimming up before the fish shows.")]
        public float fishAfter = 0.5f;
        public float silenceBeforeCouch = 1.6f;

        public const string RodMemory = "ocean rod";
        const string ToldMemory = "ocean all five told";

        public static bool Crafted => StoryMemory.Is(RodMemory, "crafted");

        // For a test played from code: every prompt is pressed, and the reel held.
        [System.NonSerialized] public bool testInput;
        bool Pressed => testInput || Main.inst.input.interactPressed;
        bool Held => testInput || Main.inst.input.interactHeld;

        bool busy;
        PlayerMovement player;
        PlayerControl control;
        Animator animator;
        TextMeshProUGUI words;

        // Holding the rod: where (the hands) and which way the oar's blade end points.
        Transform rod;
        Transform reel, lineTop, bobber, hook, rodLine;
        bool holding;
        Vector3 holdAim;
        float reelSpin;
        LineRenderer line;
        bool lineSlack = true;
        // The line as a rope: points moved by their own speed and gravity, kept apart by its length, lying on the
        // water where they reach it.
        const int RopePoints = 36;
        Vector3[] rope, ropeBefore;
        float ropeLength;
        // The dive's pose: arms over the head (pointing down, head first) or swimming.
        enum Arms { Down, Fishing, Overhead, Swim }
        Arms arms = Arms.Down;
        float swimPhase;

        bool AllWon => director != null && director.artifacts.Count > 0 && director.artifacts.TrueForAll(a => a != null && a.Won);

        void Start()
        {
            if (Crafted)
            {
                GiveUpTheOar();
                // Left during the dive (played up out of the way, and kept as the character's place): back on
                // the raft, for fishing.
                PlayerMovement current = PlayerMovement.Current;
                if (current != null && raft != null && current.transform.position.y > raft.transform.position.y + 10f)
                {
                    Transform deck = raft.deck.transform;
                    Vector3 top = deck.TransformPoint(raft.deck.center + Vector3.up * raft.deck.size.y * 0.5f);
                    PlayerControl.Of(current).MoveTo(top + Vector3.up * PlayerControl.Of(current).Standing, Quaternion.Euler(0f, raft.transform.eulerAngles.y, 0f));
                }
            }
            if (AllWon && !StoryMemory.Is(ToldMemory, "yes") && !Crafted)
                StartCoroutine(TellAllFive());
        }

        // The oar is the rod now: gone from the raft, which is no longer steered; the artifacts are in the rod.
        void GiveUpTheOar()
        {
            if (raft != null)
            {
                if (raft.oar != null)
                    raft.oar.gameObject.SetActive(false);
                if (raft.steerTrigger != null)
                    raft.steerTrigger.gameObject.SetActive(false);
            }
            if (director != null)
                foreach (Artifact artifact in director.artifacts)
                    if (artifact != null)
                        artifact.gameObject.SetActive(false);
        }

        IEnumerator TellAllFive()
        {
            yield return new WaitForSeconds(1.5f);
            PlayerMovement current;
            while ((current = PlayerMovement.Current) == null || !PlayerControl.Of(current).Free || Main.inst.dialogue.IsTalking())
                yield return null;
            StoryMemory.Set(ToldMemory, "yes");
            if (allFiveVoice != null)
                Main.inst.dialogue.StartDialogue(allFiveVoice);
        }

        // Whether the raft has a side to cast from where it is now: looked at every half second, not every frame.
        bool openHere;
        float openLookedAt = -1f;

        void Update()
        {
            bool crafted = Crafted;
            bool steered = raft != null && raft.Steered;
            bool allWon = AllWon;
            if (allWon && !crafted && !steered && Time.time - openLookedAt > 0.5f)
            {
                openLookedAt = Time.time;
                openHere = OpenSide(out _);
            }

            // All five won: Craft takes the place of Steer at the raft (not while steering, when it could not be
            // used). Steer stays only where there is no open water to cast into, to take the raft out to some.
            if (craftTrigger != null)
                SetActive(craftTrigger.gameObject, allWon && !crafted && !busy && !steered);
            if (fishTrigger != null)
                SetActive(fishTrigger.gameObject, crafted && !busy);
            if (raft != null && raft.steerTrigger != null && !steered)
            {
                if (crafted)
                    // (Raft.LetGo would bring the steering back: never steered after, but kept off anyway.)
                    SetActive(raft.steerTrigger.gameObject, false);
                else if (allWon)
                    SetActive(raft.steerTrigger.gameObject, !openHere);
            }
        }

        static void SetActive(GameObject thing, bool on)
        {
            if (thing.activeSelf != on)
                thing.SetActive(on);
        }

        // ---- Crafting ---------------------------------------------------------------------------------------------

        // For the Craft trigger.
        public void Craft()
        {
            if (busy || !TakePlayer(false))
                return;
            if (!OpenSide(out _))
            {
                if (tooMuchLand != null)
                    Main.inst.dialogue.StartDialogue(tooMuchLand);
                return;
            }
            StartCoroutine(Crafting());
        }

        IEnumerator Crafting()
        {
            busy = true;
            control.Take(this);
            StandStill();
            foreach (Artifact artifact in director.artifacts)
                if (artifact != null)
                    artifact.gameObject.SetActive(false);
            if (jigsaw != null)
                yield return jigsaw.Play(player.transform.position, player.gameObject.layer);
            else
                yield return Fade(1f, 0.5f);

            StoryMemory.Set(RodMemory, "crafted");
            GiveUpTheOar();
            SaveManager.Save();
            control.Release(this);
            busy = false;
            // Straight on to fishing, out of the black.
            if (OpenSide(out Vector3 side))
                yield return Fishing(side, true);
            else
                yield return Fade(0f, 0.5f);
        }

        // ---- Fishing ----------------------------------------------------------------------------------------------

        // For the Fish trigger.
        public void Fish()
        {
            if (busy || !TakePlayer(false))
                return;
            if (!OpenSide(out Vector3 side))
            {
                if (tooMuchLand != null)
                    Main.inst.dialogue.StartDialogue(tooMuchLand);
                return;
            }
            StartCoroutine(Fishing(side, false));
        }

        bool TakePlayer(bool must)
        {
            player = PlayerMovement.Current;
            if (player == null)
                return false;
            control = PlayerControl.Of(player);
            animator = player.GetComponentInChildren<Animator>();
            return must || control.Free;
        }

        // The side of the raft (its forward, back, right or left, flat) with open water to cast into: deep
        // enough from the deck's edge all the way to a little past where the bobber lands. The deepest, if several.
        public bool OpenSide(out Vector3 side)
        {
            side = Vector3.zero;
            if (raft == null || raft.deck == null)
                return false;
            Transform deck = raft.deck.transform;
            Vector3 half = raft.deck.size * 0.5f;
            float best = float.MinValue;
            Vector3[] ways = { deck.forward, -deck.forward, deck.right, -deck.right };
            float[] reach = { half.z, half.z, half.x, half.x };
            for (int i = 0; i < ways.Length; i++)
            {
                Vector3 way = Vector3.ProjectOnPlane(ways[i], Vector3.up).normalized;
                Vector3 edge = deck.TransformPoint(raft.deck.center) + way * reach[i];
                float shallowest = float.MaxValue;
                bool open = true;
                for (float d = 0.5f; d <= castDistance + 2f; d += 0.5f)
                {
                    float depth = Swimming.Level - SeaBed(edge + way * d);
                    shallowest = Mathf.Min(shallowest, depth);
                    if (depth < openDepth)
                    {
                        open = false;
                        break;
                    }
                }
                if (open && shallowest > best)
                {
                    best = shallowest;
                    side = way;
                }
            }
            return side != Vector3.zero;
        }

        // The highest solid thing under a place: the land or the sea bed, not the invisible swimming floor, the
        // raft or the character.
        float SeaBed(Vector3 at)
        {
            float highest = float.MinValue;
            foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 40f, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == Swimming.Floor || (raft != null && hit.collider.transform.IsChildOf(raft.transform)))
                    continue;
                PlayerMovement character = player != null ? player : PlayerMovement.Current;
                if (character != null && hit.collider.transform.IsChildOf(character.transform))
                    continue;
                highest = Mathf.Max(highest, hit.point.y);
            }
            return highest;
        }

        IEnumerator Fishing(Vector3 side, bool fromBlack)
        {
            busy = true;
            TakePlayer(true);
            control.Take(this);
            StandStill();
            // Not pointed to from here on: the character is on it, then gone.
            if (raft.TryGetComponent(out QuestTarget pointer))
                pointer.enabled = false;

            // At the deck's edge on that side, facing out.
            Transform deck = raft.deck.transform;
            Vector3 half = raft.deck.size * 0.5f;
            float reach = Mathf.Abs(Vector3.Dot(side, deck.forward)) > 0.5f ? half.z : half.x;
            Vector3 deckTop = deck.TransformPoint(raft.deck.center + Vector3.up * half.y);
            Vector3 stand = deckTop + side * (reach - 0.45f) + Vector3.up * control.Standing;
            control.MoveTo(stand, Quaternion.LookRotation(side, Vector3.up));
            Vector3 castAt = deckTop + side * (reach + castDistance);
            castAt.y = Swimming.Level;

            MakeRod();
            holding = true;
            arms = Arms.Fishing;
            holdAim = Aim(side, rodLean);

            // The view: from the side, the character and where the bobber lands both in it. From its left: the side
            // of the rod the reel is on (as drawn).
            Vector3 across = -Vector3.Cross(Vector3.up, side);
            Vector3 between = Vector3.Lerp(stand, castAt, 0.45f);
            GameObject view = MakeView("CM Fishing Camera", between + across * 10.5f + Vector3.up * 3.2f, between + Vector3.up * 0.3f, 40f, 32);
            if (fromBlack)
            {
                Main.inst.camera.Cut();
                yield return null;
                yield return Fade(0f, 0.6f);
            }
            words = Jigsaw.MakeWords();

            for (int round = 1; round <= 3; round++)
            {
                Hang();
                // Cast.
                yield return Prompt(castWord);
                yield return Cast(side, castAt);

                if (round < 3)
                {
                    yield return Floating(emptyWait);
                    NPCTrigger talk = round == 1 ? firstTalk : secondTalk;
                    if (talk != null)
                    {
                        words.text = "";
                        Main.inst.dialogue.StartDialogue(talk);
                        yield return null;
                        while (Main.inst.dialogue.IsTalking())
                        {
                            FloatBobber(castAt);
                            yield return null;
                        }
                    }
                    // Reel the empty hook in.
                    yield return ReelIn(castAt);
                    continue;
                }

                // The third: a nibble, two, then it goes under, slowly, and the pull.
                yield return Floating(2.5f);
                yield return Dip(castAt, 0.18f, 0.25f);
                yield return Floating(0.9f);
                yield return Dip(castAt, 0.25f, 0.3f);
                yield return Floating(1.2f);
                words.text = InputPrompts.Format($"{Main.inst.dialogue.promptButton} {reelWord}", out bool _);
                for (float t = 0f; t < 3.2f; t += Time.deltaTime)
                {
                    bobber.position = castAt + Vector3.down * (t * t * 0.18f) + side * (t * 0.25f);
                    holdAim = Aim(side, Mathf.Lerp(rodLean, -5f, t / 3.2f));
                    lineSlack = false;
                    if (Held)
                        reelSpin += 600f * Time.deltaTime;
                    yield return null;
                }
                words.text = "";
                yield return Yank(stand, bobber.position, side);
            }

            Destroy(words.gameObject);
            Destroy(view);
            yield return Dive();
        }

        // The rod in the hands, its line hanging from the oar's blade end with the bobber and the hook on it.
        void MakeRod()
        {
            if (rod != null)
                Destroy(rod.gameObject);
            rod = Instantiate(rodPrefab).transform;
            rod.name = "Held Fishing Rod";
            reel = rod.Find("Reel");
            lineTop = rod.Find("Line Top");
            bobber = rod.Find("Bobber");
            hook = rod.Find("Hook");
            rodLine = rod.Find("Rod Line");
            // The bobber and the hook go their own way; the line is drawn to them.
            if (bobber != null)
                bobber.SetParent(null, true);
            if (hook != null)
                hook.SetParent(null, true);
            if (rodLine != null)
                rodLine.gameObject.SetActive(false);
            line = rod.gameObject.AddComponent<LineRenderer>();
            line.positionCount = RopePoints;
            line.widthMultiplier = 0.016f;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.75f));
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            rope = null;
            line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var look = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            look.SetColor("_BaseColor", new Color(0.85f, 0.83f, 0.82f));
            line.sharedMaterial = look;
            SetLayer(rod, player.gameObject.layer);
            SetLayer(bobber, player.gameObject.layer);
            SetLayer(hook, player.gameObject.layer);
        }

        static void SetLayer(Transform root, int layer)
        {
            if (root == null)
                return;
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = layer;
        }

        // The way the blade end points: out along `side`, `lean` degrees up from level.
        static Vector3 Aim(Vector3 side, float lean)
        {
            return (side * Mathf.Cos(lean * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(lean * Mathf.Deg2Rad)).normalized;
        }

        Vector3 TipPoint => lineTop != null ? lineTop.position : rod.position;

        // The bobber and the hook hanging under the blade end (as on the made rod).
        void Hang()
        {
            lineSlack = true;
            if (hook != null)
                hook.gameObject.SetActive(true);
        }

        IEnumerator Prompt(string word)
        {
            words.text = InputPrompts.Format($"{Main.inst.dialogue.promptButton} {word}", out bool _);
            yield return null;
            yield return new WaitForSeconds(0.25f);
            while (!Pressed)
                yield return null;
            words.text = "";
        }

        // The rod swung back and over, the bobber flying out in an arc to land at `to`.
        IEnumerator Cast(Vector3 side, Vector3 to)
        {
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                holdAim = Aim(side, Mathf.Lerp(rodLean, 75f, t / 0.3f));
                yield return null;
            }
            if (hook != null)
                hook.gameObject.SetActive(false);
            Vector3 from = bobber.position;
            for (float t = 0f; t < castTime; t += Time.deltaTime)
            {
                float k = t / castTime;
                holdAim = Aim(side, Mathf.Lerp(75f, rodLean - 8f, Mathf.Clamp01(k * 2.5f)));
                Vector3 at = Vector3.Lerp(from, to, k);
                at.y += Mathf.Sin(k * Mathf.PI) * 2.2f;
                bobber.position = at;
                lineSlack = false;
                reelSpin -= 900f * Time.deltaTime;
                yield return null;
            }
            bobber.position = to;
            holdAim = Aim(side, rodLean);
            Splash(to);
        }

        IEnumerator Floating(float seconds)
        {
            Vector3 at = bobber.position;
            at.y = Swimming.Level;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                FloatBobber(at);
                yield return null;
            }
        }

        void FloatBobber(Vector3 at)
        {
            lineSlack = true;
            bobber.position = new Vector3(at.x, Swimming.Level + 0.04f + Mathf.Sin(Time.time * 2.3f) * 0.035f, at.z);
            bobber.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 6f, 0f, Mathf.Sin(Time.time * 1.3f) * 6f);
        }

        IEnumerator Dip(Vector3 at, float depth, float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                FloatBobber(at);
                bobber.position += Vector3.down * (Mathf.Sin(t / time * Mathf.PI) * depth);
                yield return null;
            }
        }

        // Held, the bobber comes back across the water to the raft, the reel turning; then up out of the water,
        // hanging, the hook on it empty.
        IEnumerator ReelIn(Vector3 castAt)
        {
            words.text = InputPrompts.Format($"{Main.inst.dialogue.promptButton} {reelWord}", out bool _);
            Vector3 at = castAt;
            Vector3 home = TipPoint;
            home.y = Swimming.Level;
            while (Vector3.Distance(Flat(at), Flat(home)) > 1.2f)
            {
                if (Held)
                {
                    at = Vector3.MoveTowards(at, home, reelSpeed * Time.deltaTime);
                    reelSpin += 540f * Time.deltaTime;
                }
                FloatBobber(at);
                if (Held)
                    lineSlack = false;
                yield return null;
            }
            words.text = "";
            // Out of the water, swinging up under the blade end.
            Vector3 from = bobber.position;
            if (hook != null)
            {
                hook.gameObject.SetActive(true);
                hook.position = from + Vector3.down * 0.5f;
            }
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                bobber.position = Vector3.Lerp(from, TipPoint + Vector3.down * 0.62f, Mathf.SmoothStep(0f, 1f, t / 0.5f));
                yield return null;
            }
            yield return new WaitForSeconds(0.4f);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Pulled off the raft: up and out in an arc over the water to where the line goes in, and in, head first.
        IEnumerator Yank(Vector3 stand, Vector3 under, Vector3 side)
        {
            PlayerVoice voice = PlayerVoice.Of(player);
            if (voice != null)
                voice.HitBig();
            Vector3 into = new Vector3(under.x, Swimming.Level - 1.2f, under.z) - side * 1.5f;
            Quaternion facing = Quaternion.LookRotation(side, Vector3.up);
            for (float t = 0f; t < 0.85f; t += Time.deltaTime)
            {
                float k = t / 0.85f;
                Vector3 at = Vector3.Lerp(stand, into, k);
                at.y += Mathf.Sin(k * Mathf.PI) * 2.4f;
                Quaternion pitch = Quaternion.AngleAxis(Mathf.Lerp(0f, 110f, k), Vector3.Cross(Vector3.up, side));
                control.MoveTo(at, pitch * facing);
                holdAim = Aim(side, -10f - 60f * k);
                lineSlack = false;
                if (k > 0.75f && Main.inst.camera.screenFade.alpha < 1f)
                    Main.inst.camera.screenFade.alpha = (k - 0.75f) / 0.25f;
                yield return null;
            }
            Splash(new Vector3(into.x, Swimming.Level, into.z));
            Main.inst.camera.screenFade.alpha = 1f;
            yield return new WaitForSeconds(0.3f);
        }

        // A ring of foam that spreads and fades where something hits the water.
        void Splash(Vector3 at)
        {
            StartCoroutine(Ring(at));
        }

        IEnumerator Ring(Vector3 at)
        {
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.name = "Splash";
            var look = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            look.SetFloat("_Surface", 1f);
            look.SetFloat("_Blend", 0f);
            look.SetOverrideTag("RenderType", "Transparent");
            look.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            look.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            look.SetInt("_ZWrite", 0);
            look.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            look.renderQueue = 3000;
            ring.GetComponent<MeshRenderer>().sharedMaterial = look;
            ring.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                float k = t / 0.8f;
                ring.transform.position = at + Vector3.up * 0.03f;
                ring.transform.localScale = new Vector3(0.3f + k * 1.6f, 0.005f, 0.3f + k * 1.6f);
                look.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.7f * (1f - k)));
                yield return null;
            }
            Destroy(ring);
            Destroy(look);
        }

        // ---- The dive ---------------------------------------------------------------------------------------------

        IEnumerator Dive()
        {
            CameraMan cameras = Main.inst.camera;
            CanvasGroup black = cameras.screenFade;
            if (bobber != null)
                bobber.gameObject.SetActive(false);
            if (hook != null)
                hook.gameObject.SetActive(false);

            // Up out of the way of everything, seen from the side (the studio view: only the character's layer).
            Vector3 middle = new Vector3(player.transform.position.x, Swimming.Level + diveHeight, player.transform.position.z);
            // What the camera looks at: below the character, so it is high on the screen.
            Vector3 seen = middle + Vector3.down * diveLookDown;
            Vector3 eye = seen + Vector3.back * diveCameraDistance;
            GameObject view = MakeView("CM Dive Camera", eye, seen, 40f, 70);
            cameras.EnterStudio(view);
            Camera main = cameras.mainCamera;
            main.backgroundColor = waterTop;
            float x = 0f, sideSpeed = 0f;
            Quaternion headDown = Quaternion.LookRotation(Vector3.back, Vector3.down);
            control.MoveTo(middle, headDown);
            arms = Arms.Overhead;
            holdAim = Vector3.down;

            // A light of its own from the camera's side, for the character and the junk.
            var lamp = new GameObject("Dive Light").AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.transform.rotation = Quaternion.LookRotation(new Vector3(0.3f, -0.6f, 1f));
            lamp.intensity = 1.1f;
            lamp.cullingMask = 1 << player.gameObject.layer;
            lamp.shadows = LightShadows.None;

            var bits = new List<Transform>();
            var hit = new HashSet<Transform>();
            var drift = new Dictionary<Transform, Vector3>();
            var bubbles = new List<Transform>();
            float nextJunk = 1.2f, nextBubble = 0f;
            int layer = player.gameObject.layer;
            float halfHigh = diveCameraDistance * Mathf.Tan(20f * Mathf.Deg2Rad);

            yield return null;
            yield return Fade(0f, 0.4f);

            for (float t = 0f; t < diveTime; t += Time.deltaTime)
            {
                float k = t / diveTime;
                main.backgroundColor = Color.Lerp(waterTop, waterDeep, Mathf.Pow(k, 1.6f));
                lamp.intensity = Mathf.Lerp(1.1f, 0.55f, k);
                float speed = Mathf.Lerp(junkSpeedFrom, junkSpeedTo, k);

                // Left and right; knocked aside it slides back to being steered.
                float wanted = Main.inst.input.navigate.x * diveSideSpeed;
                sideSpeed = Mathf.MoveTowards(sideSpeed, wanted, 14f * Time.deltaTime);
                x = Mathf.Clamp(x + sideSpeed * Time.deltaTime, -diveHalfWidth, diveHalfWidth);
                Vector3 at = middle + Vector3.right * x + Vector3.up * (Mathf.Sin(t * 1.3f) * 0.08f);
                control.MoveTo(at, Quaternion.AngleAxis(-sideSpeed * 4f, Vector3.forward) * headDown);

                // The junk, coming up from below.
                if (t >= nextJunk && t < diveTime - 4f && junk != null && junk.Length > 0)
                {
                    nextJunk = t + Mathf.Lerp(junkEveryFrom, junkEveryTo, k) * Random.Range(0.7f, 1.3f);
                    GameObject made = Instantiate(junk[Random.Range(0, junk.Length)]);
                    made.transform.position = seen + new Vector3(Random.Range(-diveHalfWidth, diveHalfWidth), -halfHigh - 1.5f, Random.Range(-0.3f, 0.3f));
                    made.transform.rotation = Random.rotation;
                    made.transform.localScale = Vector3.one * Random.Range(1.2f, 1.8f);
                    SetLayer(made.transform, layer);
                    bits.Add(made.transform);
                    drift[made.transform] = new Vector3(Random.Range(-0.4f, 0.4f), 0f, 0f);
                }
                Vector3 body = player.transform.position;
                for (int i = bits.Count - 1; i >= 0; i--)
                {
                    Transform bit = bits[i];
                    bit.position += (Vector3.up * speed + drift[bit]) * Time.deltaTime;
                    bit.Rotate(new Vector3(40f, 70f, 25f) * Time.deltaTime, Space.Self);
                    if (bit.position.y > seen.y + halfHigh + 2f)
                    {
                        Destroy(bit.gameObject);
                        bits.RemoveAt(i);
                        continue;
                    }
                    // Hit: the body is upright about its middle, ~1.8 m long.
                    if (!hit.Contains(bit))
                    {
                        float along = Mathf.Clamp(bit.position.y - body.y, -0.85f, 0.85f);
                        Vector2 off = new Vector2(bit.position.x - body.x, bit.position.y - (body.y + along));
                        if (off.magnitude < 0.35f + 0.28f * bit.localScale.x)
                        {
                            hit.Add(bit);
                            float away = Mathf.Sign(body.x - bit.position.x + 0.001f);
                            sideSpeed = away * 6f;
                            drift[bit] = new Vector3(-away * 2.5f, 0f, 0f);
                            PlayerVoice voice = PlayerVoice.Of(player);
                            if (voice != null)
                                voice.Hit();
                            StartCoroutine(Ouf(body + Vector3.right * (away * 0.6f) + Vector3.back * 0.6f, layer));
                        }
                    }
                }

                // Bubbles going up past, faster than the junk: the speed of the fall.
                if (t >= nextBubble)
                {
                    nextBubble = t + 0.05f;
                    GameObject bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(bubble.GetComponent<Collider>());
                    bubble.transform.position = seen + new Vector3(Random.Range(-6f, 6f), -halfHigh - 1f, Random.Range(0.5f, 4f));
                    bubble.transform.localScale = Vector3.one * Random.Range(0.04f, 0.12f);
                    bubble.layer = layer;
                    bubble.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bubbles.Add(bubble.transform);
                }
                for (int i = bubbles.Count - 1; i >= 0; i--)
                {
                    bubbles[i].position += Vector3.up * (speed * 2.2f * Time.deltaTime);
                    if (bubbles[i].position.y > seen.y + halfHigh + 3f)
                    {
                        Destroy(bubbles[i].gameObject);
                        bubbles.RemoveAt(i);
                    }
                }
                yield return null;
            }

            // The bottom: the fall slows to a stop, hanging on to the rod, the line going on down into the dark.
            Vector3 place = player.transform.position;
            Quaternion hanging = player.transform.rotation;
            float still = 0f;
            void Drifting(float slow)
            {
                still += Time.deltaTime;
                foreach (Transform bubble in bubbles)
                    bubble.position += Vector3.up * (Mathf.Lerp(junkSpeedTo * 2f, 0.4f, slow) * Time.deltaTime);
                foreach (Transform bit in bits)
                    bit.position += Vector3.up * (Mathf.Lerp(junkSpeedTo, 0.15f, slow) * Time.deltaTime);
            }
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                Drifting(Mathf.SmoothStep(0f, 1f, t / 1.4f));
                control.MoveTo(place + Vector3.up * (Mathf.Sin(still * 1.3f) * 0.08f), Quaternion.Slerp(hanging, headDown, t / 1.4f));
                yield return null;
            }

            // (E) LET GO.
            words = Jigsaw.MakeWords();
            words.text = InputPrompts.Format($"{Main.inst.dialogue.promptButton} {letGoWord}", out bool _);
            yield return null;
            for (float t = 0f; t < 0.4f || !Pressed; t += Time.deltaTime)
            {
                Drifting(1f);
                control.MoveTo(place + Vector3.up * (Mathf.Sin(still * 1.3f) * 0.08f), headDown);
                yield return null;
            }
            words.text = "";

            // It lets go: the rod goes on down, the reel spinning free, and the character floats, turning upright.
            holding = false;
            arms = Arms.Down;
            Vector3 rodFall = Vector3.zero;
            Quaternion upright = Quaternion.LookRotation(Vector3.back, Vector3.up);
            Vector3 floatFrom = place + Vector3.up * (Mathf.Sin(still * 1.3f) * 0.08f);
            float sink = diveLookDown + 0.8f;
            float rodGone = 0f;
            void RodFalling()
            {
                if (rod == null || rodGone > 4f)
                    return;
                rodGone += Time.deltaTime;
                rodFall += Vector3.down * (9f * Time.deltaTime);
                rod.position += rodFall * Time.deltaTime;
                if (reel != null)
                    reel.Rotate(Vector3.forward, Mathf.Lerp(1600f, 300f, rodGone / 4f) * Time.deltaTime, Space.Self);
                line.SetPosition(0, TipPoint);
                for (int i = 1; i < line.positionCount; i++)
                    line.SetPosition(i, TipPoint + Vector3.down * (i * 1.5f));
            }
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                Drifting(1f);
                RodFalling();
                float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.5f) / 1.5f));
                // Sinking a little as it turns: in the lower half of the screen, with the way up above it.
                float sunk = Mathf.SmoothStep(0f, 1f, t / 2.2f);
                control.MoveTo(floatFrom + Vector3.down * (sink * sunk), Quaternion.Slerp(headDown, upright, turn));
                yield return null;
            }
            place = floatFrom + Vector3.down * sink;

            // (E) SWIM UP.
            words.text = InputPrompts.Format($"{Main.inst.dialogue.promptButton} {swimUpWord}", out bool _);
            yield return null;
            for (float t = 0f; t < 0.4f || !Pressed; t += Time.deltaTime)
            {
                Drifting(1f);
                RodFalling();
                control.MoveTo(place + Vector3.up * (Mathf.Sin(still * 1.1f) * 0.1f), upright);
                yield return null;
            }
            Destroy(words.gameObject);
            words = null;

            // Swimming up toward the light, and the fish coming up from below: swallowed.
            arms = Arms.Swim;
            place = player.transform.position;
            swallowed = false;
            bool fishComing = false;
            for (float t = 0f; !swallowed; t += Time.deltaTime)
            {
                Drifting(1f);
                RodFalling();
                place += Vector3.up * (Mathf.Min(1.4f, 0.6f + t * 1.5f) * Time.deltaTime);
                control.MoveTo(place, upright);
                main.backgroundColor = Color.Lerp(waterDeep, Color.Lerp(waterDeep, waterTop, 0.35f), Mathf.Clamp01(t / 2f));
                swimPhase += Time.deltaTime * 2.2f;
                if (!fishComing && t >= fishAfter)
                {
                    fishComing = true;
                    StartCoroutine(Swallow());
                }
                yield return null;
            }
            // Black at once, and silence, before the couch.
            float volume = AudioListener.volume;
            AudioListener.volume = 0f;
            yield return new WaitForSeconds(silenceBeforeCouch);
            AudioListener.volume = volume;

            foreach (Transform bit in bits)
                Destroy(bit.gameObject);
            foreach (Transform bubble in bubbles)
                Destroy(bubble.gameObject);
            if (rod != null)
                Destroy(rod.gameObject);
            Destroy(lamp.gameObject);
            // (Still black: the world comes back behind it, for the couch to load over.)
            cameras.ExitStudio(view);
            Destroy(view);
            if (boss != null)
                boss.Begin();
        }

        // "ouf", by the character, rising and fading.
        IEnumerator Ouf(Vector3 at, int layer)
        {
            var go = new GameObject("Ouf");
            go.layer = layer;
            var text = go.AddComponent<TextMeshPro>();
            text.text = ouf;
            text.fontSize = 4f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            TMP_FontAsset hand = Resources.Load<TMP_FontAsset>("Fonts/Handwriting SDF");
            if (hand != null)
                text.font = hand;
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float k = t / 0.9f;
                go.transform.position = at + Vector3.up * (k * 0.8f);
                go.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                text.color = new Color(1f, 1f, 1f, 1f - k * k);
                go.transform.localScale = Vector3.one * (k < 0.15f ? k / 0.15f : 1f);
                yield return null;
            }
            Destroy(go);
        }

        // The user's two frames, over everything, then black, and silence.
        bool swallowed;

        // The fish over the screen, mouth up: up from below, slowing, as if it had seen the character; a moment;
        // then up over it all at once, bigger and bigger, and black.
        IEnumerator Swallow()
        {
            var canvasObject = new GameObject("Swallow");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var image = new GameObject("Fish").AddComponent<RawImage>();
            image.transform.SetParent(canvasObject.transform, false);
            image.raycastTarget = false;
            image.texture = fish;
            if (fish == null)
                image.color = Color.black;
            RectTransform rect = image.rectTransform;
            // Bottom middle of the screen, its own shape, about the screen's height.
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            float high = Screen.height / canvas.scaleFactor * 0.95f;
            float aspect = fish != null ? fish.width / (float)fish.height : 0.87f;
            rect.sizeDelta = new Vector2(high * aspect, high);
            float screenHigh = Screen.height / canvas.scaleFactor;

            // Up, slowing, its mouth stopping under the character.
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / 1f, 3f);
                rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, screenHigh * 0.42f, k));
                yield return null;
            }
            yield return new WaitForSeconds(0.22f);
            // Gulp.
            float from = screenHigh * 0.42f;
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                float k = t / 0.2f;
                k *= k;
                rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(from, screenHigh * 1.5f, k));
                rect.localScale = Vector3.one * Mathf.Lerp(1f, 2.4f, k);
                yield return null;
            }
            Main.inst.camera.screenFade.alpha = 1f;
            Destroy(canvasObject);
            swallowed = true;
        }

        // ---- Shared -----------------------------------------------------------------------------------------------

        GameObject MakeView(string name, Vector3 at, Vector3 look, float fieldOfView, int priority)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var camera = go.AddComponent<CinemachineCamera>();
            LensSettings lens = camera.Lens;
            lens.FieldOfView = fieldOfView;
            camera.Lens = lens;
            camera.Priority = new PrioritySettings { Enabled = true, Value = priority };
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at, Vector3.up));
            go.SetActive(true);
            return go;
        }

        void StandStill()
        {
            if (animator != null)
                foreach (string still in new[] { "VelX", "VelZ", "Speed", "Turn" })
                    animator.SetFloat(still, 0f);
            if (player != null)
                player.Velocity = Vector3.zero;
        }

        static IEnumerator Fade(float to, float seconds)
        {
            CanvasGroup black = Main.inst.camera.screenFade;
            float from = black.alpha;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                black.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            black.alpha = to;
        }

        // ---- The pose and the rod, after the animation ------------------------------------------------------------

        void LateUpdate()
        {
            if (rod == null || player == null)
                return;
            if (animator != null && animator.isHuman)
                Pose();

            if (holding)
            {
                // The hands: about the chest, out in front. Head first, beside the head and in front of it (toward
                // the camera), not through it or over its face.
                Vector3 hands = HandsPoint();
                if (arms == Arms.Overhead)
                    hands += player.transform.forward * 0.3f + player.transform.right * 0.38f;
                Vector3 x = -holdAim;
                Vector3 up = Vector3.ProjectOnPlane(Vector3.up, x);
                if (up.sqrMagnitude < 0.001f)
                    up = Vector3.ProjectOnPlane(-player.transform.forward, x);
                up.Normalize();
                Vector3 z = Vector3.Cross(x, up);
                rod.rotation = Quaternion.LookRotation(z, up);
                rod.position = hands - rod.rotation * new Vector3(2.45f, 0f, 0f);
            }
            if (reel != null && holding)
                reel.localRotation = Quaternion.Euler(0f, 0f, reelSpin);

            // The line, from the blade end to the bobber: a sag while slack, straight while pulled.
            if (line != null && holding && bobber != null && bobber.gameObject.activeSelf)
            {
                Vector3 a = TipPoint, b = bobber.position + Vector3.up * 0.12f;
                Rope(a, b);
                line.SetPositions(rope);
                if (hook != null && hook.gameObject.activeSelf)
                    hook.position = bobber.position + Vector3.down * 0.5f;
            }
            else if (line != null && holding && arms == Arms.Overhead)
            {
                rope = null;
                // Down into the dark, off the screen.
                Vector3 a = TipPoint;
                for (int i = 0; i < line.positionCount; i++)
                    line.SetPosition(i, a + Vector3.down * (i * 1.5f));
            }
        }

        void Rope(Vector3 a, Vector3 b)
        {
            float distance = Vector3.Distance(a, b);
            if (rope == null)
            {
                rope = new Vector3[RopePoints];
                ropeBefore = new Vector3[RopePoints];
                for (int i = 0; i < RopePoints; i++)
                    rope[i] = ropeBefore[i] = Vector3.Lerp(a, b, i / (RopePoints - 1f));
                ropeLength = distance;
            }
            // Slack: a little longer than the way across, so it hangs from the tip and lies on the water; pulled,
            // as long as the way. Paid out at once (the cast), taken in by the reel more slowly.
            float wanted = lineSlack ? distance * 1.05f + 0.6f : distance * 0.995f;
            ropeLength = wanted > ropeLength ? wanted : Mathf.MoveTowards(ropeLength, wanted, 4f * Time.deltaTime);
            ropeLength = Mathf.Max(ropeLength, distance * 0.99f);

            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            float water = Swimming.Level + 0.03f;
            float segment = ropeLength / (RopePoints - 1);
            const int steps = 2;
            float h = dt / steps;
            for (int step = 0; step < steps; step++)
            {
                for (int i = 1; i < RopePoints - 1; i++)
                {
                    Vector3 now = rope[i];
                    Vector3 speed = (now - ropeBefore[i]) * 0.985f;
                    bool wet = now.y <= water + 0.01f;
                    if (wet)
                        speed *= 0.8f;
                    ropeBefore[i] = now;
                    // A breath of wind across it.
                    Vector3 wind = new Vector3(Mathf.Sin(Time.time * 1.7f + i * 0.35f), 0f, Mathf.Cos(Time.time * 1.3f + i * 0.21f)) * 0.6f;
                    rope[i] = now + speed + (Vector3.down * 9.81f + (wet ? Vector3.zero : wind)) * (h * h);
                    if (rope[i].y < water)
                        rope[i].y = water;
                }
                for (int round = 0; round < 24; round++)
                {
                    rope[0] = a;
                    rope[RopePoints - 1] = b;
                    for (int i = 0; i < RopePoints - 1; i++)
                    {
                        Vector3 gap = rope[i + 1] - rope[i];
                        float length = gap.magnitude;
                        // A rope: it only keeps from stretching; slack, it just hangs.
                        if (length <= segment)
                            continue;
                        Vector3 fix = gap * ((length - segment) / length);
                        bool pinnedA = i == 0, pinnedB = i + 1 == RopePoints - 1;
                        if (pinnedA && pinnedB)
                            continue;
                        if (pinnedA)
                            rope[i + 1] -= fix;
                        else if (pinnedB)
                            rope[i] += fix;
                        else
                        {
                            rope[i] += fix * 0.5f;
                            rope[i + 1] -= fix * 0.5f;
                        }
                    }
                }
                rope[0] = a;
                rope[RopePoints - 1] = b;
            }
        }

        Vector3 HandsPoint()
        {
            Transform left = animator != null ? animator.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform right = animator != null ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (left != null && right != null)
                return (left.position + right.position) * 0.5f;
            return player.transform.position + player.transform.up * 0.3f + player.transform.forward * 0.45f;
        }

        void Pose()
        {
            Transform body = player.transform;
            Vector3 right = body.right;
            float upper, lower;
            switch (arms)
            {
                case Arms.Fishing: upper = -62f; lower = -28f; break;
                case Arms.Overhead: upper = -165f; lower = 0f; break;
                case Arms.Swim:
                    upper = -90f + Mathf.Sin(swimPhase * Mathf.PI) * 70f;
                    lower = -15f;
                    break;
                default: return;
            }
            foreach (HumanBodyBones arm in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
            {
                Transform bone = animator.GetBoneTransform(arm);
                if (bone == null)
                    continue;
                float swim = arms == Arms.Swim && arm == HumanBodyBones.RightUpperArm ? Mathf.Sin(swimPhase * Mathf.PI + Mathf.PI) * 70f - Mathf.Sin(swimPhase * Mathf.PI) * 70f : 0f;
                bone.rotation = Quaternion.AngleAxis(upper + swim, right) * bone.rotation;
            }
            foreach (HumanBodyBones arm in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm })
            {
                Transform bone = animator.GetBoneTransform(arm);
                if (bone != null)
                    bone.rotation = Quaternion.AngleAxis(lower, right) * bone.rotation;
            }
        }
    }
}
