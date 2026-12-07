using PixelFrontier.Core;
using TMPro;
using UnityEngine;

namespace PixelFrontier.Combat
{
    public sealed class FloatingDamageNumber : MonoBehaviour, IPoolable
    {
        [SerializeField] private TextMeshPro textMesh;
        [SerializeField] private float riseSpeed = 1.5f;
        [SerializeField] private float lifetime = 0.7f;

        private static readonly Color NormalColor = Color.white;
        private static readonly Color CritColor = new(1f, 0.83f, 0.23f, 1f);
        private static readonly Color PlayerDamageColor = new(1f, 0.30f, 0.30f, 1f);

        private float _elapsed;
        private float _activeLifetime;
        private Color _baseColor;
        private Vector3 _driftVelocity;

        private void Awake()
        {
            if (textMesh == null)
            {
                textMesh = GetComponent<TextMeshPro>();
            }
        }

        public void Initialize(int damage, bool isCritical, bool targetIsPlayer)
        {
            _elapsed = 0f;
            _activeLifetime = lifetime;

            if (textMesh != null)
            {
                textMesh.text = isCritical ? $"{damage}!" : damage.ToString();
                _baseColor = targetIsPlayer
                    ? PlayerDamageColor
                    : (isCritical ? CritColor : NormalColor);
                textMesh.color = _baseColor;
            }

            float scale = isCritical ? 1.25f : 1.0f;
            transform.localScale = new Vector3(scale, scale, 1f);
            _driftVelocity = new Vector3(Random.Range(-0.45f, 0.45f), riseSpeed, 0f);
        }

        public void InitializeNotice(string message, Color color)
        {
            _elapsed = 0f;
            _activeLifetime = Mathf.Max(1.25f, lifetime * 1.8f);

            if (textMesh != null)
            {
                textMesh.text = message ?? string.Empty;
                _baseColor = color;
                textMesh.color = _baseColor;
            }

            transform.localScale = new Vector3(0.78f, 0.78f, 1f);
            _driftVelocity = new Vector3(0f, riseSpeed * 0.65f, 0f);
        }

        public void OnSpawnFromPool()
        {
            _elapsed = 0f;
        }

        public void OnReturnToPool()
        {
            _elapsed = 0f;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _elapsed += dt;
            transform.position += _driftVelocity * dt;

            float dur = _activeLifetime > 0f ? _activeLifetime : lifetime;
            if (textMesh != null && dur > 0f)
            {
                float alpha = Mathf.Clamp01(1f - (_elapsed / dur));
                Color c = _baseColor;
                c.a = alpha;
                textMesh.color = c;
            }

            if (_elapsed >= dur)
            {
                if (ObjectPool.Instance != null)
                {
                    ObjectPool.Instance.Despawn(gameObject);
                }
                else
                {
                    gameObject.SetActive(false);
                }
            }
        }
    }
}
