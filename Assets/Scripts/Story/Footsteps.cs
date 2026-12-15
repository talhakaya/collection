using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // The character's footsteps, after abide's, with its indoor set (wood walking, carpet running) everywhere, the
    // ground not looked at. A step every so often
    // while it moves along the ground, quicker the faster it goes, each a random clip (never the same one twice in
    // a row) at a slightly random pitch. A stop resets the timer partway, so the first step comes soon after setting
    // off but not at once.
    [RequireComponent(typeof(CharacterController))]
    public class Footsteps : MonoBehaviour
    {
        public List<AudioClip> walk = new List<AudioClip>();
        [Tooltip("Used from halfway between walking and sprinting speed.")]
        public List<AudioClip> run = new List<AudioClip>();
        [Range(0f, 1f)] public float volume = 0.5f;
        [Tooltip("Steps a second at walking speed and at sprinting speed; in between, in between.")]
        public float walkStepsPerSecond = 1.8f;
        public float sprintStepsPerSecond = 2.9f;
        public float walkSpeed = 1.9f;
        public float sprintSpeed = 5.72f;
        public float pitchMin = 0.85f;
        public float pitchMax = 1.15f;

        CharacterController controller;
        AudioSource source;
        Vector3 lastPosition;
        float timer;
        AudioClip lastClip;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            lastPosition = transform.position;
        }

        void Update()
        {
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            float dt = Time.deltaTime;
            float speed = dt > 0f ? delta.magnitude / dt : 0f;

            float rate = Mathf.Lerp(walkStepsPerSecond, sprintStepsPerSecond, Mathf.InverseLerp(walkSpeed, sprintSpeed, speed));
            float period = 1f / Mathf.Max(0.1f, rate);

            // Standing, in the air, carried off (a teleport, a ride), switched off or on the sea's floor (the desert
            // before it drains): no steps.
            if (speed < 0.3f || delta.magnitude > 1f || !controller.enabled || !controller.isGrounded || Swimming.Now
                || TelevisionEncounter.SeaIn)
            {
                timer = period * 0.6f;
                return;
            }

            timer += dt;
            if (timer < period)
                return;
            timer = 0f;
            Play(speed > (walkSpeed + sprintSpeed) * 0.5f && run.Count > 0 ? run : walk);
        }

        void Play(List<AudioClip> clips)
        {
            if (clips.Count == 0)
                return;
            int index = Random.Range(0, clips.Count);
            if (clips[index] == lastClip && clips.Count > 1)
                index = (index + Random.Range(1, clips.Count)) % clips.Count;
            lastClip = clips[index];
            source.pitch = Random.Range(pitchMin, pitchMax);
            source.PlayOneShot(lastClip, volume);
        }
    }
}
