using UnityEngine;

namespace PixelFrontier.Player
{
    /// <summary>
    /// Full 16-bit SNES/Terraria pixel-art animation controller (v0.7.2):
    /// Supports differentiated Vanguard & Mystic sprite sets with:
    /// - 3-frame breathing Idle
    /// - 6-frame fluid Walk cycle
    /// - Distinct Jump (rising) & Fall (descending) airborne poses
    /// - Attack strike / cast pose
    /// All sharing bottom-center feet pivots so characters never sink or float.
    /// </summary>
    public sealed class PlayerVisualAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private PlayerController controller;
        [SerializeField] private PlayerStats stats;

        [Header("Vanguard Core & Extended Frames (v0.7.2, Bottom-Center Pivot)")]
        [SerializeField] private Sprite idleSprite;
        [SerializeField] private Sprite walkFrameA;
        [SerializeField] private Sprite walkFrameB;
        [SerializeField] private Sprite attackSprite;
        [SerializeField] private Sprite[] vanguardIdleFrames;
        [SerializeField] private Sprite[] vanguardWalkFrames;
        [SerializeField] private Sprite vanguardJumpSprite;
        [SerializeField] private Sprite vanguardFallSprite;

        [Header("Mystic Core & Extended Frames (v0.7.2, Bottom-Center Pivot)")]
        [SerializeField] private Sprite mysticIdleSprite;
        [SerializeField] private Sprite mysticWalkFrameA;
        [SerializeField] private Sprite mysticWalkFrameB;
        [SerializeField] private Sprite mysticAttackSprite;
        [SerializeField] private Sprite[] mysticIdleFrames;
        [SerializeField] private Sprite[] mysticWalkFrames;
        [SerializeField] private Sprite mysticJumpSprite;
        [SerializeField] private Sprite mysticFallSprite;

        [Header("Timing")]
        [SerializeField] private float idleFrameRate = 3.2f;
        [SerializeField] private float walkFrameRate = 9.5f;
        [SerializeField] private float attackAnimDuration = 0.19f;

        private float _walkTimer;
        private float _idleTimer;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null) _baseScale = spriteRenderer.transform.localScale;
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (controller == null) controller = GetComponent<PlayerController>();
            if (stats == null) stats = GetComponent<PlayerStats>();
        }

        private void Start()
        {
            ApplyIdleFrame();
        }

        public void ApplyIdleFrame()
        {
            if (spriteRenderer == null) return;
            bool isMystic = stats != null && stats.ActiveArchetype == "Mystic";
            Sprite chosen = isMystic
                ? (mysticIdleFrames != null && mysticIdleFrames.Length > 0 && mysticIdleFrames[0] != null ? mysticIdleFrames[0] : mysticIdleSprite)
                : (vanguardIdleFrames != null && vanguardIdleFrames.Length > 0 && vanguardIdleFrames[0] != null ? vanguardIdleFrames[0] : idleSprite);
            if (chosen != null)
            {
                spriteRenderer.sprite = chosen;
            }
        }

        private void Update()
        {
            if (spriteRenderer == null) return;

            bool isMystic = stats != null && stats.ActiveArchetype == "Mystic";
            Sprite[] idles = isMystic ? mysticIdleFrames : vanguardIdleFrames;
            Sprite[] walks = isMystic ? mysticWalkFrames : vanguardWalkFrames;
            Sprite fallbackIdle = isMystic && mysticIdleSprite != null ? mysticIdleSprite : idleSprite;
            Sprite fallbackWA = isMystic && mysticWalkFrameA != null ? mysticWalkFrameA : walkFrameA;
            Sprite fallbackWB = isMystic && mysticWalkFrameB != null ? mysticWalkFrameB : walkFrameB;
            Sprite jumpSp = isMystic ? mysticJumpSprite : vanguardJumpSprite;
            Sprite fallSp = isMystic ? mysticFallSprite : vanguardFallSprite;
            Sprite atk = isMystic && mysticAttackSprite != null ? mysticAttackSprite : attackSprite;

            // 1. Attacking / Casting pose
            bool attackingNow = combat != null && (Time.time - combat.LastAttackTimestamp) <= attackAnimDuration;
            if (attackingNow && atk != null)
            {
                spriteRenderer.sprite = atk;
                spriteRenderer.transform.localScale = Vector3.Lerp(spriteRenderer.transform.localScale, new Vector3(_baseScale.x * 1.08f, _baseScale.y * 0.94f, _baseScale.z), Time.deltaTime * 22f);
                return;
            }

            // 2. Airborne Jump vs Fall pose
            if (controller != null && !controller.IsGrounded && body != null)
            {
                float vy = body.linearVelocity.y;
                if (vy > 0.35f && jumpSp != null)
                {
                    spriteRenderer.sprite = jumpSp;
                    spriteRenderer.transform.localScale = Vector3.Lerp(spriteRenderer.transform.localScale, new Vector3(_baseScale.x * 0.92f, _baseScale.y * 1.08f, _baseScale.z), Time.deltaTime * 16f);
                    return;
                }
                if (vy <= 0.35f && fallSp != null)
                {
                    spriteRenderer.sprite = fallSp;
                    spriteRenderer.transform.localScale = Vector3.Lerp(spriteRenderer.transform.localScale, new Vector3(_baseScale.x * 0.96f, _baseScale.y * 1.04f, _baseScale.z), Time.deltaTime * 14f);
                    return;
                }
            }

            spriteRenderer.transform.localScale = Vector3.Lerp(spriteRenderer.transform.localScale, _baseScale, Time.deltaTime * 16f);

            // 3. Fluid 6-frame Walk cycle
            float vx = body != null ? Mathf.Abs(body.linearVelocity.x) : 0f;
            if (vx > 0.2f)
            {
                _idleTimer = 0f;
                float speedScale = Mathf.Clamp(vx / 4.5f, 0.75f, 1.45f);
                _walkTimer += Time.deltaTime * walkFrameRate * speedScale;
                if (walks != null && walks.Length > 0)
                {
                    int idx = Mathf.FloorToInt(_walkTimer) % walks.Length;
                    if (walks[idx] != null)
                    {
                        spriteRenderer.sprite = walks[idx];
                        return;
                    }
                }
                if (fallbackWA != null && fallbackWB != null)
                {
                    spriteRenderer.sprite = (Mathf.FloorToInt(_walkTimer) % 2) == 0 ? fallbackWA : fallbackWB;
                    return;
                }
            }

            // 4. Gentle 3-frame breathing Idle cycle
            _walkTimer = 0f;
            _idleTimer += Time.deltaTime * idleFrameRate;
            if (idles != null && idles.Length > 0)
            {
                int idx = Mathf.FloorToInt(_idleTimer) % idles.Length;
                if (idles[idx] != null)
                {
                    spriteRenderer.sprite = idles[idx];
                    return;
                }
            }
            if (fallbackIdle != null)
            {
                spriteRenderer.sprite = fallbackIdle;
            }
        }
    }
}
