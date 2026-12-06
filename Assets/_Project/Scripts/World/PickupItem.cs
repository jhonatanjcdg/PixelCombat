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
        [Header("Item")]
        [SerializeField] private ItemDataSO itemData;
        [SerializeField] private string itemId = "wood";
        [SerializeField] private string displayName = "Madera";
        [SerializeField] private int amount = 1;

        [Header("Magnet & Collection")]
        [SerializeField] private float pickupDelay = 0.25f;
        [SerializeField] private float magnetRadius = 3.2f;
        [SerializeField] private float collectRadius = 0.55f;
        [SerializeField] private float magnetSpeed = 10f;

        private static readonly Dictionary<string, int> SessionCounts = new();

        private Rigidbody2D _rb;
        private Transform _playerTransform;
        private IDamageable _playerDamageable;
        private float _delayTimer;
        private float _defaultGravityScale = 2.0f;
        private float _resolveRetryTimer;
        private bool _collected;

        public string ItemId => itemData != null && !string.IsNullOrEmpty(itemData.itemId) ? itemData.itemId : itemId;
        public static int GatherBonusPercent { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSessionCounts()
        {
            SessionCounts.Clear();
            GatherBonusPercent = 0;
        }

        public static int GetSessionCount(string id)
        {
            return !string.IsNullOrEmpty(id) && SessionCounts.TryGetValue(id, out int count) ? count : 0;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.freezeRotation = true;
            _defaultGravityScale = _rb.gravityScale > 0f ? _rb.gravityScale : 2.0f;
        }

        public void Launch(Vector2 initialVelocity)
        {
            _collected = false;
            _delayTimer = pickupDelay;
            _rb.gravityScale = _defaultGravityScale;
            _rb.linearVelocity = initialVelocity;
        }

        public void OnSpawnFromPool()
        {
            _collected = false;
            _delayTimer = pickupDelay;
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
            if (GatherBonusPercent > 0 && itemData != null && itemData.category == ItemCategory.Material)
            {
                if (Random.value * 100f < GatherBonusPercent)
                {
                    effectiveAmount += 1;
                }
            }

            int newTotal;
            var inv = PixelFrontier.Inventory.InventoryManager.Instance;
            if (inv != null)
            {
                ItemDataSO resolvedItem = itemData != null ? itemData : inv.ItemDatabase?.GetItemById(resolvedId);
                if (resolvedItem != null)
                {
                    inv.AddItem(resolvedItem, effectiveAmount);
                    newTotal = inv.GetItemCount(resolvedItem);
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

            SessionCounts[resolvedId] = newTotal;
            EventBus.Publish(new PickupCollectedEvent(resolvedId, resolvedName, effectiveAmount, newTotal));

            if (ObjectPool.Instance != null)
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
