using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Lightweight 2D projectile fired by bosses and ranged enemies.
    /// Damages alive players (local or Co-op targets via CoopCombatRegistry) and auto-despawns via ObjectPool.
    /// </summary>
    public sealed class EnemyProjectile : MonoBehaviour, IPoolable
    {
        [SerializeField] private float hitRadius = 0.55f;
        [SerializeField] private float spinSpeedDeg = 220f;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private Vector2 _velocity;
        private ElementType _element;
        private int _damage = 14;
        private float _knockback = 4.5f;
        private float _lifeTimer = 3.2f;
        private float _trailTimer;
        private GameObject _owner;
        private bool _initialized;

        public static GameObject SpawnPooled(GameObject prefab, Vector3 origin, Quaternion rotation)
        {
            if (prefab == null) return null;
            return ObjectPool.Instance != null
                ? ObjectPool.Instance.Spawn(prefab, origin, rotation)
                : Instantiate(prefab, origin, rotation);
        }

        public void OnSpawnFromPool()
        {
            _initialized = false;
            _trailTimer = 0f;
            _lifeTimer = 3.2f;
            _owner = null;
            _velocity = Vector2.zero;
            if (spriteRenderer != null)
            {
                spriteRenderer.transform.localRotation = Quaternion.identity;
            }
        }

        public void OnReturnToPool()
        {
            _initialized = false;
            _owner = null;
            _velocity = Vector2.zero;
        }

        public void Initialize(Vector2 velocity, int damage, float knockback, GameObject owner, float lifetime = 3.2f, ElementType element = ElementType.Physical)
        {
            _velocity = velocity;
            _damage = Mathf.Max(1, damage);
            _knockback = knockback;
            _owner = owner;
            _element = element;
            _lifeTimer = Mathf.Max(0.4f, lifetime);
            _trailTimer = 0f;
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

            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = 0.075f;
                VFXManager.Instance?.SpawnProjectileTrail(transform.position, new Color(0.86f, 0.42f, 1f, 0.9f), new Color(1f, 0.72f, 0.32f, 0.85f));
            }

            _lifeTimer -= dt;
            if (_lifeTimer <= 0f || transform.position.y < (AdventureSession.Current != null ? -AdventureGraph.Rise - 3 : -2f))
            {
                DespawnSelf();
                return;
            }

            // Only Host or Solo evaluates authoritative projectile hits
            if (CoopRuntimeBridge.IsCoopClient) return;

            PlayerStats localStats = EntityRegistry.GetPlayerStats();
            Transform fallbackT = localStats != null ? localStats.transform : EntityRegistry.GetPlayerTransform();
            IDamageable fallbackDmg = localStats;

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
                    var info = new DamageInfo(_damage, 1f, dir, _knockback, _owner != null ? _owner : gameObject, element: _element);
                    damageable.TakeDamage(in info);
                    if (VFXManager.Instance != null)
                    {
                        VFXManager.Instance.SpawnProjectileImpact(transform.position, new Color(0.92f, 0.42f, 1f, 1f), new Color(1f, 0.75f, 0.32f, 1f));
                    }
                    else
                    {
                        PixelBurstSpawner.Instance?.SpawnEnemyHit(transform.position, "projectile", 5);
                    }
                    DespawnSelf();
                }
            }
        }

        private void DespawnSelf()
        {
            _initialized = false;
            if (ObjectPool.Instance != null && TryGetComponent(out PooledInstance pooled) && pooled.PoolOwner == ObjectPool.Instance)
            {
                ObjectPool.Instance.Despawn(gameObject);
            }
            else if (gameObject != null)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }
    }
}
