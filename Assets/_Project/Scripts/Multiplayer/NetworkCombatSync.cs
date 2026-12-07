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

        private bool HandleClientRequestEnemyDamage(int entityKey, int attackerAtk, float skillMultiplier, float hitDirection, float knockbackForce)
        {
            if (!IsSpawned || IsServer) return false;
            RequestEnemyDamageServerRpc(entityKey, attackerAtk, skillMultiplier, hitDirection, knockbackForce);
            return true;
        }

        private void HandleHostBroadcastEnemyDamage(int entityKey, int currentHp, int scaledMaxHp, int finalDamage, bool isCritical, bool killed)
        {
            if (!IsSpawned || !IsServer) return;
            BroadcastEnemyDamageClientRpc(entityKey, currentHp, scaledMaxHp, finalDamage, isCritical, killed);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestEnemyDamageServerRpc(int entityKey, int attackerAtk, float skillMultiplier, float hitDirection, float knockbackForce)
        {
            CoopCombatRegistry.ApplyHostAuthoritativeDamage(entityKey, attackerAtk, skillMultiplier, hitDirection, knockbackForce);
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
    }
}
