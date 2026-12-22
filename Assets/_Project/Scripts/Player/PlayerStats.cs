using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Player
{
    public sealed class PlayerStats : MonoBehaviour, IDamageable
    {
        [Header("Vanguard Base Stats (v0.7.1: No Stamina)")]
        [SerializeField] private int maxHP = 120;
        [SerializeField] private int defense = 5;
        [SerializeField] private int maxMP = 40;
        [SerializeField] private int attack = 10;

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

        // Phase 3: Level progression & active combat buffs/block/parry
        private int _levelBonusHP;
        private int _levelBonusDEF;
        private int _levelBonusATK;
        private int _levelBonusMP;
        private float _tempAtkMultiplier = 1f;
        private float _tempAtkBuffTimer;
        private float _tempDamageReduction;
        private float _tempDefBuffTimer;
        private float _parryWindowTimer;
        private bool _isBlocking;

        public string ActiveArchetype { get; private set; } = "Vanguard";
        public int CurrentHP { get; private set; }
        public int MaxHP => maxHP + _bonusHP + _levelBonusHP;
        public int CurrentMP { get; private set; }
        public int MaxMP => maxMP + _bonusMP + _levelBonusMP;
        public int Attack
        {
            get
            {
                int rawAtk = attack + _bonusATK + _cardBonusATK + _petBonusATK + _levelBonusATK;
                float mult = (_statusHandler != null ? _statusHandler.AttackMultiplier : 1f) * _tempAtkMultiplier;
                return Mathf.Max(1, Mathf.RoundToInt(rawAtk * mult));
            }
        }
        public int Defense
        {
            get
            {
                int rawDef = defense + _bonusDEF + _cardBonusDEF + _petBonusDEF + _levelBonusDEF;
                float mult = _statusHandler != null ? _statusHandler.DefenseMultiplier : 1f;
                return Mathf.Max(0, Mathf.RoundToInt(rawDef * mult));
            }
        }
        public bool IsBlocking => _isBlocking;
        public bool IsParryWindowActive => _parryWindowTimer > 0f;
        public float KnockbackResist => 0f;
        public bool IsAlive { get; private set; } = true;
        public bool IsDowned { get; private set; }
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
            EntityRegistry.RegisterPlayer(this);
            EventBus.Subscribe<CoopLocalPlayerRevivedEvent>(HandleCoopLocalPlayerRevived);
            EventBus.Subscribe<CoopTeamWipeEvent>(HandleCoopTeamWipe);
            EventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilledForXp);
            EventBus.Subscribe<QuestsUpdatedEvent>(HandleQuestsUpdatedForXp);
            EventBus.Subscribe<PlayerLevelUpEvent>(HandlePlayerLevelUp);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopLocalPlayerRevivedEvent>(HandleCoopLocalPlayerRevived);
            EventBus.Unsubscribe<CoopTeamWipeEvent>(HandleCoopTeamWipe);
            EventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilledForXp);
            EventBus.Unsubscribe<QuestsUpdatedEvent>(HandleQuestsUpdatedForXp);
            EventBus.Unsubscribe<PlayerLevelUpEvent>(HandlePlayerLevelUp);
            EntityRegistry.UnregisterPlayer(this);
        }

        private void HandleEnemyKilledForXp(EnemyKilledEvent evt)
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentSaveData == null) return;
            var save = GameManager.Instance.CurrentSaveData;
            var world = WorldSelectionState.SelectedWorld;
            int xp = evt.Mode == GameModeType.Exploration && world != null && world.worldId == evt.WorldId
                ? PlayerProgression.ExplorationKillXp(save.level, world.recommendedLevel, evt.IsBoss)
                : evt.IsBoss ? PlayerProgression.XpPerBoss : PlayerProgression.XpPerNormalEnemy;
            PlayerProgression.AddExperience(save, xp, out _);
        }

        private void HandleQuestsUpdatedForXp(QuestsUpdatedEvent evt)
        {
            if (string.IsNullOrEmpty(evt.NotificationMessage) || !evt.NotificationMessage.Contains("completada")) return;
            if (GameManager.Instance == null || GameManager.Instance.CurrentSaveData == null) return;
            PlayerProgression.AddExperience(GameManager.Instance.CurrentSaveData, PlayerProgression.XpPerQuestCompleted, out _);
        }

        private void HandlePlayerLevelUp(PlayerLevelUpEvent evt)
        {
            RefreshLevelBonusStats(evt.NewLevel);
            if (Application.isPlaying)
            {
                AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 1.0f);
                VFXManager.Instance?.SpawnLevelUp(transform.position);
                EventBus.Publish(new FloatingWorldNoticeEvent(HitPopupPosition, $"¡NIVEL {evt.NewLevel}! (+1 Punto Habilidad)", new Color(1f, 0.90f, 0.25f, 1f)));
            }
        }

        public void RefreshLevelBonusStats(int levelOverride = -1)
        {
            int lv = levelOverride > 0
                ? levelOverride
                : (GameManager.Instance?.CurrentSaveData != null ? GameManager.Instance.CurrentSaveData.level : 1);
            int prevMaxHp = MaxHP;
            int prevMaxMp = MaxMP;
            PlayerProgression.ComputeLevelBonusStats(ActiveArchetype, lv, out _levelBonusHP, out _levelBonusDEF, out _levelBonusMP, out _levelBonusATK);
            if (_initialized)
            {
                if (MaxHP > prevMaxHp) CurrentHP = Mathf.Min(MaxHP, CurrentHP + (MaxHP - prevMaxHp));
                if (MaxMP > prevMaxMp) CurrentMP = Mathf.Min(MaxMP, CurrentMP + (MaxMP - prevMaxMp));
                PublishVitals();
            }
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
                attack = 9;
            }
            else
            {
                maxHP = 120;
                defense = 5;
                maxMP = 40;
                attack = 10;
            }

            RefreshLevelBonusStats();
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
            if (_parryWindowTimer > 0f)
            {
                _parryWindowTimer -= dt;
            }
            if (_tempAtkBuffTimer > 0f)
            {
                _tempAtkBuffTimer -= dt;
                if (_tempAtkBuffTimer <= 0f) _tempAtkMultiplier = 1f;
            }
            if (_tempDefBuffTimer > 0f)
            {
                _tempDefBuffTimer -= dt;
                if (_tempDefBuffTimer <= 0f) _tempDamageReduction = 0f;
            }

            if (!IsAlive)
            {
                if (Application.isPlaying)
                {
                    StepDeathState(dt, Time.unscaledDeltaTime);
                }
                return;
            }

            TickManaRegen(dt);
        }

        public void StepDeathTimerForTests(float dt, float unscaledDt)
        {
            if (IsAlive) return;
            StepDeathState(dt, unscaledDt);
        }

        private void StepDeathState(float dt, float unscaledDt)
        {
            if (_handlingDeathTransition || _autoRespawnCancelled) return;

            if (SceneLoader.Instance != null && SceneLoader.Instance.IsTransitioning)
            {
                _handlingDeathTransition = true;
                return;
            }

            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                if (!IsDowned)
                {
                    IsDowned = true;
                    _respawnTimer = coopAutoReviveDelay;
                    SetGhostVisualAlpha(0.45f);
                    CoopRuntimeBridge.OnLocalPlayerDownedChanged?.Invoke(true);
                    return;
                }

                _respawnTimer -= dt;
                if (_respawnTimer <= 0f)
                {
                    RespawnAtSpawnInCoop();
                }
                return;
            }

            if (autoRespawnDelay > 0f)
            {
                // The death overlay pauses solo simulation, but its countdown must continue.
                _respawnTimer -= unscaledDt;
                if (_respawnTimer <= 0f)
                {
                    _handlingDeathTransition = true;
                    ExecutePostDeathReturn();
                }
            }
        }

        public void InitializeVitals()
        {
            CurrentHP = MaxHP;
            CurrentMP = MaxMP;
            IsAlive = true;
            IsDowned = false;
            SetGhostVisualAlpha(1f);
            _invulnerabilityTimer = 0f;
            _respawnTimer = 0f;
            _handlingDeathTransition = false;
            _autoRespawnCancelled = false;
            _initialized = true;
            if (gameObject.activeInHierarchy)
            {
                EntityRegistry.RegisterPlayer(this);
            }
            PublishVitals();
        }

        public float LifeStealPercent { get; private set; }
        public float CritChanceBonus { get; private set; }
        public float CritDamageBonus { get; private set; }
        public float EnchantManaRegenBonus { get; private set; }
        public float ElementalResistPercent { get; private set; }
        public float BossDamagePercent { get; private set; }
        public float GatheringBonusPercent { get; private set; }

        public void ApplyEnchantmentBonuses(
            float lifeStealPercent,
            float critChanceBonus,
            float critDamageBonus,
            float manaRegenBonus,
            float elementalResistPercent,
            float bossDamagePercent,
            float gatheringBonusPercent)
        {
            LifeStealPercent = Mathf.Max(0f, lifeStealPercent);
            CritChanceBonus = Mathf.Max(0f, critChanceBonus);
            CritDamageBonus = Mathf.Max(0f, critDamageBonus);
            EnchantManaRegenBonus = Mathf.Max(0f, manaRegenBonus);
            ElementalResistPercent = Mathf.Clamp(elementalResistPercent, 0f, 80f);
            BossDamagePercent = Mathf.Max(0f, bossDamagePercent);
            GatheringBonusPercent = Mathf.Max(0f, gatheringBonusPercent);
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

        public void RestoreMana(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentMP = Mathf.Min(MaxMP, CurrentMP + amount);
            PublishVitals();
        }

        public bool TrySpendMana(int amount)
        {
            if (!IsAlive || amount < 0 || CurrentMP < amount) return false;
            CurrentMP = Mathf.Max(0, CurrentMP - amount);
            PublishVitals();
            return true;
        }

        private void TickManaRegen(float deltaTime)
        {
            float perSecond = _petMpRegenPerSecond + EnchantManaRegenBonus;
            if (perSecond <= 0f || !IsAlive || CurrentMP >= MaxMP || deltaTime <= 0f)
            {
                return;
            }

            _mpRegenAccumulator += perSecond * deltaTime;
            int wholeMp = Mathf.FloorToInt(_mpRegenAccumulator);
            if (wholeMp > 0)
            {
                _mpRegenAccumulator -= wholeMp;
                CurrentMP = Mathf.Min(MaxMP, CurrentMP + wholeMp);
                PublishVitals();
            }
        }

        public void GrantBriefInvulnerability(float seconds)
        {
            _invulnerabilityTimer = Mathf.Max(_invulnerabilityTimer, Mathf.Max(0f, seconds));
        }

        public void SetBlocking(bool blocking)
        {
            _isBlocking = blocking;
        }

        public void TriggerParryWindow(float duration = 0.28f)
        {
            _parryWindowTimer = Mathf.Max(_parryWindowTimer, Mathf.Max(0.05f, duration));
        }

        public void ApplyTemporaryDefenseBuff(float damageReduction01, float durationSeconds)
        {
            _tempDamageReduction = Mathf.Clamp01(damageReduction01);
            _tempDefBuffTimer = Mathf.Max(_tempDefBuffTimer, durationSeconds);
        }

        public void ApplyTemporaryAttackBuff(float atkMultiplier, float durationSeconds)
        {
            _tempAtkMultiplier = Mathf.Max(1f, atkMultiplier);
            _tempAtkBuffTimer = Mathf.Max(_tempAtkBuffTimer, durationSeconds);
        }

        public void Heal(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentHP = Mathf.Min(MaxHP, CurrentHP + amount);
            PublishVitals();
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

            // Perfect Parry Window: negates incoming damage and counter-strikes the attacker!
            if (_parryWindowTimer > 0f)
            {
                _parryWindowTimer = 0f;
                if (damageInfo.Attacker != null && damageInfo.Attacker.TryGetComponent(out IDamageable attackerDmg) && attackerDmg.IsAlive)
                {
                    var counterInfo = new DamageInfo(Attack, 2.0f, -damageInfo.HitDirection, 6.5f, gameObject);
                    attackerDmg.TakeDamage(in counterInfo);
                }
                if (Application.isPlaying)
                {
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 1.2f);
                    EventBus.Publish(new FloatingWorldNoticeEvent(HitPopupPosition, "¡PARRY PERFECTO!", new Color(1f, 0.92f, 0.35f, 1f)));
                }
                return new DamageResult(0, false, false);
            }

            DamageCalculator.CalculationResult calc = DamageCalculator.CalculatePsg2(
                damageInfo.RawAttackerAtk,
                Defense,
                damageInfo.SkillMultiplier);

            int incomingDmg = calc.Damage;
            if (damageInfo.Element != ElementType.Physical && ElementalResistPercent > 0f)
                incomingDmg = Mathf.Max(1, Mathf.RoundToInt(incomingDmg * (1f - ElementalResistPercent * 0.01f)));
            float reduction = _tempDamageReduction;
            if (_isBlocking) reduction = Mathf.Max(reduction, 0.55f);
            if (reduction > 0f)
            {
                incomingDmg = Mathf.Max(1, Mathf.RoundToInt(incomingDmg * (1f - Mathf.Clamp01(reduction))));
            }

            int applied = ReceivedDamage(incomingDmg);
            bool killed = ApplyDirectDamage(incomingDmg, calc.IsCritical);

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

            return new DamageResult(applied, calc.IsCritical, killed);
        }

        private static int ReceivedDamage(int damage)
        {
            int baseDamage = Mathf.Max(1, damage);
            return AdventureSession.Current != null && AdventureSession.Current.CurseLeft > 0
                ? Mathf.Min(baseDamage, int.MaxValue / 2) * 2 : baseDamage;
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

            int clampedDamage = ReceivedDamage(damage);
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
            CurrentMP = MaxMP;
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
                PixelFrontier.World.FarmingSystem.Instance?.SaveToPlayerData(save);
                PixelFrontier.World.TownProgressionSystem.Instance?.SaveToPlayerData(save);
                PixelFrontier.Quests.ExtendedQuestTracker.Instance?.SaveToPlayerData(save);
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
            EventBus.Publish(new PlayerVitalsChangedEvent(CurrentHP, MaxHP, CurrentMP, MaxMP));
        }
    }
}
