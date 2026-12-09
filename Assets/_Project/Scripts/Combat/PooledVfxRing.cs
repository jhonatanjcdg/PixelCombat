using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Pooled expanding aura/shockwave ring recycled through ObjectPool with zero GC allocations.
    /// </summary>
    public sealed class PooledVfxRing : MonoBehaviour, IPoolable
    {
        private SpriteRenderer _sr;
        private float _elapsed;
        private float _duration = 0.55f;
        private float _startScale = 0.45f;
        private float _targetScale = 4.0f;
        private float _yFlatten = 0.68f;
        private Color _baseColor = Color.white;

        public void Configure(
            Sprite ringSprite,
            Color color,
            float duration = 0.55f,
            float startScale = 0.45f,
            float targetScale = 4.0f,
            float yFlatten = 0.68f,
            int sortingOrder = 20)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();

            if (ringSprite != null) _sr.sprite = ringSprite;
            _sr.sortingOrder = sortingOrder;
            _baseColor = color;
            _sr.color = color;

            _elapsed = 0f;
            _duration = Mathf.Max(0.1f, duration);
            _startScale = startScale;
            _targetScale = Mathf.Max(startScale + 0.2f, targetScale);
            _yFlatten = yFlatten;
            transform.localScale = new Vector3(_startScale, _startScale * _yFlatten, 1f);
        }

        public void OnSpawnFromPool()
        {
            _elapsed = 0f;
        }

        public void OnReturnToPool()
        {
            _elapsed = 0f;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed >= _duration)
            {
                if (ObjectPool.Instance != null)
                {
                    ObjectPool.Instance.Despawn(gameObject);
                }
                else
                {
                    gameObject.SetActive(false);
                }
                return;
            }

            float t = _elapsed / _duration;
            float eased = 1f - ((1f - t) * (1f - t));
            float sc = _startScale + (_targetScale - _startScale) * eased;
            transform.localScale = new Vector3(sc, sc * _yFlatten, 1f);

            if (_sr != null)
            {
                Color c = _baseColor;
                c.a = _baseColor.a * (1f - t * t);
                _sr.color = c;
            }
        }
    }
}
