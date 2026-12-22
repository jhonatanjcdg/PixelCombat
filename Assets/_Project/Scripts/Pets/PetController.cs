using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Pets
{
    /// <summary>
    /// Active companion pet behavior (v0.7.2):
    /// - Ground pets (Slime Bebé, Lobo Ártico): follow on the floor with gravity, slime hop/wolf stride,
    ///   and leap onto elevated platforms to stay with the hero.
    /// - Flying pets (Murciélago, Elemental Ígneo): glide in the air with wing-flap / ember sparkles.
    /// - Proportional visualScale applied in both Solo & Co-op.
    /// </summary>
    public sealed class PetController : MonoBehaviour
    {
        [SerializeField] private Transform playerTransform;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private Vector2 flyingFollowOffset = new(-1.25f, 1.18f);
        [SerializeField] private float groundFollowDistanceX = 1.25f;
        [SerializeField] private float groundGravity = 26f;
        [SerializeField] private float groundJumpVelocity = 11.2f;
        [SerializeField] private float defaultFloorY = 0f;

        private PetHatchery _overrideHatchery;
        private float _attackTimer;
        private float _animTimer;
        private float _verticalVelocity;
        private float _hopCooldown;
        private float _emberTimer;
        private bool _isGrounded = true;
        private float _baseScale = 0.65f;
        private PetMovementMode _currentMode = PetMovementMode.Ground;
        private readonly Collider2D[] _scanBuffer = new Collider2D[12];

        public PetMovementMode CurrentMovementMode => _currentMode;
        public float CurrentVisualScale => _baseScale;
        public bool IsGroundedPet => _currentMode == PetMovementMode.Ground;

        private PetHatchery ActiveHatchery => _overrideHatchery != null ? _overrideHatchery : PetHatchery.Instance;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void OnEnable()
        {
            EntityRegistry.RegisterPet(this);
            EventBus.Subscribe<ActivePetChangedEvent>(HandleActivePetChanged);
            RefreshVisualAndPassive();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ActivePetChangedEvent>(HandleActivePetChanged);
            ClearPassiveBonuses();
            EntityRegistry.UnregisterPet(this);
        }

        private void Start()
        {
            RefreshVisualAndPassive();
            SnapNearPlayer();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            PetHatchery hatchery = ActiveHatchery;
            if (hatchery == null) return;

            PetDataSO data = hatchery.GetActivePetData();
            OwnedPetState state = hatchery.GetActivePetState();
            if (data == null || state == null)
            {
                if (spriteRenderer != null) spriteRenderer.enabled = false;
                return;
            }

            if (_attackTimer > 0f) _attackTimer -= dt;
            if (_skillCooldownTimer > 0f) _skillCooldownTimer -= dt;

            StepFollow(data, state, dt);
            TryAutoAttack(data, state);
        }

        private float _skillCooldownTimer;
        private GameObject AttackOwner => playerTransform != null ? playerTransform.gameObject : gameObject;

        public bool TryCastActiveSkill(PlayerStats stats = null)
        {
            PetHatchery hatchery = ActiveHatchery;
            if (hatchery == null || _skillCooldownTimer > 0f) return false;

            PetDataSO data = hatchery.GetActivePetData();
            OwnedPetState state = hatchery.GetActivePetState();
            if (data == null || state == null) return false;

            PlayerStats targetStats = stats != null ? stats : playerStats;
            float affMult = PetDataSO.GetAffinityMultiplier(state.Affinity);
            _skillCooldownTimer = Mathf.Max(2f, data.activeSkillCooldown);

            switch (data.activeSkill)
            {
                case PetActiveSkillType.HealingPulse:
                    if (targetStats != null) targetStats.Heal(Mathf.RoundToInt(15 * affMult));
                    return true;
                case PetActiveSkillType.ArcaneSurge:
                    if (targetStats != null) targetStats.RestoreMana(Mathf.RoundToInt(18 * affMult));
                    return true;
                case PetActiveSkillType.AegisShield:
                    if (targetStats != null) targetStats.ApplyTemporaryDefenseBuff(0.30f * affMult, 5f);
                    return true;
                case PetActiveSkillType.ResourceMagnet:
                    var pickups = FindObjectsByType<PixelFrontier.World.PickupItem>();
                    for (int i = 0; i < pickups.Length; i++)
                    {
                        if (pickups[i] != null && Vector2.Distance(transform.position, pickups[i].transform.position) <= 6f)
                        {
                            pickups[i].transform.position = transform.position;
                        }
                    }
                    return true;
                default: // PowerStrike
                    var enemies = EntityRegistry.Enemies;
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        if (enemies[i] != null && enemies[i].IsAlive && Vector2.Distance(transform.position, enemies[i].transform.position) <= data.attackRange + 2f)
                        {
                            int dmg = Mathf.RoundToInt(data.GetAttackForLevel(state.Level) * 2f * affMult);
                            var info = new DamageInfo(dmg, 1.25f, 0f, 0f, AttackOwner, element: data.attackElement);
                            enemies[i].TakeDamage(in info);
                            return true;
                        }
                    }
                    return true;
            }
        }

        public void InitializeForTests(Transform player, PlayerStats stats, PetHatchery hatchery)
        {
            playerTransform = player;
            playerStats = stats;
            playerController = player != null ? player.GetComponent<PlayerController>() : null;
            _overrideHatchery = hatchery;
            RefreshVisualAndPassive();
            SnapNearPlayer();
        }

        public void StepFollowForTests(float dt)
        {
            PetHatchery hatchery = ActiveHatchery;
            if (hatchery == null) return;
            PetDataSO data = hatchery.GetActivePetData();
            OwnedPetState state = hatchery.GetActivePetState();
            if (data == null || state == null) return;
            StepFollow(data, state, dt);
        }

        public void RefreshVisualAndPassive()
        {
            PetHatchery hatchery = ActiveHatchery;
            PetDataSO data = hatchery != null ? hatchery.GetActivePetData() : null;
            OwnedPetState state = hatchery != null ? hatchery.GetActivePetState() : null;

            if (data == null || state == null)
            {
                if (spriteRenderer != null) spriteRenderer.enabled = false;
                ClearPassiveBonuses();
                return;
            }

            _currentMode = data.movementMode;
            _baseScale = data.GetEffectiveScale(state.Level);

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                Sprite s = data.GetSpriteForLevel(state.Level, false);
                if (s != null) spriteRenderer.sprite = s;
                transform.localScale = new Vector3(_baseScale, _baseScale, 1f);
            }

            ApplyPassiveBonus(data, state);
        }

        private void SnapNearPlayer()
        {
            if (playerTransform == null) return;
            int facing = playerController != null ? playerController.FacingDirection : 1;
            if (_currentMode == PetMovementMode.Flying)
            {
                transform.position = playerTransform.position + new Vector3(flyingFollowOffset.x * facing, flyingFollowOffset.y, 0f);
            }
            else
            {
                float floorY = SampleGroundSurfaceY(playerTransform.position.x - (groundFollowDistanceX * facing), playerTransform.position.y + 0.8f);
                transform.position = new Vector3(playerTransform.position.x - (groundFollowDistanceX * facing), floorY, 0f);
                _verticalVelocity = 0f;
                _isGrounded = true;
            }
        }

        public bool AttackTargetForTests(IDamageable target)
        {
            PetHatchery hatchery = ActiveHatchery;
            if (hatchery == null || target == null || !target.IsAlive) return false;
            PetDataSO data = hatchery.GetActivePetData();
            OwnedPetState state = hatchery.GetActivePetState();
            if (data == null || state == null) return false;

            ExecuteAttack(target, data, state);
            return true;
        }

        private void HandleActivePetChanged(ActivePetChangedEvent evt)
        {
            RefreshVisualAndPassive();
            SnapNearPlayer();
        }

        private void StepFollow(PetDataSO data, OwnedPetState state, float dt)
        {
            if (playerTransform == null) return;
            _currentMode = data.movementMode;
            _baseScale = data.GetEffectiveScale(state.Level);

            int facing = playerController != null ? playerController.FacingDirection : 1;
            bool isSlime = !string.IsNullOrEmpty(data.petId) && data.petId.Contains("slime");
            bool isFire = !string.IsNullOrEmpty(data.petId) && data.petId.Contains("fire");

            if (_currentMode == PetMovementMode.Flying)
            {
                // Smooth hovering flight with subtle bob & wing flap
                float bob = Mathf.Sin(Time.time * (isFire ? 3.2f : 5.4f)) * 0.14f;
                Vector3 desired = playerTransform.position + new Vector3(flyingFollowOffset.x * facing, flyingFollowOffset.y + bob, 0f);
                if ((desired - transform.position).sqrMagnitude > 144f)
                {
                    transform.position = desired;
                }
                else
                {
                    transform.position = Vector3.Lerp(transform.position, desired, Mathf.Clamp01(data.followSpeed * dt));
                }

                _animTimer += dt * (isFire ? 5.5f : 7.5f);
                bool altFrame = (Mathf.FloorToInt(_animTimer) % 2) == 1;
                if (spriteRenderer != null)
                {
                    Sprite frame = data.GetSpriteForLevel(state.Level, altFrame);
                    if (frame != null) spriteRenderer.sprite = frame;
                    spriteRenderer.flipX = facing < 0;
                }
                transform.localScale = new Vector3(_baseScale, _baseScale, 1f);

                if (isFire && Application.isPlaying)
                {
                    _emberTimer -= dt;
                    if (_emberTimer <= 0f)
                    {
                        _emberTimer = 0.42f;
                        PixelBurstVfx.Spawn(transform.position + new Vector3(0f, 0.25f, 0f), new Color(1f, 0.50f, 0.12f, 1f), new Color(1f, 0.90f, 0.35f, 1f), 3, 1.4f, -1.8f, 0.34f, 0.30f);
                    }
                }
                return;
            }

            // GROUND MOVEMENT (Slime Bebé & Lobo Ártico): gravity, floor collision, hop/run & platform jumping!
            float targetX = playerTransform.position.x - (groundFollowDistanceX * facing);
            Vector3 pos = transform.position;

            if ((playerTransform.position - pos).sqrMagnitude > 144f)
            {
                SnapNearPlayer();
                pos = transform.position;
            }

            float dx = targetX - pos.x;
            float absDx = Mathf.Abs(dx);
            float moveX = 0f;
            if (absDx > 0.18f)
            {
                float speed = Mathf.Max(3.5f, data.followSpeed) * (absDx > 3.0f ? 1.25f : 1.0f);
                moveX = Mathf.Sign(dx) * Mathf.Min(absDx, speed * dt);
                pos.x += moveX;
            }

            // Check if player climbed onto an elevated platform -> jump up to follow!
            float dyToPlayer = playerTransform.position.y - pos.y;
            if (_hopCooldown > 0f) _hopCooldown -= dt;

            if (_isGrounded)
            {
                if (dyToPlayer > 0.85f && _hopCooldown <= 0f)
                {
                    _verticalVelocity = groundJumpVelocity;
                    _isGrounded = false;
                    _hopCooldown = 0.45f;
                }
                else if (isSlime && absDx > 0.35f && _hopCooldown <= 0f)
                {
                    // Cute rhythmic Slime hop along the ground!
                    _verticalVelocity = 5.4f;
                    _isGrounded = false;
                    _hopCooldown = 0.38f;
                }
            }

            // Integrate gravity & clamp cleanly to ground or platform surface
            _verticalVelocity -= groundGravity * dt;
            float nextY = pos.y + (_verticalVelocity * dt);
            float floorY = SampleGroundSurfaceY(pos.x, pos.y + 0.65f);

            if (nextY <= floorY && _verticalVelocity <= 0f)
            {
                pos.y = floorY;
                _verticalVelocity = 0f;
                _isGrounded = true;
            }
            else
            {
                pos.y = nextY;
                if (pos.y < defaultFloorY)
                {
                    pos.y = defaultFloorY;
                    _verticalVelocity = 0f;
                    _isGrounded = true;
                }
            }

            transform.position = pos;

            // Ground animations (Slime squash/stretch vs Wolf stride frames)
            if (Mathf.Abs(moveX) > 0.002f || !_isGrounded)
            {
                _animTimer += dt * (isSlime ? 6.0f : 8.5f);
            }
            bool groundAlt = !_isGrounded || (Mathf.Abs(moveX) > 0.002f && (Mathf.FloorToInt(_animTimer) % 2) == 1);
            if (spriteRenderer != null)
            {
                Sprite frame = data.GetSpriteForLevel(state.Level, groundAlt);
                if (frame != null) spriteRenderer.sprite = frame;
                if (Mathf.Abs(dx) > 0.25f) spriteRenderer.flipX = dx < 0f;
                else spriteRenderer.flipX = facing < 0;
            }

            if (isSlime)
            {
                float stretchY = !_isGrounded ? 1.14f : (1f + Mathf.Sin(Time.time * 5.2f) * 0.05f);
                float squashX = 1f / Mathf.Sqrt(stretchY);
                transform.localScale = new Vector3(_baseScale * squashX, _baseScale * stretchY, 1f);
            }
            else
            {
                transform.localScale = new Vector3(_baseScale, _baseScale, 1f);
            }
        }

        private float SampleGroundSurfaceY(float x, float rayOriginY)
        {
            int groundMask = 1 << 8; // Layer 8 = Ground
            RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, rayOriginY), Vector2.down, 4.5f, groundMask);
            if (hit.collider != null && !hit.collider.isTrigger)
            {
                return hit.point.y;
            }
            return defaultFloorY;
        }

        private void TryAutoAttack(PetDataSO data, OwnedPetState state)
        {
            if (_attackTimer > 0f || playerStats == null || !playerStats.IsAlive) return;

            IDamageable nearest = FindNearestEnemy(data.attackRange);
            if (nearest == null) return;

            _attackTimer = Mathf.Max(0.4f, data.attackInterval);
            ExecuteAttack(nearest, data, state);
        }

        private IDamageable FindNearestEnemy(float range)
        {
            Vector2 center = playerTransform != null ? (Vector2)playerTransform.position : (Vector2)transform.position;
            ContactFilter2D filter = default;
            filter.useLayerMask = enemyLayer.value != 0;
            filter.layerMask = enemyLayer;
            filter.useTriggers = true;

            int count = Physics2D.OverlapCircle(center, range, filter, _scanBuffer);
            IDamageable best = null;
            float bestSqr = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = _scanBuffer[i];
                if (col == null) continue;
                IDamageable dmg = col.GetComponentInParent<IDamageable>();
                if (dmg == null || !dmg.IsAlive || dmg.TargetType != DamageTargetType.Enemy) continue;

                float dSqr = ((Vector2)col.transform.position - center).sqrMagnitude;
                if (dSqr < bestSqr)
                {
                    bestSqr = dSqr;
                    best = dmg;
                }
            }

            return best;
        }

        private void ExecuteAttack(IDamageable target, PetDataSO data, OwnedPetState state)
        {
            int atk = data.GetAttackForLevel(state.Level, state.Affinity);
            float dir = 1f;
            if (target is Component c)
            {
                dir = c.transform.position.x >= transform.position.x ? 1f : -1f;
            }

            var info = new DamageInfo(atk, 1f, dir, 1.5f, AttackOwner, element: data.attackElement);
            DamageResult res = target.TakeDamage(in info);
            if (res.FinalDamage > 0)
            {
                ActiveHatchery?.AddActivePetXp(res.TargetKilled ? 25 : 10);
            }
        }

        private void ApplyPassiveBonus(PetDataSO data, OwnedPetState state)
        {
            float val = data.GetPassiveValueForLevel(state.Level, state.Affinity);
            int bonusAtk = data.passiveType == PetPassiveType.BonusAttack ? Mathf.RoundToInt(val) : 0;
            int bonusDef = data.passiveType == PetPassiveType.BonusDefense ? Mathf.RoundToInt(val) : 0;
            float mpRegen = data.passiveType == PetPassiveType.ManaRegenPerSecond ? val : 0f;
            int gatherPct = data.passiveType == PetPassiveType.GatherBonusPercent ? Mathf.RoundToInt(val) : 0;

            if (playerStats != null)
            {
                playerStats.ApplyPetBonuses(bonusAtk, bonusDef, mpRegen);
            }
            PickupItem.GatherBonusPercent = gatherPct;
        }

        private void ClearPassiveBonuses()
        {
            if (playerStats != null)
            {
                playerStats.ApplyPetBonuses(0, 0, 0f);
            }
            PickupItem.GatherBonusPercent = 0;
        }
    }
}
