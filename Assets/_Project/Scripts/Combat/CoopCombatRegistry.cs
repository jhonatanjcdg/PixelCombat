using System.Collections.Generic;
using PixelFrontier.Core;
using PixelFrontier.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Deterministic per-scene registry for enemies, bosses, chests, resource nodes, and WorldConfigSO lookup
    /// so Co-op RPCs and Late Joiners synchronize world state cleanly without tight assembly coupling.
    /// </summary>
    public static class CoopCombatRegistry
    {
        private static readonly Dictionary<int, EnemyAI> Enemies = new();
        private static readonly Dictionary<int, BossAI> Bosses = new();
        private static readonly Dictionary<int, LootChest> Chests = new();
        private static readonly Dictionary<int, ResourceNode> ResourceNodes = new();
        private static readonly Dictionary<string, WorldConfigSO> WorldsById = new();
        private static readonly List<(Transform Transform, IDamageable Damageable)> RemotePlayers = new();
        private static int _nextKey = 1;
        private static int _nextChestIndex;
        private static int _nextNodeIndex;
        private static bool _sceneHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Clear();
            WorldsById.Clear();
            RemotePlayers.Clear();
            _sceneHooked = false;
        }

        public static void Clear()
        {
            Enemies.Clear();
            Bosses.Clear();
            Chests.Clear();
            ResourceNodes.Clear();
            _lastClientAttackTime.Clear();
            _nextKey = 1;
            _nextChestIndex = 0;
            _nextNodeIndex = 0;
        }

        private static void EnsureSceneHook()
        {
            if (_sceneHooked) return;
            _sceneHooked = true;
            SceneManager.sceneUnloaded += _ => Clear();
            CoopRuntimeBridge.OnClientApplySelectedWorldId = ApplyWorldById;
            CoopRuntimeBridge.OnApplyNetworkChestOpened = HandleNetworkChestOpened;
            CoopRuntimeBridge.OnApplyNetworkResourceNodeSnapshot = HandleNetworkResourceNodeSnapshot;
        }

        public static int RegisterEnemy(EnemyAI enemy)
        {
            if (enemy == null) return 0;
            EnsureSceneHook();
            int key = _nextKey++;
            Enemies[key] = enemy;
            return key;
        }

        public static void UnregisterEnemy(int key)
        {
            if (key != 0) Enemies.Remove(key);
        }

        public static int RegisterBoss(BossAI boss)
        {
            if (boss == null) return 0;
            EnsureSceneHook();
            int key = _nextKey++;
            Bosses[key] = boss;
            return key;
        }

        public static void UnregisterBoss(int key)
        {
            if (key != 0) Bosses.Remove(key);
        }

        public static int RegisterChest(LootChest chest)
        {
            if (chest == null) return -1;
            EnsureSceneHook();
            int idx = _nextChestIndex++;
            Chests[idx] = chest;
            return idx;
        }

        public static void UnregisterChest(int idx)
        {
            if (idx >= 0) Chests.Remove(idx);
        }

        public static int RegisterResourceNode(ResourceNode node)
        {
            if (node == null) return -1;
            EnsureSceneHook();
            int idx = _nextNodeIndex++;
            ResourceNodes[idx] = node;
            return idx;
        }

        public static void UnregisterResourceNode(int idx)
        {
            if (idx >= 0) ResourceNodes.Remove(idx);
        }

        public static void RegisterWorlds(WorldConfigSO[] worlds)
        {
            EnsureSceneHook();
            if (worlds == null) return;
            for (int i = 0; i < worlds.Length; i++)
            {
                if (worlds[i] != null && !string.IsNullOrEmpty(worlds[i].worldId))
                {
                    WorldsById[worlds[i].worldId] = worlds[i];
                }
            }
        }

        public static WorldConfigSO ResolveWorldById(string worldId)
        {
            if (string.IsNullOrEmpty(worldId)) return null;
            return WorldsById.TryGetValue(worldId, out WorldConfigSO cfg) ? cfg : null;
        }

        public static void ApplyWorldById(string worldId)
        {
            WorldConfigSO config = ResolveWorldById(worldId);
            if (config != null)
            {
                WorldSelectionState.SelectedWorld = config;
                WorldSelectionState.SessionGoldEarned = 0;
            }
        }

        public static bool TryGetEnemy(int key, out EnemyAI enemy)
        {
            return Enemies.TryGetValue(key, out enemy) && enemy != null;
        }

        public static bool TryGetBoss(int key, out BossAI boss)
        {
            return Bosses.TryGetValue(key, out boss) && boss != null;
        }

        private static readonly Dictionary<ulong, float> _lastClientAttackTime = new();

        public static bool ValidateHostAttackRequest(
            ulong senderClientId,
            int entityKey,
            Vector3 attackerPos,
            int reportedAtk,
            float reportedMultiplier,
            bool isRangedOrSkill,
            float currentTime,
            out int clampedAtk,
            out float clampedMultiplier,
            out string rejectReason)
        {
            clampedAtk = Mathf.Clamp(reportedAtk, 1, 500);
            float safeMultiplier = float.IsNaN(reportedMultiplier) || float.IsInfinity(reportedMultiplier)
                ? 1f
                : reportedMultiplier;
            clampedMultiplier = Mathf.Clamp(safeMultiplier, 0.25f, 3.0f);
            rejectReason = null;

            if (_lastClientAttackTime.TryGetValue(senderClientId, out float lastTime) &&
                currentTime >= lastTime &&
                (currentTime - lastTime) < 0.12f)
            {
                rejectReason = "Cooldown";
                return false;
            }

            Vector3 targetPos;
            if (TryGetEnemy(entityKey, out EnemyAI enemy) && enemy.IsAlive)
            {
                targetPos = enemy.transform.position;
            }
            else if (TryGetBoss(entityKey, out BossAI boss) && boss.IsAlive)
            {
                targetPos = boss.transform.position;
            }
            else
            {
                rejectReason = "TargetNotFoundOrDead";
                return false;
            }

            float maxReach = isRangedOrSkill ? 15.0f : 4.8f;
            if (Vector2.Distance(attackerPos, targetPos) > maxReach)
            {
                rejectReason = "OutOfRange";
                return false;
            }

            _lastClientAttackTime[senderClientId] = currentTime;
            return true;
        }

        public static ElementType SanitizeElementType(int elementTypeInt)
        {
            return elementTypeInt >= (int)ElementType.Physical && elementTypeInt <= (int)ElementType.Dark
                ? (ElementType)elementTypeInt
                : ElementType.Physical;
        }

        public static bool ApplyHostAuthoritativeDamage(
            int entityKey,
            int attackerAtk,
            float skillMultiplier,
            float hitDirection,
            float knockbackForce,
            ElementType element = ElementType.Physical)
        {
            var info = new DamageInfo(attackerAtk, skillMultiplier, hitDirection, knockbackForce, null, element: element);
            if (TryGetEnemy(entityKey, out EnemyAI enemy) && enemy.IsAlive)
            {
                enemy.TakeDamage(in info);
                return true;
            }
            if (TryGetBoss(entityKey, out BossAI boss) && boss.IsAlive)
            {
                boss.TakeDamage(in info);
                return true;
            }
            return false;
        }

        public static void ApplyClientDamageSnapshot(
            int entityKey,
            int newHp,
            int scaledMaxHp,
            int damageAmount,
            bool isCritical,
            bool killed)
        {
            if (TryGetEnemy(entityKey, out EnemyAI enemy))
            {
                enemy.ApplyNetworkDamageSnapshot(newHp, scaledMaxHp, damageAmount, isCritical, killed);
                return;
            }
            if (TryGetBoss(entityKey, out BossAI boss))
            {
                boss.ApplyNetworkDamageSnapshot(newHp, scaledMaxHp, damageAmount, isCritical, killed);
            }
        }

        public static bool CanOpenChest(int index)
        {
            return Chests.TryGetValue(index, out var chest) && chest != null && !chest.Opened &&
                chest.TryGetComponent(out Collider2D trigger) && trigger.isActiveAndEnabled;
        }

        public static void HandleNetworkChestOpened(int chestIndex)
        {
            if (Chests.TryGetValue(chestIndex, out LootChest chest) && chest != null)
            {
                chest.ApplyNetworkOpened(grantLocalRewards: true);
            }
        }

        public static void MarkChestOpenedSilently(int chestIndex)
        {
            if (Chests.TryGetValue(chestIndex, out LootChest chest) && chest != null)
            {
                chest.ApplyNetworkOpened(grantLocalRewards: false);
            }
        }

        public static bool TryApplyHostResourceNodeDamage(
            int nodeIndex,
            int attackerAtk,
            float skillMultiplier,
            out int newHp,
            out int maxHp,
            out int damageAmount,
            out bool isCritical,
            out bool harvested)
        {
            newHp = 0;
            maxHp = 1;
            damageAmount = 0;
            isCritical = false;
            harvested = false;

            if (!ResourceNodes.TryGetValue(nodeIndex, out ResourceNode node) || node == null || !node.IsAlive ||
                (node.TryGetComponent(out Collider2D collider) && !collider.enabled))
            {
                return false;
            }

            var info = new DamageInfo(attackerAtk, skillMultiplier, 1f, 0f, null);
            DamageResult res = node.ApplyAuthoritativeDamage(in info);
            newHp = node.CurrentHP;
            maxHp = node.MaxHP;
            damageAmount = res.FinalDamage;
            isCritical = res.IsCritical;
            harvested = res.TargetKilled;
            return true;
        }

        public static void HandleNetworkResourceNodeSnapshot(
            int nodeIndex, int newHp, int maxHp, int damageAmount, bool isCritical, bool harvested)
        {
            if (ResourceNodes.TryGetValue(nodeIndex, out ResourceNode node) && node != null)
            {
                node.ApplyNetworkDamageSnapshot(newHp, maxHp, damageAmount, isCritical, harvested);
            }
        }

        public static void MarkNodeHarvestedSilently(int nodeIndex)
        {
            if (ResourceNodes.TryGetValue(nodeIndex, out ResourceNode node) && node != null)
            {
                node.ApplyNetworkDamageSnapshot(0, node.MaxHP, 0, false, true, spawnLocalDrops: false);
            }
        }

        public static void RegisterRemotePlayer(Transform playerTransform, IDamageable damageable)
        {
            if (playerTransform == null || damageable == null) return;
            for (int i = 0; i < RemotePlayers.Count; i++)
            {
                if (RemotePlayers[i].Transform == playerTransform)
                {
                    RemotePlayers[i] = (playerTransform, damageable);
                    return;
                }
            }
            RemotePlayers.Add((playerTransform, damageable));
        }

        public static void UnregisterRemotePlayer(Transform playerTransform)
        {
            if (playerTransform == null) return;
            for (int i = RemotePlayers.Count - 1; i >= 0; i--)
            {
                if (RemotePlayers[i].Transform == null || RemotePlayers[i].Transform == playerTransform)
                {
                    RemotePlayers.RemoveAt(i);
                }
            }
        }

        public static bool FindClosestAlivePlayer(
            Vector3 origin,
            Transform localTransform,
            IDamageable localDamageable,
            out Transform bestTransform,
            out IDamageable bestDamageable)
        {
            bestTransform = null;
            bestDamageable = null;
            float bestSqr = float.MaxValue;

            if (localTransform != null && localDamageable != null && localDamageable.IsAlive)
            {
                bestTransform = localTransform;
                bestDamageable = localDamageable;
                bestSqr = (localTransform.position - origin).sqrMagnitude;
            }

            if (CoopRuntimeBridge.IsCoopHost && RemotePlayers.Count > 0)
            {
                for (int i = RemotePlayers.Count - 1; i >= 0; i--)
                {
                    var entry = RemotePlayers[i];
                    if (entry.Transform == null)
                    {
                        RemotePlayers.RemoveAt(i);
                        continue;
                    }
                    if (entry.Damageable == null || !entry.Damageable.IsAlive)
                    {
                        continue;
                    }

                    float sqr = (entry.Transform.position - origin).sqrMagnitude;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        bestTransform = entry.Transform;
                        bestDamageable = entry.Damageable;
                    }
                }
            }

            return bestTransform != null && bestDamageable != null;
        }
    }
}
