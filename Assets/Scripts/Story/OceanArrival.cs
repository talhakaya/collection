using System.Collections;
using Collection.Saving;
using UnityEngine;

namespace Collection.Story
{
    // Coming to the ocean, the first time: out of the sky, as into the grassy field, but into the sea.
    //
    // The character falls from `height` metres over where it stands in the scene, turning over as it comes,
    // goes into the water with a splash, down under it, and comes back up swimming (Swimming takes over once it
    // is let go). The camera is the game's own, following it down: there is no grass here to come in ugly.
    //
    // Once in a save slot (StoryMemory "ocean arrived"), unless `everyTime` is ticked. Played straight from the
    // editor while the slot is at another level, it happens every time and is not written in the slot.
    [DefaultExecutionOrder(20)]
    public class OceanArrival : MonoBehaviour
    {
        const string Memory = "ocean arrived";

        public float height = 35f;
        public float gravity = 20f;
        [Tooltip("Turns over on the way down.")]
        public float turns = 1.2f;
        [Tooltip("How far under the water it goes (m) before coming back up, and how long that takes (s).")]
        public float under = 1.6f;
        public float upAgain = 1.4f;
        [Tooltip("The splash's drops: a particles material (see-through).")]
        public Material splash;
        public int drops = 60;
        [Tooltip("Every time the scene starts, not once in a slot.")]
        public bool everyTime;

        public static bool Arriving { get; private set; }

        IEnumerator Start()
        {
            bool slotsLevel = gameObject.scene.path == Collection.Controls.GameContext.StoryLevelScenes[StoryLevels.Current];
            if (!everyTime && slotsLevel && StoryMemory.Is(Memory, "yes"))
                yield break;
            // Played from the editor and come back from a game: back where it was (StoryDirector), not arriving.
            if (!slotsLevel && StoryLevels.EditorPlaceKept)
                yield break;
            PlayerMovement player = PlayerMovement.Current;
            if (player == null)
                yield break;
            Arriving = true;
            PlayerControl control = PlayerControl.Of(player);
            control.Take(this);
            Transform body = player.transform;
            Transform model = player.GetComponentInChildren<Animator>().transform;
            Vector3 modelPlace = model.localPosition;
            Quaternion modelTurn = model.localRotation;

            float level = Swimming.Level;
            Vector3 landing = body.position;
            float floor = level - (FindFirstObjectByType<Swimming>() is Swimming swim ? swim.floorDepth : 1.2f) + control.Standing;
            Vector3 at = new Vector3(landing.x, level + height, landing.z);
            control.MoveTo(at, body.rotation);
            yield return null;

            // Down, turning over about the middle of the body.
            float fall = 0f;
            float spin = 0f;
            float spinRate = turns * 360f / Mathf.Sqrt(2f * height / gravity);
            while (at.y > level + 0.2f)
            {
                fall += gravity * Time.deltaTime;
                at.y -= fall * Time.deltaTime;
                spin += spinRate * Time.deltaTime;
                control.MoveTo(at, body.rotation);
                model.localRotation = Quaternion.AngleAxis(spin, Vector3.right) * modelTurn;
                model.localPosition = modelPlace + Vector3.up * 0.9f - Quaternion.AngleAxis(spin, Vector3.right) * Vector3.up * 0.9f;
                yield return null;
            }

            // In: a splash, and on down a little.
            Splash(new Vector3(at.x, level, at.z));
            model.localRotation = modelTurn;
            model.localPosition = modelPlace;
            float deepest = floor - under;
            float speed = fall;
            while (at.y > deepest && speed > 0.5f)
            {
                speed = Mathf.MoveTowards(speed, 0f, 30f * Time.deltaTime);
                at.y = Mathf.Max(deepest, at.y - speed * Time.deltaTime);
                control.MoveTo(at, body.rotation);
                yield return null;
            }

            // And back up, swimming.
            float from = at.y;
            for (float t = 0f; t < upAgain; t += Time.deltaTime)
            {
                at.y = Mathf.Lerp(from, floor + 0.05f, Mathf.SmoothStep(0f, 1f, t / upAgain));
                control.MoveTo(at, body.rotation);
                yield return null;
            }
            control.MoveTo(new Vector3(at.x, floor + 0.05f, at.z), body.rotation);
            control.Release(this);
            Arriving = false;
            if (slotsLevel)
            {
                StoryMemory.Set(Memory, "yes");
                SaveManager.MarkDirty();
            }
        }

        void Splash(Vector3 at)
        {
            if (splash == null)
                return;
            var go = new GameObject("Splash");
            go.transform.position = at;
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = 1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.gravityModifier = 1.6f;
            main.startColor = new Color(0.92f, 0.97f, 1f, 0.9f);
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)drops) });
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = splash;
            particles.Play();
        }
    }
}
