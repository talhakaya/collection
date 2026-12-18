using UnityEngine;

namespace Collection.Story
{
    // The storm over the storm island (Over-Eating 101's): nearer the island the day grows dark, rain falls round
    // the camera and now and then lightning shows everything for a moment.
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
        public float rainPerSecond = 1400f;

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

        void OnDestroy()
        {
            Apply(0f, 0f);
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
            main.startLifetime = 0.9f;
            main.startSpeed = 22f;
            main.startSize3D = true;
            main.startSizeX = 0.045f;
            main.startSizeY = 0.7f;
            main.startSizeZ = 0.045f;
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.6f);
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 1f, 36f);
            shape.rotation = new Vector3(90f, 0f, 0f);
            var emission = rain.emission;
            emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.03f;
            renderer.lengthScale = 1f;
            if (rainMaterial != null)
                renderer.sharedMaterial = rainMaterial;
            rain.Play();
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

            if (rain != null)
            {
                rain.transform.position = from + Vector3.up * 12f;
                var emission = rain.emission;
                emission.rateOverTime = rainPerSecond * Amount;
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
