using UnityEngine;

namespace PixelFrontier.Player
{
    /// <summary>
    /// Lightweight 2D pixel-art animation controller (Idle, Walk cycle, Attack frame)
    /// without Animator overhead (GDD §9.4 mobile optimization).
    /// </summary>
    public sealed class PlayerVisualAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private PlayerController controller;

        [Header("Pixel Art Animation Frames (16 PPU, Point)")]
        [SerializeField] private Sprite idleSprite;
        [SerializeField] private Sprite walkFrameA;
        [SerializeField] private Sprite walkFrameB;
        [SerializeField] private Sprite attackSprite;
        [SerializeField] private float walkFrameRate = 7f;
        [SerializeField] private float attackAnimDuration = 0.16f;

        private float _walkTimer;
        private float _attackAnimTimer;
        private bool _wasAttacking;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (controller == null) controller = GetComponent<PlayerController>();
        }

        private void Update()
        {
            if (spriteRenderer == null) return;

            float dt = Time.deltaTime;
            bool isAttackHeld = controller != null && controller.IsAttackInputHeld;
            if (isAttackHeld && !_wasAttacking)
            {
                _attackAnimTimer = attackAnimDuration;
            }
            _wasAttacking = isAttackHeld;

            if (_attackAnimTimer > 0f)
            {
                _attackAnimTimer -= dt;
                if (attackSprite != null)
                {
                    spriteRenderer.sprite = attackSprite;
                    return;
                }
            }

            float vx = body != null ? Mathf.Abs(body.linearVelocity.x) : 0f;
            if (vx > 0.2f && walkFrameA != null && walkFrameB != null)
            {
                _walkTimer += dt * walkFrameRate;
                spriteRenderer.sprite = (Mathf.FloorToInt(_walkTimer) % 2) == 0 ? walkFrameA : walkFrameB;
            }
            else if (idleSprite != null)
            {
                _walkTimer = 0f;
                spriteRenderer.sprite = idleSprite;
            }
        }
    }
}
