using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    /// <summary>
    /// Smooth torch candle flicker for URP 2D Light2D without Update allocations.
    /// </summary>
    public sealed class Light2DFlicker : MonoBehaviour
    {
        [SerializeField] private Light2D targetLight;
        [SerializeField] private float minIntensity = 0.72f;
        [SerializeField] private float maxIntensity = 1.05f;
        [SerializeField] private float flickerSpeed = 9.5f;

        private float _seed;

        private void Awake()
        {
            if (targetLight == null) targetLight = GetComponentInChildren<Light2D>();
            _seed = Random.Range(0f, 100f);
        }

        private void Update()
        {
            if (targetLight == null) return;
            float n = Mathf.PerlinNoise(_seed, Time.time * flickerSpeed);
            targetLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, n);
        }
    }
}
