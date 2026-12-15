using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // A fire of drawn flames (the user's drawings, Assets/Story/Fire): squares standing on the coals, each turned
    // to the camera, that keep being born, growing, swaying, rising a little and dying away, each a new drawing,
    // size and lean every time. Each flame's blend is its own mix of normal and additive (Flame shader). A light
    // flickers with them.
    //
    // `strength` (0..1) is how much fire there is: flames grow and die to it, so a fire can be lit (Light) or put
    // out by changing it.
    public class Fire : MonoBehaviour
    {
        public Texture2D[] drawings;
        [Tooltip("The Flame shader's material: each flame gets its own copy's values by a property block.")]
        public Material material;

        [Header("Flames")]
        public int count = 9;
        [Tooltip("How far from the middle flames stand (m), and how high above it they start.")]
        public float radius = 0.22f;
        public float baseHeight = 0.05f;
        [Tooltip("A flame's height at its tallest (m), smallest to largest.")]
        public Vector2 size = new Vector2(0.45f, 0.85f);
        [Tooltip("Seconds a flame lives, shortest to longest.")]
        public Vector2 life = new Vector2(0.55f, 1.1f);
        [Tooltip("How far a flame rises in its life (m).")]
        public float rise = 0.12f;
        [Tooltip("How far a flame leans and sways (degrees).")]
        public float lean = 14f;
        [Tooltip("The mix of additive blend, lowest to highest (0 normal, 1 additive).")]
        public Vector2 additive = new Vector2(0.15f, 0.85f);

        [Header("Light")]
        [Tooltip("Unticked: no light of its own (for fires that stand by others that have one: lights are few).")]
        public bool withLight = true;
        public Color lightColour = new Color(1f, 0.82f, 0.62f);
        public float lightIntensity = 3f;
        public float lightRange = 7f;

        [Range(0, 1)] public float strength = 1f;
        [Tooltip("How fast strength moves to where Light or PutOut sends it (per second).")]
        public float growSpeed = 1.2f;

        class Flame
        {
            public Transform transform;
            public MeshRenderer renderer;
            public float born, lifetime, height, aspect, roll, sway, swaySpeed;
            public Vector3 at;
        }

        readonly List<Flame> flames = new List<Flame>();
        MaterialPropertyBlock block;
        Light glow;
        float target = -1f;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            for (int i = 0; i < count; i++)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Flame";
                Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(transform, false);
                quad.layer = gameObject.layer;
                var flame = new Flame { transform = quad.transform, renderer = quad.GetComponent<MeshRenderer>() };
                flame.renderer.sharedMaterial = material;
                flame.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                flame.renderer.receiveShadows = false;
                flames.Add(flame);
                // Not all born together.
                Reborn(flame, Time.time - Random.Range(0f, life.y));
            }

            if (!withLight)
                return;
            var lamp = new GameObject("Fire Light");
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = Vector3.up * (size.y * 1.2f);
            glow = lamp.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = lightColour;
            glow.range = lightRange;
            glow.shadows = LightShadows.None;
        }

        // Lit from nothing (or from where it is) up to full.
        public void Light(bool fromNothing = true)
        {
            if (fromNothing)
                strength = 0f;
            target = 1f;
        }

        public void PutOut() => target = 0f;

        void Reborn(Flame flame, float at)
        {
            flame.born = at;
            flame.lifetime = Random.Range(life.x, life.y);
            Texture2D drawing = drawings != null && drawings.Length > 0 ? drawings[Random.Range(0, drawings.Length)] : null;
            flame.aspect = drawing != null ? drawing.width / (float)drawing.height : 0.75f;
            // The middle ones tallest.
            Vector2 spot = Random.insideUnitCircle * radius;
            float middle = 1f - spot.magnitude / Mathf.Max(radius, 0.0001f);
            flame.height = Mathf.Lerp(size.x, size.y, Mathf.Clamp01(middle * 0.7f + Random.value * 0.5f));
            flame.at = new Vector3(spot.x, baseHeight, spot.y);
            flame.roll = Random.Range(-lean, lean) * 0.5f;
            flame.sway = Random.Range(0f, 6.28f);
            flame.swaySpeed = Random.Range(5f, 9f);
            // A drawing the other way round half the time.
            bool mirrored = Random.value < 0.5f;

            flame.renderer.GetPropertyBlock(block);
            if (drawing != null)
                block.SetTexture("_BaseMap", drawing);
            block.SetVector("_BaseMap_ST", new Vector4(mirrored ? -1f : 1f, 1f, mirrored ? 1f : 0f, 0f));
            block.SetFloat("_Additive", Random.Range(additive.x, additive.y));
            flame.renderer.SetPropertyBlock(block);
        }

        void LateUpdate()
        {
            if (target >= 0f)
            {
                strength = Mathf.MoveTowards(strength, target, growSpeed * Time.deltaTime);
                if (strength == target)
                    target = -1f;
            }

            Camera view = Camera.main;
            Vector3 toCamera = view != null ? view.transform.position - transform.position : -transform.forward;
            toCamera.y = 0f;
            Quaternion facing = toCamera.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(-toCamera.normalized, Vector3.up) : transform.rotation;
            float scale = transform.lossyScale.y;

            foreach (Flame flame in flames)
            {
                float t = (Time.time - flame.born) / flame.lifetime;
                if (t >= 1f)
                {
                    Reborn(flame, Time.time);
                    t = 0f;
                }
                // Quick to grow, slower to die.
                float shape = t < 0.3f ? Mathf.SmoothStep(0f, 1f, t / 0.3f) : Mathf.SmoothStep(1f, 0f, (t - 0.3f) / 0.7f);
                float height = flame.height * Mathf.Lerp(0.35f, 1f, shape) * Mathf.Clamp01(shape * 3f) * strength;
                float width = height * flame.aspect * Mathf.Lerp(1.5f, 1.1f, t);
                float roll = flame.roll + Mathf.Sin(Time.time * flame.swaySpeed + flame.sway) * lean * 0.5f;

                Vector3 bottom = transform.TransformPoint(flame.at + Vector3.up * (rise * t));
                flame.transform.rotation = facing * Quaternion.Euler(0f, 0f, roll);
                // Standing on its bottom edge, which stays put as it turns.
                flame.transform.position = bottom + flame.transform.up * (height * scale * 0.5f);
                flame.transform.localScale = new Vector3(width, height, 1f);
                flame.renderer.enabled = height > 0.001f;
            }

            if (glow != null)
            {
                float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 7f, 0.3f) + 0.1f * Mathf.Sin(Time.time * 23f);
                glow.intensity = lightIntensity * strength * flicker;
                glow.enabled = strength > 0.01f;
            }
        }
    }
}
