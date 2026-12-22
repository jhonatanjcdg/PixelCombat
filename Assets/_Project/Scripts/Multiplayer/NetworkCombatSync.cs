using PixelFrontier.Combat;
using PixelFrontier.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Multiplayer
{
    /// <summary>
    /// Persistent Host-spawned NGO coordinator handling authoritative enemy/boss damage RPCs,
    /// synchronized CoopDifficultyScaler player counts, and Host-driven Portal scene transitions.
    /// </summary>
    public sealed class NetworkCombatSync : NetworkBehaviour
    {
        private readonly NetworkVariable<int> _syncedPlayerCount = new(
            1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            _syncedPlayerCount.OnValueChanged += HandleSyncedPlayerCountChanged;
            if (IsServer)
            {
                int count = NetworkManager.Singleton != null
                    ? Mathf.Clamp(NetworkManager.Singleton.ConnectedClientsIds.Count, 1, CoopDifficultyScaler.MaxPlayers)
                    : 1;
                _syncedPlayerCount.Value = count;
            }

            CoopDifficultyScaler.SetActivePlayerCount(_syncedPlayerCount.Value);

            CoopRuntimeBridge.OnClientRequestEnemyDamage = HandleClientRequestEnemyDamage;
            CoopRuntimeBridge.OnHostBroadcastEnemyDamage = HandleHostBroadcastEnemyDamage;
            CoopRuntimeBridge.OnCoopBroadcastPlayerProjectile = HandleLocalPlayerProjectileBroadcast;
            CoopRuntimeBridge.OnCoopBroadcastHealingWave = HandleLocalHealingWaveBroadcast;
        }

        public override void OnNetworkDespawn()
        {
            _syncedPlayerCount.OnValueChanged -= HandleSyncedPlayerCountChanged;
            if (CoopRuntimeBridge.OnClientRequestEnemyDamage == HandleClientRequestEnemyDamage)
            {
                CoopRuntimeBridge.OnClientRequestEnemyDamage = null;
            }
            if (CoopRuntimeBridge.OnHostBroadcastEnemyDamage == HandleHostBroadcastEnemyDamage)
            {
                CoopRuntimeBridge.OnHostBroadcastEnemyDamage = null;
            }
            if (CoopRuntimeBridge.OnCoopBroadcastPlayerProjectile == HandleLocalPlayerProjectileBroadcast)
            {
                CoopRuntimeBridge.OnCoopBroadcastPlayerProjectile = null;
            }
            if (CoopRuntimeBridge.OnCoopBroadcastHealingWave == HandleLocalHealingWaveBroadcast)
            {
                CoopRuntimeBridge.OnCoopBroadcastHealingWave = null;
            }
            base.OnNetworkDespawn();
        }

        public void UpdateSyncedPlayerCount(int playerCount)
        {
            if (!IsServer || !IsSpawned) return;
            _syncedPlayerCount.Value = Mathf.Clamp(playerCount, CoopDifficultyScaler.MinPlayers, CoopDifficultyScaler.MaxPlayers);
        }

        private void HandleSyncedPlayerCountChanged(int previous, int current)
        {
            CoopDifficultyScaler.SetActivePlayerCount(current);
        }

        private bool HandleClientRequestEnemyDamage(int entityKey, int attackerAtk, float skillMultiplier, float hitDirection, float knockbackForce, int elementType)
        {
            if (!IsSpawned || IsServer) return false;
            RequestEnemyDamageServerRpc(entityKey, attackerAtk, skillMultiplier, hitDirection, knockbackForce, elementType);
            return true;
        }

        private void HandleHostBroadcastEnemyDamage(int entityKey, int currentHp, int scaledMaxHp, int finalDamage, bool isCritical, bool killed)
        {
            if (!IsSpawned || !IsServer) return;
            BroadcastEnemyDamageClientRpc(entityKey, currentHp, scaledMaxHp, finalDamage, isCritical, killed);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestEnemyDamageServerRpc(
            int entityKey,
            int attackerAtk,
            float skillMultiplier,
            float hitDirection,
            float knockbackForce,
            int elementType,
            RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            Vector3 attackerPos = transform.position;
            if (NetworkManager.Singleton != null &&
                NetworkManager.Singleton.ConnectedClients.TryGetValue(senderId, out NetworkClient client) &&
                client.PlayerObject != null)
            {
                attackerPos = client.PlayerObject.transform.position;
            }

            bool isRangedOrSkill = skillMultiplier > 1.36f;
            if (!CoopCombatRegistry.ValidateHostAttackRequest(
                senderId,
                entityKey,
                attackerPos,
                attackerAtk,
                skillMultiplier,
                isRangedOrSkill,
                Time.unscaledTime,
                out int clampedAtk,
                out float clampedMult,
                out _))
            {
                return;
            }

            ElementType elem = CoopCombatRegistry.SanitizeElementType(elementType);
            CoopCombatRegistry.ApplyHostAuthoritativeDamage(entityKey, clampedAtk, clampedMult, hitDirection, knockbackForce, elem);
        }

        [Rpc(SendTo.NotServer)]
        public void BroadcastEnemyDamageClientRpc(int entityKey, int newHp, int scaledMaxHp, int damageAmount, bool isCritical, bool killed)
        {
            CoopCombatRegistry.ApplyClientDamageSnapshot(entityKey, newHp, scaledMaxHp, damageAmount, isCritical, killed);
        }

        [Rpc(SendTo.NotServer)]
        public void NotifyPortalWorldClientRpc(FixedString64Bytes worldId)
        {
            CoopRuntimeBridge.OnClientApplySelectedWorldId?.Invoke(worldId.ToString());
        }

        private void HandleLocalPlayerProjectileBroadcast(
            Vector3 origin, Vector2 direction, int projType, float speed, int damage, float knockback, bool inflictsBurn, bool inflictsFreeze, string sceneName)
        {
            if (!IsSpawned) return;
            BroadcastPlayerProjectileServerRpc(origin, direction, (byte)projType, speed, damage, knockback, inflictsBurn, inflictsFreeze, new FixedString64Bytes(sceneName ?? string.Empty));
        }

        private void HandleLocalHealingWaveBroadcast(Vector3 origin, int healAmount, float radius, string casterName, string sceneName)
        {
            if (!IsSpawned) return;
            string safeName = string.IsNullOrEmpty(casterName) ? "Aliado" : (casterName.Length > 24 ? casterName.Substring(0, 24) : casterName);
            BroadcastHealingWaveServerRpc(origin, healAmount, radius, new FixedString32Bytes(safeName), new FixedString64Bytes(sceneName ?? string.Empty));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BroadcastPlayerProjectileServerRpc(
            Vector3 origin, Vector2 direction, byte projType, float speed, int damage, float knockback, bool inflictsBurn, bool inflictsFreeze, FixedString64Bytes sceneName, RpcParams rpcParams = default)
        {
            BroadcastPlayerProjectileClientRpc(rpcParams.Receive.SenderClientId, origin, direction, projType, speed, damage, knockback, inflictsBurn, inflictsFreeze, sceneName);
        }

        [Rpc(SendTo.Everyone)]
        public void BroadcastPlayerProjectileClientRpc(
            ulong senderClientId, Vector3 origin, Vector2 direction, byte projType, float speed, int damage, float knockback, bool inflictsBurn, bool inflictsFreeze, FixedString64Bytes sceneName)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == senderClientId) return;
            if (!string.Equals(sceneName.ToString(), SceneManager.GetActiveScene().name, System.StringComparison.Ordinal)) return;
            CoopRuntimeBridge.OnApplyNetworkPlayerProjectile?.Invoke(origin, direction, projType, speed, damage, knockback, inflictsBurn, inflictsFreeze, sceneName.ToString());
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BroadcastHealingWaveServerRpc(
            Vector3 origin, int healAmount, float radius, FixedString32Bytes casterName, FixedString64Bytes sceneName, RpcParams rpcParams = default)
        {
            BroadcastHealingWaveClientRpc(rpcParams.Receive.SenderClientId, origin, healAmount, radius, casterName, sceneName);
        }

        [Rpc(SendTo.Everyone)]
        public void BroadcastHealingWaveClientRpc(
            ulong senderClientId, Vector3 origin, int healAmount, float radius, FixedString32Bytes casterName, FixedString64Bytes sceneName)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == senderClientId) return;
            if (!string.Equals(sceneName.ToString(), SceneManager.GetActiveScene().name, System.StringComparison.Ordinal)) return;
            CoopRuntimeBridge.OnApplyNetworkHealingWave?.Invoke(origin, healAmount, radius, casterName.ToString(), sceneName.ToString());
        }
    }
}
