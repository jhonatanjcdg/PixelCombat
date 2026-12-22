using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.World
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PickupItem : MonoBehaviour, IPoolable
    {
        public const float DropperProtectionSeconds = 1.5f;

        [Header("Item")]
        [SerializeField] private ItemDataSO itemData;
        [SerializeField] private string itemId = "wood";
        [SerializeField] private string displayName = "Madera";
        [SerializeField] private int amount = 1;

        [Header("Magnet & Collection (v0.7.2: Smaller Visual & Tighter Magnet)")]
        [SerializeField] private float pickupDelay = 0.25f;
        [SerializeField] private float magnetRadius = 1.15f;
        [SerializeField] private float collectRadius = 0.50f;
        [SerializeField] private float magnetSpeed = 10f;
        [SerializeField] private float visualScale = 0.65f;

        private static readonly Dictionary<string, int> SessionCounts = new();
        private static readonly Dictionary<int, PickupItem> ActiveNetworkDrops = new();
        private static readonly List<PickupItem> ActivePickups = new();

        public static int ActivePickupCount => ActivePickups.Count;

        private Rigidbody2D _rb;
        private Transform _playerTransform;
        private IDamageable _playerDamageable;
        private float _delayTimer;
        private float _defaultGravityScale = 2.0f;
        private float _resolveRetryTimer;
        private bool _collected;
        private bool _isDynamicInstance;
        private int _networkDropId;

        public string ItemId => itemData != null && !string.IsNullOrEmpty(itemData.itemId) ? itemData.itemId : itemId;
        public int Amount => amount;
        public float RemainingPickupDelay => Mathf.Max(0f, _delayTimer);
        public int NetworkDropId => _networkDropId;
        public float MagnetRadius => magnetRadius;
        public float VisualScale => visualScale;
        public static int GatherBonusPercent { get; set; }

        private static bool _sceneCleanupHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSessionCounts()
        {
            SessionCounts.Clear();
            ActiveNetworkDrops.Clear();
            ActivePickups.Clear();
            GatherBonusPercent = 0;
            _sceneCleanupHooked = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureSceneCleanupHooked()
        {
            if (_sceneCleanupHooked) return;
            _sceneCleanupHooked = true;
            SceneLoader.OnBeforeSceneTransitionCleanup += HandleBeforeSceneCleanup;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private static void HandleBeforeSceneCleanup()
        {
            DespawnAllActive();
            PixelBurstVfx.ClearAllActive();
        }

        private static void HandleSceneUnloaded(UnityEngine.SceneManagement.Scene unloaded)
        {
            DespawnAllActive();
            PixelBurstVfx.ClearAllActive();
        }

        public static int DespawnAllActive()
        {
            int cleaned = 0;
            for (int i = ActivePickups.Count - 1; i >= 0; i--)
            {
                PickupItem p = ActivePickups[i];
                if (p == null)
                {
                    ActivePickups.RemoveAt(i);
                    continue;
                }

                p._collected = true;
                if (ObjectPool.Instance != null && p.TryGetComponent(out PooledInstance pooled) && pooled.PoolOwner == ObjectPool.Instance)
                {
                    ObjectPool.Instance.Despawn(p.gameObject);
                }
                else
                {
                    if (Application.isPlaying) Destroy(p.gameObject);
                    else DestroyImmediate(p.gameObject);
                }
                cleaned++;
            }
            ActivePickups.Clear();
            ActiveNetworkDrops.Clear();
            return cleaned;
        }

        public static int GetSessionCount(string id)
        {
            return !string.IsNullOrEmpty(id) && SessionCounts.TryGetValue(id, out int count) ? count : 0;
        }

        /// <summary>
        /// Spawns a world ground pickup for ANY ItemDataSO (used by Inventory "TIRAR" / drag-out drop in Solo & Co-op).
        /// Applies 1.5 s pickup protection for the player who dropped it so teammates can grab it immediately.
        /// </summary>
        public static PickupItem SpawnDynamicDrop(
            ItemDataSO item,
            int quantity,
            Vector3 worldPosition,
            Vector2 launchVelocity,
            bool isLocalDropper,
            int networkDropId = 0)
        {
            if (item == null || quantity <= 0) return null;

            var go = new GameObject($"Drop_{item.itemId}_{quantity}");
            go.transform.position = worldPosition;
            go.transform.localScale = new Vector3(0.65f, 0.65f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = item.icon;
            sr.sortingOrder = 8;

            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.30f;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2.0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var pickup = go.AddComponent<PickupItem>();
            pickup.ConfigureDynamicDrop(item, quantity, isLocalDropper ? DropperProtectionSeconds : 0.25f, networkDropId);
            pickup.Launch(launchVelocity, isLocalDropper ? DropperProtectionSeconds : 0.25f);
            return pickup;
        }

        public static void DespawnNetworkDrop(int dropId)
        {
            if (dropId <= 0) return;
            if (ActiveNetworkDrops.TryGetValue(dropId, out PickupItem pickup))
            {
                ActiveNetworkDrops.Remove(dropId);
                if (pickup != null && !pickup._collected)
                {
                    pickup._collected = true;
                    Destroy(pickup.gameObject);
                }
            }
        }

        public void ConfigureDynamicDrop(ItemDataSO data, int qty, float customDelay, int networkDropId = 0)
        {
            itemData = data;
            itemId = data != null ? data.itemId : string.Empty;
            displayName = data != null ? data.displayName : string.Empty;
            amount = Mathf.Max(1, qty);
            pickupDelay = Mathf.Max(0.15f, customDelay);
            _delayTimer = pickupDelay;
            _isDynamicInstance = true;
            _networkDropId = networkDropId;
            if (!ActivePickups.Contains(this)) ActivePickups.Add(this);

            if (networkDropId > 0)
            {
                ActiveNetworkDrops[networkDropId] = this;
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.freezeRotation = true;
            _defaultGravityScale = _rb.gravityScale > 0f ? _rb.gravityScale : 2.0f;
            float sc = Mathf.Clamp(visualScale, 0.45f, 1.0f);
            transform.localScale = new Vector3(sc, sc, 1f);
        }

        private void OnEnable()
        {
            if (!ActivePickups.Contains(this)) ActivePickups.Add(this);
        }

        private void OnDisable()
        {
            ActivePickups.Remove(this);
        }

        private void OnDestroy()
        {
            ActivePickups.Remove(this);
            if (_networkDropId > 0 && ActiveNetworkDrops.TryGetValue(_networkDropId, out PickupItem existing) && existing == this)
            {
                ActiveNetworkDrops.Remove(_networkDropId);
            }
        }

        public void Launch(Vector2 initialVelocity, float overrideDelay = -1f)
        {
            _collected = false;
            _delayTimer = overrideDelay >= 0f ? overrideDelay : pickupDelay;
            if (_rb != null)
            {
                _rb.gravityScale = _defaultGravityScale;
                _rb.linearVelocity = initialVelocity;
            }
        }

        public void OnSpawnFromPool()
        {
            _collected = false;
            _isDynamicInstance = false;
            _networkDropId = 0;
            _delayTimer = pickupDelay;
            float sc = Mathf.Clamp(visualScale, 0.45f, 1.0f);
            transform.localScale = new Vector3(sc, sc, 1f);
            if (_rb != null)
            {
                _rb.gravityScale = _defaultGravityScale;
                _rb.linearVelocity = Vector2.zero;
            }
            ResolvePlayerReference();
        }

        public void OnReturnToPool()
        {
            _collected = false;
            if (_rb != null)
            {
                _rb.gravityScale = _defaultGravityScale;
                _rb.linearVelocity = Vector2.zero;
            }
        }

        private void Update()
        {
            if (_delayTimer > 0f)
            {
                _delayTimer -= Time.deltaTime;
            }
        }

        private void FixedUpdate()
        {
            if (_collected || _delayTimer > 0f)
            {
                return;
            }

            if (_playerTransform == null)
            {
                if (_resolveRetryTimer <= 0f)
                {
                    _resolveRetryTimer = 0.5f;
                    ResolvePlayerReference();
                }
                else
                {
                    _resolveRetryTimer -= Time.fixedDeltaTime;
                }
                if (_playerTransform == null) return;
            }

            if (_playerDamageable != null && !_playerDamageable.IsAlive)
            {
                _rb.gravityScale = _defaultGravityScale;
                return;
            }

            Vector2 targetPos = (Vector2)_playerTransform.position + new Vector2(0f, 0.7f);
            Vector2 currentPos = _rb.position;
            Vector2 toPlayer = targetPos - currentPos;
            float sqrDist = toPlayer.sqrMagnitude;

            if (sqrDist <= collectRadius * collectRadius)
            {
                Collect();
                return;
            }

            if (sqrDist <= magnetRadius * magnetRadius)
            {
                _rb.gravityScale = 0f;
                float dist = Mathf.Sqrt(sqrDist);
                Vector2 dir = dist > 0.0001f ? toPlayer / dist : Vector2.zero;
                _rb.linearVelocity = dir * magnetSpeed;
            }
            else
            {
                _rb.gravityScale = _defaultGravityScale;
            }
        }

        private void Collect()
        {
            _collected = true;

            string resolvedId = itemData != null && !string.IsNullOrEmpty(itemData.itemId) ? itemData.itemId : itemId;
            string resolvedName = itemData != null && !string.IsNullOrEmpty(itemData.displayName) ? itemData.displayName : displayName;
            int effectiveAmount = amount;
            if (!_isDynamicInstance && GatherBonusPercent > 0 && itemData != null && itemData.category == ItemCategory.Material)
            {
                if (Random.value * 100f < GatherBonusPercent)
                {
                    effectiveAmount += 1;
                }
            }

            int newTotal;
            var inv = InventoryManager.Instance;
            if (inv != null)
            {
                ItemDataSO resolvedItem = itemData != null ? itemData : inv.ItemDatabase?.GetItemById(resolvedId);
                if (resolvedItem != null)
                {
                    int remaining = inv.AddItem(resolvedItem, effectiveAmount);
                    int added = effectiveAmount - remaining;
                    newTotal = inv.GetItemCount(resolvedItem);

                    if (remaining > 0)
                    {
                        if (added > 0)
                        {
                            SessionCounts[resolvedId] = newTotal;
                            EventBus.Publish(new PickupCollectedEvent(resolvedId, resolvedName, added, newTotal));
                        }
                        else
                        {
                            EventBus.Publish(new CoopToastMessageEvent("Mochila llena: libera espacio para recoger objetos."));
                        }

                        amount = remaining;
                        _collected = false;
                        _delayTimer = 0.75f;
                        return;
                    }
                }
                else
                {
                    newTotal = GetSessionCount(resolvedId) + effectiveAmount;
                    AddToSaveInventory(resolvedId, effectiveAmount);
                }
            }
            else
            {
                newTotal = GetSessionCount(resolvedId) + effectiveAmount;
                AddToSaveInventory(resolvedId, effectiveAmount);
            }

            if (_networkDropId > 0)
            {
                ActiveNetworkDrops.Remove(_networkDropId);
                CoopRuntimeBridge.OnCoopRequestClaimDroppedItem?.Invoke(_networkDropId);
            }

            SessionCounts[resolvedId] = newTotal;
            EventBus.Publish(new PickupCollectedEvent(resolvedId, resolvedName, effectiveAmount, newTotal));

            if (_isDynamicInstance)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
            else if (ObjectPool.Instance != null)
            {
                ObjectPool.Instance.Despawn(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private static void AddToSaveInventory(string id, int qty)
        {
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (save == null || string.IsNullOrEmpty(id) || qty <= 0) return;

            for (int i = 0; i < save.inventory.Count; i++)
            {
                if (save.inventory[i].itemId == id)
                {
                    InventorySlotSaveData entry = save.inventory[i];
                    entry.quantity += qty;
                    save.inventory[i] = entry;
                    return;
                }
            }

            save.inventory.Add(new InventorySlotSaveData { itemId = id, quantity = qty });
        }

        private void ResolvePlayerReference()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo != null)
            {
                _playerTransform = playerGo.transform;
                _playerDamageable = playerGo.GetComponent<IDamageable>();
            }
        }
    }
}
