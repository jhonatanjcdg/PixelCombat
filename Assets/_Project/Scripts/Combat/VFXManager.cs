using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Combat
{
    public enum BiomeAmbienceKind
    {
        None = 0,
        GrasslandsFireflies = 1,
        DarklandsWisps = 2,
        MushroomSpores = 3,
        SnowFlakes = 4,
        RuinsDust = 5,
        InfernoAshes = 6
    }

    /// <summary>
    /// Centralized, 100% ObjectPool-backed VFX & biome ambient particle manager.
    /// Zero GC allocations in Update/FixedUpdate.
    /// </summary>
    public sealed class VFXManager : MonoBehaviour
    {
        public static VFXManager Instance { get; private set; }

        [Header("Pixel-Art VFX Sprites")]
        [SerializeField] private Sprite pixelSparkSprite;
        [SerializeField] private Sprite auraRingSprite;
        [SerializeField] private int prewarmParticles = 48;
        [SerializeField] private int prewarmRings = 8;

        private GameObject _particleTemplate;
        private GameObject _ringTemplate;
        private Sprite _fallbackPixelSprite;
        private Sprite _fallbackRingSprite;
        private bool _prewarmed;

        private BiomeAmbienceKind _activeAmbience = BiomeAmbienceKind.None;
        private float _ambienceTimer;
        private int _maxParticleBudget = 48;
        private bool _ambientEnabled = true;

        public int MaxParticleBudget => _maxParticleBudget;
        public bool AmbientEnabled => _ambientEnabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
            GraphicsQualitySettings.OnQualityChanged += HandleQualityChanged;
            HandleQualityChanged();
        }

        private void OnDestroy()
        {
            GraphicsQualitySettings.OnQualityChanged -= HandleQualityChanged;
            if (Instance == this) Instance = null;
        }

        private void HandleQualityChanged()
        {
            var eff = GraphicsQualitySettings.GetEffectivePreset();
            ApplyQualityBudget(GraphicsQualitySettings.GetParticleBudget(eff), GraphicsQualitySettings.AmbientEffectsEnabled);
        }

        public void ApplyQualityBudget(int maxParticles, bool ambientEnabled)
        {
            _maxParticleBudget = Mathf.Clamp(maxParticles, 8, 128);
            _ambientEnabled = ambientEnabled;
        }

        private void Start()
        {
            EnsureTemplatesAndPrewarm();
        }

        public void SetBiomeAmbience(BiomeAmbienceKind kind)
        {
            _activeAmbience = kind;
            _ambienceTimer = 0.08f;
        }

        private void Update()
        {
            if (!_ambientEnabled || _activeAmbience == BiomeAmbienceKind.None || !Application.isPlaying) return;

            _ambienceTimer -= Time.deltaTime;
            if (_ambienceTimer > 0f) return;

            _ambienceTimer = _activeAmbience == BiomeAmbienceKind.SnowFlakes ? 0.14f : 0.24f;
            SpawnSingleAmbientParticle();
        }

        private void EnsureTemplatesAndPrewarm()
        {
            if (_particleTemplate == null)
            {
                _particleTemplate = new GameObject("VFX_PooledParticleTemplate");
                _particleTemplate.SetActive(false);
                var sr = _particleTemplate.AddComponent<SpriteRenderer>();
                sr.sprite = ResolvePixelSprite();
                sr.sortingOrder = 22;
                _particleTemplate.AddComponent<PixelBurstParticle>();
                if (Application.isPlaying) DontDestroyOnLoad(_particleTemplate);
            }

            if (_ringTemplate == null)
            {
                _ringTemplate = new GameObject("VFX_PooledRingTemplate");
                _ringTemplate.SetActive(false);
                var sr = _ringTemplate.AddComponent<SpriteRenderer>();
                sr.sprite = ResolveRingSprite();
                sr.sortingOrder = 20;
                _ringTemplate.AddComponent<PooledVfxRing>();
                if (Application.isPlaying) DontDestroyOnLoad(_ringTemplate);
            }

            if (!_prewarmed && ObjectPool.Instance != null)
            {
                _prewarmed = true;
                ObjectPool.Instance.Prewarm(_particleTemplate, prewarmParticles);
                ObjectPool.Instance.Prewarm(_ringTemplate, prewarmRings);
            }
        }

        private Sprite ResolvePixelSprite()
        {
            if (pixelSparkSprite != null) return pixelSparkSprite;
            if (_fallbackPixelSprite != null) return _fallbackPixelSprite;

            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color[] cols = new Color[16];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _fallbackPixelSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16f);
            return _fallbackPixelSprite;
        }

        private Sprite ResolveRingSprite()
        {
            if (auraRingSprite != null) return auraRingSprite;
            if (_fallbackRingSprite != null) return _fallbackRingSprite;

            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = Color.clear;
                    if (r >= 0.72f && r <= 0.98f)
                    {
                        c = r > 0.86f ? new Color(1f, 1f, 1f, 0.95f) : new Color(0.85f, 0.95f, 1f, 0.82f);
                    }
                    else if (r < 0.72f)
                    {
                        c = new Color(1f, 1f, 1f, 0.16f * (1f - r));
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            _fallbackRingSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16f);
            return _fallbackRingSprite;
        }

        public void SpawnBurst(
            Vector3 worldPos,
            Color primaryColor,
            Color secondaryColor,
            int count = 8,
            float speed = 4.2f,
            float gravity = 10f,
            float lifetime = 0.34f,
            float scale = 0.55f)
        {
            if (!Application.isPlaying || ObjectPool.Instance == null) return;
            EnsureTemplatesAndPrewarm();

            int clamped = Mathf.Clamp(count, 1, 20);
            Sprite sp = ResolvePixelSprite();
            for (int i = 0; i < clamped; i++)
            {
                GameObject go = ObjectPool.Instance.Spawn(_particleTemplate, worldPos, Quaternion.identity);
                if (go == null) continue;

                float angleDeg = (360f / clamped) * i + Random.Range(-22f, 22f);
                float rad = angleDeg * Mathf.Deg2Rad;
                float spd = speed * Random.Range(0.55f, 1.25f);
                Vector2 vel = new(Mathf.Cos(rad) * spd, Mathf.Sin(rad) * spd + (gravity > 0f ? 1.3f : 0.4f));
                Color c = (i % 2 == 0) ? primaryColor : secondaryColor;
                float pScale = scale * Random.Range(0.75f, 1.2f);

                if (go.TryGetComponent(out PixelBurstParticle p))
                {
                    p.Configure(vel, c, Random.Range(-240f, 240f), lifetime, gravity, pScale, sp);
                }
            }
        }

        public void SpawnRing(
            Vector3 worldPos,
            Color ringColor,
            float duration = 0.55f,
            float startScale = 0.45f,
            float targetScale = 4.0f,
            float yFlatten = 0.68f)
        {
            if (!Application.isPlaying || ObjectPool.Instance == null) return;
            EnsureTemplatesAndPrewarm();

            GameObject go = ObjectPool.Instance.Spawn(_ringTemplate, worldPos, Quaternion.identity);
            if (go != null && go.TryGetComponent(out PooledVfxRing ring))
            {
                ring.Configure(ResolveRingSprite(), ringColor, duration, startScale, targetScale, yFlatten);
            }
        }

        public void SpawnMeleeHit(Vector3 pos, Color weaponColor, bool isCrit)
        {
            Color c2 = isCrit ? new Color(1f, 0.96f, 0.45f, 1f) : Color.white;
            SpawnBurst(pos, weaponColor, c2, isCrit ? 12 : 7, isCrit ? 5.2f : 3.8f, 8f, 0.28f, isCrit ? 0.62f : 0.48f);
        }

        public void SpawnProjectileTrail(Vector3 pos, Color c1, Color c2)
        {
            SpawnBurst(pos, c1, c2, 1, 0.85f, 0.4f, 0.16f, 0.32f);
        }

        public void SpawnProjectileImpact(Vector3 pos, Color c1, Color c2)
        {
            SpawnBurst(pos, c1, c2, 8, 4.1f, 6f, 0.28f, 0.50f);
        }

        public void SpawnHealingWave(Vector3 worldPos, float maxScale = 4.2f)
        {
            SpawnRing(worldPos + new Vector3(0f, 0.65f, 0f), new Color(0.38f, 1f, 0.58f, 0.92f), 0.58f, 0.45f, maxScale, 0.68f);
            SpawnBurst(
                worldPos + new Vector3(0f, 0.8f, 0f),
                new Color(0.32f, 0.98f, 0.54f, 1f),
                new Color(1f, 0.92f, 0.42f, 1f),
                12, 3.3f, -2.5f, 0.54f, 0.52f);
        }

        public void SpawnMiningSparks(Vector3 pos)
        {
            SpawnBurst(pos, new Color(1f, 0.92f, 0.42f, 1f), Color.white, 9, 4.8f, 11f, 0.30f, 0.48f);
        }

        public void SpawnChoppingSplinters(Vector3 pos)
        {
            SpawnBurst(pos, new Color(0.76f, 0.48f, 0.22f, 1f), new Color(0.54f, 0.32f, 0.14f, 1f), 9, 4.0f, 12f, 0.34f, 0.56f);
        }

        public void SpawnCombineResult(Vector3 pos, bool success)
        {
            if (success)
            {
                SpawnRing(pos + new Vector3(0f, 0.7f, 0f), new Color(1f, 0.88f, 0.32f, 0.92f), 0.52f, 0.4f, 3.4f, 0.72f);
                SpawnBurst(pos + new Vector3(0f, 0.9f, 0f), new Color(1f, 0.90f, 0.30f, 1f), new Color(0.45f, 1f, 0.62f, 1f), 14, 4.5f, -1.8f, 0.52f, 0.58f);
            }
            else
            {
                SpawnBurst(pos + new Vector3(0f, 0.9f, 0f), new Color(0.62f, 0.60f, 0.64f, 0.9f), new Color(0.42f, 0.40f, 0.45f, 0.85f), 10, 2.5f, -1.4f, 0.48f, 0.62f);
            }
        }

        public void SpawnSmeltComplete(Vector3 pos)
        {
            SpawnBurst(pos + new Vector3(0f, 0.8f, 0f), new Color(1f, 0.64f, 0.18f, 1f), new Color(1f, 0.90f, 0.36f, 1f), 10, 3.4f, -2.2f, 0.48f, 0.52f);
        }

        public void SpawnChestOpen(Vector3 pos, Color tierColor)
        {
            SpawnRing(pos + new Vector3(0f, 0.6f, 0f), tierColor, 0.48f, 0.35f, 3.2f, 0.7f);
            SpawnBurst(pos + new Vector3(0f, 0.8f, 0f), tierColor, new Color(1f, 0.95f, 0.65f, 1f), 12, 4.4f, 5.0f, 0.45f, 0.54f);
        }

        public void SpawnLevelUp(Vector3 pos)
        {
            SpawnRing(pos + new Vector3(0f, 0.75f, 0f), new Color(1f, 0.90f, 0.34f, 0.95f), 0.64f, 0.45f, 4.4f, 0.72f);
            SpawnBurst(pos + new Vector3(0f, 0.85f, 0f), new Color(1f, 0.92f, 0.35f, 1f), new Color(0.55f, 0.95f, 1f, 1f), 16, 4.8f, -2.8f, 0.62f, 0.58f);
        }

        public void SpawnBossFuryPulse(Vector3 pos, Color auraColor)
        {
            SpawnRing(pos + new Vector3(0f, 0.8f, 0f), auraColor, 0.55f, 0.65f, 4.2f, 0.66f);
            SpawnBurst(pos + new Vector3(0f, 1.0f, 0f), auraColor, new Color(1f, 0.82f, 0.32f, 1f), 8, 3.2f, -1.6f, 0.42f, 0.56f);
        }

        public void SpawnSeismicShockwave(Vector3 pos, Color waveColor)
        {
            SpawnRing(pos + new Vector3(0f, 0.25f, 0f), waveColor, 0.48f, 0.7f, 6.4f, 0.36f);
            SpawnBurst(pos + new Vector3(0f, 0.35f, 0f), waveColor, new Color(0.88f, 0.78f, 0.62f, 1f), 14, 5.8f, 12f, 0.38f, 0.60f);
        }

        private void SpawnSingleAmbientParticle()
        {
            if (ObjectPool.Instance == null) return;
            EnsureTemplatesAndPrewarm();

            Camera cam = Camera.main;
            Vector3 center = cam != null ? cam.transform.position : Vector3.zero;
            float rx = center.x + Random.Range(-11f, 11f);
            float ry = _activeAmbience == BiomeAmbienceKind.SnowFlakes
                ? center.y + Random.Range(3.2f, 5.8f)
                : center.y + Random.Range(-2.5f, 4.5f);

            GameObject go = ObjectPool.Instance.Spawn(_particleTemplate, new Vector3(rx, ry, 0f), Quaternion.identity);
            if (go == null || !go.TryGetComponent(out PixelBurstParticle p)) return;

            Vector2 vel;
            Color tint;
            float life;
            float grav;
            float scale;

            switch (_activeAmbience)
            {
                case BiomeAmbienceKind.GrasslandsFireflies:
                    vel = new Vector2(Random.Range(-0.55f, 0.55f), Random.Range(0.25f, 0.75f));
                    tint = new Color(0.84f, 1f, 0.45f, 0.85f);
                    life = 1.6f; grav = -0.15f; scale = 0.36f;
                    break;
                case BiomeAmbienceKind.DarklandsWisps:
                    vel = new Vector2(Random.Range(-0.45f, 0.45f), Random.Range(0.35f, 0.85f));
                    tint = new Color(0.68f, 0.48f, 1f, 0.78f);
                    life = 1.5f; grav = -0.2f; scale = 0.38f;
                    break;
                case BiomeAmbienceKind.MushroomSpores:
                    vel = new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(0.15f, 0.65f));
                    tint = Random.value < 0.5f ? new Color(0.52f, 0.98f, 0.66f, 0.82f) : new Color(0.92f, 0.55f, 1f, 0.80f);
                    life = 1.7f; grav = 0.05f; scale = 0.38f;
                    break;
                case BiomeAmbienceKind.SnowFlakes:
                    vel = new Vector2(Random.Range(-0.85f, -0.15f), Random.Range(-1.8f, -1.0f));
                    tint = new Color(0.92f, 0.97f, 1f, 0.88f);
                    life = 2.2f; grav = 0.1f; scale = 0.34f;
                    break;
                case BiomeAmbienceKind.InfernoAshes:
                    vel = new Vector2(Random.Range(-0.5f, 0.6f), Random.Range(0.9f, 1.8f));
                    tint = Random.value < 0.6f ? new Color(1f, 0.54f, 0.18f, 0.9f) : new Color(1f, 0.86f, 0.30f, 0.85f);
                    life = 1.4f; grav = -0.35f; scale = 0.38f;
                    break;
                default: // RuinsDust
                    vel = new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0.1f, 0.4f));
                    tint = new Color(0.96f, 0.88f, 0.64f, 0.72f);
                    life = 1.8f; grav = 0.02f; scale = 0.34f;
                    break;
            }

            p.Configure(vel, tint, Random.Range(-45f, 45f), life, grav, scale, ResolvePixelSprite());
        }

        public void SpawnWalkDust(Vector3 pos, float moveDir)
        {
            SpawnBurst(pos + new Vector3(-Mathf.Sign(moveDir) * 0.2f, 0.08f, 0f),
                new Color(0.84f, 0.78f, 0.66f, 0.65f),
                new Color(0.95f, 0.90f, 0.80f, 0.45f),
                2, 1.2f, 1.5f, 0.22f, 0.28f);
        }

        public void SpawnLandingDust(Vector3 pos)
        {
            SpawnBurst(pos + new Vector3(0f, 0.08f, 0f),
                new Color(0.88f, 0.82f, 0.70f, 0.78f),
                new Color(0.98f, 0.94f, 0.84f, 0.60f),
                6, 2.6f, 2.0f, 0.26f, 0.34f);
        }

        public void SpawnMaterialFragments(Vector3 pos, bool isWood)
        {
            Color c1 = isWood ? new Color(0.72f, 0.46f, 0.22f, 1f) : new Color(0.68f, 0.72f, 0.78f, 1f);
            Color c2 = isWood ? new Color(0.48f, 0.28f, 0.12f, 1f) : new Color(0.90f, 0.92f, 0.96f, 1f);
            SpawnBurst(pos, c1, c2, 8, 4.2f, 10f, 0.34f, 0.44f);
        }

        public void SpawnMagicExplosion(Vector3 pos, Color magicColor)
        {
            SpawnRing(pos, magicColor, 0.42f, 0.35f, 3.2f, 0.85f);
            SpawnBurst(pos, magicColor, Color.white, 14, 5.4f, 2.5f, 0.36f, 0.52f);
        }

        public void SpawnRareLootBeam(Vector3 pos, Color rarityColor)
        {
            SpawnRing(pos, rarityColor, 0.65f, 0.30f, 2.0f, 0.45f);
            SpawnBurst(pos, rarityColor, Color.white, 6, 2.0f, -1.5f, 0.55f, 0.40f);
        }

        public void SpawnChestOpenBurst(Vector3 pos)
        {
            SpawnRing(pos + new Vector3(0f, 0.4f, 0f), new Color(1f, 0.84f, 0.28f, 0.95f), 0.50f, 0.4f, 2.6f, 0.7f);
            SpawnBurst(pos + new Vector3(0f, 0.45f, 0f), new Color(1f, 0.88f, 0.32f, 1f), Color.white, 12, 4.5f, 4f, 0.45f, 0.50f);
        }

        public void SpawnBossDefeatCelebration(Vector3 pos, Color bossColor)
        {
            SpawnRing(pos + new Vector3(0f, 0.8f, 0f), bossColor, 0.75f, 0.6f, 5.5f, 0.75f);
            SpawnBurst(pos + new Vector3(0f, 0.8f, 0f), bossColor, new Color(1f, 0.92f, 0.38f, 1f), 24, 6.8f, 6f, 0.65f, 0.64f);
        }
    }
}
