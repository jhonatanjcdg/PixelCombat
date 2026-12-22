using PixelFrontier.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;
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

        [Header("World-Space 16-Bit Diorama")]
        [SerializeField] private Transform[] worldClouds;
        [SerializeField] private float[] worldCloudSpeeds;
        [SerializeField] private float worldWrapLeftX = -22f;
        [SerializeField] private float worldWrapRightX = 22f;
        [SerializeField] private SpriteRenderer[] worldStars;
        [SerializeField] private SpriteRenderer worldCampfireRenderer;
        [SerializeField] private Sprite[] campfireFrames;
        [SerializeField] private SpriteRenderer worldCampfireGlowRenderer;
        [SerializeField] private Light2D campfireLight2D;
        [SerializeField] private float baseLightIntensity = 1.85f;
        [SerializeField] private float baseLightRadius = 7.4f;
        [SerializeField] private Transform[] worldHeroTransforms;
        [SerializeField] private Sprite[] vanguardIdle;
        [SerializeField] private Sprite[] mysticIdle;

        private float _fireTimer;
        private int _fireFrameIndex;
        private bool _fireToggle;
        private Vector2 _heroBasePos;
        private Vector2 _bannerBasePos;
        private SpriteRenderer[] _worldHeroes;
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
            if (worldHeroTransforms != null && worldHeroTransforms.Length > 0)
            {
                _worldHeroes = new SpriteRenderer[worldHeroTransforms.Length];
                for (int i = 0; i < worldHeroTransforms.Length; i++)
                {
                    if (worldHeroTransforms[i] != null)
                        _worldHeroes[i] = worldHeroTransforms[i].GetComponent<SpriteRenderer>();
                }
            }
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

            if (worldClouds != null)
            {
                for (int i = 0; i < worldClouds.Length; i++)
                {
                    Transform c = worldClouds[i];
                    if (c == null) continue;
                    float spd = (worldCloudSpeeds != null && i < worldCloudSpeeds.Length) ? worldCloudSpeeds[i] : 0.25f;
                    Vector3 p = c.localPosition;
                    p.x += spd * dt;
                    if (p.x > worldWrapRightX) p.x = worldWrapLeftX;
                    c.localPosition = p;
                }
            }

            if (worldStars != null)
            {
                for (int i = 0; i < worldStars.Length; i++)
                {
                    SpriteRenderer s = worldStars[i];
                    if (s == null) continue;
                    float alpha = 0.28f + 0.72f * Mathf.Abs(Mathf.Sin(t * (1.1f + (i % 6) * 0.28f) + i * 1.37f));
                    Color col = s.color;
                    col.a = alpha;
                    s.color = col;
                }
            }

            if (worldCampfireRenderer != null && campfireFrames != null && campfireFrames.Length > 0)
            {
                _fireTimer += dt;
                if (_fireTimer >= 0.16f)
                {
                    _fireTimer = 0f;
                    _fireFrameIndex = (_fireFrameIndex + 1) % campfireFrames.Length;
                    if (campfireFrames[_fireFrameIndex] != null)
                        worldCampfireRenderer.sprite = campfireFrames[_fireFrameIndex];
                }
            }

            if (worldCampfireGlowRenderer != null)
            {
                float glow = 0.30f + 0.12f * Mathf.Sin(t * 6.8f) + 0.05f * Mathf.Cos(t * 12.5f);
                Color c = worldCampfireGlowRenderer.color;
                c.a = Mathf.Clamp(glow, 0.20f, 0.46f);
                worldCampfireGlowRenderer.color = c;
            }

            if (campfireLight2D != null)
            {
                campfireLight2D.intensity = baseLightIntensity + 0.26f * Mathf.Sin(t * 7.2f) + 0.14f * Mathf.Cos(t * 14.5f);
                campfireLight2D.pointLightOuterRadius = baseLightRadius + 0.35f * Mathf.Sin(t * 5.8f);
            }

            if (_worldHeroes == null) return;
            for (int i = 0; i < _worldHeroes.Length; i++)
            {
                Sprite[] idle = i == 0 ? vanguardIdle : mysticIdle;
                if (_worldHeroes[i] == null || idle == null || idle.Length < 4) continue;
                _worldHeroes[i].sprite = idle[HeroSpriteSet.IdleIndex(t + i * 0.83f)];
            }
        }
    }
}
