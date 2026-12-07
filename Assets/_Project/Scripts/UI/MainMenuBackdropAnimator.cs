using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Animates the 16-bit RPG Main Menu backdrop: drifting pixel clouds, twinkling stars,
    /// flickering 2-frame campfire with warm glow, gentle hero breathing idle, and floating title banner.
    /// </summary>
    public sealed class MainMenuBackdropAnimator : MonoBehaviour
    {
        [Header("Drifting Pixel Clouds")]
        [SerializeField] private RectTransform[] clouds;
        [SerializeField] private float[] cloudSpeeds;
        [SerializeField] private float wrapLeftX = -1150f;
        [SerializeField] private float wrapRightX = 1150f;

        [Header("Twinkling Stars")]
        [SerializeField] private Image[] stars;

        [Header("Campfire & Foreground Hero")]
        [SerializeField] private Image campfireImage;
        [SerializeField] private Sprite campfireFrame1;
        [SerializeField] private Sprite campfireFrame2;
        [SerializeField] private Image campfireGlowImage;
        [SerializeField] private RectTransform heroRect;
        [SerializeField] private RectTransform titleBannerRect;

        private float _fireTimer;
        private bool _fireToggle;
        private Vector2 _heroBasePos;
        private Vector2 _bannerBasePos;
        private bool _capturedBases;

        private void Start()
        {
            CaptureBasePositions();
        }

        private void CaptureBasePositions()
        {
            if (_capturedBases) return;
            _capturedBases = true;
            if (heroRect != null) _heroBasePos = heroRect.anchoredPosition;
            if (titleBannerRect != null) _bannerBasePos = titleBannerRect.anchoredPosition;
        }

        private void Update()
        {
            CaptureBasePositions();
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            if (clouds != null)
            {
                for (int i = 0; i < clouds.Length; i++)
                {
                    RectTransform c = clouds[i];
                    if (c == null) continue;
                    float spd = (cloudSpeeds != null && i < cloudSpeeds.Length) ? cloudSpeeds[i] : 18f;
                    Vector2 p = c.anchoredPosition;
                    p.x += spd * dt;
                    if (p.x > wrapRightX) p.x = wrapLeftX;
                    c.anchoredPosition = p;
                }
            }

            if (stars != null)
            {
                for (int i = 0; i < stars.Length; i++)
                {
                    Image s = stars[i];
                    if (s == null) continue;
                    float alpha = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * (1.3f + (i % 5) * 0.35f) + i * 1.7f));
                    Color col = s.color;
                    col.a = alpha;
                    s.color = col;
                }
            }

            if (campfireImage != null && campfireFrame1 != null && campfireFrame2 != null)
            {
                _fireTimer += dt;
                if (_fireTimer >= 0.22f)
                {
                    _fireTimer = 0f;
                    _fireToggle = !_fireToggle;
                    campfireImage.sprite = _fireToggle ? campfireFrame2 : campfireFrame1;
                }
            }

            if (campfireGlowImage != null)
            {
                float glow = 0.22f + 0.12f * Mathf.Sin(t * 7.5f) + 0.05f * Mathf.Cos(t * 13.0f);
                Color c = campfireGlowImage.color;
                c.a = Mathf.Clamp(glow, 0.14f, 0.42f);
                campfireGlowImage.color = c;
            }

            if (heroRect != null)
            {
                float bob = Mathf.Sin(t * 2.6f) * 3.5f;
                heroRect.anchoredPosition = _heroBasePos + new Vector2(0f, bob);
            }

            if (titleBannerRect != null)
            {
                float floatY = Mathf.Sin(t * 1.6f) * 4f;
                titleBannerRect.anchoredPosition = _bannerBasePos + new Vector2(0f, floatY);
            }
        }
    }
}
