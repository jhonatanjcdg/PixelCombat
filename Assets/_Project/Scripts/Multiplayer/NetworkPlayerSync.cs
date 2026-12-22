using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using PixelFrontier.World;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Authentication;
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
        private const byte AnimJump = 3;
        private const byte AnimFall = 4;
        private const byte AnimDash = 5;

        private static readonly List<NetworkPlayerSync> RemotePlayers = new();
        public static IReadOnlyList<NetworkPlayerSync> ActiveRemotePlayers => RemotePlayers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RemotePlayers.Clear();
        }

        [Header("Remote Avatar Visuals")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private TextMeshPro nameTagText;
        [SerializeField] private Transform hpFillTransform;
        [SerializeField] private BoxCollider2D reviveTriggerCollider;
        [SerializeField] private TextMeshPro downedPromptText;

        [Header("Remote Pet Visuals (v0.6.2)")]
        [SerializeField] private GameObject remotePetRoot;
        [SerializeField] private SpriteRenderer remotePetRenderer;
        [SerializeField] private PetDatabaseSO petDatabase;

        [Header("Remote Hero Animation")]
        [SerializeField] private HeroSpriteSet vanguard;
        [SerializeField] private HeroSpriteSet mystic;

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
        private readonly NetworkVariable<FixedString64Bytes> _netUgsPlayerId = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString32Bytes> _netUgsPlayerTag = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString32Bytes> _netActivePetId = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<byte> _netPetLevel = new(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> _netPetEvolved = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<Vector2> _netPetPos = new(
            Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> _netPetFlipX = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<byte> _netPetMovementMode = new(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> _netPetVisualScale = new(
            0.65f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString64Bytes> _netCurrentScene = new(
            new FixedString64Bytes("02_TownHub"), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private string _overrideRemoteSceneForTests;

        private PlayerController _localController;
        private PlayerStats _localStats;
        private PlayerCombat _localCombat;
        private Rigidbody2D _localRb;
        private PetController _localPetController;
        private float _sendTimer;
        private float _animationTime;
        private byte _previousAnim;

        // Read-only synced snapshots for CoopPartyHUD & automated tests
        public string SyncedDisplayName => _netName.Value.ToString();
        public int SyncedCurrentHp => _netCurrentHp.Value;
        public int SyncedMaxHp => Mathf.Max(1, _netMaxHp.Value);
        public bool SyncedIsDowned => _netIsDowned.Value;
        public string SyncedUgsPlayerId => _netUgsPlayerId.Value.ToString();
        public string SyncedUgsPlayerTag => _netUgsPlayerTag.Value.ToString();
        public string SyncedActivePetId => _netActivePetId.Value.ToString();
        public int SyncedPetLevel => _netPetLevel.Value;
        public bool SyncedPetEvolved => _netPetEvolved.Value;
        public Vector2 SyncedPetPosition => _netPetPos.Value;
        public string SyncedSceneName => !string.IsNullOrEmpty(_overrideRemoteSceneForTests) ? _overrideRemoteSceneForTests : _netCurrentScene.Value.ToString();
        public bool IsInSameSceneAsLocal => string.Equals(SyncedSceneName, SceneManager.GetActiveScene().name, System.StringComparison.Ordinal);
        public GameObject VisualRoot => visualRoot;
        public GameObject RemotePetRoot => remotePetRoot;
        public SpriteRenderer RemotePetRenderer => remotePetRenderer;

        // IInteractable (enabled on remote downed avatars in SAME scene so alive teammates can press [E] Revivir)
        public string InteractPrompt => $"[E] Revivir a {_netName.Value}";
        public Transform Transform => transform;

        // IDamageable (used strictly on Host so authoritative enemies only target remote clients in the SAME scene)
        public bool IsAlive => !IsOwner && IsSpawned && IsInSameSceneAsLocal && !_netIsDowned.Value && _netCurrentHp.Value > 0;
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
                if (remotePetRoot != null) remotePetRoot.SetActive(false);
                SceneManager.sceneLoaded += HandleSceneLoaded;
                _netCurrentScene.Value = new FixedString64Bytes(SceneManager.GetActiveScene().name);
                BindLocalPlayer();
                PushOwnerMetadata();
            }
            else
            {
                if (!RemotePlayers.Contains(this)) RemotePlayers.Add(this);
                SceneManager.sceneLoaded += HandleSceneLoaded;
                _netName.OnValueChanged += HandleNameChanged;
                _netCurrentHp.OnValueChanged += HandleHpChanged;
                _netMaxHp.OnValueChanged += HandleHpChanged;
                _netFacing.OnValueChanged += HandleFacingChanged;
                _netIsDowned.OnValueChanged += HandleDownedChanged;
                _netActivePetId.OnValueChanged += HandlePetIdChanged;
                _netPetLevel.OnValueChanged += HandlePetLevelChanged;
                _netPetEvolved.OnValueChanged += HandlePetEvolvedChanged;
                _netCurrentScene.OnValueChanged += HandleRemoteSceneChanged;

                transform.position = new Vector3(_netPos.Value.x, _netPos.Value.y, 0f);
                RefreshRemoteNameTag();
                RefreshRemoteHpBar();
                ApplyRemoteFacing(_netFacing.Value);
                RefreshRemoteDownedVisuals();
                RefreshRemotePetAppearance();
                if (remotePetRoot != null)
                {
                    remotePetRoot.transform.position = new Vector3(_netPetPos.Value.x, _netPetPos.Value.y, 0f);
                }
                RefreshRemoteSceneVisibility();
            }
        }

        public override void OnNetworkDespawn()
        {
            RemotePlayers.Remove(this);
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            _netName.OnValueChanged -= HandleNameChanged;
            _netCurrentHp.OnValueChanged -= HandleHpChanged;
            _netMaxHp.OnValueChanged -= HandleHpChanged;
            _netFacing.OnValueChanged -= HandleFacingChanged;
            _netIsDowned.OnValueChanged -= HandleDownedChanged;
            _netActivePetId.OnValueChanged -= HandlePetIdChanged;
            _netPetLevel.OnValueChanged -= HandlePetLevelChanged;
            _netPetEvolved.OnValueChanged -= HandlePetEvolvedChanged;
            _netCurrentScene.OnValueChanged -= HandleRemoteSceneChanged;
            CoopCombatRegistry.UnregisterRemotePlayer(transform);
            base.OnNetworkDespawn();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsOwner)
            {
                _netCurrentScene.Value = new FixedString64Bytes(scene.name);
                BindLocalPlayer();
                PushOwnerMetadata();
            }
            else
            {
                RefreshRemoteSceneVisibility();
            }
        }

        private void HandleRemoteSceneChanged(FixedString64Bytes prev, FixedString64Bytes curr)
        {
            RefreshRemoteSceneVisibility();
        }

        public void RefreshRemoteSceneVisibility(string localSceneOverride = null)
        {
            string localScene = !string.IsNullOrEmpty(localSceneOverride) ? localSceneOverride : SceneManager.GetActiveScene().name;
            bool sameScene = string.Equals(SyncedSceneName, localScene, System.StringComparison.Ordinal);

            if (visualRoot != null) visualRoot.SetActive(sameScene);
            if (remotePetRoot != null)
            {
                bool hasPet = !string.IsNullOrEmpty(SyncedActivePetId);
                remotePetRoot.SetActive(sameScene && hasPet);
            }
            if (reviveTriggerCollider != null)
            {
                reviveTriggerCollider.enabled = sameScene && _netIsDowned.Value;
            }
            if (downedPromptText != null)
            {
                downedPromptText.gameObject.SetActive(sameScene && _netIsDowned.Value);
            }

            if (IsServer)
            {
                if (sameScene) CoopCombatRegistry.RegisterRemotePlayer(transform, this);
                else CoopCombatRegistry.UnregisterRemotePlayer(transform);
            }
        }

        public void ApplySceneFilterForTests(GameObject visRoot, GameObject petRoot, string remoteSceneName, string localSceneName)
        {
            visualRoot = visRoot;
            remotePetRoot = petRoot;
            _overrideRemoteSceneForTests = remoteSceneName;
            RefreshRemoteSceneVisibility(localSceneName);
        }

        private void BindLocalPlayer()
        {
            Transform playerT = EntityRegistry.GetPlayerTransform();
            if (playerT != null)
            {
                GameObject playerObj = playerT.gameObject;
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
            _localPetController = EntityRegistry.ActivePet;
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

            try
            {
                if (AuthenticationService.Instance != null && AuthenticationService.Instance.IsSignedIn &&
                    !string.IsNullOrEmpty(AuthenticationService.Instance.PlayerId))
                {
                    _netUgsPlayerId.Value = new FixedString64Bytes(AuthenticationService.Instance.PlayerId);
                }
            }
            catch
            {
                // Safe offline fallback
            }

            if (FriendsManager.Instance != null && !string.IsNullOrEmpty(FriendsManager.Instance.LocalPlayerTag) &&
                FriendsManager.Instance.LocalPlayerTag != "Sin conectar")
            {
                string tag = FriendsManager.Instance.LocalPlayerTag;
                if (tag.Length > 30) tag = tag.Substring(0, 30);
                _netUgsPlayerTag.Value = new FixedString32Bytes(tag);
            }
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
            if (_localController.IsDodging)
            {
                anim = AnimDash;
            }
            else if (_localCombat != null && (Time.time - _localCombat.LastAttackTimestamp) <= 0.21f)
            {
                anim = AnimAttack;
            }
            else if (_localRb != null && !_localController.IsGrounded)
            {
                anim = _localRb.linearVelocity.y > 0.35f ? AnimJump : AnimFall;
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

            // Push active companion pet state & world position so all Co-op teammates see our pet
            PetHatchery hatchery = PetHatchery.Instance;
            PetDataSO petData = hatchery != null ? hatchery.GetActivePetData() : null;
            OwnedPetState petState = hatchery != null ? hatchery.GetActivePetState() : null;
            if (petData != null && petState != null)
            {
                var nextId = new FixedString32Bytes(petData.petId ?? string.Empty);
                if (!_netActivePetId.Value.Equals(nextId)) _netActivePetId.Value = nextId;
                byte lvl = (byte)Mathf.Clamp(petState.Level, 1, 255);
                if (_netPetLevel.Value != lvl) _netPetLevel.Value = lvl;
                bool evo = petData.IsEvolved(petState.Level);
                if (_netPetEvolved.Value != evo) _netPetEvolved.Value = evo;

                if (_localPetController == null) _localPetController = EntityRegistry.ActivePet;
                Vector2 petPos = _localPetController != null
                    ? (Vector2)_localPetController.transform.position
                    : pos + new Vector2(-1.35f * facing, 0.95f);
                if ((petPos - _netPetPos.Value).sqrMagnitude > 0.0004f) _netPetPos.Value = petPos;
                bool petFlip = facing < 0;
                if (_netPetFlipX.Value != petFlip) _netPetFlipX.Value = petFlip;
                byte moveMode = (byte)petData.movementMode;
                if (_netPetMovementMode.Value != moveMode) _netPetMovementMode.Value = moveMode;
                float petScale = petData.GetEffectiveScale(petState.Level);
                if (Mathf.Abs(_netPetVisualScale.Value - petScale) > 0.01f) _netPetVisualScale.Value = petScale;
            }
            else if (!_netActivePetId.Value.IsEmpty)
            {
                _netActivePetId.Value = default;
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

            HeroSpriteSet frames = _netArchetype.Value == 1 ? mystic : vanguard;
            byte anim = _netAnim.Value;
            _animationTime = anim == _previousAnim ? _animationTime + Time.deltaTime : 0f;
            _previousAnim = anim;
            if (frames?.idle is { Length: > 0 })
            {
                spriteRenderer.sprite = anim switch
                {
                    AnimDash => frames.dash,
                    AnimJump => frames.jump,
                    AnimFall => frames.fall,
                    AnimAttack => frames.attack[HeroSpriteSet.AttackIndex(_animationTime / 0.21f)],
                    AnimWalk => frames.walk[Mathf.FloorToInt(_animationTime * walkFrameRate) % frames.walk.Length],
                    _ => frames.idle[HeroSpriteSet.IdleIndex(_animationTime)]
                };
            }
            UpdateRemotePetMotion();
        }

        private void UpdateRemotePetMotion()
        {
            if (remotePetRoot == null || !remotePetRoot.activeSelf) return;

            bool isFlying = _netPetMovementMode.Value == (byte)PetMovementMode.Flying;
            float bob = isFlying ? Mathf.Sin(Time.time * 4.5f) * 0.10f : 0f;
            Vector3 petTarget = new(_netPetPos.Value.x, _netPetPos.Value.y + bob, 0f);
            if ((remotePetRoot.transform.position - petTarget).sqrMagnitude > 36f)
            {
                remotePetRoot.transform.position = petTarget;
            }
            else
            {
                remotePetRoot.transform.position = Vector3.Lerp(
                    remotePetRoot.transform.position,
                    petTarget,
                    Mathf.Clamp01(remoteLerpSpeed * Time.deltaTime));
            }

            if (remotePetRenderer != null)
            {
                remotePetRenderer.flipX = _netPetFlipX.Value;
                PetDatabaseSO db = petDatabase != null ? petDatabase : PetHatchery.Instance?.PetDatabase;
                PetDataSO data = db != null ? db.GetPetById(_netActivePetId.Value.ToString()) : null;
                if (data != null)
                {
                    bool alt = (Mathf.FloorToInt(Time.time * 6.5f) % 2) == 1;
                    Sprite sp = data.GetSpriteForLevel(_netPetLevel.Value, alt);
                    if (sp != null) remotePetRenderer.sprite = sp;
                }
            }
        }

        private void HandlePetIdChanged(FixedString32Bytes prev, FixedString32Bytes curr) => RefreshRemotePetAppearance();
        private void HandlePetLevelChanged(byte prev, byte curr) => RefreshRemotePetAppearance();
        private void HandlePetEvolvedChanged(bool prev, bool curr) => RefreshRemotePetAppearance();

        private void RefreshRemotePetAppearance()
        {
            ApplyRemotePetVisual(
                _netActivePetId.Value.ToString(),
                _netPetLevel.Value,
                _netPetEvolved.Value,
                _netPetPos.Value,
                _netPetFlipX.Value,
                petDatabase != null ? petDatabase : PetHatchery.Instance?.PetDatabase);
        }

        public void ApplyRemotePetVisual(
            string petId,
            int level,
            bool evolved,
            Vector2 worldPos,
            bool flipX,
            PetDatabaseSO db)
        {
            if (remotePetRoot == null) return;
            bool hasPet = !string.IsNullOrEmpty(petId);
            remotePetRoot.SetActive(hasPet);
            if (!hasPet) return;

            PetDataSO data = db != null ? db.GetPetById(petId) : null;
            if (remotePetRenderer != null)
            {
                Sprite sp = data != null
                    ? (evolved && data.evolvedSprite != null ? data.evolvedSprite : data.GetSpriteForLevel(level))
                    : null;
                remotePetRenderer.sprite = sp;
                remotePetRenderer.enabled = sp != null;
                remotePetRenderer.flipX = flipX;
            }

            float scale = data != null
                ? data.GetEffectiveScale(evolved ? data.evolveLevel : level)
                : (evolved ? 0.78f : 0.65f);
            remotePetRoot.transform.localScale = new Vector3(scale, scale, 1f);
            if ((remotePetRoot.transform.position - (Vector3)worldPos).sqrMagnitude > 36f || !Application.isPlaying)
            {
                remotePetRoot.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            }
        }

        public void ConfigureRemotePetVisualForTests(GameObject root, SpriteRenderer sr, PetDatabaseSO db)
        {
            remotePetRoot = root;
            remotePetRenderer = sr;
            petDatabase = db;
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
