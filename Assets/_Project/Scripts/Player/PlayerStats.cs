using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Player
{
    public sealed class PlayerStats : MonoBehaviour, IDamageable
    {
        [Header("Vanguard Base Stats (GDD 4.1)")]
        [SerializeField] private int maxHP = 120;
        [SerializeField] private int defense = 5;
        [SerializeField] private int maxMP = 40;
        [SerializeField] private float maxSP = 100f;
        [SerializeField] private int attack = 10;

        [Header("Stamina Regeneration (GDD 4.2)")]
        [SerializeField] private float staminaRegenRate = 12f;
        [SerializeField] private float staminaRegenDelay = 1.2f;

        [Header("Combat & Respawn")]
        [SerializeField] private float invulnerabilityDuration = 0.35f;
        [SerializeField] private float autoRespawnDelay = 4.0f;
        [SerializeField] private float coopAutoReviveDelay = 10.0f;

        private bool _initialized;
        private float _invulnerabilityTimer;
        private float _respawnTimer;
        private bool _handlingDeathTransition;
        private bool _autoRespawnCancelled;
        private Vector3 _spawnPosition;
        private PlayerController _controller;
        private SpriteRenderer _spriteRenderer;
        private Color _baseSpriteColor = Color.white;

        private int _bonusHP;
        private int _bonusDEF;
        private int _bonusATK;
        private int _bonusMP;
        private int _cardBonusATK;
        private int _cardBonusDEF;
        private int _petBonusATK;
        private int _petBonusDEF;
        private float _petMpRegenPerSecond;
        private float _mpRegenAccumulator;
        private StatusEffectHandler _statusHandler;

        public string ActiveArchetype { get; private set; } = "Vanguard";
        public int CurrentHP { get; private set; }
        public int MaxHP => maxHP + _bonusHP;
        public int CurrentMP { get; private set; }
        public int MaxMP => maxMP + _bonusMP;
        public float CurrentSP { get; private set; }
        public float MaxSP => maxSP;
        public int Attack => attack + _bonusATK + _cardBonusATK + _petBonusATK;
        public int Defense
        {
            get
            {
                int rawDef = defense + _bonusDEF + _cardBonusDEF + _petBonusDEF;
                float mult = _statusHandler != null ? _statusHandler.DefenseMultiplier : 1f;
                return Mathf.Max(0, Mathf.RoundToInt(rawDef * mult));
            }
        }
        public float KnockbackResist => 0f;
        public bool IsAlive { get; private set; } = true;
        public bool IsDowned { get; private set; }
        public float TimeSinceLastStaminaSpend { get; private set; }
        public float AutoRespawnDelay => CoopRuntimeBridge.IsCoopSessionActive ? coopAutoReviveDelay : autoRespawnDelay;
        public float RemainingRespawnSeconds => !IsAlive && !_autoRespawnCancelled ? Mathf.Max(0f, _respawnTimer) : 0f;

        public DamageTargetType TargetType => DamageTargetType.Player;
        public Vector3 HitPopupPosition => transform.position + new Vector3(0f, 1.5f, 0f);

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _statusHandler = GetComponent<StatusEffectHandler>();
            _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (_spriteRenderer != null) _baseSpriteColor = _spriteRenderer.color;
            _spawnPosition = transform.position;
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                ApplyArchetype(GameManager.Instance.CurrentSaveData.heroArchetype);
            }
            else if (!_initialized)
            {
                InitializeVitals();
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CoopLocalPlayerRevivedEvent>(HandleCoopLocalPlayerRevived);
            EventBus.Subscribe<CoopTeamWipeEvent>(HandleCoopTeamWipe);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopLocalPlayerRevivedEvent>(HandleCoopLocalPlayerRevived);
            EventBus.Unsubscribe<CoopTeamWipeEvent>(HandleCoopTeamWipe);
        }

        public void ApplyArchetype(string archetype)
        {
            string normalized = GameManager.NormalizeArchetype(archetype);
            ActiveArchetype = normalized;
            if (normalized == "Mystic")
            {
                maxHP = 95;
                defense = 8;
                maxMP = 70;
                maxSP = 100f;
                attack = 9;
            }
            else
            {
                maxHP = 120;
                defense = 5;
                maxMP = 40;
                maxSP = 100f;
                attack = 10;
            }

            InitializeVitals();
        }

        private void Start()
        {
            if (PixelFrontier.Inventory.EquipmentManager.Instance != null)
            {
                PixelFrontier.Inventory.EquipmentManager.Instance.BindPlayer(this, GetComponent<PlayerCombat>());
            }
            PublishVitals();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_invulnerabilityTimer > 0f)
            {
                _invulnerabilityTimer -= dt;
            }

            if (!IsAlive)
            {
                if (Application.isPlaying && !_handlingDeathTransition && !_autoRespawnCancelled)
                {
                    if (SceneLoader.Instance != null && SceneLoader.Instance.IsTransitioning)
                    {
                        _handlingDeathTransition = true;
                        return;
                    }

                    if (IsDowned && CoopRuntimeBridge.IsCoopSessionActive)
                    {
                        _respawnTimer -= dt;
                        if (_respawnTimer <= 0f)
                        {
                            RespawnAtSpawnInCoop();
                        }
                        return;
                    }

                    if (autoRespawnDelay > 0f)
                    {
                        _respawnTimer -= dt;
                        if (_respawnTimer <= 0f)
                        {
                            _handlingDeathTransition = true;
                            ExecutePostDeathReturn();
                        }
                    }
                }
                return;
            }

            TickStaminaRegen(dt);
            TickManaRegen(dt);
        }

        public void InitializeVitals()
        {
            CurrentHP = MaxHP;
            CurrentMP = MaxMP;
            CurrentSP = MaxSP;
            IsAlive = true;
            IsDowned = false;
            SetGhostVisualAlpha(1f);
            TimeSinceLastStaminaSpend = staminaRegenDelay;
            _invulnerabilityTimer = 0f;
            _respawnTimer = 0f;
            _handlingDeathTransition = false;
            _autoRespawnCancelled = false;
            _initialized = true;
            PublishVitals();
        }

        public void ApplyEquipmentBonuses(int bonusHp, int bonusDef, int bonusAtk, int bonusMp)
        {
            int prevMaxHp = MaxHP;
            int prevMaxMp = MaxMP;

            _bonusHP = Mathf.Max(0, bonusHp);
            _bonusDEF = Mathf.Max(0, bonusDef);
            _bonusATK = Mathf.Max(0, bonusAtk);
            _bonusMP = Mathf.Max(0, bonusMp);

            if (_initialized)
            {
                if (MaxHP > prevMaxHp) CurrentHP = Mathf.Min(MaxHP, CurrentHP + (MaxHP - prevMaxHp));
                else CurrentHP = Mathf.Min(MaxHP, CurrentHP);

                if (MaxMP > prevMaxMp) CurrentMP = Mathf.Min(MaxMP, CurrentMP + (MaxMP - prevMaxMp));
                else CurrentMP = Mathf.Min(MaxMP, CurrentMP);

                PublishVitals();
            }
        }

        public void ApplyCardBonuses(int bonusAtk, int bonusDef)
        {
            _cardBonusATK = Mathf.Max(0, bonusAtk);
            _cardBonusDEF = Mathf.Max(0, bonusDef);
            PublishVitals();
        }

        public void ApplyPetBonuses(int bonusAtk, int bonusDef, float mpRegenPerSecond)
        {
            _petBonusATK = Mathf.Max(0, bonusAtk);
            _petBonusDEF = Mathf.Max(0, bonusDef);
            _petMpRegenPerSecond = Mathf.Max(0f, mpRegenPerSecond);
            PublishVitals();
        }

        public void BindStatusHandler(StatusEffectHandler handler)
        {
            _statusHandler = handler;
        }

        public void RestoreStamina(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            CurrentSP = Mathf.Min(maxSP, CurrentSP + amount);
            PublishVitals();
        }

        private void TickManaRegen(float deltaTime)
        {
            if (_petMpRegenPerSecond <= 0f || !IsAlive || CurrentMP >= MaxMP || deltaTime <= 0f)
            {
                return;
            }

            _mpRegenAccumulator += _petMpRegenPerSecond * deltaTime;
            int wholeMp = Mathf.FloorToInt(_mpRegenAccumulator);
            if (wholeMp > 0)
            {
                _mpRegenAccumulator -= wholeMp;
                CurrentMP = Mathf.Min(MaxMP, CurrentMP + wholeMp);
                PublishVitals();
            }
        }

        public void Heal(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentHP = Mathf.Min(MaxHP, CurrentHP + amount);
            PublishVitals();
        }

        public bool CanSpendStamina(float amount)
        {
            return IsAlive && amount >= 0f && CurrentSP >= amount;
        }

        public bool TrySpendStamina(float amount)
        {
            if (!_initialized)
            {
                InitializeVitals();
            }

            if (!CanSpendStamina(amount))
            {
                return false;
            }

            CurrentSP = Mathf.Max(0f, CurrentSP - amount);
            TimeSinceLastStaminaSpend = 0f;
            PublishVitals();
            return true;
        }

        public void TickStaminaRegen(float deltaTime)
        {
            if (!_initialized)
            {
                InitializeVitals();
            }

            if (!IsAlive || deltaTime <= 0f)
            {
                return;
            }

            if (_statusHandler != null && _statusHandler.IsStaminaRegenBlocked)
            {
                return;
            }

            TimeSinceLastStaminaSpend += deltaTime;
            if (TimeSinceLastStaminaSpend <= staminaRegenDelay || CurrentSP >= maxSP)
            {
                return;
            }

            float regenDt = Mathf.Min(deltaTime, TimeSinceLastStaminaSpend - staminaRegenDelay);
            float previousSp = CurrentSP;
            CurrentSP = Mathf.Min(maxSP, CurrentSP + (staminaRegenRate * regenDt));
            if (!Mathf.Approximately(previousSp, CurrentSP))
            {
                PublishVitals();
            }
        }

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            if (!_initialized)
            {
                InitializeVitals();
            }

            if (!IsAlive || _invulnerabilityTimer > 0f)
            {
                return new DamageResult(0, false, false);
            }

            DamageCalculator.CalculationResult calc = DamageCalculator.CalculatePsg2(
                damageInfo.RawAttackerAtk,
                Defense,
                damageInfo.SkillMultiplier);

            bool killed = ApplyDirectDamage(calc.Damage, calc.IsCritical);

            if (invulnerabilityDuration > 0f && !killed)
            {
                _invulnerabilityTimer = invulnerabilityDuration;
            }

            if (_controller != null && damageInfo.KnockbackForce > 0f)
            {
                Vector2 kb = DamageCalculator.CalculateKnockback(
                    damageInfo.HitDirection,
                    damageInfo.KnockbackForce,
                    KnockbackResist);
                _controller.ApplyKnockback(kb);
            }

            return new DamageResult(calc.Damage, calc.IsCritical, killed);
        }

        public bool ApplyDirectDamage(int damage, bool isCritical = false)
        {
            if (!_initialized)
            {
                InitializeVitals();
            }

            if (!IsAlive)
            {
                return false;
            }

            int clampedDamage = Mathf.Max(1, damage);
            CurrentHP = Mathf.Max(0, CurrentHP - clampedDamage);

            EventBus.Publish(new DamageDealtEvent(HitPopupPosition, clampedDamage, isCritical, true));

            bool killed = CurrentHP <= 0;
            if (killed)
            {
                IsAlive = false;
                if (CoopRuntimeBridge.IsCoopSessionActive)
                {
                    IsDowned = true;
                    _respawnTimer = coopAutoReviveDelay;
                    SetGhostVisualAlpha(0.45f);
                    CoopRuntimeBridge.OnLocalPlayerDownedChanged?.Invoke(true);
                }
                else
                {
                    IsDowned = false;
                    _respawnTimer = autoRespawnDelay;
                }
                EventBus.Publish(new PlayerDiedEvent(transform.position));
            }

            PublishVitals();
            return killed;
        }

        public void ReviveInPlaceInCoop(float healthFraction = 0.5f, string revivedByName = null)
        {
            if (IsAlive && !IsDowned) return;

            _statusHandler?.ClearAllEffects();
            IsAlive = true;
            IsDowned = false;
            CurrentHP = Mathf.Max(1, Mathf.RoundToInt(MaxHP * Mathf.Clamp(healthFraction, 0.25f, 1f)));
            CurrentSP = MaxSP;
            _invulnerabilityTimer = 1.25f;
            _respawnTimer = 0f;
            _handlingDeathTransition = false;
            _autoRespawnCancelled = false;
            SetGhostVisualAlpha(1f);
            PublishVitals();
            CoopRuntimeBridge.OnLocalPlayerDownedChanged?.Invoke(false);

            if (!string.IsNullOrWhiteSpace(revivedByName))
            {
                EventBus.Publish(new CoopToastMessageEvent($"¡{revivedByName} te ha revivido!"));
            }
        }

        public void RespawnAtSpawnInCoop()
        {
            transform.position = _spawnPosition;
            _statusHandler?.ClearAllEffects();
            InitializeVitals();
            _invulnerabilityTimer = 1.5f;
            CoopRuntimeBridge.OnLocalPlayerDownedChanged?.Invoke(false);
            EventBus.Publish(new CoopToastMessageEvent("Has reaparecido en el punto inicial."));
        }

        private void HandleCoopLocalPlayerRevived(CoopLocalPlayerRevivedEvent evt)
        {
            ReviveInPlaceInCoop(evt.HealthFraction, evt.RevivedByName);
        }

        private void HandleCoopTeamWipe(CoopTeamWipeEvent evt)
        {
            _handlingDeathTransition = true;
            _autoRespawnCancelled = true;
            _respawnTimer = 0f;
        }

        private void SetGhostVisualAlpha(float alpha)
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (_spriteRenderer == null) return;
            Color c = _baseSpriteColor;
            c.a = alpha;
            _spriteRenderer.color = c;
        }

        public void RespawnAtFullVitals()
        {
            _statusHandler?.ClearAllEffects();
            InitializeVitals();
        }

        public void RespawnInTownNow()
        {
            if (IsAlive) return;
            _handlingDeathTransition = true;
            _autoRespawnCancelled = true;
            transform.position = _spawnPosition;
            RespawnAtFullVitals();
        }

        public void TriggerReturnToTownOnDeath()
        {
            if (_handlingDeathTransition) return;
            _handlingDeathTransition = true;
            _autoRespawnCancelled = true;

            string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (activeScene == "03_Exploration" || activeScene == "04_Arena" || activeScene == "05_Survival")
            {
                HandleFairDeathReturnToTown();
            }
            else if (activeScene == "02_TownHub")
            {
                transform.position = _spawnPosition;
                RespawnAtFullVitals();
            }
            else
            {
                HandleFairDeathReturnToTown();
            }
        }

        public void CancelAutoRespawnForManualSceneChange()
        {
            _handlingDeathTransition = true;
            _autoRespawnCancelled = true;
            _respawnTimer = 0f;
        }

        public void SetInvulnerabilityDurationForTests(float seconds)
        {
            invulnerabilityDuration = Mathf.Max(0f, seconds);
        }

        private void ExecutePostDeathReturn()
        {
            string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (activeScene == "03_Exploration" || activeScene == "04_Arena" || activeScene == "05_Survival")
            {
                HandleFairDeathReturnToTown();
            }
            else
            {
                transform.position = _spawnPosition;
                RespawnAtFullVitals();
            }
        }

        private void HandleFairDeathReturnToTown()
        {
            Time.timeScale = 1f;

            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                PlayerSaveData save = GameManager.Instance.CurrentSaveData;
                int penalty = Mathf.RoundToInt(PixelFrontier.World.WorldSelectionState.SessionGoldEarned * 0.15f);
                if (penalty > 0)
                {
                    save.gold = Mathf.Max(0, save.gold - penalty);
                }
                PixelFrontier.Inventory.InventoryManager.Instance?.SaveToPlayerData(save);
                PixelFrontier.Inventory.EquipmentManager.Instance?.SaveToPlayerData(save);
                PixelFrontier.Crafting.SmeltingSystem.Instance?.SaveToPlayerData(save);
                PixelFrontier.Pets.PetHatchery.Instance?.SaveToPlayerData(save);
                PixelFrontier.Quests.QuestManager.Instance?.SaveToPlayerData(save);
                save.lastSceneName = "02_TownHub";
                GameManager.Instance.SaveGame();
            }

            PixelFrontier.World.WorldSelectionState.SessionGoldEarned = 0;
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene("02_TownHub", useFade: true);
            }
            else if (Application.isPlaying)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("02_TownHub");
            }
        }

        private void PublishVitals()
        {
            EventBus.Publish(new PlayerVitalsChangedEvent(CurrentHP, MaxHP, CurrentMP, MaxMP, CurrentSP, maxSP));
        }
    }
}
