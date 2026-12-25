using UnityEngine;

namespace Collection.Story
{
    // The storm over the storm island (Over-Eating 101's): nearer the island the day grows dark, rain falls round
    // the camera, slanting in the wind, splashing round the character's feet, and now and then lightning shows
    // everything for a moment. (Heavier since the user's play: it did not feel like a storm. Both rains are plain
    // particle systems, about 5000 drops and 300 splashes alive at most.)
    //
    // How much storm there is goes from none at `outer` metres from this object's middle to all of it at `inner`.
    // What it changes - the sun, the ambient light, the sky's exposure, fog - is taken as it is when the scene
    // starts and given back as the storm lifts. The sky is a copy of the scene's, so the asset is never changed.
    [DefaultExecutionOrder(100)]
    public class StormWeather : MonoBehaviour
    {
        public float inner = 30f;
        public float outer = 70f;
        public Light sun;
        [Range(0f, 1f)] public float sunLeft = 0.04f;
        [Range(0f, 1f)] public float ambientLeft = 0.08f;
        [Range(0f, 1f)] public float skyLeft = 0.12f;
        public Color fogColour = new Color(0.05f, 0.06f, 0.09f);
        public float fogDensity = 0.035f;

        [Header("Rain")]
        public Material rainMaterial;
        public float rainPerSecond = 5000f;
        public float splashesPerSecond = 900f;
        [Tooltip("The wind: the rain's sideways speed (m/s), x and z.")]
        public Vector2 wind = new Vector2(8f, 3f);
        [Tooltip("The island's ground over this object (m), where the splashes are.")]
        public float groundHeight = 1.03f;

        [Header("Lightning")]
        [Tooltip("Seconds between flashes, shortest to longest.")]
        public Vector2 lightningEvery = new Vector2(6f, 14f);
        public float flashIntensity = 2.2f;
        public AudioClip thunder;

        public float Amount { get; private set; }

        float sunIntensity;
        Color ambient;
        float ambientIntensity;
        bool fog;
        Color fogWas;
        float densityWas;
        FogMode fogModeWas;
        Material skyCopy;
        Material skyWas;
        float exposureWas = 1f;
        ParticleSystem rain;
        ParticleSystem splashes;
        float nextFlash;
        float flash;

        void Start()
        {
            if (sun == null)
                sun = RenderSettings.sun;
            if (sun != null)
                sunIntensity = sun.intensity;
            ambient = RenderSettings.ambientLight;
            ambientIntensity = RenderSettings.ambientIntensity;
            fog = RenderSettings.fog;
            fogWas = RenderSettings.fogColor;
            densityWas = RenderSettings.fogDensity;
            fogModeWas = RenderSettings.fogMode;
            skyWas = RenderSettings.skybox;
            if (skyWas != null && skyWas.HasProperty("_Exposure"))
            {
                skyCopy = new Material(skyWas) { name = skyWas.name + " (storm)" };
                exposureWas = skyWas.GetFloat("_Exposure");
                RenderSettings.skybox = skyCopy;
            }
            MakeRain();
            nextFlash = Time.time + Random.Range(lightningEvery.x, lightningEvery.y);
        }

        static readonly int GlowDim = Shader.PropertyToID("_GlowDim");

        void OnDestroy()
        {
            Apply(0f, 0f);
            Shader.SetGlobalFloat(GlowDim, 0f);
            if (skyWas != null)
                RenderSettings.skybox = skyWas;
            if (skyCopy != null)
                Destroy(skyCopy);
        }

        void MakeRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            rain = go.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rain.main;
            main.loop = true;
            main.startLifetime = 0.75f;
            main.startSpeed = 26f;
            main.startSize3D = true;
            main.startSizeX = 0.07f;
            main.startSizeY = 0.9f;
            main.startSizeZ = 0.07f;
            main.maxParticles = 5500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.8f, 0.85f, 0.95f, 0.85f);
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            // Flat, 40 m across and 30 m along the camera's way of looking: the box is turned to emit downward,
            // which turns its y into the world's z (as 40 x 1 x 40 it stood on edge, a sheet of rain in one band
            // across the picture).
            shape.scale = new Vector3(40f, 30f, 1f);
            var blown = rain.velocityOverLifetime;
            blown.enabled = true;
            blown.space = ParticleSystemSimulationSpace.World;
            blown.x = new ParticleSystem.MinMaxCurve(wind.x);
            blown.y = new ParticleSystem.MinMaxCurve(0f);
            blown.z = new ParticleSystem.MinMaxCurve(wind.y);
            shape.rotation = new Vector3(90f, 0f, 0f);
            var emission = rain.emission;
            emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.06f;
            renderer.lengthScale = 1f;
            if (rainMaterial != null)
                renderer.sharedMaterial = rainMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rain.Play();

            // Splashes: little flat rings on the ground round the character, growing and gone.
            var splashGo = new GameObject("Splashes");
            splashGo.transform.SetParent(transform, false);
            splashes = splashGo.AddComponent<ParticleSystem>();
            splashes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var splashMain = splashes.main;
            splashMain.loop = true;
            splashMain.startLifetime = 0.3f;
            splashMain.startSpeed = 0f;
            splashMain.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            splashMain.maxParticles = 400;
            splashMain.simulationSpace = ParticleSystemSimulationSpace.World;
            splashMain.startColor = new Color(0.85f, 0.9f, 1f, 0.8f);
            var splashShape = splashes.shape;
            splashShape.shapeType = ParticleSystemShapeType.Box;
            splashShape.scale = new Vector3(22f, 0f, 22f);
            var grow = splashes.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.3f, 1f, 1f));
            var fade = splashes.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var splashRenderer = splashGo.GetComponent<ParticleSystemRenderer>();
            splashRenderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            splashRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (rainMaterial != null)
                splashRenderer.sharedMaterial = rainMaterial;
            var splashEmission = splashes.emission;
            splashEmission.rateOverTime = 0f;
            splashes.Play();
        }

        void Update()
        {
            Camera view = Camera.main;
            Vector3 from = view != null ? view.transform.position : transform.position;
            Vector3 off = from - transform.position;
            off.y = 0f;
            Amount = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, off.magnitude));

            // Lightning.
            if (Amount > 0.5f && Time.time >= nextFlash)
            {
                nextFlash = Time.time + Random.Range(lightningEvery.x, lightningEvery.y);
                flash = 1f;
                if (thunder != null)
                    AudioSource.PlayClipAtPoint(thunder, from + Random.insideUnitSphere * 20f, 0.8f);
            }
            // Two quick flickers, then fading.
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 2.5f);
            float shown = flash > 0.75f ? (Mathf.Sin(Time.time * 60f) > 0f ? 1f : 0.3f) : flash * flash;

            Apply(Amount, shown * Amount);
            // The artifacts' glow, unlit, would stand out pale in the dark: faded with the storm.
            Shader.SetGlobalFloat(GlowDim, Amount);

            if (rain != null)
            {
                // Over the character, not the camera: the camera is high and looks down, and drops made round it
                // ended before they came down past what it looks at. Upwind, as they slant.
                PlayerMovement focus = PlayerMovement.Current;
                Vector3 over = focus != null ? focus.transform.position : from;
                // Centred beyond the character, where the camera sees more ground, and its near edge short of the
                // camera: drops falling by the lens were huge blurred streaks.
                Vector3 forward = view != null ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up) : Vector3.forward;
                if (forward.sqrMagnitude < 0.01f)
                    forward = Vector3.forward;
                forward.Normalize();
                Vector3 upwind = new Vector3(wind.x, 0f, wind.y) * 0.5f;
                rain.transform.SetPositionAndRotation(over + forward * 8f + Vector3.up * 14f - upwind, Quaternion.LookRotation(forward));
                var emission = rain.emission;
                emission.rateOverTime = rainPerSecond * Amount;
            }
            if (splashes != null)
            {
                PlayerMovement player = PlayerMovement.Current;
                // On the island's ground round the character, not out at sea.
                Vector3 feet = player != null ? player.transform.position : transform.position;
                Vector3 fromMiddle = feet - transform.position;
                fromMiddle.y = 0f;
                bool onLand = player != null && !Swimming.Now && fromMiddle.magnitude < inner;
                splashes.transform.position = new Vector3(feet.x, transform.position.y + groundHeight, feet.z);
                var splashing = splashes.emission;
                splashing.rateOverTime = onLand ? splashesPerSecond * Amount : 0f;
            }
        }

        void Apply(float storm, float lightning)
        {
            if (sun != null)
                sun.intensity = Mathf.Lerp(sunIntensity, sunIntensity * sunLeft, storm) + flashIntensity * lightning;
            RenderSettings.ambientLight = Color.Lerp(ambient, ambient * ambientLeft, storm) + Color.white * (0.4f * lightning);
            RenderSettings.ambientIntensity = Mathf.Lerp(ambientIntensity, ambientIntensity * ambientLeft, storm) + lightning;
            if (skyCopy != null)
                skyCopy.SetFloat("_Exposure", Mathf.Lerp(exposureWas, exposureWas * skyLeft, storm) + lightning * 0.8f);
            bool foggy = storm > 0.01f;
            RenderSettings.fog = fog || foggy;
            if (foggy)
            {
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = Color.Lerp(fog ? fogWas : fogColour, fogColour, storm) + Color.white * (0.3f * lightning);
                RenderSettings.fogDensity = Mathf.Lerp(fog ? densityWas : 0f, fogDensity, storm);
            }
            else
            {
                RenderSettings.fogMode = fogModeWas;
                RenderSettings.fogColor = fogWas;
                RenderSettings.fogDensity = densityWas;
            }
        }
    }
}
