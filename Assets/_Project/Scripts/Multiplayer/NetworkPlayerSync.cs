using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Multiplayer
{
    /// <summary>
    /// NGO Player synchronization component:
    /// - On Owner: tracks the active scene's local Player (position, facing, animation state, HP, Downed, name).
    /// - On Remote Clients: renders an interpolated pixel-art avatar with overhead name tag, HP bar,
    ///   Downed ghost visuals + [E] Revivir interactable trigger, and Host enemy aggro target proxy.
    /// Keeps offline Solo gameplay 100% isolated when NGO is not running.
    /// </summary>
    public sealed class NetworkPlayerSync : NetworkBehaviour, IInteractable, IDamageable
    {
        public const byte AnimIdle = 0;
        public const byte AnimWalk = 1;
        public const byte AnimAttack = 2;

        [Header("Remote Avatar Visuals")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private TextMeshPro nameTagText;
        [SerializeField] private Transform hpFillTransform;
        [SerializeField] private BoxCollider2D reviveTriggerCollider;
        [SerializeField] private TextMeshPro downedPromptText;

        [Header("Vanguard Sprites")]
        [SerializeField] private Sprite vanguardIdle;
        [SerializeField] private Sprite vanguardWalkA;
        [SerializeField] private Sprite vanguardWalkB;
        [SerializeField] private Sprite vanguardAttack;

        [Header("Mystic Sprites")]
        [SerializeField] private Sprite mysticIdle;
        [SerializeField] private Sprite mysticWalkA;
        [SerializeField] private Sprite mysticWalkB;
        [SerializeField] private Sprite mysticAttack;

        [Header("Sync Tuning")]
        [SerializeField] private float sendIntervalSeconds = 0.05f;
        [SerializeField] private float remoteLerpSpeed = 16f;
        [SerializeField] private float walkFrameRate = 7.5f;

        private readonly NetworkVariable<Vector2> _netPos = new(
            Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<sbyte> _netFacing = new(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<byte> _netAnim = new(
            AnimIdle, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<byte> _netArchetype = new(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> _netCurrentHp = new(
            120, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> _netMaxHp = new(
            120, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString32Bytes> _netName = new(
            new FixedString32Bytes("Aventurero"), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> _netIsDowned = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private PlayerController _localController;
        private PlayerStats _localStats;
        private PlayerCombat _localCombat;
        private Rigidbody2D _localRb;
        private float _sendTimer;
        private float _walkTimer;

        // IInteractable (enabled on remote downed avatars so alive teammates can press [E] Revivir)
        public string InteractPrompt => $"[E] Revivir a {_netName.Value}";
        public Transform Transform => transform;

        // IDamageable (used strictly on Host so authoritative enemies can target & damage remote clients independently)
        public bool IsAlive => !IsOwner && IsSpawned && !_netIsDowned.Value && _netCurrentHp.Value > 0;
        public int Defense => 5;
        public float KnockbackResist => 0f;
        public DamageTargetType TargetType => DamageTargetType.Player;
        public Vector3 HitPopupPosition => transform.position + new Vector3(0f, 1.5f, 0f);

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (visualRoot != null)
            {
                // Owner already renders the scene's local Player object; remotes render this synced avatar.
                visualRoot.SetActive(!IsOwner);
            }

            if (IsOwner)
            {
                if (reviveTriggerCollider != null) reviveTriggerCollider.enabled = false;
                if (downedPromptText != null) downedPromptText.gameObject.SetActive(false);
                SceneManager.sceneLoaded += HandleSceneLoaded;
                BindLocalPlayer();
                PushOwnerMetadata();
            }
            else
            {
                _netName.OnValueChanged += HandleNameChanged;
                _netCurrentHp.OnValueChanged += HandleHpChanged;
                _netMaxHp.OnValueChanged += HandleHpChanged;
                _netFacing.OnValueChanged += HandleFacingChanged;
                _netIsDowned.OnValueChanged += HandleDownedChanged;

                if (IsServer)
                {
                    CoopCombatRegistry.RegisterRemotePlayer(transform, this);
                }

                transform.position = new Vector3(_netPos.Value.x, _netPos.Value.y, 0f);
                RefreshRemoteNameTag();
                RefreshRemoteHpBar();
                ApplyRemoteFacing(_netFacing.Value);
                RefreshRemoteDownedVisuals();
            }
        }

        public override void OnNetworkDespawn()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            _netName.OnValueChanged -= HandleNameChanged;
            _netCurrentHp.OnValueChanged -= HandleHpChanged;
            _netMaxHp.OnValueChanged -= HandleHpChanged;
            _netFacing.OnValueChanged -= HandleFacingChanged;
            _netIsDowned.OnValueChanged -= HandleDownedChanged;
            CoopCombatRegistry.UnregisterRemotePlayer(transform);
            base.OnNetworkDespawn();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsOwner)
            {
                BindLocalPlayer();
                PushOwnerMetadata();
            }
        }

        private void BindLocalPlayer()
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
            {
                _localController = playerObj.GetComponent<PlayerController>();
                _localStats = playerObj.GetComponent<PlayerStats>();
                _localCombat = playerObj.GetComponent<PlayerCombat>();
                _localRb = playerObj.GetComponent<Rigidbody2D>();
            }
            else
            {
                _localController = null;
                _localStats = null;
                _localCombat = null;
                _localRb = null;
            }
        }

        private void PushOwnerMetadata()
        {
            string heroName = GameManager.Instance?.CurrentSaveData != null && !string.IsNullOrWhiteSpace(GameManager.Instance.CurrentSaveData.heroName)
                ? GameManager.Instance.CurrentSaveData.heroName
                : $"Héroe {OwnerClientId + 1}";
            if (heroName.Length > 24) heroName = heroName.Substring(0, 24);
            _netName.Value = new FixedString32Bytes(heroName);

            bool isMystic = _localStats != null
                ? _localStats.ActiveArchetype == "Mystic"
                : (GameManager.Instance?.CurrentSaveData?.heroArchetype == "Mystic");
            _netArchetype.Value = isMystic ? (byte)1 : (byte)0;
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsOwner)
            {
                UpdateOwnerSend();
            }
            else
            {
                UpdateRemoteVisuals();
            }
        }

        private void UpdateOwnerSend()
        {
            _sendTimer -= Time.deltaTime;
            if (_sendTimer > 0f) return;
            _sendTimer = sendIntervalSeconds;

            if (_localController == null)
            {
                BindLocalPlayer();
                if (_localController == null) return;
            }

            Vector2 pos = _localController.transform.position;
            if ((pos - _netPos.Value).sqrMagnitude > 0.0004f)
            {
                _netPos.Value = pos;
                transform.position = new Vector3(pos.x, pos.y, 0f);
            }

            sbyte facing = _localController.FacingDirection < 0 ? (sbyte)-1 : (sbyte)1;
            if (_netFacing.Value != facing)
            {
                _netFacing.Value = facing;
            }

            byte anim = AnimIdle;
            if (_localCombat != null && (Time.time - _localCombat.LastAttackTimestamp) <= 0.18f)
            {
                anim = AnimAttack;
            }
            else if (_localRb != null && Mathf.Abs(_localRb.linearVelocity.x) > 0.2f)
            {
                anim = AnimWalk;
            }
            if (_netAnim.Value != anim)
            {
                _netAnim.Value = anim;
            }

            if (_localStats != null)
            {
                if (_netMaxHp.Value != _localStats.MaxHP) _netMaxHp.Value = _localStats.MaxHP;
                if (_netCurrentHp.Value != _localStats.CurrentHP) _netCurrentHp.Value = _localStats.CurrentHP;
                byte arch = _localStats.ActiveArchetype == "Mystic" ? (byte)1 : (byte)0;
                if (_netArchetype.Value != arch) _netArchetype.Value = arch;
                bool downed = _localStats.IsDowned || !_localStats.IsAlive;
                if (_netIsDowned.Value != downed) _netIsDowned.Value = downed;
            }
        }

        private void UpdateRemoteVisuals()
        {
            Vector3 target = new(_netPos.Value.x, _netPos.Value.y, 0f);
            float distSqr = (transform.position - target).sqrMagnitude;
            if (distSqr > 36f)
            {
                transform.position = target;
            }
            else
            {
                transform.position = Vector3.Lerp(transform.position, target, Mathf.Clamp01(remoteLerpSpeed * Time.deltaTime));
            }

            if (spriteRenderer == null) return;

            bool isMystic = _netArchetype.Value == 1;
            Sprite idle = isMystic && mysticIdle != null ? mysticIdle : vanguardIdle;
            Sprite wA = isMystic && mysticWalkA != null ? mysticWalkA : vanguardWalkA;
            Sprite wB = isMystic && mysticWalkB != null ? mysticWalkB : vanguardWalkB;
            Sprite atk = isMystic && mysticAttack != null ? mysticAttack : vanguardAttack;

            byte anim = _netAnim.Value;
            if (anim == AnimAttack && atk != null)
            {
                spriteRenderer.sprite = atk;
            }
            else if (anim == AnimWalk && wA != null && wB != null)
            {
                _walkTimer += Time.deltaTime * walkFrameRate;
                spriteRenderer.sprite = (Mathf.FloorToInt(_walkTimer) % 2) == 0 ? wA : wB;
            }
            else if (idle != null)
            {
                _walkTimer = 0f;
                spriteRenderer.sprite = idle;
            }
        }

        private void HandleNameChanged(FixedString32Bytes prev, FixedString32Bytes curr) => RefreshRemoteNameTag();
        private void HandleHpChanged(int prev, int curr) => RefreshRemoteHpBar();
        private void HandleFacingChanged(sbyte prev, sbyte curr) => ApplyRemoteFacing(curr);
        private void HandleDownedChanged(bool prev, bool curr) => RefreshRemoteDownedVisuals();

        public void Interact(GameObject interactor)
        {
            if (IsOwner || !_netIsDowned.Value || NetworkSessionState.Instance == null) return;

            string reviverName = GameManager.Instance?.CurrentSaveData != null && !string.IsNullOrWhiteSpace(GameManager.Instance.CurrentSaveData.heroName)
                ? GameManager.Instance.CurrentSaveData.heroName
                : "Compañero";
            NetworkSessionState.Instance.RequestReviveTeammate(OwnerClientId, reviverName);
        }

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            if (!IsServer || IsOwner || !IsAlive)
            {
                return new DamageResult(0, false, false);
            }

            DeliverEnemyDamageOwnerRpc(
                damageInfo.RawAttackerAtk,
                damageInfo.SkillMultiplier,
                damageInfo.HitDirection,
                damageInfo.KnockbackForce);
            return new DamageResult(1, false, false);
        }

        [Rpc(SendTo.Owner)]
        private void DeliverEnemyDamageOwnerRpc(int rawAtk, float skillMult, float hitDir, float kbForce)
        {
            if (_localStats == null) BindLocalPlayer();
            if (_localStats == null || !_localStats.IsAlive) return;

            var info = new DamageInfo(rawAtk, skillMult, hitDir, kbForce, null);
            _localStats.TakeDamage(in info);
        }

        private void RefreshRemoteDownedVisuals()
        {
            bool downed = !IsOwner && _netIsDowned.Value;
            if (reviveTriggerCollider != null)
            {
                reviveTriggerCollider.enabled = downed;
            }
            if (downedPromptText != null)
            {
                downedPromptText.gameObject.SetActive(downed);
                downedPromptText.text = downed ? "[E] REVIVIR" : string.Empty;
            }
            if (spriteRenderer != null)
            {
                Color c = spriteRenderer.color;
                c.a = downed ? 0.45f : 1f;
                spriteRenderer.color = c;
            }
        }

        private void RefreshRemoteNameTag()
        {
            if (nameTagText != null)
            {
                nameTagText.text = _netName.Value.ToString();
            }
        }

        private void RefreshRemoteHpBar()
        {
            if (hpFillTransform == null) return;
            float ratio = _netMaxHp.Value > 0 ? Mathf.Clamp01((float)_netCurrentHp.Value / _netMaxHp.Value) : 0f;
            Vector3 sc = hpFillTransform.localScale;
            sc.x = ratio;
            hpFillTransform.localScale = sc;
        }

        private void ApplyRemoteFacing(sbyte facing)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = facing < 0;
            }
        }
    }
}
