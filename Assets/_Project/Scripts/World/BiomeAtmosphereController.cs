using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    /// <summary>
    /// Phase 5 URP 2D Global Light2D & Biome Atmosphere controller:
    /// applies biome palettes, guarantees readable night visibility (>= 0.42),
    /// drives ambient particles, and attaches pooled-safe Light2D to torches/spells/crystals.
    /// </summary>
    public sealed class BiomeAtmosphereController : MonoBehaviour
    {
        [SerializeField] private Light2D globalLight;
        [SerializeField] private float dayNightTransitionSpeed = 1.8f;

        private BiomePaletteProfile _activePalette;
        private float _targetNightFactor;
        private float _currentNightFactor;

        public BiomePaletteProfile ActivePalette => _activePalette;
        public float CurrentNightFactor => _currentNightFactor;

        private void Awake()
        {
            if (globalLight == null)
            {
                Light2D[] lights = FindObjectsByType<Light2D>();
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null && lights[i].lightType == Light2D.LightType.Global)
                    {
                        globalLight = lights[i];
                        break;
                    }
                }
            }
            _activePalette = ArtDirectionPalette.GetTownPalette();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<DayNightChangedEvent>(HandleDayNightChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DayNightChangedEvent>(HandleDayNightChanged);
        }

        private void HandleDayNightChanged(DayNightChangedEvent evt)
        {
            _targetNightFactor = evt.IsNight ? 1f : 0f;
            if (!Application.isPlaying)
            {
                ApplyDayNightBlend(_targetNightFactor);
            }
        }

        private void Update()
        {
            if (!Mathf.Approximately(_currentNightFactor, _targetNightFactor))
            {
                _currentNightFactor = Mathf.MoveTowards(_currentNightFactor, _targetNightFactor, Time.deltaTime * dayNightTransitionSpeed);
                ApplyDayNightBlend(_currentNightFactor);
            }
        }

        public void ApplyTownAtmosphere()
        {
            _activePalette = ArtDirectionPalette.GetTownPalette();
            ApplyDayNightBlend(_currentNightFactor);
            VFXManager.Instance?.SetBiomeAmbience(_activePalette.AmbienceKind);
        }

        public void ApplyBiome(BiomeIdentityType biome)
        {
            _activePalette = ArtDirectionPalette.GetPalette(biome);
            ApplyDayNightBlend(_currentNightFactor);
            VFXManager.Instance?.SetBiomeAmbience(_activePalette.AmbienceKind);
        }

        public void ApplyDayNightBlend(float nightFactor01)
        {
            _currentNightFactor = Mathf.Clamp01(nightFactor01);
            if (globalLight == null) return;

            globalLight.color = Color.Lerp(_activePalette.AmbientDayColor, _activePalette.AmbientNightColor, _currentNightFactor);
            float intensity = Mathf.Lerp(_activePalette.AmbientDayIntensity, _activePalette.AmbientNightIntensity, _currentNightFactor);
            globalLight.intensity = Mathf.Max(ArtDirectionPalette.MinNightVisibilityIntensity, intensity);
        }

        public static Light2D AttachDynamicPointLight(
            GameObject target,
            Color color,
            float intensity = 0.85f,
            float outerRadius = 3.2f,
            bool flicker = false)
        {
            if (target == null) return null;
            Light2D light = target.GetComponentInChildren<Light2D>();
            if (light == null)
            {
                var lightGo = new GameObject("DynamicPointLight2D");
                lightGo.transform.SetParent(target.transform, false);
                light = lightGo.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
            }
            light.color = color;
            light.intensity = intensity;
            light.pointLightOuterRadius = Mathf.Max(0.5f, outerRadius);
            light.pointLightInnerRadius = Mathf.Max(0.1f, outerRadius * 0.25f);
            if (flicker && light.GetComponent<Light2DFlicker>() == null)
            {
                light.gameObject.AddComponent<Light2DFlicker>();
            }
            return light;
        }
    }
}
