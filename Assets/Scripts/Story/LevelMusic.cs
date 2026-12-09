using System;
using System.Collections.Generic;
using Collection.Saving;
using UnityEngine;

namespace Collection.Story
{
    // What a scene plays (StoryMusic): one in each scene that has music.
    //
    //   The track: the scene's own, from the start. In a story level, it can wait for a conversation to have been
    //   had (`after`) and stop for good once another has (`until`): in the desert, the flute only once the
    //   character has been sent off by the TV and the sea has gone (TelevisionEncounter.SeaIn), and not in its
    //   ending.
    //
    //   Places: while the character is within one, its own track instead (the village's). Only over the scene's
    //   track, not over a cue's.
    //
    //   Cues: a conversation or a cutscene starting or ending changes what plays from then on: a track, the
    //   scene's own again (`level`), or nothing.
    //
    // Tracks that loop come back in where they were left (StoryMusic's resume), so leaving the village and coming
    // back, or playing a game and coming back, carries on with them.
    public class LevelMusic : MonoBehaviour
    {
        public AudioClip track;
        public bool loop = true;
        [Tooltip("Not until this conversation has been had (empty: from the start).")]
        public string after;
        [Tooltip("Not once this conversation has started (empty: never stops).")]
        public string until;
        [Tooltip("Seconds to fade in at the start.")]
        public float fadeIn = 2f;

        [Serializable]
        public class Place
        {
            public string name;
            [Tooltip("The place's middle; or, if it has children (the houses of a village), each of them.")]
            public Transform middle;
            [Tooltip("How far from the middle (or from any of its children) the place reaches (m), on the ground.")]
            public float radius = 25f;
            [Tooltip("Or a box: inside this collider (the cave's zone), in place of the middle and radius.")]
            public Collider area;
            public AudioClip track;
        }
        public List<Place> places = new List<Place>();

        public enum When { Starts, Ends }

        [Serializable]
        public class Cue
        {
            [Tooltip("A conversation's name (its Yarn node), or a cutscene's id.")]
            public string what;
            public When when;
            [Tooltip("What plays from then on. Empty: nothing, unless `level` is ticked.")]
            public AudioClip track;
            public bool loop = true;
            [Tooltip("The scene's own track (and its places) again.")]
            public bool level;
            public float fade = 2f;
        }
        public List<Cue> cues = new List<Cue>();

        // Whether a cue has the music: the scene's track and its places wait.
        bool cued;
        bool hooked;

        // (Hooked before anything starts, so that a conversation starting with the scene is heard.)
        void Awake()
        {
            Hook();
        }

        void Start()
        {
            if (track != null && LevelOn())
                StoryMusic.Play(track, loop, loop, fadeIn);
        }

        bool Had(string conversation) =>
            !string.IsNullOrEmpty(conversation) && SaveManager.Slot.story.conversations.Contains(conversation);

        bool LevelOn() =>
            (string.IsNullOrEmpty(after) || Had(after)) && !Had(until) && !untilStarted && !TelevisionEncounter.SeaIn && !FieldArrival.Falling;

        bool untilStarted;

        // The scene's track or a place's, as the character goes about.
        void Update()
        {
            if (cued || track == null || !LevelOn())
                return;
            AudioClip wanted = track;
            PlayerMovement player = PlayerMovement.Current;
            if (player != null)
            {
                foreach (Place place in places)
                {
                    if ((place.middle == null && place.area == null) || place.track == null)
                        continue;
                    if (Within(place, player.transform.position))
                    {
                        wanted = place.track;
                        break;
                    }
                }
            }
            if (StoryMusic.Playing != wanted)
                StoryMusic.Play(wanted, true, true, 2f);
        }

        static bool Within(Place place, Vector3 at)
        {
            if (place.area != null)
                return place.area.enabled && place.area.gameObject.activeInHierarchy && place.area.bounds.Contains(at);
            if (place.middle.childCount == 0)
                return Near(place.middle.position, at, place.radius);
            foreach (Transform part in place.middle)
                if (Near(part.position, at, place.radius))
                    return true;
            return false;
        }

        static bool Near(Vector3 a, Vector3 b, float radius)
        {
            a.y = b.y = 0f;
            return (a - b).sqrMagnitude <= radius * radius;
        }

        void Hook()
        {
            if (hooked)
                return;
            hooked = true;
            foreach (NPCTrigger trigger in FindObjectsByType<NPCTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                NPCTrigger t = trigger;
                t.onConversationStart.AddListener(() => On(t.conversation, When.Starts));
                t.onConversationEnd.AddListener(() => On(t.conversation, When.Ends));
            }
            foreach (Cutscene cutscene in FindObjectsByType<Cutscene>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Cutscene c = cutscene;
                c.onStart.AddListener(() => On(c.id, When.Starts));
                c.onEnd.AddListener(() => On(c.id, When.Ends));
            }
        }

        void On(string what, When when)
        {
            if (when == When.Starts && !string.IsNullOrEmpty(until) && what == until)
                untilStarted = true;
            foreach (Cue cue in cues)
            {
                if (cue.what != what || cue.when != when)
                    continue;
                if (cue.level)
                {
                    cued = false;
                    if (track != null && LevelOn())
                        StoryMusic.Play(track, loop, loop, cue.fade);
                }
                else
                {
                    cued = true;
                    StoryMusic.Play(cue.track, cue.loop, cue.loop, cue.fade);
                }
            }
        }

        // For a level's own story (FieldStory: the chase): this plays from now on, over the scene's track and its
        // places, until GiveBack. Null: nothing.
        public void Take(AudioClip clip, bool loop = true, float fade = 2f)
        {
            cued = true;
            StoryMusic.Play(clip, loop, loop, fade);
        }

        public void GiveBack()
        {
            cued = false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
            foreach (Place place in places)
            {
                if (place.middle == null)
                    continue;
                if (place.middle.childCount == 0)
                    Gizmos.DrawWireSphere(place.middle.position, place.radius);
                foreach (Transform part in place.middle)
                    Gizmos.DrawWireSphere(part.position, place.radius);
            }
        }
    }
}
