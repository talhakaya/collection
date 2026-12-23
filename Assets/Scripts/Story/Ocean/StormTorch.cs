using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // The torch on the storm island. Taken from its stand (the stand's NPCTrigger -> Take), it is carried in the
    // character's right hand. It catches from any fire it is held near (the campfire, a lit brazier) and lights
    // any brazier it is held near while burning.
    //
    // Out in the rain it burns down: `lifeInRain` seconds of rain and it is out, faster running (`runningTimes`).
    // Under anything (a roof, a rock: something over it within `coverHeight`) it burns up again. Into the sea:
    // out at once. Off the island it goes back to its stand.
    //
    // A bar over it (`meter`) shows how long it has left: emptying in the rain, filling under cover; shown only
    // while it is carried burning. (The user found it hard to tell how long they could stay out in the rain.)
    //
    // Every brazier lit: the island is solved.
    public class StormTorch : MonoBehaviour
    {
        public OceanIsland island;
        public StormWeather weather;
        public Fire fire;
        [Tooltip("Where it lies when not carried.")]
        public Transform stand;
        public NPCTrigger takeTrigger;
        public List<Brazier> braziers = new List<Brazier>();
        [Tooltip("Fires that are always lit, to light it from (the campfire).")]
        public List<Fire> alwaysLit = new List<Fire>();
        public float lifeInRain = 5f;
        public float runningTimes = 2f;
        public float coverHeight = 12f;
        [Tooltip("This near a fire (m): catches from it, or lights it.")]
        public float reach = 1.6f;
        [Tooltip("Held in the hand: where, from the hand bone, and how it leans from upright (degrees, the character's way).")]
        public Vector3 inHand = new Vector3(0f, 0.05f, 0.03f);
        public Vector3 inHandTurn = new Vector3(12f, 0f, 0f);
        [Header("Meter")]
        public Transform meter;
        [Tooltip("The bar's fill, a unit wide in the meter's space, shortened from the right as it burns down.")]
        public Transform meterFill;
        [Tooltip("How high over the character's middle it is (m): over the head.")]
        public float meterAbove = 1.75f;
        public AudioClip catchSound;
        public AudioClip outSound;

        Transform hand;
        bool carried;
        bool lit;
        float life;
        float caught;

        public bool Lit => lit;

        void Start()
        {
            // Its own, not under the torch: in the hand it would take the hand bone's scale.
            if (meter != null)
                meter.SetParent(null, true);
            life = lifeInRain;
            PutBack();
            if (island != null && island.SolvedBefore)
                foreach (Brazier brazier in braziers)
                    brazier.Light(false);
        }

        // For the stand's trigger.
        public void Take()
        {
            PlayerMovement player = PlayerMovement.Current;
            if (player == null || carried)
                return;
            Animator animator = player.GetComponentInChildren<Animator>();
            hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : player.transform;
            transform.SetParent(hand, false);
            carried = true;
            if (takeTrigger != null)
                takeTrigger.gameObject.SetActive(false);
        }

        void PutBack()
        {
            carried = false;
            transform.SetParent(stand, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            GoOut(false);
            if (takeTrigger != null)
                takeTrigger.gameObject.SetActive(true);
        }

        void Catch()
        {
            lit = true;
            life = lifeInRain;
            caught = 0f;
            if (catchSound != null)
                AudioSource.PlayClipAtPoint(catchSound, transform.position, 0.6f);
        }

        void GoOut(bool withSound)
        {
            if (lit && withSound && outSound != null)
                AudioSource.PlayClipAtPoint(outSound, transform.position, 0.7f);
            lit = false;
            fire.PutOut();
        }

        bool Covered()
        {
            Vector3 from = transform.position + Vector3.up * 0.3f;
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.up, coverHeight, ~0, QueryTriggerInteraction.Ignore))
            {
                if (PlayerMovement.Current != null && hit.collider.transform.IsChildOf(PlayerMovement.Current.transform))
                    continue;
                return true;
            }
            return false;
        }

        void Update()
        {
            if (!carried)
                return;
            if (island != null && !island.PlayerOn)
            {
                PutBack();
                return;
            }

            Vector3 at = transform.position;
            if (lit)
            {
                if (Swimming.Now)
                {
                    GoOut(true);
                }
                else
                {
                    bool raining = weather == null || weather.Amount > 0.4f;
                    if (raining && !Covered())
                        life -= Time.deltaTime * (Main.inst.input.sprint ? runningTimes : 1f);
                    else
                        life = Mathf.MoveTowards(life, lifeInRain, Time.deltaTime * lifeInRain);
                    // Smaller as it goes; grown in a moment once caught.
                    caught = Mathf.MoveTowards(caught, 1f, Time.deltaTime * 2.5f);
                    fire.strength = caught * Mathf.Lerp(0.25f, 1f, life / lifeInRain);
                    if (life <= 0f)
                        GoOut(true);
                }
            }

            if (!lit && !Swimming.Now)
            {
                foreach (Fire source in alwaysLit)
                    if (source != null && Near(source.transform.position, at))
                    {
                        Catch();
                        break;
                    }
                if (!lit)
                    foreach (Brazier brazier in braziers)
                        if (brazier.Lit && Near(brazier.FirePoint, at))
                        {
                            Catch();
                            break;
                        }
            }

            if (lit)
            {
                foreach (Brazier brazier in braziers)
                {
                    if (!brazier.Lit && Near(brazier.FirePoint, at))
                    {
                        brazier.Light(true);
                        if (island != null && braziers.TrueForAll(b => b.Lit))
                            island.Solve();
                    }
                }
            }
        }

        // Held upright in the fist whatever the hand is doing (the walk swings it).
        void LateUpdate()
        {
            if (carried && hand != null)
            {
                transform.position = hand.position + hand.rotation * inHand;
                Vector3 facing = hand.root.forward;
                facing.y = 0f;
                transform.rotation = Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? facing : Vector3.forward) * Quaternion.Euler(inHandTurn);
            }
            ShowMeter();
        }

        void ShowMeter()
        {
            if (meter == null)
                return;
            bool shown = carried && lit;
            if (meter.gameObject.activeSelf != shown)
                meter.gameObject.SetActive(shown);
            if (!shown)
                return;
            Camera view = Camera.main;
            // Over the head, facing the camera.
            PlayerMovement player = PlayerMovement.Current;
            meter.position = (player != null ? player.transform.position : transform.position) + Vector3.up * meterAbove;
            if (view != null)
                meter.rotation = view.transform.rotation;
            float left = Mathf.Clamp01(life / lifeInRain);
            meterFill.localScale = new Vector3(left, 1f, 0.001f);
            meterFill.localPosition = new Vector3((left - 1f) * 0.5f, 0f, -0.01f);
        }

        bool Near(Vector3 fireAt, Vector3 at)
        {
            Vector3 off = fireAt - at;
            return off.magnitude < reach;
        }
    }
}
