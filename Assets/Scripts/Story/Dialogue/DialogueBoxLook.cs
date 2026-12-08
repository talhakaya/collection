using UnityEngine;
using UnityEngine.UI;

namespace Collection.Story
{
    // The dialogue box drawn like the menus' buttons: their nine pictures of drawn dashes round the edge
    // (Resources/Menu/ButtonLong-1 to 9), played on and back over and over, faintly, behind the words. On the
    // box's own object (its Image is the dark backing); the pictures go on a child made at the start, first among
    // the box's children so that the words are drawn over them.
    [RequireComponent(typeof(RectTransform))]
    public class DialogueBoxLook : MonoBehaviour
    {
        const string Pictures = "Menu/ButtonLong-";
        const int Frames = 9;

        [Tooltip("How much the dashes show (0 to 1): faint, so that they do not get in the way of the words.")]
        [Range(0f, 1f)] public float strength = 0.3f;
        [Tooltip("Pictures a second.")]
        public float frameRate = 8f;
        [Tooltip("How far the pictures reach past the box on each side (canvas pixels).")]
        public float spill = 6f;

        Sprite[] frames;
        Image dashes;

        void Awake()
        {
            frames = new Sprite[Frames];
            for (int i = 0; i < Frames; i++)
                frames[i] = Resources.Load<Sprite>(Pictures + (i + 1));
            if (frames[0] == null)
            {
                enabled = false;
                return;
            }

            var made = new GameObject("Dashes", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)made.transform;
            rect.SetParent(transform, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-spill, -spill);
            rect.offsetMax = new Vector2(spill, spill);
            dashes = made.GetComponent<Image>();
            dashes.raycastTarget = false;
            dashes.sprite = frames[0];
            // The pictures are white dashes on black: over the black box, only the dashes show.
            float alpha = QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.GammaToLinearSpace(strength) : strength;
            dashes.color = new Color(1f, 1f, 1f, alpha);
        }

        // On to the ninth and back to the first, round and round.
        void Update()
        {
            int round = (Frames - 1) * 2;
            int at = Mathf.FloorToInt(Time.unscaledTime * frameRate) % round;
            int shown = at < Frames ? at : round - at;
            if (dashes.sprite != frames[shown])
                dashes.sprite = frames[shown];
        }
    }
}
