using System.Collections;
using System.Collections.Generic;
using Collection.Saving;
using UnityEngine;

namespace Collection.Story
{
    // How the grassy field's story goes, after the arrival (FieldArrival) and the villager's talk:
    //
    //   Nothing is pointed to (but the bicycle): the village is to be found. The cubes can be won already, if they
    //   are come across.
    //
    //   The first time the character is in the village (`village`), the elder calls out from the big house's roof
    //   (`elderCall`), and is pointed to until talked to (`elderMission`). From then on the cubes not won yet are
    //   pointed to; while some are still out there the elder only says so (`elderWaiting`).
    //
    //   With every cube won, the elder is pointed to again and has the level's big talk (StoryDirector's
    //   allArtifactsTrigger, onlyOnce): the cubes are put together (a cutscene) and night falls (another: FieldNight).
    //   At its end the chase starts (BeginChase).
    //
    //   The chase: the day's people are gone and the night's (`nightPeople`, each a Chaser, the elder among them)
    //   come after the character, to the chase's own music. Caught while standing (not down, not getting up, not
    //   rolling, not just up again), the character falls; on the bicycle, it is thrown off. Caught twice, it all
    //   starts again from `chaseStart`, everyone back where they wait. Got through for `surviveFor` seconds, the
    //   lone man in the house by the west pond is pointed to; they keep chasing, but not into his place (`safe`).
    //   Talking to him (`loneGuyEnd`) ends the chase and the level: the couch, and the level's boss (LevelBoss).
    //
    // All of it is kept in the save slot (the conversations had, StoryMemory "field chase"), so the level starts as
    // it was left; left in the middle of the chase, it starts again from its beginning.
    [DefaultExecutionOrder(10)]
    public class FieldStory : MonoBehaviour
    {
        const string ChaseMemory = "field chase";

        public StoryDirector director;
        public LevelMusic music;
        public LevelBoss boss;

        [Header("The village and the elder")]
        [Tooltip("Being in here the first time has the elder call out.")]
        public Collider village;
        [Tooltip("The elder calling out (onlyOnce, no collider: started from here).")]
        public NPCTrigger elderCall;
        [Tooltip("The elder giving the mission (onlyOnce).")]
        public NPCTrigger elderMission;
        [Tooltip("The elder while cubes are still out there.")]
        public NPCTrigger elderWaiting;
        [Tooltip("Pointing to the elder.")]
        public QuestTarget elder;

        [Header("Day and night")]
        [Tooltip("The village's people by day, the elder among them: gone once the chase starts.")]
        public GameObject dayPeople;
        [Tooltip("The village's people at night, each a Chaser where it waits: there once the chase starts.")]
        public GameObject nightPeople;

        [Header("The chase")]
        public AudioClip chaseTrack;
        [Tooltip("Where the character starts the chase again from, after being caught twice or coming back to it.")]
        public Transform chaseStart;
        public float surviveFor = 60f;
        [Tooltip("How many times the character can be caught before it starts again.")]
        public int caughtTimes = 2;
        [Tooltip("Seconds after getting up before the character can be caught again.")]
        public float grace = 2f;
        [Tooltip("Where they do not follow: the lone man's place.")]
        public Collider safe;

        [Header("The crafting and the fires")]
        [Tooltip("The artifacts crafted into a fire (a Campfire, its Fire unlit): there from the crafting on. Its children Gasoline, Kindling and Flint are the other three artifacts laid by the coal, gone as it lights.")]
        public GameObject campfire;
        [Tooltip("The crafting played as a jigsaw. None: the pieces are laid by the coal and the fire takes, as a cutscene.")]
        public FieldJigsaw jigsaw;
        [Tooltip("The village burning: a big fire in every house's doorway (but the lone man's), each a wall nobody gets through. There from nightfall on.")]
        public GameObject villageFires;
        [Tooltip("Seconds of the crafting: on the black, then looking at the pieces before the fire takes, then the fire growing.")]
        public float craftLook = 1f;
        public float craftBurn = 1.6f;

        [Header("The lone man")]
        public QuestTarget loneGuy;
        [Tooltip("What he says before the chase is through.")]
        public NPCTrigger loneGuyTalk;
        [Tooltip("The level's last conversation: its start ends the chase, its end calls LevelBoss.Begin.")]
        public NPCTrigger loneGuyEnd;
        [Tooltip("The spare mat the character sleeps on at the end: a box, its forward toward where the head goes, its scale its size.")]
        public Transform mat;
        [Tooltip("How high above the mat the body's back lies (m): the body's own thickness behind its middle.")]
        public float lieAbove = 0.12f;

        public bool Chasing { get; private set; }
        public float ChaseStartedAt { get; private set; }

        readonly List<Chaser> chasers = new List<Chaser>();
        float chaseTime;
        int caught;
        bool restarting;
        bool wasDown;
        float graceUntil;

        static bool Had(string conversation) =>
            !string.IsNullOrEmpty(conversation) && SaveManager.Slot.story.conversations.Contains(conversation);

        static bool Survived => StoryMemory.Is(ChaseMemory, "survived");

        bool BigTalkHad => Chasing || (director.allArtifactsTrigger != null && Had(director.allArtifactsTrigger.conversation));

        bool AllWon
        {
            get
            {
                foreach (Artifact artifact in director.artifacts)
                    if (artifact != null && !artifact.Won)
                        return false;
                return director.artifacts.Count > 0;
            }
        }

        void OnEnable()
        {
            DialogueMan.OnDialogueComplete += AfterTalk;
        }

        void OnDisable()
        {
            DialogueMan.OnDialogueComplete -= AfterTalk;
        }

        void Start()
        {
            if (nightPeople != null)
                nightPeople.GetComponentsInChildren(true, chasers);
            foreach (Chaser chaser in chasers)
                chaser.story = this;

            if (BigTalkHad)
                BeginChase(!Survived);
            else
                Apply();
        }

        // Who is there, what can be talked to and what is pointed to, as the story stands.
        void Apply()
        {
            bool called = Had(elderCall.conversation);
            bool mission = Had(elderMission.conversation);
            bool night = BigTalkHad;
            bool allWon = AllWon;
            bool survived = Survived;

            director.pointToArtifacts = mission && !night;
            if (!called)
                elderCall.gameObject.SetActive(true);
            elderMission.gameObject.SetActive(!mission);
            if (elderWaiting != null)
                elderWaiting.gameObject.SetActive(mission && !allWon && !night);
            NPCTrigger bigTalk = director.allArtifactsTrigger;
            if (bigTalk != null && !night)
                bigTalk.gameObject.SetActive(mission && allWon);
            if (elder != null)
                elder.pointed = !night && ((called && !mission) || (mission && allWon));

            if (campfire != null && night)
                campfire.SetActive(true);
            if (villageFires != null)
                villageFires.SetActive(night);

            if (dayPeople != null)
                dayPeople.SetActive(!night);
            if (nightPeople != null)
                nightPeople.SetActive(night);

            if (loneGuy != null)
                loneGuy.pointed = night && survived;
            if (loneGuyTalk != null)
                // (By day only: at night, before the chase is got through, he has nothing to say yet.)
                loneGuyTalk.gameObject.SetActive(!night);
            if (loneGuyEnd != null)
                loneGuyEnd.gameObject.SetActive(night && survived);
        }

        // After any conversation, once it has been noted as had.
        void AfterTalk()
        {
            StartCoroutine(ApplyNextFrame());
        }

        IEnumerator ApplyNextFrame()
        {
            yield return null;
            Apply();
        }

        void Update()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null)
                return;

            // The elder's call, the first time the character is in the village.
            if (!Chasing && elderCall.isActiveAndEnabled && !Had(elderCall.conversation) && village != null
                && village.bounds.Contains(player.transform.position) && !FieldArrival.Arriving
                && !Main.inst.dialogue.IsTalking() && PlayerControl.Of(player).Free)
                elderCall.TryStartDialogue();

            if (!Chasing)
                return;

            Ragdoll ragdoll = player.GetComponent<Ragdoll>();
            bool down = ragdoll != null && ragdoll.Down;
            if (wasDown && !down)
                graceUntil = Time.time + grace;
            wasDown = down;

            if (!restarting && !Main.inst.dialogue.IsTalking())
            {
                chaseTime += Time.deltaTime;
                if (chaseTime >= surviveFor && !Survived)
                {
                    StoryMemory.Set(ChaseMemory, "survived");
                    Apply();
                }
            }
        }

        // ---- The chase ---------------------------------------------------------------------------------------------

        // For the end of the elder's big talk; and on loading a slot that is in the chase. `fromTheStart`: the
        // character is put at chaseStart.
        public void BeginChase() => BeginChase(false);

        void BeginChase(bool fromTheStart)
        {
            Chasing = true;
            // The cubes went into what the elder made of them.
            foreach (Artifact artifact in director.artifacts)
                if (artifact != null)
                    artifact.gameObject.SetActive(false);
            Apply();
            foreach (Chaser chaser in chasers)
                chaser.GoHome();
            Restart();
            if (fromTheStart)
                PutAtStart();
            if (music != null)
                music.Take(chaseTrack);
        }

        void Restart()
        {
            ChaseStartedAt = Time.time;
            chaseTime = 0f;
            caught = 0;
            graceUntil = Time.time + grace;
        }

        void PutAtStart()
        {
            if (chaseStart == null)
                return;
            PlayerMovement player = PlayerMovement.Current;
            if (player == null)
                return;
            PlayerControl control = PlayerControl.Of(player);
            control.MoveTo(chaseStart.position + Vector3.up * control.Standing, Quaternion.Euler(0f, chaseStart.eulerAngles.y, 0f));
            player.Velocity = Vector3.zero;
        }

        // For the FieldJigsaw cutscene's start (a cutscene that is untilFinished): the artifacts are crafted into
        // a fire, by the player as a jigsaw (FieldJigsaw); then, out of the black, it burns on the elder's roof.
        // Without the jigsaw: through black, the four of them lie on the roof as in the user's drawing - the coal
        // heaped, the kindling on it, the gasoline and the flint by it - and the fire takes on the coal and the
        // other three are gone into it.
        public void Craft()
        {
            StartCoroutine(jigsaw != null ? CraftingJigsaw() : Crafting());
        }

        IEnumerator CraftingJigsaw()
        {
            foreach (Artifact artifact in director.artifacts)
                if (artifact != null)
                    artifact.gameObject.SetActive(false);
            Transform player = PlayerMovement.Current.transform;
            yield return jigsaw.Play(player.position, player.gameObject.layer);

            // On black: the fire made is on the roof, burning.
            if (campfire != null)
            {
                campfire.SetActive(true);
                foreach (Transform child in campfire.transform)
                    if (child.GetComponent<Fire>() == null && child.name != "Coal")
                        child.gameObject.SetActive(false);
                Fire fire = campfire.GetComponentInChildren<Fire>(true);
                if (fire != null)
                    fire.strength = 1f;
            }
            Main.inst.camera.Cut();
            yield return new WaitForSeconds(0.3f);
            yield return Fade(Main.inst.camera.screenFade, 0f, 0.6f);
            Cutscene.FinishRunning();
        }

        IEnumerator Crafting()
        {
            CanvasGroup black = Main.inst.camera.screenFade;
            yield return Fade(black, 1f, 0.5f);
            foreach (Artifact artifact in director.artifacts)
                if (artifact != null)
                    artifact.gameObject.SetActive(false);

            Fire fire = campfire != null ? campfire.GetComponentInChildren<Fire>(true) : null;
            var pieces = new List<Transform>();
            if (campfire != null)
            {
                campfire.SetActive(true);
                foreach (Transform child in campfire.transform)
                    if (child.GetComponent<Fire>() == null && child.name != "Coal")
                    {
                        child.gameObject.SetActive(true);
                        pieces.Add(child);
                    }
            }
            if (fire != null)
            {
                fire.strength = 0f;
                fire.PutOut();
            }
            yield return new WaitForSeconds(0.4f);
            yield return Fade(black, 0f, 0.5f);
            yield return new WaitForSeconds(craftLook);

            // The fire takes, and the gasoline, the kindling and the flint shrink away into it.
            if (fire != null)
                fire.Light();
            var sizes = new List<Vector3>();
            foreach (Transform piece in pieces)
                sizes.Add(piece.localScale);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
            {
                for (int i = 0; i < pieces.Count; i++)
                    pieces[i].localScale = sizes[i] * Mathf.SmoothStep(1f, 0f, t);
                yield return null;
            }
            for (int i = 0; i < pieces.Count; i++)
            {
                pieces[i].gameObject.SetActive(false);
                pieces[i].localScale = sizes[i];
            }
            yield return new WaitForSeconds(craftBurn);
            Cutscene.FinishRunning();
        }

        // For the Night cutscene's start, as night falls: the village is on fire.
        public void BurnTheVillage()
        {
            if (villageFires != null)
                villageFires.SetActive(true);
        }

        // For the lone man's last conversation, as it starts.
        public void EndChase()
        {
            Chasing = false;
            if (music != null)
                music.Take(null);
        }

        // For the end of the lone man's last conversation: the character goes to sleep on the spare mat (`mat`),
        // then the couch and the boss.
        public void EndLevel()
        {
            StartCoroutine(GoToSleep());
        }

        // To the foot of the mat, walking, along the navigation mesh; turned away from its head; down on its back
        // along it; the face on the screen goes off; then black, and the level is over.
        IEnumerator GoToSleep()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player != null && mat != null)
            {
                PlayerControl control = PlayerControl.Of(player);
                control.Take(this, false);
                CharacterController body = player.GetComponent<CharacterController>();
                Animator animator = player.GetComponentInChildren<Animator>();

                // The mat's foot: its middle, back along it by a little less than half its length.
                Vector3 head = mat.forward;
                Vector3 foot = mat.position - head * (mat.lossyScale.z * 0.5f - 0.1f);
                var corners = new List<Vector3>();
                var path = new UnityEngine.AI.NavMeshPath();
                if (UnityEngine.AI.NavMesh.SamplePosition(player.transform.position, out var from, 2f, ~0)
                    && UnityEngine.AI.NavMesh.SamplePosition(foot, out var to, 2f, ~0)
                    && UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position, ~0, path)
                    && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
                    corners.AddRange(path.corners);
                corners.Add(foot);

                const float walk = 1.9f;
                float gave = Time.time + 12f;
                foreach (Vector3 corner in corners)
                {
                    while (Time.time < gave)
                    {
                        Vector3 way = corner - player.transform.position;
                        way.y = 0f;
                        if (way.magnitude < 0.08f)
                            break;
                        Quaternion facing = Quaternion.LookRotation(way, Vector3.up);
                        player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, facing, 420f * Time.deltaTime);
                        Vector3 step = way.normalized * Mathf.Min(walk * Time.deltaTime, way.magnitude);
                        body.Move(step + Vector3.down * 2f * Time.deltaTime);
                        Walking(animator, walk);
                        yield return null;
                    }
                }
                Walking(animator, 0f);

                // Turned with its back to the mat's head, to lie down backwards along it.
                Quaternion away = Quaternion.LookRotation(-head, Vector3.up);
                while (Quaternion.Angle(player.transform.rotation, away) > 1f)
                {
                    player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, away, 300f * Time.deltaTime);
                    Walking(animator, 0f);
                    yield return null;
                }
                yield return new WaitForSeconds(0.3f);

                // Down onto its back: the body tipped over backwards about its feet, onto the mat.
                control.Take(this, true);
                TelevisionHead tv = player.GetComponentInChildren<TelevisionHead>();
                if (tv != null)
                    tv.keepFullSize = true;
                if (animator != null)
                {
                    Transform model = animator.transform;
                    Quaternion standing = model.localRotation;
                    Vector3 place = model.localPosition;
                    float matTop = mat.position.y + mat.lossyScale.y * 0.5f;
                    float lift = matTop - player.transform.position.y + control.Standing - 0.02f + lieAbove;
                    for (float t = 0f; t < 1f; t += Time.deltaTime / 1.3f)
                    {
                        float eased = Mathf.SmoothStep(0f, 1f, t);
                        model.localRotation = Quaternion.Euler(-90f * eased, 0f, 0f) * standing;
                        model.localPosition = place + Vector3.up * (lift * eased);
                        yield return null;
                    }
                    model.localRotation = Quaternion.Euler(-90f, 0f, 0f) * standing;
                    model.localPosition = place + Vector3.up * lift;
                }

                // Asleep: the screen goes off.
                yield return new WaitForSeconds(1.2f);
                ScreenFace face = player.GetComponentInChildren<ScreenFace>();
                if (face != null)
                    face.TurnOff();
                yield return new WaitForSeconds(1.8f);
            }

            yield return Fade(Main.inst.camera.screenFade, 1f, 1.5f);
            yield return new WaitForSeconds(0.5f);
            if (boss != null)
                boss.Begin();
        }

        static readonly int VelZParam = Animator.StringToHash("VelZ");
        static readonly int VelXParam = Animator.StringToHash("VelX");
        static readonly int SpeedParam = Animator.StringToHash("Speed");

        static void Walking(Animator animator, float speed)
        {
            if (animator == null)
                return;
            animator.SetFloat(VelXParam, 0f, 0.1f, Time.deltaTime);
            animator.SetFloat(VelZParam, speed, 0.1f, Time.deltaTime);
            animator.SetFloat(SpeedParam, speed, 0.1f, Time.deltaTime);
        }

        public bool Safe(Vector3 at) => safe != null && safe.bounds.Contains(at);

        bool Upright(PlayerMovement player)
        {
            if (restarting || Time.time < graceUntil || Main.inst.dialogue.IsTalking())
                return false;
            Ragdoll ragdoll = player.GetComponent<Ragdoll>();
            if (ragdoll != null && (ragdoll.Down || ragdoll.GettingUp))
                return false;
            PlayerRoll roll = player.GetComponent<PlayerRoll>();
            return roll == null || !roll.Rolling;
        }

        // A chaser has reached the character.
        public void Touched(Chaser chaser)
        {
            PlayerMovement player = PlayerMovement.Current;
            if (!Chasing || player == null || !Upright(player))
                return;
            caught++;
            graceUntil = Time.time + grace;

            Bicycle bicycle = director.bicycle;
            if (bicycle != null && bicycle.Ridden)
            {
                bicycle.Throw();
            }
            else
            {
                Ragdoll ragdoll = player.GetComponent<Ragdoll>();
                if (ragdoll != null)
                {
                    Vector3 away = player.transform.position - chaser.transform.position;
                    away.y = 0f;
                    away = away.sqrMagnitude > 0.001f ? away.normalized : player.transform.forward;
                    // The one cry, as they get hold of it, and not another on landing.
                    ragdoll.landing = Ragdoll.Landing.Nothing;
                    Transform model = ragdoll.animator.transform;
                    ragdoll.Fall(away * 4f + Vector3.up * 2.5f, Vector3.Cross(Vector3.up, away) * 4f, model.localPosition, model.localRotation);
                }
                PlayerVoice.Of(player)?.Hit();
            }

            if (caught >= caughtTimes)
                StartCoroutine(StartOver());
        }

        // Caught too often: from the chase's beginning again, through black.
        IEnumerator StartOver()
        {
            restarting = true;
            PlayerMovement player = PlayerMovement.Current;
            Ragdoll ragdoll = player != null ? player.GetComponent<Ragdoll>() : null;
            if (ragdoll != null)
                ragdoll.held = true;
            yield return new WaitForSeconds(1.5f);

            CanvasGroup black = Main.inst.camera.screenFade;
            yield return Fade(black, 1f, 0.6f);
            if (ragdoll != null)
            {
                ragdoll.held = false;
                ragdoll.StandUpNow();
            }
            PutAtStart();
            foreach (Chaser chaser in chasers)
                chaser.GoHome();
            // (From now, so that nobody sets off again while it is still black; and again as it clears.)
            Restart();
            yield return new WaitForSeconds(0.4f);
            restarting = false;
            Restart();
            yield return Fade(black, 0f, 0.6f);
        }

        static IEnumerator Fade(CanvasGroup black, float to, float seconds)
        {
            if (black == null)
                yield break;
            while (!Mathf.Approximately(black.alpha, to))
            {
                black.alpha = Mathf.MoveTowards(black.alpha, to, Time.unscaledDeltaTime / seconds);
                yield return null;
            }
        }
    }
}
