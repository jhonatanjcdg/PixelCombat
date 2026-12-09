using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Lightweight pixel-art burst particle effect (metallic mining sparks, wood splinters,
    /// heal sparkles, tier-colored weapon impacts) with automatic cleanup on scene transitions.
    /// </summary>
    public sealed class PixelBurstVfx : MonoBehaviour
    {
        private static readonly List<PixelBurstVfx> ActiveBursts = new();
        private static Sprite _cachedPixelSprite;

        private struct ParticleState
        {
            public Transform Tr;
            public SpriteRenderer Sr;
            public Vector2 Vel;
            public float Gravity;
            public Color StartColor;
        }

        private ParticleState[] _particles;
        private float _elapsed;
        private float _lifetime = 0.36f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveBursts.Clear();
            _cachedPixelSprite = null;
        }

        private static Sprite GetPixelSprite()
        {
            if (_cachedPixelSprite != null) return _cachedPixelSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color[] cols = new Color[16];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _cachedPixelSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16f);
            return _cachedPixelSprite;
        }

        public static void ClearAllActive()
        {
            for (int i = ActiveBursts.Count - 1; i >= 0; i--)
            {
                if (ActiveBursts[i] != null)
                {
                    Destroy(ActiveBursts[i].gameObject);
                }
            }
            ActiveBursts.Clear();
        }

        public static void Spawn(Vector3 worldPos, Color primaryColor, Color secondaryColor, int count = 8, float speed = 4.2f, float gravity = 10f, float lifetime = 0.34f, float scale = 0.55f)
        {
            if (!Application.isPlaying) return;

            if (VFXManager.Instance != null && Core.ObjectPool.Instance != null)
            {
                VFXManager.Instance.SpawnBurst(worldPos, primaryColor, secondaryColor, count, speed, gravity, lifetime, scale);
                return;
            }

            var root = new GameObject("PixelBurstVfx");
            root.transform.position = worldPos;
            var vfx = root.AddComponent<PixelBurstVfx>();
            vfx.Init(primaryColor, secondaryColor, Mathf.Clamp(count, 3, 18), speed, gravity, lifetime, scale);
        }

        private void OnEnable()
        {
            if (!ActiveBursts.Contains(this)) ActiveBursts.Add(this);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            ActiveBursts.Remove(this);
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene s, LoadSceneMode mode)
        {
            Destroy(gameObject);
        }

        private void Init(Color primary, Color secondary, int count, float speed, float gravity, float lifetime, float scale)
        {
            _lifetime = Mathf.Max(0.12f, lifetime);
            _particles = new ParticleState[count];
            Sprite sp = GetPixelSprite();

            for (int i = 0; i < count; i++)
            {
                var pGo = new GameObject($"P_{i}");
                pGo.transform.SetParent(transform, false);
                float angleDeg = (360f / count) * i + Random.Range(-22f, 22f);
                float rad = angleDeg * Mathf.Deg2Rad;
                float spd = speed * Random.Range(0.55f, 1.25f);
                Vector2 vel = new Vector2(Mathf.Cos(rad) * spd, Mathf.Sin(rad) * spd + (gravity > 0f ? 1.4f : 0.6f));
                pGo.transform.localScale = Vector3.one * (scale * Random.Range(0.7f, 1.25f));

                var sr = pGo.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingOrder = 22;
                Color c = (i % 2 == 0) ? primary : secondary;
                sr.color = c;

                _particles[i] = new ParticleState
                {
                    Tr = pGo.transform,
                    Sr = sr,
                    Vel = vel,
                    Gravity = gravity,
                    StartColor = c
                };
            }
        }

        private void Update()
        {
            if (_particles == null)
            {
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            _elapsed += dt;
            if (_elapsed >= _lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float t = Mathf.Clamp01(_elapsed / _lifetime);
            float alpha = 1f - (t * t);

            for (int i = 0; i < _particles.Length; i++)
            {
                ParticleState ps = _particles[i];
                if (ps.Tr == null) continue;
                ps.Vel.y -= ps.Gravity * dt;
                ps.Tr.localPosition += new Vector3(ps.Vel.x * dt, ps.Vel.y * dt, 0f);
                ps.Tr.Rotate(0f, 0f, 220f * dt);
                Color c = ps.StartColor;
                c.a = alpha;
                ps.Sr.color = c;
                _particles[i] = ps;
            }
        }
    }
}
