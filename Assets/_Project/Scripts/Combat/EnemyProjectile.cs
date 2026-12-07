using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Lightweight 2D projectile fired by bosses and ranged enemies.
    /// Damages alive players (local or Co-op targets via CoopCombatRegistry) and auto-despawns.
    /// </summary>
    public sealed class EnemyProjectile : MonoBehaviour
    {
        [SerializeField] private float hitRadius = 0.55f;
        [SerializeField] private float spinSpeedDeg = 220f;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private Vector2 _velocity;
        private int _damage = 14;
        private float _knockback = 4.5f;
        private float _lifeTimer = 3.2f;
        private GameObject _owner;
        private bool _initialized;

        public void Initialize(Vector2 velocity, int damage, float knockback, GameObject owner, float lifetime = 3.2f)
        {
            _velocity = velocity;
            _damage = Mathf.Max(1, damage);
            _knockback = knockback;
            _owner = owner;
            _lifeTimer = Mathf.Max(0.4f, lifetime);
            _initialized = true;
        }

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void Update()
        {
            if (!_initialized) return;

            float dt = Time.deltaTime;
            transform.position += (Vector3)(_velocity * dt);
            if (spriteRenderer != null)
            {
                spriteRenderer.transform.Rotate(0f, 0f, spinSpeedDeg * dt);
            }

            _lifeTimer -= dt;
            if (_lifeTimer <= 0f || transform.position.y < -2.0f)
            {
                Destroy(gameObject);
                return;
            }

            // Only Host or Solo evaluates authoritative projectile hits
            if (CoopRuntimeBridge.IsCoopClient) return;

            GameObject localPlayer = GameObject.FindWithTag("Player");
            Transform fallbackT = localPlayer != null ? localPlayer.transform : null;
            IDamageable fallbackDmg = localPlayer != null ? localPlayer.GetComponent<IDamageable>() : null;

            if (CoopCombatRegistry.FindClosestAlivePlayer(
                transform.position,
                fallbackT,
                fallbackDmg,
                out Transform target,
                out IDamageable damageable))
            {
                Vector2 targetCenter = (Vector2)target.position + new Vector2(0f, 0.45f);
                if (Vector2.Distance(transform.position, targetCenter) <= hitRadius)
                {
                    float dir = Mathf.Abs(_velocity.x) > 0.05f ? Mathf.Sign(_velocity.x) : 1f;
                    var info = new DamageInfo(_damage, 1f, dir, _knockback, _owner != null ? _owner : gameObject);
                    damageable.TakeDamage(in info);
                    PixelBurstSpawner.Instance?.SpawnEnemyHit(transform.position, "projectile", 5);
                    Destroy(gameObject);
                }
            }
        }
    }
}
