using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class TrapPlacer : MonoBehaviour
    {
        public static TrapPlacer Instance { get; private set; }

        public const float MinTrapSpacing = 0.9f;
        public const float GridCellSize = 1.0f;
        public const int MaxActiveStructures = 80;

        public static readonly Color ValidPreviewColor = new(0.22f, 0.92f, 0.42f, 0.45f);
        public static readonly Color InvalidPreviewColor = new(0.95f, 0.25f, 0.25f, 0.45f);

        [SerializeField] private GameObject woodWallPrefab;
        [SerializeField] private GameObject spikeTrapPrefab;
        [SerializeField] private GameObject torchPrefab;

        private readonly List<TrapBase> _activeStructures = new();
        private readonly Dictionary<Vector2Int, TrapBase> _occupiedCells = new();
        private int _nextStructureId = 1;
        private int _nextProvisionalStructureId = 1;
        private GameObject _previewGhost;
        private SpriteRenderer _previewRenderer;
        private static Sprite _fallbackBlockSprite;

        public IReadOnlyList<TrapBase> ActiveStructures
        {
            get
            {
                PruneDestroyedStructures();
                return _activeStructures;
            }
        }

        public void InitializeForTests(GameObject wallPrefab, GameObject spikePrefab = null, GameObject torch = null)
        {
            woodWallPrefab = wallPrefab;
            spikeTrapPrefab = spikePrefab;
            torchPrefab = torch;
        }

        public static Vector3 SnapToGrid(Vector3 worldPos)
        {
            float gx = Mathf.Round(worldPos.x / GridCellSize) * GridCellSize;
            float gy = Mathf.Max(0f, Mathf.Round(worldPos.y / GridCellSize) * GridCellSize);
            return new Vector3(gx, gy, 0f);
        }

        public static Vector2Int ToGridCell(Vector3 worldPos)
        {
            Vector3 snapped = SnapToGrid(worldPos);
            return new Vector2Int(Mathf.RoundToInt(snapped.x), Mathf.RoundToInt(snapped.y));
        }

        public bool IsPositionOccupiedByTrap(Vector3 pos)
        {
            PruneDestroyedStructures();
            Vector2Int cell = ToGridCell(pos);
            if (_occupiedCells.TryGetValue(cell, out TrapBase cellTrap) && cellTrap != null && cellTrap.IsAlive && cellTrap.gameObject.activeInHierarchy)
            {
                return true;
            }

            var traps = EntityRegistry.Traps;
            for (int i = 0; i < traps.Count; i++)
            {
                TrapBase t = traps[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                Vector3 tp = t.transform.position;
                if (Mathf.Abs(tp.x - pos.x) < MinTrapSpacing && Mathf.Abs(tp.y - pos.y) < 1.0f)
                {
                    return true;
                }
            }
            return false;
        }

        private void Awake()
        {
            Instance = this;
        }

        public void BindNetworkCallbacksForTests()
        {
            CoopRuntimeBridge.OnApplyNetworkTrapPlaced = SpawnTrapById;
            CoopRuntimeBridge.OnApplyNetworkStructureAction = HandleNetworkStructureAction;
        }

        private void OnEnable()
        {
            CoopRuntimeBridge.OnApplyNetworkTrapPlaced = SpawnTrapById;
            CoopRuntimeBridge.OnApplyNetworkStructureAction = HandleNetworkStructureAction;
        }

        private void OnDisable()
        {
            if (CoopRuntimeBridge.OnApplyNetworkTrapPlaced == SpawnTrapById)
            {
                CoopRuntimeBridge.OnApplyNetworkTrapPlaced = null;
            }
            if (CoopRuntimeBridge.OnApplyNetworkStructureAction == HandleNetworkStructureAction)
            {
                CoopRuntimeBridge.OnApplyNetworkStructureAction = null;
            }
            HideBuildPreview();
        }

        private void OnDestroy()
        {
            if (_previewGhost != null) Destroy(_previewGhost);
            if (Instance == this) Instance = null;
        }

        public bool CanPlaceAt(TrapType type, Vector3 worldPos, InventoryManager inv, out string reason)
        {
            PruneDestroyedStructures();
            Vector3 snapped = SnapToGrid(worldPos);

            if (_activeStructures.Count >= MaxActiveStructures)
            {
                reason = $"Límite de {MaxActiveStructures} estructuras alcanzado.";
                return false;
            }
            if (IsPositionOccupiedByTrap(snapped))
            {
                reason = "Ya hay una estructura en esta celda.";
                return false;
            }
            if (inv != null)
            {
                StructureDefinition def = SurvivalStructureCatalog.Get(type);
                if (def.PrimaryCostQty > 0 && inv.GetItemCount(def.PrimaryCostItemId) < def.PrimaryCostQty)
                {
                    reason = $"Faltan materiales ({def.PrimaryCostQty}x {def.PrimaryCostItemId}).";
                    return false;
                }
                if (def.SecondaryCostQty > 0 && !string.IsNullOrEmpty(def.SecondaryCostItemId) &&
                    inv.GetItemCount(def.SecondaryCostItemId) < def.SecondaryCostQty)
                {
                    reason = $"Faltan materiales ({def.SecondaryCostQty}x {def.SecondaryCostItemId}).";
                    return false;
                }
            }

            reason = string.Empty;
            return true;
        }

        public bool UpdateBuildPreview(TrapType type, Vector3 worldPos, InventoryManager inv)
        {
            Vector3 snapped = SnapToGrid(worldPos);
            bool valid = CanPlaceAt(type, snapped, inv, out _);

            if (_previewGhost == null)
            {
                _previewGhost = new GameObject("BuildPreviewGhost");
                _previewRenderer = _previewGhost.AddComponent<SpriteRenderer>();
                _previewRenderer.sprite = GetFallbackSprite();
                _previewRenderer.sortingOrder = 25;
            }

            _previewGhost.SetActive(true);
            _previewGhost.transform.position = snapped + new Vector3(0f, 0.5f, 0f);
            _previewRenderer.color = valid ? ValidPreviewColor : InvalidPreviewColor;
            return valid;
        }

        public void HideBuildPreview()
        {
            if (_previewGhost != null)
            {
                _previewGhost.SetActive(false);
            }
        }

        public Color GetCurrentPreviewColor() => _previewRenderer != null ? _previewRenderer.color : Color.clear;

        public bool TryPlaceStructure(TrapType type, Vector3 worldPos, InventoryManager inv, out TrapBase placed, bool consumeMaterials = true)
        {
            placed = null;
            Vector3 snapped = SnapToGrid(worldPos);
            if (!CanPlaceAt(type, snapped, consumeMaterials ? inv : null, out string reason))
            {
                if (!string.IsNullOrEmpty(reason)) EventBus.Publish(new CoopToastMessageEvent(reason));
                return false;
            }

            if (consumeMaterials && inv != null)
            {
                StructureDefinition def = SurvivalStructureCatalog.Get(type);
                if (def.PrimaryCostQty > 0 && !TryConsumeFromInventory(inv, def.PrimaryCostItemId, def.PrimaryCostQty)) return false;
                if (def.SecondaryCostQty > 0 && !string.IsNullOrEmpty(def.SecondaryCostItemId) &&
                    !TryConsumeFromInventory(inv, def.SecondaryCostItemId, def.SecondaryCostQty))
                {
                    return false;
                }
            }

            if (CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.OnCoopRequestStructureAction != null)
            {
                int baseHp = SurvivalStructureCatalog.Get(type).BaseMaxHP;
                CoopRuntimeBridge.OnCoopRequestStructureAction(0, 0, (int)type, snapped, baseHp, 1);

                TrapBase syncedExisting = FindStructureByCell(snapped);
                if (syncedExisting != null && syncedExisting.IsAlive)
                {
                    placed = syncedExisting;
                }
                else
                {
                    int provisionalId = -(_nextProvisionalStructureId++);
                    placed = SpawnStructureRuntime(type, snapped, provisionalId, 1, baseHp);
                }
            }
            else
            {
                int id = _nextStructureId++;
                placed = SpawnStructureRuntime(type, snapped, id, 1, -1);
            }
            EventBus.Publish(new TrapPlacedEvent(SurvivalStructureCatalog.Get(type).ItemId, ResolveTrapMode()));
            return placed != null;
        }

        public bool TryRepairStructure(TrapBase target, InventoryManager inv, float costMultiplier = 1f)
        {
            if (target == null || !target.IsAlive || target.CurrentHP >= target.MaxHP) return false;

            StructureDefinition def = SurvivalStructureCatalog.Get(target.Kind);
            int cost = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(1, def.PrimaryCostQty / 2) * Mathf.Clamp(costMultiplier, 0.25f, 2f)));
            if (inv != null && !TryConsumeFromInventory(inv, def.PrimaryCostItemId, cost))
            {
                return false;
            }

            int missing = target.MaxHP - target.CurrentHP;
            int repaired = target.Repair(missing);
            if (repaired > 0 && CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.OnCoopRequestStructureAction != null)
            {
                CoopRuntimeBridge.OnCoopRequestStructureAction(1, target.StructureId, (int)target.Kind, target.transform.position, target.CurrentHP, target.Level);
            }
            return repaired > 0;
        }

        public bool TryUpgradeStructure(TrapBase target, InventoryManager inv)
        {
            if (target == null || !target.IsAlive || target.Level >= TrapBase.MaxStructureLevel) return false;

            StructureDefinition def = SurvivalStructureCatalog.Get(target.Kind);
            int nextLvl = target.Level + 1;
            int reqPrimary = Mathf.Max(1, def.PrimaryCostQty * nextLvl);
            if (inv != null && !TryConsumeFromInventory(inv, def.PrimaryCostItemId, reqPrimary))
            {
                return false;
            }

            bool upgraded = target.TryUpgrade();
            if (upgraded && CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.OnCoopRequestStructureAction != null)
            {
                CoopRuntimeBridge.OnCoopRequestStructureAction(2, target.StructureId, (int)target.Kind, target.transform.position, target.CurrentHP, target.Level);
            }
            return upgraded;
        }

        public bool TryDismantleStructure(TrapBase target, InventoryManager inv, ItemDatabaseSO itemDb, out int refundedPrimary, out int refundedSecondary)
        {
            refundedPrimary = 0;
            refundedSecondary = 0;
            if (target == null || !target.gameObject.activeInHierarchy) return false;

            StructureDefinition def = SurvivalStructureCatalog.Get(target.Kind);
            (int pQty, int sQty) = SurvivalStructureCatalog.GetPartialRefund(target.Kind, target.Level);
            refundedPrimary = pQty;
            refundedSecondary = sQty;

            if (inv != null && itemDb != null)
            {
                ItemDataSO pItem = itemDb.GetItemById(def.PrimaryCostItemId);
                if (pItem != null && pQty > 0) inv.AddItem(pItem, pQty);

                if (sQty > 0 && !string.IsNullOrEmpty(def.SecondaryCostItemId))
                {
                    ItemDataSO sItem = itemDb.GetItemById(def.SecondaryCostItemId);
                    if (sItem != null) inv.AddItem(sItem, sQty);
                }
            }

            if (CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.OnCoopRequestStructureAction != null)
            {
                CoopRuntimeBridge.OnCoopRequestStructureAction(3, target.StructureId, (int)target.Kind, target.transform.position, 0, target.Level);
            }

            RemoveStructure(target);
            return true;
        }

        public TrapBase SpawnStructureRuntime(TrapType type, Vector3 pos, int structureId, int level = 1, int overrideHp = -1)
        {
            Vector3 snapped = SnapToGrid(pos);
            Vector2Int cell = ToGridCell(snapped);
            if (_occupiedCells.TryGetValue(cell, out TrapBase existing) && existing != null && existing.IsAlive)
            {
                return existing;
            }

            if (structureId == 0) structureId = _nextStructureId++;
            else if (structureId > 0 && structureId >= _nextStructureId) _nextStructureId = structureId + 1;

            StructureDefinition def = SurvivalStructureCatalog.Get(type);
            GameObject prefab = ResolveTrapPrefab(def.ItemId);
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, snapped, Quaternion.identity);
            }
            else
            {
                go = new GameObject($"Structure_{type}_{structureId}");
                go.transform.position = snapped;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = GetFallbackSprite();
                sr.color = def.Tint;
                sr.sortingOrder = 5;
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.95f, 0.95f);
                col.isTrigger = type == TrapType.SpikeTrap || type == TrapType.FireTrap || type == TrapType.FrostTrap || type == TrapType.Torch;
                go.AddComponent<TrapBase>();
            }

            TrapBase tb = go.GetComponent<TrapBase>();
            if (tb == null) tb = go.AddComponent<TrapBase>();
            tb.ConfigureFromCatalog(type, structureId, level, overrideHp);

            _activeStructures.Add(tb);
            _occupiedCells[cell] = tb;
            return tb;
        }

        public void ClearAllStructures()
        {
            for (int i = 0; i < _activeStructures.Count; i++)
            {
                if (_activeStructures[i] != null)
                {
                    DestroyImmediate(_activeStructures[i].gameObject);
                }
            }
            _activeStructures.Clear();
            _occupiedCells.Clear();
        }

        private void RemoveStructure(TrapBase target)
        {
            if (target == null) return;
            Vector2Int cell = ToGridCell(target.transform.position);
            if (_occupiedCells.TryGetValue(cell, out TrapBase mapped) && mapped == target)
            {
                _occupiedCells.Remove(cell);
            }
            _activeStructures.Remove(target);
            target.gameObject.SetActive(false);
            if (!Application.isPlaying) EntityRegistry.UnregisterTrap(target);
            if (Application.isPlaying) Destroy(target.gameObject);
            else DestroyImmediate(target.gameObject);
        }

        private void PruneDestroyedStructures()
        {
            for (int i = _activeStructures.Count - 1; i >= 0; i--)
            {
                TrapBase t = _activeStructures[i];
                if (t == null || !t.IsAlive || !t.gameObject.activeInHierarchy)
                {
                    if (t != null)
                    {
                        Vector2Int cell = ToGridCell(t.transform.position);
                        if (_occupiedCells.TryGetValue(cell, out TrapBase mapped) && mapped == t)
                        {
                            _occupiedCells.Remove(cell);
                        }
                    }
                    _activeStructures.RemoveAt(i);
                }
            }
        }

        private void HandleNetworkStructureAction(int actionType, int structureId, int trapTypeInt, Vector3 pos, int hp, int level)
        {
            TrapType type = (TrapType)Mathf.Clamp(trapTypeInt, 0, 14);
            int safeLevel = Mathf.Max(1, level);
            switch (actionType)
            {
                case 0: // Place / Late-Join sync
                    TrapBase existing = FindStructureByCell(pos);
                    if (existing != null && existing.IsAlive)
                    {
                        if (existing.Kind != type)
                        {
                            RemoveStructure(existing);
                            SpawnStructureRuntime(type, pos, structureId, safeLevel, hp > 0 ? hp : -1);
                        }
                        else
                        {
                            existing.ConfigureFromCatalog(type, structureId, safeLevel, hp > 0 ? hp : -1);
                            if (structureId > 0 && structureId >= _nextStructureId) _nextStructureId = structureId + 1;
                        }
                    }
                    else
                    {
                        SpawnStructureRuntime(type, pos, structureId, safeLevel, hp > 0 ? hp : -1);
                    }
                    break;
                case 1: // Repair
                case 2: // Upgrade
                case 4: // Damage snapshot
                    TrapBase target = FindStructureById(structureId) ?? FindStructureByCell(pos);
                    if (target != null)
                    {
                        if (actionType == 4 && hp <= 0)
                        {
                            RemoveStructure(target);
                        }
                        else
                        {
                            target.ConfigureFromCatalog(type, structureId > 0 ? structureId : target.StructureId, safeLevel, hp > 0 ? hp : target.MaxHP);
                        }
                    }
                    break;
                case 3: // Dismantle
                    TrapBase victim = FindStructureById(structureId) ?? FindStructureByCell(pos);
                    if (victim != null) RemoveStructure(victim);
                    break;
            }
        }

        private TrapBase FindStructureByCell(Vector3 pos)
        {
            Vector2Int cell = ToGridCell(pos);
            if (_occupiedCells.TryGetValue(cell, out TrapBase mapped) && mapped != null && mapped.gameObject.activeInHierarchy)
            {
                return mapped;
            }
            return null;
        }

        private TrapBase FindStructureById(int structureId)
        {
            for (int i = 0; i < _activeStructures.Count; i++)
            {
                if (_activeStructures[i] != null && _activeStructures[i].StructureId == structureId)
                {
                    return _activeStructures[i];
                }
            }
            return null;
        }

        public bool TryPlaceFromHotbar(ItemDataSO item, PlayerController player)
        {
            if (item == null || player == null || item.category != ItemCategory.Trap) return false;

            GameObject prefab = ResolveTrapPrefab(item.itemId);
            if (prefab == null && !SurvivalStructureCatalog.TryGetByItemId(item.itemId, out _)) return false;

            Vector3 spawnPos = SnapToGrid(new Vector3(player.transform.position.x + (player.FacingDirection * 1.4f), 0f, 0f));
            if (IsPositionOccupiedByTrap(spawnPos))
            {
                EventBus.Publish(new CoopToastMessageEvent("Ya hay una defensa en esa posición."));
                return false;
            }

            if (CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.OnCoopRequestPlaceTrap != null)
            {
                CoopRuntimeBridge.OnCoopRequestPlaceTrap(item.itemId, spawnPos);
            }
            else if (prefab != null)
            {
                GameObject spawned = Instantiate(prefab, spawnPos, Quaternion.identity);
                RegisterSpawnedTrap(spawned, spawnPos);
            }
            else if (SurvivalStructureCatalog.TryGetByItemId(item.itemId, out StructureDefinition def))
            {
                SpawnStructureRuntime(def.Type, spawnPos, 0, 1, -1);
            }

            EventBus.Publish(new TrapPlacedEvent(item.itemId, ResolveTrapMode()));
            return true;
        }

        private static GameModeType? ResolveTrapMode()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "05_Survival")
            {
                return GameModeType.Survival;
            }
            return WorldSelectionState.SelectedWorld != null ? WorldSelectionState.SelectedWorld.mode : (GameModeType?)null;
        }

        public void SpawnTrapById(string itemId, Vector3 spawnPos)
        {
            GameObject prefab = ResolveTrapPrefab(itemId);
            if (prefab != null)
            {
                GameObject spawned = Instantiate(prefab, spawnPos, Quaternion.identity);
                RegisterSpawnedTrap(spawned, spawnPos);
            }
            else if (SurvivalStructureCatalog.TryGetByItemId(itemId, out StructureDefinition def))
            {
                SpawnStructureRuntime(def.Type, spawnPos, 0, 1, -1);
            }
        }

        private void RegisterSpawnedTrap(GameObject spawned, Vector3 spawnPos)
        {
            if (spawned == null || !spawned.TryGetComponent(out TrapBase tb)) return;
            if (!_activeStructures.Contains(tb)) _activeStructures.Add(tb);
            _occupiedCells[ToGridCell(spawnPos)] = tb;
            EntityRegistry.RegisterTrap(tb);
        }

        private GameObject ResolveTrapPrefab(string itemId)
        {
            return itemId switch
            {
                "wood_wall" => woodWallPrefab,
                "spike_trap" => spikeTrapPrefab,
                "torch" => torchPrefab,
                _ => null
            };
        }

        private static bool TryConsumeFromInventory(InventoryManager inv, string itemId, int quantity)
        {
            if (inv == null || string.IsNullOrEmpty(itemId) || quantity <= 0) return false;
            if (inv.GetItemCount(itemId) < quantity) return false;

            int remaining = quantity;
            var containers = new[]
            {
                (InventoryContainerType.Backpack, InventoryManager.BackpackSize),
                (InventoryContainerType.Hotbar, InventoryManager.HotbarSize)
            };
            for (int c = 0; c < containers.Length && remaining > 0; c++)
            {
                var (container, count) = containers[c];
                for (int i = 0; i < count && remaining > 0; i++)
                {
                    InventorySlot slot = inv.GetSlot(container, i);
                    if (slot.IsEmpty || slot.item == null || slot.item.itemId != itemId) continue;
                    int take = Mathf.Min(remaining, slot.quantity);
                    if (inv.RemoveFromSlot(container, i, take))
                    {
                        remaining -= take;
                    }
                }
            }
            return remaining <= 0;
        }

        private static Sprite GetFallbackSprite()
        {
            if (_fallbackBlockSprite != null) return _fallbackBlockSprite;
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var cols = new Color[256];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _fallbackBlockSprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
            return _fallbackBlockSprite;
        }
    }
}
