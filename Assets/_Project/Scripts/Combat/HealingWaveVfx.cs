using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Expanding green-gold healing aura wave spawned by Healing Staves (Solo & Co-op).
    /// Auto-cleans on scene transitions.
    /// </summary>
    public sealed class HealingWaveVfx : MonoBehaviour
    {
        private static readonly List<HealingWaveVfx> ActiveWaves = new();
        private static Sprite _ringSprite;

        private SpriteRenderer _sr;
        private float _elapsed;
        private float _duration = 0.58f;
        private float _targetScale = 4.2f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveWaves.Clear();
            _ringSprite = null;
        }

        public static void RegisterRingSprite(Sprite sprite)
        {
            if (sprite != null) _ringSprite = sprite;
        }

        private static Sprite GetOrCreateRingSprite()
        {
            if (_ringSprite != null) return _ringSprite;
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
                        c = r > 0.86f ? new Color(1f, 0.94f, 0.45f, 0.95f) : new Color(0.32f, 0.96f, 0.54f, 0.85f);
                    }
                    else if (r < 0.72f)
                    {
                        c = new Color(0.45f, 1f, 0.65f, 0.18f * (1f - r));
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            _ringSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16f);
            return _ringSprite;
        }

        public static void Spawn(Vector3 worldPos, float maxScale = 4.2f)
        {
            if (!Application.isPlaying) return;

            if (VFXManager.Instance != null && Core.ObjectPool.Instance != null)
            {
                VFXManager.Instance.SpawnHealingWave(worldPos, maxScale);
                return;
            }

            var go = new GameObject("HealingWaveVfx");
            go.transform.position = worldPos + new Vector3(0f, 0.65f, 0f);
            var wave = go.AddComponent<HealingWaveVfx>();
            wave._targetScale = Mathf.Max(1.8f, maxScale);

            PixelBurstVfx.Spawn(
                worldPos + new Vector3(0f, 0.8f, 0f),
                new Color(0.32f, 0.98f, 0.54f, 1f),
                new Color(1f, 0.92f, 0.42f, 1f),
                14,
                3.4f,
                -2.6f,
                0.56f,
                0.52f);
        }

        private void Awake()
        {
            _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sprite = GetOrCreateRingSprite();
            _sr.sortingOrder = 20;
            _sr.color = Color.white;
            transform.localScale = Vector3.one * 0.45f;
        }

        private void OnEnable()
        {
            if (!ActiveWaves.Contains(this)) ActiveWaves.Add(this);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            ActiveWaves.Remove(this);
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene s, LoadSceneMode mode) => Destroy(gameObject);

        private void Update()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed >= _duration)
            {
                Destroy(gameObject);
                return;
            }
            float t = Mathf.Clamp01(_elapsed / _duration);
            float eased = 1f - ((1f - t) * (1f - t));
            float sc = Mathf.Lerp(0.45f, _targetScale, eased);
            transform.localScale = new Vector3(sc, sc * 0.68f, 1f);
            Color c = _sr.color;
            c.a = 1f - (t * t);
            _sr.color = c;
        }
    }
}
