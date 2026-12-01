using UnityEngine;

namespace SunsetMinecraft
{
    /// <summary>
    /// Rotates the Astro pivot around the scene origin and drives a smooth
    /// day/night transition. The sun and moon orbit as children of the pivot,
    /// while the directional light and the blended panoramic skybox follow the
    /// same cycle.
    /// </summary>
    [DisallowMultipleComponent]
    public class AstroDayNightCycle : MonoBehaviour
    {
        [Header("Orbit")]
        [Tooltip("Axis the Astro pivot rotates around. Z keeps the sun and moon in the XY plane, in front of the default camera.")]
        [SerializeField] private Vector3 orbitAxis = Vector3.forward;

        [Tooltip("Seconds for a complete day + night cycle.")]
        [Min(1f)]
        [SerializeField] private float fullCycleSeconds = 120f;

        [Tooltip("Angle (degrees) at the start of the cycle. 0 = sun at the zenith, 90 = sun setting in front of the scene.")]
        [Range(0f, 360f)]
        [SerializeField] private float startAngle = 60f;

        [Tooltip("Also animate while the editor is not in play mode.")]
        [SerializeField] private bool animateInEditMode = false;

        [Header("Celestial bodies")]
        [SerializeField] private Transform sun;
        [SerializeField] private Transform moon;

        [Header("Sun / moon light")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private Color dayLightColor = new Color(1f, 0.956f, 0.84f);
        [SerializeField] private Color nightLightColor = new Color(0.48f, 0.58f, 0.86f);
        [SerializeField] private float dayLightIntensity = 2f;
        [SerializeField] private float nightLightIntensity = 0.35f;

        [Tooltip("How quickly the light fades as the active body touches the horizon.")]
        [SerializeField] private float lightHorizonFade = 0.15f;

        [Header("Skybox blend")]
        [Tooltip("Material using the Skybox/Panoramic Blend shader.")]
        [SerializeField] private Material skyboxBlendMaterial;

        [Tooltip("Vertical range (in sun direction Y) used for the day/night fade. Bigger = longer, softer twilight.")]
        [SerializeField] private float skyTransitionWidth = 0.3f;

        [SerializeField] private float dayAmbientIntensity = 1f;
        [SerializeField] private float nightAmbientIntensity = 0.35f;
        [SerializeField] private bool refreshEnvironmentLighting = true;
        [SerializeField] private float environmentRefreshInterval = 0.5f;

        [Header("Night detection")]
        [Tooltip("DayFactor below this value counts as night (0 = full night, 1 = full day).")]
        [Range(0f, 1f)]
        [SerializeField] private float nightBelow = 0.3f;

        [Tooltip("DayFactor above this value counts as day again. Keep it higher than 'Night Below' so it does not flicker at dusk/dawn.")]
        [Range(0f, 1f)]
        [SerializeField] private float dayAbove = 0.5f;

        private static readonly int BlendId = Shader.PropertyToID("_Blend");

        private float cycleTime;
        private Material runtimeSkybox;
        private Material originalSkybox;
        private float originalAmbientIntensity;
        private float lastEnvironmentRefresh;
        private bool initialized;

        /// <summary>1 = full day, 0 = full night.</summary>
        public float DayFactor { get; private set; } = 1f;

        /// <summary>True while it is night (with hysteresis between dusk and dawn).</summary>
        public bool IsNight { get; private set; }

        /// <summary>Fired when night starts (true) or ends (false).</summary>
        public event System.Action<bool> NightChanged;

        private void OnEnable()
        {
            CacheReferences();

            originalSkybox = RenderSettings.skybox;
            originalAmbientIntensity = RenderSettings.ambientIntensity;

            if (skyboxBlendMaterial != null)
            {
                // Use a runtime copy so playing the scene never dirties the
                // material asset stored in the project.
                runtimeSkybox = new Material(skyboxBlendMaterial)
                {
                    name = skyboxBlendMaterial.name + " (Runtime)",
                    hideFlags = HideFlags.DontSave
                };
                RenderSettings.skybox = runtimeSkybox;
            }
            else if (originalSkybox != null && originalSkybox.HasProperty(BlendId))
            {
                runtimeSkybox = originalSkybox;
            }

            cycleTime = 0f;
            initialized = true;
            Apply();
        }

        private void OnDisable()
        {
            if (runtimeSkybox != null && RenderSettings.skybox == runtimeSkybox)
            {
                RenderSettings.skybox = originalSkybox;
            }

            if (runtimeSkybox != null && runtimeSkybox != originalSkybox)
            {
                if (Application.isPlaying)
                {
                    Destroy(runtimeSkybox);
                }
                else
                {
                    DestroyImmediate(runtimeSkybox);
                }
            }

            RenderSettings.ambientIntensity = originalAmbientIntensity;
            runtimeSkybox = null;
            initialized = false;
        }

        private void OnValidate()
        {
            fullCycleSeconds = Mathf.Max(1f, fullCycleSeconds);
            skyTransitionWidth = Mathf.Max(0.001f, skyTransitionWidth);
            lightHorizonFade = Mathf.Max(0.001f, lightHorizonFade);
            dayAbove = Mathf.Max(dayAbove, nightBelow);
            environmentRefreshInterval = Mathf.Max(0.05f, environmentRefreshInterval);

            if (initialized)
            {
                CacheReferences();
                Apply();
            }
        }

        private void Update()
        {
            if (!Application.isPlaying && !animateInEditMode)
            {
                return;
            }

            float delta = Application.isPlaying ? Time.deltaTime : Time.unscaledDeltaTime;
            cycleTime = Mathf.Repeat(cycleTime + delta / fullCycleSeconds, 1f);
            Apply();
        }

        private void Apply()
        {
            // Rotate the pivot around the scene origin. The sun and moon are
            // children, so they follow this rotation without any extra maths.
            float angle = startAngle + cycleTime * 360f;
            Vector3 axis = orbitAxis.sqrMagnitude > 0.0001f
                ? orbitAxis.normalized
                : Vector3.forward;
            transform.localRotation = Quaternion.AngleAxis(angle, axis);

            Vector3 sunDirection = GetDirection(sun);
            Vector3 moonDirection = GetDirection(moon);

            // 1 = full day, 0 = full night. SmoothStep keeps the transition
            // soft around sunrise and sunset.
            float dayFactor = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(-skyTransitionWidth, skyTransitionWidth, sunDirection.y));

            DayFactor = dayFactor;
            UpdateNightState(dayFactor);

            if (runtimeSkybox != null && runtimeSkybox.HasProperty(BlendId))
            {
                runtimeSkybox.SetFloat(BlendId, 1f - dayFactor);
            }

            UpdateLight(sunDirection, moonDirection, dayFactor);

            RenderSettings.ambientIntensity = Mathf.Lerp(
                nightAmbientIntensity,
                dayAmbientIntensity,
                dayFactor);

            // The skybox is the ambient source, so refresh the environment
            // probe while the sky is actually changing. Keep it throttled so
            // the cubemap render does not cost a frame every update.
            if (refreshEnvironmentLighting &&
                Application.isPlaying &&
                dayFactor > 0.001f && dayFactor < 0.999f &&
                Time.unscaledTime - lastEnvironmentRefresh >= environmentRefreshInterval)
            {
                lastEnvironmentRefresh = Time.unscaledTime;
                DynamicGI.UpdateEnvironment();
            }
        }

        private void UpdateLight(Vector3 sunDirection, Vector3 moonDirection, float dayFactor)
        {
            if (directionalLight == null)
            {
                return;
            }

            bool sunAboveHorizon = sunDirection.y >= 0f;
            bool moonAboveHorizon = moonDirection.y >= 0f;

            // While both bodies are below the horizon there is no direct light.
            // Keep the light pointing at the sun and fade its intensity to zero.
            Vector3 activeDirection = sunAboveHorizon
                ? sunDirection
                : (moonAboveHorizon ? moonDirection : sunDirection);

            float bodyVisibility = (sunAboveHorizon || moonAboveHorizon) ? 1f : 0f;

            // A directional light shines along its forward axis, so it must
            // point from the celestial body toward the scene.
            if (activeDirection.sqrMagnitude > 0.0001f)
            {
                Vector3 forward = -activeDirection;
                Vector3 up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.999f
                    ? Vector3.forward
                    : Vector3.up;
                directionalLight.transform.rotation = Quaternion.LookRotation(forward, up);
            }

            float horizonFade = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(0f, lightHorizonFade, Mathf.Abs(activeDirection.y)));

            directionalLight.useColorTemperature = false;
            directionalLight.color = Color.Lerp(nightLightColor, dayLightColor, dayFactor);
            directionalLight.intensity =
                Mathf.Lerp(nightLightIntensity, dayLightIntensity, dayFactor) *
                horizonFade *
                bodyVisibility;
        }

        private void UpdateNightState(float dayFactor)
        {
            bool night = IsNight;

            if (!IsNight && dayFactor < nightBelow)
            {
                night = true;
            }
            else if (IsNight && dayFactor > dayAbove)
            {
                night = false;
            }

            if (night == IsNight)
            {
                return;
            }

            IsNight = night;
            NightChanged?.Invoke(IsNight);
        }

        private Vector3 GetDirection(Transform body)
        {
            if (body == null)
            {
                return Vector3.up;
            }

            return (body.position - transform.position).normalized;
        }

        private void CacheReferences()
        {
            if (sun == null)
            {
                sun = transform.Find("Sun");
            }

            if (moon == null)
            {
                moon = transform.Find("Moon");
            }

            if (directionalLight == null)
            {
                GameObject lightObject = GameObject.Find("Directional Light");
                if (lightObject != null)
                {
                    directionalLight = lightObject.GetComponent<Light>();
                }
            }
        }
    }
}