using UnityEngine;
using UnityEngine.InputSystem;

namespace MechVR
{
    public enum CityTimeOfDay
    {
        Night,
        Day
    }

    [ExecuteAlways]
    public class DayNightSkyboxController : MonoBehaviour
    {
        [Header("Mode (switch in Inspector or press L in Play Mode)")]
        [SerializeField] private CityTimeOfDay timeOfDay = CityTimeOfDay.Night;

        [Header("Skybox Materials")]
        [SerializeField] private Material nightSkybox;
        [SerializeField] private Material daySkybox;

        [Header("Scene Lighting")]
        [SerializeField] private Light sunLight;

        public CityTimeOfDay CurrentTimeOfDay => timeOfDay;

        private void OnEnable()
        {
            if (Application.isPlaying)
            {
                timeOfDay = MechGameSettings.TimeOfDay;
            }
            ApplyLighting();
        }

        private void OnValidate()
        {
            ApplyLighting();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame)
            {
                ToggleTimeOfDay();
            }
        }

        public void Configure(Material nightMat, Material dayMat, Light dirLight, CityTimeOfDay initialMode = CityTimeOfDay.Night)
        {
            nightSkybox = nightMat;
            daySkybox = dayMat;
            sunLight = dirLight;
            timeOfDay = initialMode;
            ApplyLighting();
        }

        [ContextMenu("Switch To Night")]
        public void SetNight() => SetTimeOfDay(CityTimeOfDay.Night);

        [ContextMenu("Switch To Day")]
        public void SetDay() => SetTimeOfDay(CityTimeOfDay.Day);

        [ContextMenu("Toggle Day / Night")]
        public void ToggleTimeOfDay()
        {
            SetTimeOfDay(timeOfDay == CityTimeOfDay.Night ? CityTimeOfDay.Day : CityTimeOfDay.Night);
        }

        public void SetTimeOfDay(CityTimeOfDay mode)
        {
            timeOfDay = mode;
            if (Application.isPlaying)
            {
                MechGameSettings.TimeOfDay = mode;
            }
            ApplyLighting();
        }

        public void ApplyLighting()
        {
            if (sunLight == null)
            {
                var dl = GameObject.Find("Directional Light");
                if (dl != null) sunLight = dl.GetComponent<Light>();
            }

            bool isDay = (timeOfDay == CityTimeOfDay.Day);
            Material sky = isDay ? daySkybox : nightSkybox;
            if (sky != null)
            {
                RenderSettings.skybox = sky;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

            if (isDay)
            {
                RenderSettings.fogColor = new Color(0.62f, 0.77f, 0.90f);
                RenderSettings.fogDensity = 0.00068f;
                RenderSettings.ambientSkyColor     = new Color(0.58f, 0.74f, 0.96f);
                RenderSettings.ambientEquatorColor = new Color(0.62f, 0.68f, 0.74f);
                RenderSettings.ambientGroundColor  = new Color(0.28f, 0.30f, 0.34f);

                if (sunLight != null)
                {
                    sunLight.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
                    sunLight.color = new Color(1.00f, 0.95f, 0.86f);
                    sunLight.intensity = 2.55f;
                }
            }
            else
            {
                RenderSettings.fogColor = new Color(0.055f, 0.082f, 0.155f);
                RenderSettings.fogDensity = 0.00105f;
                RenderSettings.ambientSkyColor     = new Color(0.22f, 0.30f, 0.48f);
                RenderSettings.ambientEquatorColor = new Color(0.16f, 0.20f, 0.32f);
                RenderSettings.ambientGroundColor  = new Color(0.09f, 0.11f, 0.16f);

                if (sunLight != null)
                {
                    sunLight.transform.rotation = Quaternion.Euler(36f, -32f, 0f);
                    sunLight.color = new Color(0.74f, 0.84f, 1.00f);
                    sunLight.intensity = 1.45f;
                }
            }

            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cam != null && cam.clearFlags == CameraClearFlags.SolidColor && cam.targetTexture == null)
                {
                    cam.clearFlags = CameraClearFlags.Skybox;
                }
            }

            DynamicGI.UpdateEnvironment();
        }
    }
}

