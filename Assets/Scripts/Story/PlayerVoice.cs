using System.Collections;
using UnityEngine;

namespace Collection.Story
{
    // The character's own noises, on the character: hurt (a random one of `gotHit`, never the same twice in a row),
    // hurt badly (`gotHitBig`), landing from a fall (`fallDown`), and the long scream of the fall into the grassy
    // field (`longFall`). The rest of the story asks for them (PlayerVoice.Of(player).Hit()); a noise asked for
    // while the last is still going waits until it is nearly over, so two do not pile up.
    public class PlayerVoice : MonoBehaviour
    {
        public AudioClip[] gotHit;
        public AudioClip gotHitBig;
        public AudioClip fallDown;
        public AudioClip longFall;
        [Range(0f, 1f)] public float volume = 0.9f;
        public float pitchMin = 0.95f;
        public float pitchMax = 1.05f;

        AudioSource source;
        AudioClip lastHit;
        float busyUntil;

        public static PlayerVoice Of(Component thing) => thing != null ? thing.GetComponentInParent<PlayerVoice>() : null;

        AudioSource Source()
        {
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
            }
            return source;
        }

        // Hurt, `after` seconds from now (later, if the last noise is still going).
        public void Hit(float after = 0f)
        {
            if (gotHit == null || gotHit.Length == 0)
                return;
            int index = Random.Range(0, gotHit.Length);
            if (gotHit[index] == lastHit && gotHit.Length > 1)
                index = (index + Random.Range(1, gotHit.Length)) % gotHit.Length;
            lastHit = gotHit[index];
            Say(lastHit, after);
        }

        public void HitBig(float after = 0f) => Say(gotHitBig, after);

        public void FallDown(float after = 0f) => Say(fallDown, after);

        // Played now and as it is, whatever else is going (the long scream), and stopped by Quiet.
        public AudioSource Scream(AudioClip clip)
        {
            if (clip == null)
                return null;
            AudioSource s = Source();
            s.pitch = 1f;
            s.clip = clip;
            s.volume = volume;
            s.Play();
            busyUntil = Time.time + clip.length;
            return s;
        }

        public void Quiet()
        {
            if (source != null && source.clip != null && source.isPlaying)
                source.Stop();
            busyUntil = 0f;
        }

        void Say(AudioClip clip, float after)
        {
            if (clip != null)
                StartCoroutine(Saying(clip, after));
        }

        IEnumerator Saying(AudioClip clip, float after)
        {
            float at = Mathf.Max(Time.time + after, busyUntil);
            busyUntil = at + clip.length * 0.8f;
            while (Time.time < at)
                yield return null;
            AudioSource s = Source();
            s.pitch = Random.Range(pitchMin, pitchMax);
            s.PlayOneShot(clip, volume);
        }
    }
}
