using System.Collections.Generic;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Pooled pixel-art player projectile (Arrows, Arcane Orbs, Fireballs with Burn, Frost Shards with Freeze).
    /// Recycled via ObjectPool, auto-cleaned on scene transitions, and supports visual-only Co-op replay.
    /// </summary>
    public sealed class PlayerProjectile : MonoBehaviour, IPoolable
    {
        private static readonly List<PlayerProjectile> ActiveProjectiles = new();
        private static readonly Dictionary<ProjectileVisualType, Sprite> RegisteredSprites = new();
        private static GameObject _poolTemplate;
        private static Sprite _fallbackSprite;
        private static bool _sceneHooked;

        public static int ActiveCount => ActiveProjectiles.Count;

        private SpriteRenderer _sr;
        private Vector2 _velocity;
        private int _rawAtk;
        private float _knockback;
        private LayerMask _targetLayers;
        private GameObject _owner;
        private ProjectileVisualType _visualType;
        private bool _inflictsBurn;
        private bool _inflictsFreeze;
        private bool _visualOnly;
        private float _lifetime;
        private float _remainingRange;
        public ElementType Element { get; private set; }
        private float _trailTimer;
        private bool _consumed;

        private readonly Collider2D[] _hitBuffer = new Collider2D[8];

        public ProjectileVisualType VisualType => _visualType;
        public Vector2 Velocity => _velocity;
        public int RawAttackPower => _rawAtk;
        public bool InflictsBurn => _inflictsBurn;
        public bool InflictsFreeze => _inflictsFreeze;
        public bool IsVisualOnly => _visualOnly;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveProjectiles.Clear();
            RegisteredSprites.Clear();
            _poolTemplate = null;
            _fallbackSprite = null;
            _sceneHooked = false;
        }

        public static void RegisterSprite(ProjectileVisualType type, Sprite sprite)
        {
            if (type != ProjectileVisualType.None && sprite != null)
            {
                RegisteredSprites[type] = sprite;
            }
        }

        private static void EnsureSceneCleanupHooked()
        {
            if (_sceneHooked) return;
            _sceneHooked = true;
            SceneLoader.OnBeforeSceneTransitionCleanup += DespawnAllActive;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private static void HandleSceneUnloaded(Scene s) => DespawnAllActive();

        public static void DespawnAllActive()
        {
            for (int i = ActiveProjectiles.Count - 1; i >= 0; i--)
            {
                PlayerProjectile p = ActiveProjectiles[i];
                if (p == null)
                {
                    ActiveProjectiles.RemoveAt(i);
                    continue;
                }
                p.DespawnSelf();
            }
            ActiveProjectiles.Clear();
        }

        private static Sprite ResolveSprite(ProjectileVisualType type)
        {
            if (RegisteredSprites.TryGetValue(type, out Sprite sp) && sp != null) return sp;
            if (_fallbackSprite == null)
            {
                var tex = new Texture2D(6, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                Color[] cols = new Color[24];
                for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
                tex.SetPixels(cols);
                tex.Apply();
                _fallbackSprite = Sprite.Create(tex, new Rect(0, 0, 6, 4), new Vector2(0.5f, 0.5f), 16f);
            }
            return _fallbackSprite;
        }

        private static GameObject EnsurePoolTemplate()
        {
            if (_poolTemplate != null) return _poolTemplate;
            _poolTemplate = new GameObject("PlayerProjectile_PoolTemplate");
            _poolTemplate.SetActive(false);
            var sr = _poolTemplate.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 16;
            _poolTemplate.AddComponent<PlayerProjectile>();
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(_poolTemplate);
            }
            return _poolTemplate;
        }

        public static PlayerProjectile SpawnPooled(
            Vector3 origin,
            Vector2 direction,
            float speed,
            int rawAtk,
            float knockback,
            ProjectileVisualType visualType,
            LayerMask targetLayers,
            GameObject owner,
            bool inflictsBurn = false,
            bool inflictsFreeze = false,
            bool visualOnly = false,
            ElementType element = ElementType.Physical,
            float maxDistance = float.PositiveInfinity)
        {
            EnsureSceneCleanupHooked();
            GameObject template = EnsurePoolTemplate();
            GameObject go;

            if (ObjectPool.Instance != null)
            {
                go = ObjectPool.Instance.Spawn(template, origin, Quaternion.identity);
            }
            else
            {
                go = Instantiate(template, origin, Quaternion.identity);
                go.SetActive(true);
            }

            PlayerProjectile proj = go.GetComponent<PlayerProjectile>();
            proj.Launch(origin, direction, speed, rawAtk, knockback, visualType, targetLayers, owner, inflictsBurn, inflictsFreeze, visualOnly, element, maxDistance);
            return proj;
        }

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sortingOrder = 16;
        }

        private void OnEnable()
        {
            if (!ActiveProjectiles.Contains(this)) ActiveProjectiles.Add(this);
        }

        private void OnDisable()
        {
            ActiveProjectiles.Remove(this);
        }

        public void OnSpawnFromPool()
        {
            _consumed = false;
            _lifetime = 2.6f;
            _trailTimer = 0f;
            if (!ActiveProjectiles.Contains(this)) ActiveProjectiles.Add(this);
        }

        public void OnReturnToPool()
        {
            _consumed = true;
            _velocity = Vector2.zero;
            ActiveProjectiles.Remove(this);
        }

        public void Launch(
            Vector3 origin,
            Vector2 direction,
            float speed,
            int rawAtk,
            float knockback,
            ProjectileVisualType visualType,
            LayerMask targetLayers,
            GameObject owner,
            bool inflictsBurn,
            bool inflictsFreeze,
            bool visualOnly,
            ElementType element = ElementType.Physical,
            float maxDistance = float.PositiveInfinity)
        {
            transform.position = origin;
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            _velocity = dir * Mathf.Max(3f, speed);
            _rawAtk = Mathf.Max(1, rawAtk);
            _knockback = knockback;
            _visualType = visualType == ProjectileVisualType.None ? ProjectileVisualType.Arrow : visualType;
            _targetLayers = targetLayers;
            _owner = owner;
            _inflictsBurn = inflictsBurn;
            _inflictsFreeze = inflictsFreeze;
            _visualOnly = visualOnly;
            Element = element != ElementType.Physical ? element :
                inflictsBurn ? ElementType.Fire : inflictsFreeze ? ElementType.Ice : ElementType.Physical;
            _remainingRange = Mathf.Max(0f, maxDistance);
            _lifetime = _visualType == ProjectileVisualType.Arrow ? 2.2f : 2.6f;
            _trailTimer = 0.03f;
            _consumed = false;

            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            _sr.sprite = ResolveSprite(_visualType);
            _sr.flipX = dir.x < 0f;
            _sr.color = GetTintColor(_visualType);
            float scale = _visualType == ProjectileVisualType.Arrow ? 0.92f : 1.05f;
            transform.localScale = new Vector3(scale, scale, 1f);
            transform.rotation = Quaternion.identity;

            if (!ActiveProjectiles.Contains(this)) ActiveProjectiles.Add(this);
        }

        private void Update()
        {
            if (_consumed) return;

            float dt = Time.deltaTime;
            _lifetime -= dt;
            if (_lifetime <= 0f)
            {
                DespawnSelf();
                return;
            }

            Vector3 step = new(_velocity.x * dt, _velocity.y * dt, 0f);
            if (_visualType == ProjectileVisualType.Arrow)
            {
                // Subtle realistic arrow arc
                _velocity.y -= 2.4f * dt;
            }
            if (AdvanceUntilHit(step) || _remainingRange <= 0f)
            {
                DespawnSelf();
                return;
            }

            // Luminous magic trail particles
            if (_visualType != ProjectileVisualType.Arrow)
            {
                _trailTimer -= dt;
                if (_trailTimer <= 0f)
                {
                    _trailTimer = 0.065f;
                    GetBurstColors(_visualType, out Color c1, out Color c2);
                    PixelBurstVfx.Spawn(transform.position, c1, c2, 3, 1.3f, 0.5f, 0.22f, 0.36f);
                }
            }
        }

        private float HitRadius => _visualType == ProjectileVisualType.Arrow ? 0.32f : 0.42f;

        // Sample the path on slow frames so a fast shot cannot skip a nearby hurtbox.
        private bool AdvanceUntilHit(Vector3 step)
        {
            step = Vector3.ClampMagnitude(step, _remainingRange);
            float distance = step.magnitude;
            _remainingRange -= distance;
            int samples = Mathf.Max(1, Mathf.CeilToInt(distance / HitRadius));
            Vector3 origin = transform.position;
            for (int i = 1; i <= samples; i++)
            {
                transform.position = origin + step * ((float)i / samples);
                if (CheckCollision()) return true;
            }
            return false;
        }

        private bool CheckCollision()
        {
            float radius = HitRadius;
            ContactFilter2D filter = default;
            if (_targetLayers.value != 0)
            {
                filter.useLayerMask = true;
                filter.layerMask = _targetLayers;
            }
            filter.useTriggers = true;

            int count = Physics2D.OverlapCircle(transform.position, radius, filter, _hitBuffer);
            for (int i = 0; i < count; i++)
            {
                Collider2D col = _hitBuffer[i];
                if (col == null) continue;
                if (_owner != null && (col.gameObject == _owner || col.transform.IsChildOf(_owner.transform))) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive && target.TargetType == DamageTargetType.Enemy)
                {
                    if (!_visualOnly)
                    {
                        float hitDir = _velocity.x >= 0f ? 1f : -1f;
                        var info = new DamageInfo(_rawAtk, 1.0f, hitDir, _knockback, _owner, element: Element);
                        target.TakeDamage(in info);
                    }

                    SpawnImpactBurst(transform.position);
                    return true;
                }

                // Stop on solid ground/wall layer (layer 8 = Ground)
                if (col.gameObject.layer == 8 && !col.isTrigger)
                {
                    SpawnImpactBurst(transform.position);
                    return true;
                }
            }

            return false;
        }

        private void SpawnImpactBurst(Vector3 pos)
        {
            GetBurstColors(_visualType, out Color c1, out Color c2);
            int pCount = _visualType == ProjectileVisualType.Arrow ? 5 : 10;
            PixelBurstVfx.Spawn(pos, c1, c2, pCount, 4.4f, 6f, 0.30f, 0.50f);
        }

        private void DespawnSelf()
        {
            _consumed = true;
            ActiveProjectiles.Remove(this);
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

        private static Color GetTintColor(ProjectileVisualType type)
        {
            if (RegisteredSprites.ContainsKey(type)) return Color.white;
            return type switch
            {
                ProjectileVisualType.Arrow => new Color(0.95f, 0.86f, 0.62f, 1f),
                ProjectileVisualType.ArcaneOrb => new Color(0.72f, 0.52f, 1f, 1f),
                ProjectileVisualType.Fireball => new Color(1f, 0.48f, 0.14f, 1f),
                ProjectileVisualType.FrostShard => new Color(0.54f, 0.92f, 1f, 1f),
                _ => Color.white
            };
        }

        public static void GetBurstColors(ProjectileVisualType type, out Color primary, out Color secondary)
        {
            switch (type)
            {
                case ProjectileVisualType.Fireball:
                    primary = new Color(1f, 0.45f, 0.12f, 1f);
                    secondary = new Color(1f, 0.88f, 0.30f, 1f);
                    break;
                case ProjectileVisualType.FrostShard:
                    primary = new Color(0.45f, 0.90f, 1f, 1f);
                    secondary = new Color(0.92f, 0.99f, 1f, 1f);
                    break;
                case ProjectileVisualType.ArcaneOrb:
                    primary = new Color(0.72f, 0.42f, 1f, 1f);
                    secondary = new Color(0.42f, 0.90f, 1f, 1f);
                    break;
                default:
                    primary = new Color(0.96f, 0.88f, 0.64f, 1f);
                    secondary = Color.white;
                    break;
            }
        }
    }
}
