using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Pets
{
    /// <summary>
    /// Active companion pet behavior: follows the player, auto-attacks nearby enemies,
    /// applies passive bonuses, and earns XP to evolve at level 10 (GDD §6.4).
    /// </summary>
    public sealed class PetController : MonoBehaviour
    {
        [SerializeField] private Transform playerTransform;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private Vector2 followOffset = new(-1.35f, 0.95f);

        private PetHatchery _overrideHatchery;
        private float _attackTimer;
        private readonly Collider2D[] _scanBuffer = new Collider2D[12];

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
            EventBus.Subscribe<ActivePetChangedEvent>(HandleActivePetChanged);
            RefreshVisualAndPassive();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ActivePetChangedEvent>(HandleActivePetChanged);
            ClearPassiveBonuses();
        }

        private void Start()
        {
            RefreshVisualAndPassive();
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

            FollowPlayer(data.followSpeed, dt);
            TryAutoAttack(data, state);
        }

        public void InitializeForTests(Transform player, PlayerStats stats, PetHatchery hatchery)
        {
            playerTransform = player;
            playerStats = stats;
            playerController = player != null ? player.GetComponent<PlayerController>() : null;
            _overrideHatchery = hatchery;
            RefreshVisualAndPassive();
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

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                Sprite s = data.GetSpriteForLevel(state.Level);
                if (s != null) spriteRenderer.sprite = s;
                transform.localScale = data.IsEvolved(state.Level)
                    ? new Vector3(1.25f, 1.25f, 1f)
                    : Vector3.one;
            }

            ApplyPassiveBonus(data, state.Level);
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
        }

        private void FollowPlayer(float followSpeed, float dt)
        {
            if (playerTransform == null) return;

            int facing = playerController != null ? playerController.FacingDirection : 1;
            Vector3 desired = playerTransform.position + new Vector3(followOffset.x * facing, followOffset.y + Mathf.Sin(Time.time * 3.5f) * 0.1f, 0f);
            transform.position = Vector3.Lerp(transform.position, desired, Mathf.Clamp01(followSpeed * dt));

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = facing < 0;
            }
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
            int atk = data.GetAttackForLevel(state.Level);
            float dir = 1f;
            if (target is Component c)
            {
                dir = c.transform.position.x >= transform.position.x ? 1f : -1f;
            }

            var info = new DamageInfo(atk, 1f, dir, 1.5f, gameObject);
            DamageResult res = target.TakeDamage(in info);
            if (res.FinalDamage > 0)
            {
                ActiveHatchery?.AddActivePetXp(res.TargetKilled ? 25 : 10);
            }
        }

        private void ApplyPassiveBonus(PetDataSO data, int level)
        {
            float val = data.GetPassiveValueForLevel(level);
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
