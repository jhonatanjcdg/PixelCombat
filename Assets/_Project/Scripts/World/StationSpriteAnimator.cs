using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Lightweight zero-allocation frame animator for living Town Stations (crackling Furnace flame,
    /// pulsing Runic Portal Altar, shimmering Incubator glass).
    /// </summary>
    public sealed class StationSpriteAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float frameRate = 4.5f;

        private float _timer;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void Update()
        {
            if (spriteRenderer == null || frames == null || frames.Length == 0) return;
            _timer += Time.deltaTime * Mathf.Max(0.5f, frameRate);
            int idx = Mathf.FloorToInt(_timer) % frames.Length;
            if (frames[idx] != null) spriteRenderer.sprite = frames[idx];
        }
    }
}
