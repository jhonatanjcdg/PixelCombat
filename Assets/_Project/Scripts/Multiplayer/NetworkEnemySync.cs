using PixelFrontier.Combat;
using Unity.Netcode;
using UnityEngine;

namespace PixelFrontier.Multiplayer
{
    /// <summary>
    /// Synchronizes enemies and bosses, including the active pose for client-side animation.
    /// - On Solo (not spawned via NGO): completely inert (zero overhead).
    /// - On Host (IsServer): pushes position (~20Hz), flipX, scaled HP/MaxHP, and broadcasts hit/kill RPCs.
    /// - On Clients (!IsServer): disables local AI/physics, interpolates transform from Host, updates HP bar/BossBar,
    ///   and routes local melee hits directly to this NetworkObject on the Host via ServerRpc.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkEnemySync : NetworkBehaviour
    {
        [SerializeField] private float sendIntervalSeconds = 0.05f;
        [SerializeField] private float clientLerpSpeed = 16f;

        private readonly NetworkVariable<Vector2> _netPos = new(
            Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _netFlipX = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _netCurrentHp = new(
            30, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _netMaxHp = new(
            30, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _netIsAlive = new(
            true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Only pose transitions cross the network. Playback stays local.
        private readonly NetworkVariable<EnemyPose> _netPose = new(EnemyPose.Idle);
        private EnemyVisualAnimator _animator;
        private EnemyAI _enemy;
        private BossAI _boss;
        private float _sendTimer;
        private bool _pendingDespawn;
        private float _despawnTimer;

        private void Awake()
        {
            _animator = GetComponent<EnemyVisualAnimator>();
            _enemy = GetComponent<EnemyAI>();
            _boss = GetComponent<BossAI>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (_enemy == null) _enemy = GetComponent<EnemyAI>();
            if (_boss == null) _boss = GetComponent<BossAI>();

            if (IsServer)
            {
                _netPos.Value = transform.position;
                _netFlipX.Value = ReadLocalFlipX();
                _netMaxHp.Value = ReadLocalMaxHp();
                _netCurrentHp.Value = ReadLocalCurrentHp();
                _netIsAlive.Value = ReadLocalAlive();

                if (_enemy != null)
                {
                    _enemy.SetCoopClientPuppetMode(false);
                    _enemy.OnHostAuthoritativeHitApplied = HandleHostHitApplied;
                }
                if (_boss != null)
                {
                    _boss.SetCoopClientPuppetMode(false);
                    _boss.OnHostAuthoritativeHitApplied = HandleHostHitApplied;
                }
            }
            else
            {
                if (_enemy != null)
                {
                    _enemy.SetCoopClientPuppetMode(true);
                    _enemy.DirectNetworkDamageHandler = HandleClientRequestDamage;
                }
                if (_boss != null)
                {
                    _boss.SetCoopClientPuppetMode(true);
                    _boss.DirectNetworkDamageHandler = HandleClientRequestDamage;
                }

                _netFlipX.OnValueChanged += HandleClientBoolChanged;
                _netCurrentHp.OnValueChanged += HandleClientHpChanged;
                _netMaxHp.OnValueChanged += HandleClientHpChanged;
                _netIsAlive.OnValueChanged += HandleClientBoolChanged;

                transform.position = new Vector3(_netPos.Value.x, _netPos.Value.y, transform.position.z);
                ApplyVisualSnapshotToClient();
            }
        }

        public override void OnNetworkDespawn()
        {
            _netFlipX.OnValueChanged -= HandleClientBoolChanged;
            _netCurrentHp.OnValueChanged -= HandleClientHpChanged;
            _netMaxHp.OnValueChanged -= HandleClientHpChanged;
            _netIsAlive.OnValueChanged -= HandleClientBoolChanged;

            if (_enemy != null)
            {
                if (_enemy.DirectNetworkDamageHandler == HandleClientRequestDamage) _enemy.DirectNetworkDamageHandler = null;
                if (_enemy.OnHostAuthoritativeHitApplied == HandleHostHitApplied) _enemy.OnHostAuthoritativeHitApplied = null;
            }
            if (_boss != null)
            {
                if (_boss.DirectNetworkDamageHandler == HandleClientRequestDamage) _boss.DirectNetworkDamageHandler = null;
                if (_boss.OnHostAuthoritativeHitApplied == HandleHostHitApplied) _boss.OnHostAuthoritativeHitApplied = null;
            }

            _animator?.SetRemotePose(null);
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsServer)
            {
                if (_pendingDespawn)
                {
                    _despawnTimer -= Time.unscaledDeltaTime;
                    if (_despawnTimer <= 0f && NetworkObject != null && NetworkObject.IsSpawned)
                    {
                        _pendingDespawn = false;
                        NetworkObject.Despawn(destroy: true);
                    }
                    return;
                }

                _sendTimer -= Time.deltaTime;
                if (_sendTimer > 0f) return;
                _sendTimer = sendIntervalSeconds;

                Vector2 pos = transform.position;
                if ((pos - _netPos.Value).sqrMagnitude > 0.0004f)
                {
                    _netPos.Value = pos;
                }

                if (_animator != null && _netPose.Value != _animator.CurrentPose)
                    _netPose.Value = _animator.CurrentPose;

                bool flip = ReadLocalFlipX();
                if (_netFlipX.Value != flip) _netFlipX.Value = flip;

                int maxHp = ReadLocalMaxHp();
                if (_netMaxHp.Value != maxHp) _netMaxHp.Value = maxHp;

                int curHp = ReadLocalCurrentHp();
                if (_netCurrentHp.Value != curHp) _netCurrentHp.Value = curHp;

                bool alive = ReadLocalAlive();
                if (_netIsAlive.Value != alive) _netIsAlive.Value = alive;
            }
            else
            {
                _animator?.SetRemotePose(_netPose.Value);
                Vector3 target = new(_netPos.Value.x, _netPos.Value.y, transform.position.z);
                if ((transform.position - target).sqrMagnitude > 36f)
                {
                    transform.position = target;
                }
                else
                {
                    transform.position = Vector3.Lerp(transform.position, target, Mathf.Clamp01(clientLerpSpeed * Time.deltaTime));
                }
            }
        }

        private void HandleHostHitApplied(int damage, bool isCritical, bool killed)
        {
            if (!IsSpawned || !IsServer) return;

            int curHp = ReadLocalCurrentHp();
            int maxHp = ReadLocalMaxHp();
            _netMaxHp.Value = maxHp;
            _netCurrentHp.Value = curHp;
            _netIsAlive.Value = !killed && curHp > 0;

            PlayHitFeedbackClientRpc(curHp, maxHp, damage, isCritical, killed);

            if (killed && !_pendingDespawn)
            {
                _pendingDespawn = true;
                _despawnTimer = 0.25f;
            }
        }

        private bool HandleClientRequestDamage(int attackerAtk, float skillMultiplier, float hitDirection, float knockbackForce, int elementType)
        {
            if (!IsSpawned || IsServer) return false;
            RequestDamageServerRpc(attackerAtk, skillMultiplier, hitDirection, knockbackForce, elementType);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestDamageServerRpc(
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

            TryApplyValidatedServerDamage(
                senderId,
                attackerPos,
                attackerAtk,
                skillMultiplier,
                hitDirection,
                knockbackForce,
                elementType,
                Time.unscaledTime,
                out _);
        }

        public bool TryApplyValidatedServerDamage(
            ulong senderId,
            Vector3 attackerPos,
            int attackerAtk,
            float skillMultiplier,
            float hitDirection,
            float knockbackForce,
            int elementType,
            float currentTime,
            out string rejectReason)
        {
            if (_enemy == null) _enemy = GetComponent<EnemyAI>();
            if (_boss == null) _boss = GetComponent<BossAI>();

            int entityKey = _enemy != null ? _enemy.CoopEntityKey : (_boss != null ? _boss.CoopEntityKey : 0);
            bool isRangedOrSkill = !float.IsNaN(skillMultiplier) && !float.IsInfinity(skillMultiplier) && skillMultiplier > 1.36f;

            if (!CoopCombatRegistry.ValidateHostAttackRequest(
                senderId,
                entityKey,
                attackerPos,
                attackerAtk,
                skillMultiplier,
                isRangedOrSkill,
                currentTime,
                out int clampedAtk,
                out float clampedMult,
                out rejectReason))
            {
                return false;
            }

            float safeKb = float.IsNaN(knockbackForce) || float.IsInfinity(knockbackForce) ? 0f : Mathf.Clamp(knockbackForce, 0f, 20f);
            ElementType elem = CoopCombatRegistry.SanitizeElementType(elementType);
            var info = new DamageInfo(clampedAtk, clampedMult, hitDirection, safeKb, null, element: elem);

            if (_enemy != null && _enemy.IsAlive)
            {
                _enemy.TakeDamage(in info);
                return true;
            }
            if (_boss != null && _boss.IsAlive)
            {
                _boss.TakeDamage(in info);
                return true;
            }

            rejectReason = "TargetNotFoundOrDead";
            return false;
        }

        [Rpc(SendTo.NotServer)]
        private void PlayHitFeedbackClientRpc(int newHp, int scaledMaxHp, int damageAmount, bool isCritical, bool killed)
        {
            if (_enemy != null)
            {
                _enemy.ApplyNetworkDamageSnapshot(newHp, scaledMaxHp, damageAmount, isCritical, killed);
            }
            else if (_boss != null)
            {
                _boss.ApplyNetworkDamageSnapshot(newHp, scaledMaxHp, damageAmount, isCritical, killed);
            }
        }

        private void HandleClientBoolChanged(bool prev, bool curr) => ApplyVisualSnapshotToClient();
        private void HandleClientHpChanged(int prev, int curr) => ApplyVisualSnapshotToClient();

        private void ApplyVisualSnapshotToClient()
        {
            if (_enemy != null)
            {
                _enemy.ApplyNetworkVisualState(_netFlipX.Value, _netCurrentHp.Value, _netMaxHp.Value);
            }
            else if (_boss != null)
            {
                _boss.ApplyNetworkVisualState(_netFlipX.Value, _netCurrentHp.Value, _netMaxHp.Value);
            }
        }

        private bool ReadLocalFlipX()
        {
            if (_enemy != null) return _enemy.FacingLeft;
            if (_boss != null) return _boss.FacingLeft;
            return false;
        }

        private int ReadLocalCurrentHp()
        {
            if (_enemy != null) return _enemy.CurrentHP;
            if (_boss != null) return _boss.CurrentHP;
            return 0;
        }

        private int ReadLocalMaxHp()
        {
            if (_enemy != null) return _enemy.EffectiveMaxHP;
            if (_boss != null) return _boss.EffectiveMaxHP;
            return 1;
        }

        private bool ReadLocalAlive()
        {
            if (_enemy != null) return _enemy.IsAlive;
            if (_boss != null) return _boss.IsAlive;
            return false;
        }
    }
}
