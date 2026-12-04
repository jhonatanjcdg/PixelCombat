using UnityEngine;

namespace PixelFrontier.Combat
{
    public sealed class WorldHealthBar : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer fillRenderer;
        [SerializeField] private float fullWidth = 1.0f;
        [SerializeField] private float barHeight = 0.14f;
        [SerializeField] private bool hideWhenFull = true;

        private static readonly Color HighColor = new(0.24f, 0.82f, 0.36f, 1f);
        private static readonly Color MidColor = new(0.95f, 0.78f, 0.20f, 1f);
        private static readonly Color LowColor = new(0.92f, 0.24f, 0.24f, 1f);

        public void SetHealth(int current, int max)
        {
            float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

            if (hideWhenFull)
            {
                bool show = current > 0 && current < max;
                if (gameObject.activeSelf != show)
                {
                    gameObject.SetActive(show);
                }
            }

            if (fillRenderer == null) return;

            Transform fillTransform = fillRenderer.transform;
            float scaledWidth = fullWidth * ratio;
            fillTransform.localScale = new Vector3(scaledWidth, barHeight, 1f);
            fillTransform.localPosition = new Vector3(-(fullWidth - scaledWidth) * 0.5f, 0f, -0.01f);

            fillRenderer.color = ratio > 0.5f ? HighColor : (ratio > 0.25f ? MidColor : LowColor);
        }
    }
}
