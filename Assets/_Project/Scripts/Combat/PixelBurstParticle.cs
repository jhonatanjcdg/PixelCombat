using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Pooled single pixel-art impact particle (wood chip, stone spark, slime droplet).
    /// Recycles cleanly via ObjectPool without Instantiate/Destroy churn.
    /// </summary>
    public sealed class PixelBurstParticle : MonoBehaviour, IPoolable
    {
        [SerializeField] private float lifetime = 0.36f;
        [SerializeField] private float gravity = 15f;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private Vector2 _velocity;
        private float _elapsed;
        private float _angularSpeed;
        private Color _baseColor = Color.white;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
            if (spriteRenderer != null)
            {
                _baseColor = spriteRenderer.color;
            }
        }

        public void Launch(Vector2 velocity, Color tint, float angularSpeed = 180f)
        {
            _velocity = velocity;
            _elapsed = 0f;
            _angularSpeed = angularSpeed;
            if (spriteRenderer != null)
            {
                _baseColor = tint;
                spriteRenderer.color = tint;
            }
            transform.rotation = Quaternion.identity;
        }

        public void OnSpawnFromPool()
        {
            _elapsed = 0f;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = _baseColor;
            }
        }

        public void OnReturnToPool()
        {
            _velocity = Vector2.zero;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _elapsed += dt;

            _velocity.y -= gravity * dt;
            transform.position += (Vector3)(_velocity * dt);
            transform.Rotate(0f, 0f, _angularSpeed * dt);

            if (spriteRenderer != null && lifetime > 0f)
            {
                Color c = _baseColor;
                c.a = Mathf.Clamp01(1f - (_elapsed / lifetime));
                spriteRenderer.color = c;
            }

            if (_elapsed >= lifetime)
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
