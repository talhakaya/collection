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

        [Header("The lone man")]
        public QuestTarget loneGuy;
        [Tooltip("What he says before the chase is through.")]
        public NPCTrigger loneGuyTalk;
        [Tooltip("The level's last conversation: its start ends the chase, its end calls LevelBoss.Begin.")]
        public NPCTrigger loneGuyEnd;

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

            if (dayPeople != null)
                dayPeople.SetActive(!night);
            if (nightPeople != null)
                nightPeople.SetActive(night);

            if (loneGuy != null)
                loneGuy.pointed = night && survived;
            if (loneGuyTalk != null)
                loneGuyTalk.gameObject.SetActive(!(night && survived));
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

        // For the FieldJigsaw cutscene's start, a placeholder until the cubes are modelled and there is a real
        // jigsaw: through black, and the cubes are gone into what was made of them. (Give the cutscene a
        // duration of 2.5 seconds or so.)
        public void JigsawPlaceholder()
        {
            StartCoroutine(Jigsaw());
        }

        IEnumerator Jigsaw()
        {
            CanvasGroup black = Main.inst.camera.screenFade;
            yield return Fade(black, 1f, 0.5f);
            foreach (Artifact artifact in director.artifacts)
                if (artifact != null)
                    artifact.gameObject.SetActive(false);
            yield return new WaitForSeconds(1f);
            yield return Fade(black, 0f, 0.5f);
        }

        // For the lone man's last conversation, as it starts.
        public void EndChase()
        {
            Chasing = false;
            if (music != null)
                music.Take(null);
        }

        // For the end of the lone man's last conversation.
        public void EndLevel()
        {
            if (boss != null)
                boss.Begin();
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
