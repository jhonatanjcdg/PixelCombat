using UnityEngine;

namespace PixelFrontier.Player
{
    /// <summary>
    /// Lightweight 2D pixel-art animation controller supporting differentiated Vanguard & Mystic
    /// sprite sets (Idle, Walk cycle, Attack frame) with shared bottom-center feet pivots.
    /// </summary>
    public sealed class PlayerVisualAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private PlayerController controller;
        [SerializeField] private PlayerStats stats;

        [Header("Vanguard Frames (16 PPU, Point, Bottom-Center Pivot)")]
        [SerializeField] private Sprite idleSprite;
        [SerializeField] private Sprite walkFrameA;
        [SerializeField] private Sprite walkFrameB;
        [SerializeField] private Sprite attackSprite;

        [Header("Mystic Frames (16 PPU, Point, Bottom-Center Pivot)")]
        [SerializeField] private Sprite mysticIdleSprite;
        [SerializeField] private Sprite mysticWalkFrameA;
        [SerializeField] private Sprite mysticWalkFrameB;
        [SerializeField] private Sprite mysticAttackSprite;

        [Header("Timing")]
        [SerializeField] private float walkFrameRate = 7.5f;
        [SerializeField] private float attackAnimDuration = 0.16f;

        private float _walkTimer;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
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
            Sprite chosen = isMystic && mysticIdleSprite != null ? mysticIdleSprite : idleSprite;
            if (chosen != null)
            {
                spriteRenderer.sprite = chosen;
            }
        }

        private void Update()
        {
            if (spriteRenderer == null) return;

            bool isMystic = stats != null && stats.ActiveArchetype == "Mystic";
            Sprite idle = isMystic && mysticIdleSprite != null ? mysticIdleSprite : idleSprite;
            Sprite wA = isMystic && mysticWalkFrameA != null ? mysticWalkFrameA : walkFrameA;
            Sprite wB = isMystic && mysticWalkFrameB != null ? mysticWalkFrameB : walkFrameB;
            Sprite atk = isMystic && mysticAttackSprite != null ? mysticAttackSprite : attackSprite;

            bool attackingNow = combat != null && (Time.time - combat.LastAttackTimestamp) <= attackAnimDuration;
            if (attackingNow && atk != null)
            {
                spriteRenderer.sprite = atk;
                return;
            }

            float vx = body != null ? Mathf.Abs(body.linearVelocity.x) : 0f;
            if (vx > 0.2f && wA != null && wB != null)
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
    }
}
