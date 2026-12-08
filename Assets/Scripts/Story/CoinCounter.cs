using Collection.Saving;
using TMPro;
using UnityEngine;

namespace Collection.Story
{
    // How many coins the character has, on the screen: shown when a coin is got, for `shownFor` seconds after the
    // last one, then faded away. The coins themselves are in the save slot.
    //
    // Each coin got rings: the first a C4, and each one that comes soon after the last (`run` seconds) the next note
    // up the C major scale, D4, E4... to B6, then round to C4 again. The note is made from the sound recorded a
    // given octave up (notes: C4, C5, C6) and pitched up from there by up to 11 semitones, as a sound cannot be
    // pitched up further than 3 times.
    public class CoinCounter : MonoBehaviour
    {
        public CanvasGroup group;
        public TextMeshProUGUI text;
        public float shownFor = 5f;
        public float fadeTime = 0.8f;

        [Header("Sound")]
        [Tooltip("The coin's sound as a C4, a C5 and a C6.")]
        public AudioClip[] notes = new AudioClip[3];
        [Range(0f, 1f)] public float volume = 0.7f;
        [Tooltip("Seconds within which the next coin goes a note higher.")]
        public float run = 0.6f;

        // The C major scale, in semitones up from C.
        static readonly int[] Scale = { 0, 2, 4, 5, 7, 9, 11 };
        const int Voices = 6;
        AudioSource[] voices;
        int nextVoice, step = -1;
        float lastRing = -100f;

        static CoinCounter inst;
        float sinceLast = float.MaxValue;
        int shown = -1;
        // Coins that are the character's already but are still flying to it: not counted on the screen yet.
        int onTheWay;

        public static int Coins => SaveManager.Slot.story.coins;

        void Awake()
        {
            inst = this;
            group.alpha = 0f;
        }

        public static void Add(int coins)
        {
            SaveManager.Slot.story.coins += coins;
            SaveManager.MarkDirty();
            if (inst != null)
            {
                inst.sinceLast = 0f;
                inst.Ring();
            }
        }

        // Coins that have come out of something and are on their way to the character (Coin). They are in the slot
        // from this moment, all at once: the flight is for show, and leaving in the middle of it loses nothing.
        // The screen counts each as it gets there (Arrived).
        public static void Sent(int coins)
        {
            SaveManager.Slot.story.coins += coins;
            SaveManager.MarkDirty();
            if (inst != null)
                inst.onTheWay += coins;
        }

        public static void Arrived()
        {
            if (inst == null)
                return;
            inst.onTheWay = Mathf.Max(0, inst.onTheWay - 1);
            inst.sinceLast = 0f;
            inst.Ring();
        }

        // The next note up, or the first again after a pause.
        void Ring()
        {
            float now = Time.unscaledTime;
            step = now - lastRing <= run ? (step + 1) % (Scale.Length * notes.Length) : 0;
            lastRing = now;
            int octave = step / Scale.Length;
            AudioClip clip = notes.Length > octave ? notes[octave] : null;
            if (clip == null)
                return;
            if (voices == null)
            {
                voices = new AudioSource[Voices];
                for (int i = 0; i < Voices; i++)
                {
                    voices[i] = gameObject.AddComponent<AudioSource>();
                    voices[i].playOnAwake = false;
                    voices[i].spatialBlend = 0f;
                }
            }
            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            voice.clip = clip;
            voice.volume = volume;
            voice.pitch = Mathf.Pow(2f, Scale[step % Scale.Length] / 12f);
            voice.Play();
        }

        // Shows the counter without anything being got: for a shop, say.
        public static void Show()
        {
            if (inst != null)
                inst.sinceLast = 0f;
        }

        void Update()
        {
            sinceLast += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(1f - (sinceLast - shownFor) / fadeTime);
            if (group.alpha <= 0f)
                return;

            int coins = Coins - onTheWay;
            if (coins != shown)
            {
                shown = coins;
                text.text = coins == 1 ? "1 coin" : coins + " coins";
            }
        }
    }
}
