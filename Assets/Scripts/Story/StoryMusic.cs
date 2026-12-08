using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // The music of the menu and the story: one track at a time, crossfading from one to the next.
    //
    // Made in the scene the first time something is played, and gone with the scene: a game's scene has its own
    // sounds. Where each track was when it stopped is kept (for as long as the game runs), so that a track asked
    // to `resume` comes back in where it left off: after a game, say, back in the level it was started from.
    //
    // The sources are marked as music (AudioKindOverride), so the settings' music volume applies to them. Under that,
    // it plays at `Level`, and lower still (`Ducked`) while a conversation is on, so the voices come through.
    //
    // (Gone with the scene: the duck starts again un-ducked, and a conversation is never carried across scenes.)
    public class StoryMusic : MonoBehaviour
    {
        static StoryMusic current;
        static readonly Dictionary<AudioClip, float> stoppedAt = new Dictionary<AudioClip, float>();

        // How loud the music is, all told; and how much of that while someone is talking.
        const float Level = 0.6f;
        const float Ducked = 0.45f;
        const float DuckSeconds = 0.5f;

        AudioSource[] sources;
        float[] targets, speeds, fades;
        int on;
        float duck = 1f;
        bool talking;

        // What is playing, or about to: null for nothing.
        public static AudioClip Playing => current != null ? current.sources[current.on].clip : null;

        // Fades into `clip` over `fade` seconds (out of whatever was playing). The same clip already playing goes
        // on as it is.
        public static void Play(AudioClip clip, bool loop = true, bool resume = false, float fade = 2f)
        {
            if (clip == null)
            {
                Silence(fade);
                return;
            }
            StoryMusic music = Get();
            AudioSource now = music.sources[music.on];
            if (now.clip == clip && now.isPlaying)
            {
                now.loop = loop;
                music.FadeTo(music.on, 1f, fade);
                return;
            }

            music.FadeOut(fade);
            music.on = 1 - music.on;
            AudioSource next = music.sources[music.on];
            next.Stop();
            next.clip = clip;
            next.loop = loop;
            next.volume = 0f;
            music.fades[music.on] = 0f;
            next.time = resume && stoppedAt.TryGetValue(clip, out float at) && at < clip.length - 1f ? at : 0f;
            next.Play();
            music.FadeTo(music.on, 1f, fade);
        }

        // Fades out whatever is playing.
        public static void Silence(float fade = 2f)
        {
            if (current != null)
                current.FadeOut(fade);
        }

        static StoryMusic Get()
        {
            if (current != null)
                return current;
            var made = new GameObject("Music");
            current = made.AddComponent<StoryMusic>();
            made.AddComponent<AudioKindOverride>().kind = AudioKind.Music;
            current.sources = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                AudioSource source = made.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 0f;
                current.sources[i] = source;
            }
            current.targets = new float[2];
            current.speeds = new float[2];
            current.fades = new float[2];
            DialogueMan.OnDialogueStarted += current.Talking;
            DialogueMan.OnDialogueComplete += current.NotTalking;
            return current;
        }

        void Talking() => talking = true;
        void NotTalking() => talking = false;

        void FadeTo(int i, float volume, float seconds)
        {
            targets[i] = volume;
            speeds[i] = seconds > 0f ? 1f / seconds : float.MaxValue;
        }

        // The one playing out, its place kept.
        void FadeOut(float seconds)
        {
            Remember(sources[on]);
            FadeTo(on, 0f, seconds);
        }

        static void Remember(AudioSource source)
        {
            if (source.clip != null && source.isPlaying)
                stoppedAt[source.clip] = source.time;
        }

        void Update()
        {
            // Where the one being listened to is, kept as it goes: by the time the scene is unloaded it has
            // already stopped.
            if (targets[on] > 0f)
                Remember(sources[on]);
            duck = Mathf.MoveTowards(duck, talking ? Ducked : 1f, (1f - Ducked) / DuckSeconds * Time.unscaledDeltaTime);
            for (int i = 0; i < 2; i++)
            {
                AudioSource source = sources[i];
                fades[i] = Mathf.MoveTowards(fades[i], targets[i], speeds[i] * Time.unscaledDeltaTime);
                source.volume = fades[i] * Level * duck;
                if (fades[i] <= 0f && targets[i] <= 0f && source.isPlaying)
                {
                    source.Stop();
                    source.clip = null;
                }
            }
        }

        void OnDestroy()
        {
            DialogueMan.OnDialogueStarted -= Talking;
            DialogueMan.OnDialogueComplete -= NotTalking;
            if (current == this)
                current = null;
        }
    }
}
