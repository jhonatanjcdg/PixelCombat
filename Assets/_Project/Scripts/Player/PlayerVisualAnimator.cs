using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.World;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Player
{
    public enum PlayerAnimState
    {
        Idle = 0,
        Walk = 1,
        Run = 2,
        Jump = 3,
        Fall = 4,
        Land = 5,
        Attack = 6,
        Hurt = 7,
        Die = 8,
        Dodge = 9,
        CastSkill = 10,
        Gather = 11,
        Interact = 12
    }

    [System.Serializable]
    public sealed class HeroSpriteSet
    {
        public Sprite[] idle;
        public Sprite[] walk;
        public Sprite jump;
        public Sprite fall;
        public Sprite[] attack;
        public Sprite dash;

        // Hold the open eyes for two breaths. The last drawing is a short blink.
        public static int IdleIndex(float seconds)
        {
            float phase = Mathf.Repeat(seconds, 3.6f);
            if (phase >= 3.49f) return 3;
            float breath = Mathf.Repeat(phase, 1.8f);
            return breath < 0.55f || breath >= 1.5f ? 0 : breath < 1f ? 1 : 2;
        }

        public static int AttackIndex(float progress) => progress < 0.28f ? 0 : progress < 0.68f ? 1 : 2;
    }

    public sealed class PlayerVisualAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private SpriteRenderer heldItem;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private PlayerController controller;
        [SerializeField] private PlayerStats stats;
        [SerializeField] private HeroSpriteSet vanguard;
        [SerializeField] private HeroSpriteSet mystic;
        [SerializeField] private float walkFrameRate = 11f;
        [SerializeField] private float attackAnimDuration = 0.21f;

        // Pixel coordinates of the palm relative to the bottom-center pivot.
        private static readonly Vector2[] WalkGrip = { new(10, 16), new(9, 14), new(7, 16),
            new(6, 16), new(7, 14), new(9, 16) };
        private static readonly Vector2[] AttackGrip = { new(9, 21), new(13, 16), new(10, 12) };
        private float _walkTimer;
        private float _idleTimer;
        private float _landTimer;
        private float _stepFxTimer;
        private bool _wasGrounded = true;
        private Vector3 _baseScale = Vector3.one;

        public PlayerAnimState CurrentState { get; private set; } = PlayerAnimState.Idle;
        public Vector3 BaseScale => _baseScale;
        private HeroSpriteSet Frames => stats != null && stats.ActiveArchetype == "Mystic" ? mystic : vanguard;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null) _baseScale = spriteRenderer.transform.localScale;
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (controller == null) controller = GetComponent<PlayerController>();
            if (stats == null) stats = GetComponent<PlayerStats>();
        }

        private void Start() => ApplyIdleFrame();

        public void ApplyIdleFrame()
        {
            _idleTimer = 0f;
            if (spriteRenderer != null && Frames?.idle is { Length: > 0 })
                spriteRenderer.sprite = Frames.idle[0];
        }

        private void Pose(PlayerAnimState state, Sprite sprite, Vector2 palm)
        {
            CurrentState = state;
            spriteRenderer.sprite = sprite;
            if (heldItem == null || !heldItem.enabled || heldItem.sprite == null) return;

            // PlayerCombat drives rotation and recoil. Anchor the diagonal icon's
            // lower handle to the hand after those transforms have been applied.
            Transform item = heldItem.transform;
            float facing = spriteRenderer.flipX ? -1f : 1f;
            Vector3 hand = new Vector3(palm.x * facing, palm.y, 0f) / sprite.pixelsPerUnit;
            Vector3 grip = Vector3.zero;
            if (combat != null && combat.GetActivePrimaryHandItem()?.weaponAttackType != WeaponAttackType.RangedBow)
            {
                Vector3 extents = heldItem.sprite.bounds.extents;
                grip = new Vector3(facing * extents.x, extents.y, 0f) * 0.62f;
            }
            item.localPosition = hand + item.localRotation * Vector3.Scale(grip, item.localScale);
        }

        private void LateUpdate()
        {
            HeroSpriteSet frames = Frames;
            if (spriteRenderer == null || frames?.idle == null || frames.idle.Length == 0) return;
            if (stats != null && !stats.IsAlive)
            {
                CurrentState = PlayerAnimState.Die;
                spriteRenderer.sprite = frames.idle[0];
                return;
            }

            bool grounded = controller == null || controller.IsGrounded;
            if (!_wasGrounded && grounded)
            {
                _landTimer = 0.12f;
                VFXManager.Instance?.SpawnLandingDust(transform.position);
            }
            _wasGrounded = grounded;
            _landTimer -= Time.deltaTime;

            if (controller != null && controller.IsDodging)
            {
                Pose(PlayerAnimState.Dodge, frames.dash, new Vector2(10, 10));
                return;
            }

            if (combat != null && Time.time - combat.LastAttackTimestamp < attackAnimDuration)
            {
                int frame = HeroSpriteSet.AttackIndex((Time.time - combat.LastAttackTimestamp) / attackAnimDuration);
                bool casting = combat.LastWeaponAttackType is WeaponAttackType.MagicStaff or WeaponAttackType.HealingStaff;
                PlayerAnimState state = combat.LastActionKind == HotbarActionKind.Tool ? PlayerAnimState.Gather :
                    casting ? PlayerAnimState.CastSkill : PlayerAnimState.Attack;
                Pose(state, frames.attack[frame], AttackGrip[frame]);
                return;
            }

            if (!grounded && body != null)
            {
                if (body.linearVelocity.y > 0.35f)
                    Pose(PlayerAnimState.Jump, frames.jump, new Vector2(8, 20));
                else
                    Pose(PlayerAnimState.Fall, frames.fall, new Vector2(10, 17));
                return;
            }

            float vx = body != null ? Mathf.Abs(body.linearVelocity.x) : 0f;
            if (vx > 0.2f)
            {
                _idleTimer = 0f;
                _walkTimer += Time.deltaTime * walkFrameRate * Mathf.Clamp(vx / 4.5f, 0.75f, 1.45f);
                int frame = Mathf.FloorToInt(_walkTimer) % frames.walk.Length;
                Pose(vx > 5.2f ? PlayerAnimState.Run : PlayerAnimState.Walk, frames.walk[frame], WalkGrip[frame]);
                PlayFootstep(vx);
                return;
            }

            _walkTimer = 0f;
            _idleTimer += Time.deltaTime;
            int idle = HeroSpriteSet.IdleIndex(_idleTimer);
            Pose(_landTimer > 0f ? PlayerAnimState.Land : PlayerAnimState.Idle,
                frames.idle[idle], new Vector2(8, idle == 1 || idle == 2 ? 15 : 14));
        }

        private void PlayFootstep(float vx)
        {
            _stepFxTimer -= Time.deltaTime;
            if (_stepFxTimer > 0f) return;
            _stepFxTimer = vx > 5.2f ? 0.20f : 0.28f;
            VFXManager.Instance?.SpawnWalkDust(transform.position, body.linearVelocity.x);
            FootstepSurfaceType surface = WorldSelectionState.SelectedWorld != null
                ? ArtDirectionPalette.GetPalette(WorldSelectionState.SelectedWorld.biomeIdentity).SurfaceType
                : (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "02_TownHub"
                    ? ArtDirectionPalette.GetTownPalette().SurfaceType
                    : FootstepSurfaceType.Grass);
            AudioManager.Instance?.PlayFootstep(surface);
        }
    }
}
