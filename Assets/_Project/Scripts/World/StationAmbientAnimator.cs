using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    public enum StationAmbientKind
    {
        PortalAltar = 0,
        SmeltingFurnace = 1,
        HatcheryIncubator = 2
    }

    /// <summary>
    /// Subtle ambient glow & pulse for town stations (Portal Altar vortex shimmer, Furnace ember glow).
    /// </summary>
    public sealed class StationAmbientAnimator : MonoBehaviour
    {
        [SerializeField] private StationAmbientKind kind = StationAmbientKind.PortalAltar;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Light2D pointLight;
        [SerializeField] private float pulseSpeed = 3.2f;

        private Color _baseColor = Color.white;
        private float _baseLightIntensity = 1f;

        public void Configure(StationAmbientKind ambientKind, Light2D lightRef = null)
        {
            kind = ambientKind;
            if (lightRef != null) pointLight = lightRef;
        }

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null) _baseColor = spriteRenderer.color;
            if (pointLight == null) pointLight = GetComponentInChildren<Light2D>();
            if (pointLight != null) _baseLightIntensity = pointLight.intensity;
        }

        private void Update()
        {
            float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

            if (pointLight != null)
            {
                float minMul = kind == StationAmbientKind.SmeltingFurnace ? 0.78f : 0.82f;
                float maxMul = kind == StationAmbientKind.SmeltingFurnace ? 1.24f : 1.18f;
                pointLight.intensity = _baseLightIntensity * Mathf.Lerp(minMul, maxMul, pulse);
            }

            if (spriteRenderer != null && kind == StationAmbientKind.PortalAltar)
            {
                float c = Mathf.Lerp(0.92f, 1.0f, pulse);
                spriteRenderer.color = new Color(_baseColor.r * c, _baseColor.g, _baseColor.b, _baseColor.a);
            }
        }
    }
}
